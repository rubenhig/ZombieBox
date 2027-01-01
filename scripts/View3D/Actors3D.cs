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
    private const float CorpseSeconds = 10, BonesSeconds = 2.6f, EmergeSeconds = 0.7f;
    private static readonly Color Self = new("ffd9a0");

    /// <summary>Alguien en pantalla, entre el tick anterior y el actual.</summary>
    private class Track
    {
        public Character3D Body;
        public MeshInstance3D Ring;
        public Vector2 Before, Now, Place;
        public float AngleBefore, AngleNow, Angle, Clarity, Age, BiteIn;
        public int Health;
        public bool Fresh = true;

        public void Step(Vector2 at, float angle)
        {
            bool jumped = Fresh || at.DistanceTo(Now) > 100;
            (Before, AngleBefore) = jumped ? (at, angle) : (Now, AngleNow);
            (Now, AngleNow, Fresh) = (at, angle, false);
        }

        public void Blend(float t) => (Place, Angle) = (Before.Lerp(Now, t), Mathf.LerpAngle(AngleBefore, AngleNow, t));
    }
    private record Corpse(Character3D Body, Vector2 At, float Life) { public float Age; public float Clarity = 1; }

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
        Session.GameState.StateChanged += _ => Clear();
        Session.GameState.RoundStarted += Clear;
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
    public float ClarityOf(Player player) => _players.TryGetValue(player, out Track t) ? t.Clarity : 0;

    // --- Altas y bajas ---

    private Character3D Take(CharacterModel model, bool enemy)
    {
        if (_spare.TryGetValue(model, out var stack) && stack.Count > 0)
        {
            Character3D used = stack.Pop();
            used.Revive();
            return used;
        }
        var body = new Character3D(model, enemy);
        AddChild(body);
        foreach (ShaderMaterial material in body.Materials) View.Share(material);
        return body;
    }

    private void Return(Character3D body)
    {
        body.Visible = false;
        if (!_spare.TryGetValue(body.Model, out var stack)) _spare[body.Model] = stack = new Stack<Character3D>();
        stack.Push(body);
    }

    private void Fall(Track track, float life)
    {
        track.Body.Die();
        _corpses.Add(new Corpse(track.Body, track.Place, life) { Clarity = track.Clarity });
        track.Body = null;
    }

    private Track Meet(Player player)
    {
        var track = new Track { Health = player.Health };
        _players[player] = track;
        track.Ring = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * 62 / Space3D.PixelsPerUnit }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        var paint = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = RingTexture,
            DisableReceiveShadows = true,
        };
        track.Ring.MaterialOverride = paint;
        AddChild(track.Ring);
        player.HealthChanged += health =>
        {
            if (!_players.TryGetValue(player, out Track t)) return;
            if (health < t.Health && health > 0 && t.Body != null) t.Body.TakeHit();
            // Solo cae en pantalla quien se estaba viendo. Al entrar a media partida puede caer alguien que aún
            // no está colocado: en 2D lo tapa la pared de la esquina, aquí no.
            if (health <= 0 && t.Health > 0 && t.Body != null && player.Visuals.WasShown && !Session.Level.Visibility.Walls.Any(w => w.HasPoint(t.Place)))
            {
                View.Effects.Pool(t.Place, t.Angle);
                Fall(t, CorpseSeconds);
            }
            t.Health = health;
            t.Fresh = true;
        };
        return track;
    }

    private static Texture2D RingTexture => _ring ??= new GradientTexture2D
    {
        Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One / 2, FillTo = new Vector2(1, 0.5f),
        Gradient = new Gradient
        {
            Offsets = new[] { 0, 0.62f, 0.76f, 0.82f, 0.9f, 0.96f },
            Colors = new[] { new Color(1, 1, 1, 0.1f), new Color(1, 1, 1, 0.14f), new Color(1, 1, 1, 0.3f), Colors.White, Colors.White, new Color(1, 1, 1, 0) },
        },
    };
    private static Texture2D _ring;

    /// <summary>El de la mezcla: fino y con el canto oscuro, para que se lea también sobre el suelo iluminado.</summary>
    private static Texture2D EdgedRing => _edged ??= new GradientTexture2D
    {
        Width = 192, Height = 192, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One / 2, FillTo = new Vector2(1, 0.5f),
        Gradient = new Gradient
        {
            Offsets = new[] { 0.66f, 0.755f, 0.8f, 0.87f, 0.915f, 1 },
            Colors = new[] { new Color(0, 0, 0, 0), new Color(0.1f, 0.06f, 0.03f, 0.55f), Colors.White, Colors.White, new Color(0.1f, 0.06f, 0.03f, 0.6f), new Color(0, 0, 0, 0) },
        },
    };
    private static Texture2D _edged;

    private Track Meet(Enemy enemy)
    {
        var track = new Track();
        _enemies[enemy] = track;
        enemy.TreeExiting += () =>
        {
            if (!_enemies.Remove(enemy, out Track gone) || gone.Body == null) return;
            if (gone.Body.Visible && gone.Clarity > 0.1f && Session.GameState.CurrentState == GameState.Playing && IsInsideTree() && !IsQueuedForDeletion()) Fall(gone, BonesSeconds);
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
        foreach (Player gone in _players.Keys.Where(p => !IsInstanceValid(p) || p.IsQueuedForDeletion() || !p.IsInsideTree()).ToList())
        {
            if (_players[gone].Body != null) Return(_players[gone].Body);
            _players[gone].Ring.QueueFree();
            _players.Remove(gone);
        }
        foreach (var (player, track) in _players)
        {
            track.Blend(now);
            Show(player, track, dt);
        }
        foreach (var (enemy, track) in _enemies)
        {
            track.Blend(now);
            Show(enemy, track, dt);
        }
        _contact.Begin();
        if (Look.Current.Mixed)
            foreach (Track t in _players.Values.Concat(_enemies.Values))
                if (t.Body != null && t.Clarity > 0.1f) _contact.Add(Space3D.Flat(0, Vector3.One * 92 * t.Body.Size), Space3D.At(t.Place, 0.8f), new Color(0, 0, 0, 0.85f * t.Clarity * t.Clarity));
        _contact.End();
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
            float left = c.Life - c.Age;
            c.Body.Sink(Mathf.Max(0, 0.7f - left) * 0.8f);
            c.Body.Shade(Mathf.Min(1, left / 0.8f) * View.InFrame(c.At), true, dt);
        }
    }

    private void Show(Player p, Track t, float delta)
    {
        bool me = p == Session.Viewed;
        t.Clarity = p.IsAlive && p.Visible ? p.Visuals.Clarity * (me ? 1 : View.InFrame(t.Place)) : 0;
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
        t.Body.Pose(t.Place, t.Angle, p.Velocity, p.Downed, delta);
        float blink = p.Invulnerable && Time.GetTicksMsec() / 120 % 2 == 0 ? 0.35f : 1;
        // La niebla no tapa a uno mismo, a los compañeros ni a quien solo ven ellos.
        t.Body.Shade(t.Clarity * blink, !me && p.ZIndex == 0, delta);

        Color ring = me ? new Color(Self, 0.75f) : p.Team == 0 ? new Color(0, 0, 0, 0) : Session.Viewed?.IsMate(p) == true ? Ui.Mate : Ui.Rival;
        t.Ring.Visible &= ring.A > 0;
        var paint = (StandardMaterial3D)t.Ring.MaterialOverride;
        bool mixed = Look.Current.Mixed;
        paint.AlbedoTexture = mixed ? EdgedRing : RingTexture;
        paint.AlbedoColor = new Color(mixed && me ? new Color("fff3da") : ring, (mixed && me ? 0.9f : ring.A) * t.Clarity);
        t.Ring.Position = Space3D.At(t.Place, 1.5f);
    }

    private void Show(Enemy e, Track t, float delta)
    {
        t.Clarity = e.Visible ? e.Modulate.A * View.InFrame(t.Place) : 0;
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

        // El mordisco no viaja por la red: se ve a quien está pegado a alguien a la vista.
        t.BiteIn -= delta;
        if (t.Clarity <= 0 || t.BiteIn > 0 || e.Kind.Behaviour != EnemyBehaviour.Chaser) return;
        if (!Session.Players.Any(p => p.Standing && p.Visible && p.Position.DistanceTo(t.Place) < e.Radius + ProjectileSystem.PlayerRadius + 14)) return;
        t.Body.Attack();
        t.BiteIn = 1;
    }
}
