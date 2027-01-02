using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Pone en escena a jugadores y enemigos. Cada frame copia lo que dice el juego 2D: dónde están
/// y con qué claridad se ven. A quien no se ve no se le dibuja, ni a él ni a su sombra.
/// </summary>
public partial class Actors3D : Node3D
{
    private const float CorpseSeconds = 10, BonesSeconds = 2.6f, EmergeSeconds = 0.7f, FuseNear = 70, FuseFar = 360;
    private static readonly Color Self = new("fff3da", 0.9f);

    /// <summary>Alguien en pantalla, entre el tick anterior y el actual.</summary>
    private class Track
    {
        public Character3D Body;
        public MeshInstance3D Ring;
        public StandardMaterial3D Paint;
        public Texture2D Shape;
        public Color Painted;
        public Vector2 Before, Now, Place;
        public float AngleBefore, AngleNow, Angle, Clarity, Age, BiteIn, Beat;
        public int Health;
        public bool Fresh = true;

        public void Step(Vector2 at, float angle)
        {
            bool jumped = Fresh || at.DistanceTo(Now) > 100;
            (Before, AngleBefore) = jumped ? (at, angle) : (Now, AngleNow);
            (Now, AngleNow, Fresh) = (at, angle, false);
        }

        /// <summary>
        /// Entre ticks. A quien acaba de llegar o de aparecer lejos lo coloca la red después del último tick: si no
        /// se mirara aquí, se dibujaría un momento donde estaba antes, que al entrar es la esquina del mapa.
        /// </summary>
        public void Blend(Vector2 at, float angle, float t)
        {
            if (Fresh || at.DistanceTo(Now) > 100) Step(at, angle);
            Blend(t);
        }

        private void Blend(float t) => (Place, Angle) = (Before.Lerp(Now, t), Mathf.LerpAngle(AngleBefore, AngleNow, t));
    }
    /// <summary>Quien ha caído. Sale empujado desde donde estaba y se para donde le deje la pared.</summary>
    private class Corpse
    {
        public Character3D Body;
        public Vector2 From, At, Push;
        public int Id;
        public float Life, Age, Angle, Turn, Hop, Heavy = 1;
        public bool Bled;
    }

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private readonly Dictionary<Player, Track> _players = new();
    private readonly Dictionary<Enemy, Track> _enemies = new();
    private readonly List<Corpse> _corpses = new();
    private readonly Dictionary<CharacterModel, Stack<Character3D>> _spare = new();
    private Batch3D _contact; // la sombra que los pega al suelo

    public override void _Ready()
    {
        ProcessPriority = 11;
        ProcessPhysicsPriority = 102; // después de que NetcodeSystem coloque a todos
        ShaderMaterial soft = View.Material("stain");
        soft.SetShaderParameter("shape", 2);
        AddChild(_contact = new Batch3D(new PlaneMesh { Size = Vector2.One }, soft, 128));
        Session.Projectiles.ShotShown += (id, _, _, _) => { if (Session.FindPlayer(id) is { } p && _players.TryGetValue(p, out Track t)) t.Body?.Shoot(); };
        Session.Projectiles.ImpactShown += OnImpact;
        Session.Gadgets.Launched += OnLaunch;
        Session.GameState.StateChanged += _ => Clear();
        Session.GameState.RoundStarted += Clear;
    }

    /// <summary>Lo lanza uno mismo o quien se ve justo donde sale.</summary>
    private void OnLaunch(Smoke smoke)
    {
        bool mine = smoke.Slot > 0 || Session.LocalPlayer?.PeerId == smoke.Owner;
        foreach (var (player, track) in _players)
            if (mine ? player == Session.LocalPlayer : track.Clarity > 0.1f && track.Now.DistanceTo(smoke.From) < 45)
            {
                track.Body?.Throw();
                return;
            }
    }

    private void Clear()
    {
        foreach (Corpse c in _corpses) Return(c.Body);
        _corpses.Clear();
    }

    /// <summary>De dónde sale el fogonazo de ese jugador, o null si no está en pantalla.</summary>
    public Vector3? MuzzleOf(Player player) => _players.TryGetValue(player, out Track t) && t.Body.Visible ? t.Body.Muzzle : null;
    /// <summary>Dónde se dibuja en este frame.</summary>
    public Vector2 PlaceOf(Player player) => _players.TryGetValue(player, out Track t) ? t.Place : player.Position;
    public float AngleOf(Player player) => _players.TryGetValue(player, out Track t) ? t.Angle : player.Rotation;
    /// <summary>Los jugadores de la partida, se vean o no.</summary>
    public IReadOnlyCollection<Player> People => _players.Keys;
    /// <summary>A quién se puede señalar, con lo alto que es: los rivales que se distinguen y los compañeros caídos.</summary>
    public IEnumerable<(Vector2 Place, float Height)> Tall()
    {
        foreach (var (p, t) in _players) if (p != _viewed && t.Clarity > MarkRules.ClearEnough && (p.Downed || _viewed?.IsMate(p) != true)) yield return (t.Place, p.Downed ? FallenHeight : BodyHeight);
        foreach (var (e, t) in _enemies) if (t.Clarity > MarkRules.ClearEnough) yield return (t.Place, BodyHeight * e.Kind.Scale);
    }
    /// <summary>A quién se puede disparar de lo que se ve, de atrás adelante. La lista es siempre la misma: se pregunta en cada frame.</summary>
    public List<Silhouette> Silhouettes()
    {
        _silhouettes.Clear();
        foreach (var (p, t) in _players) if (p != _viewed && p.Standing && _viewed?.IsMate(p) != true) Add(new Silhouette(t.Place, 1, t.Clarity));
        foreach (var (e, t) in _enemies) Add(new Silhouette(t.Place, e.Kind.Scale, t.Clarity));
        return _silhouettes;

        void Add(Silhouette s)
        {
            if (s.Clarity <= 0) return;
            int at = _silhouettes.Count;
            while (at > 0 && _silhouettes[at - 1].Place.Y > s.Place.Y) at--;
            _silhouettes.Insert(at, s);
        }
    }
    private readonly List<Silhouette> _silhouettes = new();
    private const float BodyHeight = 92, FallenHeight = 35;
    public float ClarityOf(Player player) => _players.TryGetValue(player, out Track t) ? t.Clarity : 0;

    // --- Altas y bajas ---

    /// <summary>Uno nuevo, guardado o no: lo usa Warmup para tenerlos hechos antes de que hagan falta.</summary>
    public Character3D Make(CharacterModel model, bool enemy)
    {
        var body = new Character3D(model, enemy);
        AddChild(body);
        foreach (ShaderMaterial material in body.Materials) View.Share(material);
        return body;
    }

    private Character3D Take(CharacterModel model, bool enemy)
    {
        if (_spare.TryGetValue(model, out var stack) && stack.Count > 0)
        {
            Character3D used = stack.Pop();
            used.Revive();
            return used;
        }
        return Make(model, enemy);
    }

    public void Return(Character3D body)
    {
        body.Visible = false;
        if (!_spare.TryGetValue(body.Model, out var stack)) _spare[body.Model] = stack = new Stack<Character3D>();
        stack.Push(body);
    }

    /// <param name="heavy">Lo que le cuesta salir empujado: 1, una persona.</param>
    private void Fall(Track track, float life, float heavy = 1, int id = 0)
    {
        track.Body.Die();
        var c = new Corpse { Body = track.Body, From = track.Place, At = track.Place, Angle = track.Angle, Turn = track.Angle, Life = life, Heavy = heavy, Id = id, Bled = heavy != 1 || id == 0 };
        _corpses.Add(c);
        Push(c);
        track.Body = null;
    }

    private const float SlideSeconds = 0.42f, LateSeconds = 0.3f, BodyRoom = 62; // tumbado, lo que ocupa hacia atrás

    /// <summary>Hacia dónde sale, según lo que se ha visto darle. Si aún no se sabe, se vuelve a preguntar (ver Slide).</summary>
    private void Push(Corpse c)
    {
        Vector2 push = Session.Moments.PushOf(c.From, c.Id) / c.Heavy;
        if (push.LengthSquared() < 1) return;
        float free = Session.Level.Visibility.FreeDistance(c.From, push.Normalized() * (push.Length() + BodyRoom)) - BodyRoom;
        // Cae de espaldas: de cara a quien le ha dado.
        (c.Push, c.Turn, c.Hop) = (push.LimitLength(Mathf.Max(0.1f, free)), (-push).Angle(), Mathf.Min(34, push.Length() * 0.26f));
        if (c.Id != 0) View.Effects.Gush(c.From, push);
    }

    private void Slide(Corpse c)
    {
        if (c.Push == Vector2.Zero && c.Age < LateSeconds) Push(c); // el impacto puede llegar algo después que la baja
        float share = 1 - Mathf.Pow(1 - Mathf.Min(1, c.Age / SlideSeconds), 3), up = Mathf.Min(1, c.Age / 0.3f);
        c.At = c.From + c.Push * share;
        c.Body.Position = Space3D.At(c.At, 4 * c.Hop * up * (1 - up));
        c.Body.Rotation = new Vector3(0, Space3D.Yaw(Mathf.LerpAngle(c.Angle, c.Turn, Mathf.Min(1, c.Age / 0.1f))), 0);
        if (c.Bled || c.Age < 0.3f) return;
        c.Bled = true;
        View.Effects.Pool(c.From + c.Push, c.Turn);
    }

    /// <summary>A quien acaba de rematar a alguien.</summary>
    public void Flourish(Player player) { if (_players.TryGetValue(player, out Track t)) t.Body?.Flourish(); }

    private Track Meet(Player player)
    {
        var track = new Track { Health = player.Health };
        _players[player] = track;
        track.Ring = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * 68 / Space3D.PixelsPerUnit }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        track.Ring.MaterialOverride = track.Paint = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = TeamLook.Ring(TeamLook.Own),
            DisableReceiveShadows = true,
        };
        AddChild(track.Ring);
        player.HealthChanged += health =>
        {
            if (!_players.TryGetValue(player, out Track t)) return;
            if (health < t.Health && health > 0 && t.Body != null) t.Body.TakeHit();
            // Solo cae en pantalla quien se estaba viendo. Al entrar a media partida puede caer alguien que aún
            // no está colocado: en 2D lo tapa la pared de la esquina, aquí no.
            if (health <= 0 && t.Health > 0 && t.Body != null && player.Visuals.WasShown && IsPlaced(t.Place))
            {
                Fall(t, CorpseSeconds, 1, player.PeerId);
            }
            t.Health = health;
            t.Fresh = true;
        };
        return track;
    }

    private Track Meet(Enemy enemy)
    {
        var track = new Track();
        _enemies[enemy] = track;
        enemy.TreeExiting += () =>
        {
            if (!_enemies.Remove(enemy, out Track gone) || gone.Body == null) return;
            if (gone.Body.Visible && gone.Clarity > 0.1f && Session.GameState.CurrentState == GameState.Playing && IsInsideTree() && !IsQueuedForDeletion()) Fall(gone, BonesSeconds, enemy.Kind.Scale > 1.2f ? 2.5f : 0.9f);
            else Return(gone.Body);
        };
        return track;
    }

    private void OnImpact(Vector2 at, Vector2 way, bool body, bool mine)
    {
        if (!body || _enemies.Count == 0) return;
        Track near = _enemies.Values.Where(t => t.Body is { Visible: true }).MinBy(t => t.Place.DistanceSquaredTo(at));
        if (near != null && near.Place.DistanceTo(at) < 60) near.Body.TakeHit();
    }

    // --- Cada tick y cada frame ---

    public override void _PhysicsProcess(double delta)
    {
        foreach (Player p in Session.Players) (_players.TryGetValue(p, out Track t) ? t : Meet(p)).Step(p.Visuals.VisualRoot.GlobalPosition, p.Rotation);
        foreach (Enemy e in Session.Enemies.All) (_enemies.TryGetValue(e, out Track t) ? t : Meet(e)).Step(e.Position, e.Rotation);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta, now = (float)Engine.GetPhysicsInterpolationFraction();
        _viewed = Session.Viewed;
        _gone.Clear();
        foreach (Player p in _players.Keys) if (!IsInstanceValid(p) || p.IsQueuedForDeletion() || !p.IsInsideTree()) _gone.Add(p);
        foreach (Player gone in _gone)
        {
            if (_players[gone].Body != null) Return(_players[gone].Body);
            _players[gone].Ring.QueueFree();
            _players.Remove(gone);
        }
        _helping.Clear();
        foreach (Player fallen in _players.Keys)
            if (fallen.Downed && fallen.ReviveShare > 0 && NearestTo(fallen.Position, Rescue.Reach, out _) is { } helper) _helping.Add(helper);
        foreach (var (player, track) in _players)
        {
            track.Blend(player.Visuals.VisualRoot.GlobalPosition, player.Rotation, now);
            Show(player, track, dt);
        }
        foreach (var (enemy, track) in _enemies)
        {
            track.Blend(enemy.Position, enemy.Rotation, now);
            Show(enemy, track, dt);
        }
        _contact.Begin();
        foreach (Track t in _players.Values) Ground(t);
        foreach (Track t in _enemies.Values) Ground(t);
        _contact.End();
        bool blind = _viewed != null && !View.Replay.On && Session.Netcode.Sight.Blind.IsBlind(_viewed.PeerId, Session.Netcode.ViewTick);
        for (int i = _corpses.Count - 1; i >= 0; i--)
        {
            Corpse c = _corpses[i];
            c.Age += dt;
            if (c.Age > c.Life)
            {
                Return(c.Body);
                _corpses.RemoveAt(i);
                continue;
            }
            Slide(c);
            float left = c.Life - c.Age;
            c.Body.Sink(Mathf.Max(0, 0.7f - left) * 0.8f);
            c.Body.Shade(Mathf.Min(1, left / 0.8f) * View.InFrame(c.At) * (blind ? BlindField.Clarity(Session.Fog.Eyes, c.At) : 1), true, dt);
        }
    }

    // Se preguntan una vez por frame: cada consulta a la sesión recorre nodos y deja basura, y la basura son tirones.
    private Player _viewed;
    private readonly List<Player> _gone = new();

    private void Ground(Track t)
    {
        if (t.Body != null && t.Clarity > 0.1f) _contact.Add(Space3D.Flat(0, Vector3.One * 92 * t.Body.Size), Space3D.At(t.Place, 0.8f), new Color(0, 0, 0, 0.85f * t.Clarity * t.Clarity));
    }

    /// <summary>
    /// Si está dentro del mapa y no en una pared. Hasta que llega su primera posición, cualquiera está en la esquina:
    /// en 2D lo tapa la pared, aquí se vería encima.
    /// </summary>
    private bool IsPlaced(Vector2 at)
    {
        if (Session.Level is not { } level || level.Bounds is { } bounds && !bounds.HasPoint(at)) return false;
        foreach (Rect2 wall in level.Visibility.Walls) if (wall.HasPoint(at)) return false;
        return true;
    }

    private readonly HashSet<Player> _helping = new();

    /// <summary>El que está de pie y a la vista más cerca de un sitio, o null.</summary>
    private Player NearestTo(Vector2 at, float reach, out float distance)
    {
        Player nearest = null;
        distance = reach;
        foreach (Player p in _players.Keys)
        {
            if (!p.Standing || !p.Visible || p.Position.DistanceTo(at) is var far && far >= distance) continue;
            (nearest, distance) = (p, far);
        }
        return nearest;
    }

    private void Show(Player p, Track t, float delta)
    {
        bool me = p == _viewed;
        t.Clarity = p.IsAlive && p.Visible && IsPlaced(t.Place) ? p.Visuals.Clarity * (me ? 1 : View.InFrame(t.Place)) : 0;
        t.Ring.Visible = t.Clarity > 0.02f;
        if (!p.IsAlive)
        {
            if (t.Body != null) t.Body.Shade(0, true, delta);
            return;
        }
        if (t.Body == null || t.Body.Model != CharacterModels.Skin(p.Skin))
        {
            if (t.Body != null) Return(t.Body);
            t.Body = Take(CharacterModels.Skin(p.Skin), enemy: false);
        }
        t.Body.Hold(p.Weapons.Current);
        t.Body.Reload(p.Weapons.Reloading || p.Visuals.RemoteReloading);
        t.Body.Carry(p == Session.LocalPlayer && p.Input.Holding > 0 && p.Gadgets[p.Input.Holding] is not Gadget.None and var held ? Guns3D.Thrown(held) : null);
        t.Body.Aims = p.Input.Aiming || p.Visuals.RemoteAiming;
        t.Body.Pose(t.Place, t.Angle, p.Velocity, p.Downed, delta, _helping.Contains(p));
        t.Body.Lean(Session.Dashes.IsDashing(p) ? p.Velocity.Angle() : null, t.Angle, delta);
        float blink = p.Invulnerable && Time.GetTicksMsec() / 120 % 2 == 0 ? 0.35f : 1;
        // La niebla no tapa a uno mismo, a los compañeros ni a quien solo ven ellos.
        t.Body.Shade(t.Clarity * blink, !me && p.ZIndex == 0, delta);

        bool teams = !me && p.Team != 0 && _viewed != null, mate = teams && _viewed.IsMate(p);
        t.Body.Mark(mate, teams && !mate);
        t.Body.Wear(!teams ? 0 : TeamLook.Suit(mate ? TeamLook.Own : TeamLook.Rival));
        Color ring = me ? Self : p.Team == 0 ? new Color(0, 0, 0, 0) : _viewed?.IsMate(p) == true ? Ui.Mate : Ui.Rival;
        t.Ring.Visible &= ring.A > 0;
        if (!t.Ring.Visible) return;
        var painted = new Color(ring, ring.A * t.Clarity);
        if (painted != t.Painted) t.Paint.AlbedoColor = t.Painted = painted;
        Texture2D shape = TeamLook.Ring(me ? TeamLook.Nobody : ring == Ui.Mate ? TeamLook.Own : TeamLook.Rival);
        if (shape != t.Shape) t.Paint.AlbedoTexture = t.Shape = shape;
        t.Ring.Position = Space3D.At(t.Place, 1.5f);
    }

    private void Show(Enemy e, Track t, float delta)
    {
        t.Clarity = e.Visible && IsPlaced(t.Place) ? e.Modulate.A * View.InFrame(t.Place) : 0;
        if (t.Body == null)
        {
            if (t.Clarity <= 0) return;
            t.Body = Take(CharacterModels.Enemy(e.Kind), enemy: true);
            t.Body.Size = e.Kind.Scale;
        }
        if (e.Visible) t.Age += delta;
        t.Body.Sink(2.2f * (1 - Mathf.SmoothStep(0, EmergeSeconds, t.Age + 0.1f)));
        t.Body.Pose(t.Place, t.Angle, e.Velocity, false, delta);
        t.Body.Shade(t.Clarity, e.ZIndex == 0, delta);

        if (e.Kind.Behaviour == EnemyBehaviour.Bomber && t.Clarity > 0)
        {
            // Le late la mecha, más deprisa cuanto más cerca tiene a alguien: avisa de que va a estallar.
            NearestTo(t.Place, FuseFar, out float gap);
            float threat = 1 - Mathf.SmoothStep(FuseNear, FuseFar, gap);
            t.Beat += delta * Mathf.Lerp(1.2f, 8, threat);
            t.Body.Fuse(Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t.Beat * Mathf.Tau), 2), threat);
        }

        // El mordisco no viaja por la red: se ve a quien está pegado a alguien a la vista.
        t.BiteIn -= delta;
        if (t.Clarity <= 0 || t.BiteIn > 0 || e.Kind.Behaviour != EnemyBehaviour.Chaser) return;
        if (!(NearestTo(t.Place, e.Radius + ProjectileSystem.PlayerRadius + 14, out _) != null)) return;
        t.Body.Attack();
        t.BiteIn = 1;
    }
}
