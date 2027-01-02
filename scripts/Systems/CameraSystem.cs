using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una cámara tal como se ve ahora.</summary>
/// <param name="Rival">De un rival: rombo. De los míos: círculo. Que no dependa solo del color.</param>
/// <param name="Mine">Mía, no de un compañero.</param>
/// <param name="On">Encendida. Apagada si aún vuela o está cegada.</param>
/// <param name="Flight">De 0, al salir, a 1, en el suelo.</param>
/// <param name="Life">De 1 a 0, lo que le queda. De las de rivales no se sabe: 1.</param>
/// <param name="Clarity">Con qué claridad se ve el sitio, de 0 a 1. Las propias, siempre 1.</param>
/// <param name="From">De dónde salió y adónde va, para dibujar el vuelo.</param>
public readonly record struct CameraView(int Id, Vector2 Position, bool Rival, bool Mine, bool On, float Flight, float Life, float Clarity, Vector2 From, Vector2 To);

/// <summary>Alguien a quien está viendo una cámara de los míos.</summary>
/// <param name="OnScreen">Ya está en la pantalla: no hace falta avisar.</param>
/// <param name="Since">Segundos que lleva viéndolo.</param>
public readonly record struct CameraSighting(int CameraId, Vector2 Camera, Player Rival, Vector2 Position, bool OnScreen, float Since);

/// <summary>
/// Cámaras lanzadas: qué ven, a quién avisan y qué hay que dibujar. Las reglas están en CameraField y lo que
/// sabe cada uno lo decide el servidor en NetcodeSystem.Cameras.
/// </summary>
public partial class CameraSystem : Node2D
{
    public CameraField Field { get; } = new();
    public Sight Sight { get; set; }
    /// <summary>Tick en que se ven los demás.</summary>
    public Func<float> ViewTick { get; set; } = () => 0;
    /// <summary>A quién se sigue en esta pantalla, o null si nadie juega en ella.</summary>
    public Func<Player> Viewed { get; set; } = () => null;
    public Func<IEnumerable<Player>> Players { get; set; } = Enumerable.Empty<Player>;
    /// <summary>Con qué claridad se ve un sitio en esta pantalla.</summary>
    public Func<Vector2, float> Clarity { get; set; } = _ => 1;
    /// <summary>De un sitio del mapa a la pantalla. La vista 3D pone aquí la suya.</summary>
    public Func<Vector2, Vector2> ToScreen { get; set; }

    /// <summary>En esta pantalla sale una, cae, se rompe o pita.</summary>
    public event Action<SpyCamera> Launched, Landed, Broke, Beeped;
    /// <summary>Una cámara de los míos acaba de ver a alguien que no sale en la pantalla.</summary>
    public event Action<CameraSighting> Spotted;

    /// <summary>A quién ven ahora las cámaras de los míos: lo que necesitan la flecha del borde y la ventana pequeña.</summary>
    public IReadOnlyList<CameraSighting> Sightings => _sightings;
    private List<CameraSighting> _sightings = new();
    /// <summary>Desde cuándo y hasta cuándo se ha visto a cada uno.</summary>
    private readonly Dictionary<int, (double Since, double Last)> _seen = new();
    private double _clock;
    /// <summary>Lo que tiene que pasar sin ver a alguien para volver a avisar de él.</summary>
    private const double QuietSeconds = 3;

    public int Thrown { get; private set; }
    private readonly List<SpyCamera> _foreseen = new();
    private readonly HashSet<int> _landed = new();
    private readonly Dictionary<int, int> _beeps = new();

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 1; // las propias se ven aunque estén en la niebla
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        ToScreen ??= at => GetViewport().CanvasTransform * at;
    }

    public void Clear()
    {
        Field.Remove(_ => true);
        _foreseen.Clear();
        _landed.Clear();
        _beeps.Clear();
        _seen.Clear();
        _sightings = new();
    }

    /// <summary>Cliente: olvida las de rondas anteriores. Las de esta pueden haber llegado antes que el aviso de que empieza.</summary>
    public void ForgetBefore(int tick)
    {
        List<SpyCamera> now = Field.All.Where(c => c.OnTick - GadgetRules.FlightTicks > tick).ToList();
        Clear();
        now.ForEach(Field.Add);
    }

    /// <summary>Si alguna cámara de alguien o de los suyos ve ese sitio, sin adelantarse a nada. Cegado, no ve por ellas.</summary>
    /// <param name="body">Lo que sobresale lo que hay ahí, o null para no contar las paredes.</param>
    public bool Sees(Player player, float tick, Vector2 at, float? body) => SeenBy(player, tick, at, body) != null;

    /// <summary>La cámara que se lo enseña, o null. Si se lo enseñan la suya y la de un compañero, la suya.</summary>
    public SpyCamera SeenBy(Player player, float tick, Vector2 at, float? body)
    {
        if (player == null || Sight.Blind.IsBlind(player.PeerId, tick)) return null;
        SpyCamera mates = null;
        foreach (SpyCamera c in Field.Of(player.PeerId, tick))
        {
            if (c.Owner != player.PeerId && mates != null || Sight.Clarity(tick, c.Eyes, at, body) <= 0) continue;
            if (c.Owner == player.PeerId) return c;
            mates = c;
        }
        return mates;
    }

    private static bool IsRival(Player player, Player other) => other != player && other.IsAlive && other.Visible && !player.IsMate(other);

    /// <summary>A quién le enseñan sus cámaras, o null. Lo usan los bots: lo mismo que sabría una persona.</summary>
    public Player SpottedBy(Player player, int tick) => Field.All.Count == 0 ? null : Players().FirstOrDefault(p => IsRival(player, p) && Sees(player, tick, p.Position, 0));

    /// <summary>La cámara rival más cercana que ve alguien con sus ojos, o null.</summary>
    public SpyCamera RivalInSight(Player player, int tick, in Eyes eyes)
    {
        SpyCamera best = null;
        foreach (SpyCamera c in Field.All)
            if (tick >= c.OnTick && !c.IsOver(tick) && !Field.IsSide(player.PeerId, c, tick) && Sight.Clarity(tick, eyes, c.Position, 0) > 0.3f
                && (best == null || c.Position.DistanceSquaredTo(eyes.Position) < best.Position.DistanceSquaredTo(eyes.Position))) best = c;
        return best;
    }

    // --- Lo que pasa ---

    /// <summary>Servidor.</summary>
    /// <param name="viewTick">Tick que veía quien lanza: en su pantalla sale entonces.</param>
    public void Throw(Player player, float aim, float distance, int tick, int viewTick)
    {
        Thrown++;
        Launched?.Invoke(Field.Throw(player.PeerId, player.Position, GadgetRules.Landing(Sight.Walls, player.Position, aim, distance), Math.Clamp(viewTick, tick - ZombieBox.Netcode.ProjectileSystem.MaxRewindTicks, tick), tick));
    }

    /// <summary>Cliente: enseña ya la que acaba de lanzar, sin esperar al servidor. Solo vuela: no ve nada.</summary>
    public void Foresee(int slot, int me, Vector2 from, Vector2 to, int tick, int viewTick)
    {
        var camera = new SpyCamera { Slot = slot, Owner = me, From = from, StartTick = viewTick, Position = to, OnTick = tick + GadgetRules.FlightTicks };
        _foreseen.Add(camera);
        Launched?.Invoke(camera);
    }

    /// <summary>Cliente: descuenta lo que ha lanzado y el servidor aún no ha confirmado.</summary>
    public GadgetSlots WithoutForeseen(GadgetSlots slots)
    {
        foreach (SpyCamera c in _foreseen) if (slots.Left(c.Slot) > 0) slots = slots.Spend(c.Slot);
        return slots;
    }

    /// <summary>Cliente: lo que cuenta el servidor de una.</summary>
    public void Tell(SpyCamera told, CameraNews news)
    {
        if (news == CameraNews.Forget)
        {
            Field.Remove(c => c.Id == told.Id);
            return;
        }
        SpyCamera camera = Field.Find(told.Id);
        bool isNew = camera == null;
        if (isNew) Field.Add(camera = told);
        bool breaks = news.Broken && !camera.Broken;
        (camera.Owner, camera.EndTick, camera.BlindUntil, camera.Broken) = (news.Owner, news.EndTick, news.BlindUntil, news.Broken);
        Field.OwnersChanged();
        if (breaks) Broke?.Invoke(camera);
        if (!isNew) return;
        int known = _foreseen.RemoveAll(c => c.Owner == camera.Owner && c.OnTick == camera.OnTick);
        // Las que se descubren ya puestas no suenan al salir ni al caer.
        if (camera.StartTick == camera.OnTick) _landed.Add(camera.Id);
        else if (known == 0 && ViewTick() < camera.OnTick) Launched?.Invoke(camera);
    }

    /// <summary>Servidor: se han roto estas.</summary>
    public void Broken(List<SpyCamera> cameras)
    {
        foreach (SpyCamera c in cameras) Broke?.Invoke(c);
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        float tick = ViewTick();
        _foreseen.RemoveAll(c => tick >= c.OnTick);
        foreach (SpyCamera c in Field.All)
        {
            if (tick < c.OnTick || c.IsOver(tick)) continue;
            if (_landed.Add(c.Id)) Landed?.Invoke(c);
            // La que se ve pita donde está; las demás las hace oír el servidor, más o menos.
            int beeps = (int)(tick - c.OnTick) / SpyCamera.BeepTicks;
            if (!c.IsOn(tick) || _beeps.TryGetValue(c.Id, out int last) && last == beeps) continue;
            _beeps[c.Id] = beeps;
            if (Viewed() is { } me && IsRivalCamera(c, me) && c.Position.DistanceTo(me.Position) < SpyCamera.BeepRange && Clarity(c.Position) > 0) Beeped?.Invoke(c);
        }
        Look(tick);
        if (View3D.Current == null) QueueRedraw();
    }

    private bool IsRivalCamera(SpyCamera c, Player me) => !Field.IsSide(me.PeerId, c, ViewTick());

    /// <summary>A quién ven mis cámaras en este frame, y el aviso de los que aparecen.</summary>
    private void Look(float tick)
    {
        _sightings = new();
        if (Viewed() is not { } me || Field.All.Count == 0 || Sight.Blind.IsBlind(me.PeerId, tick)) return;
        List<SpyCamera> mine = Field.Of(me.PeerId, tick).ToList();
        if (mine.Count == 0) return;
        Rect2 screen = GetViewport().GetVisibleRect();
        foreach (Player p in Players())
        {
            if (!IsRival(me, p) || mine.Find(c => Sight.Clarity(tick, c.Eyes, p.Position, ZombieBox.Netcode.ProjectileSystem.PlayerRadius) > 0) is not { } camera) continue;
            bool again = _seen.TryGetValue(p.PeerId, out var seen) && _clock - seen.Last < QuietSeconds;
            _seen[p.PeerId] = (again ? seen.Since : _clock, _clock);
            var sighting = new CameraSighting(camera.Id, camera.Position, p, p.Position, screen.HasPoint(ToScreen(p.Position)), (float)(_clock - _seen[p.PeerId].Since));
            _sightings.Add(sighting);
            if (!again && !sighting.OnScreen) Spotted?.Invoke(sighting);
        }
    }

    // --- Dibujo ---

    /// <summary>Lo que hay que dibujar en este instante.</summary>
    public IEnumerable<CameraView> Views
    {
        get
        {
            float tick = ViewTick();
            Player me = Viewed();
            bool blind = me != null && Sight.Blind.IsBlind(me.PeerId, tick);
            return Field.All.Concat(_foreseen).Where(c => tick >= c.StartTick && !c.IsOver(tick)).Select(c =>
            {
                bool rival = me == null || IsRivalCamera(c, me);
                Vector2 at = c.InFlight(tick);
                float life = c.EndTick == int.MaxValue ? 1 : Mathf.Clamp((c.EndTick - tick) / SpyCamera.LifeTicks, 0, 1);
                return new CameraView(c.Id, at, rival, c.Owner == me?.PeerId, c.IsOn(tick), c.ProgressAt(tick), life, blind && !BlindField.Reaches(me.Position, at) ? 0 : rival ? Clarity(at) : 1, c.From, c.Position);
            });
        }
    }

    public override void _Draw()
    {
        if (View3D.Current != null) return; // las dibuja Gadgets3D
        foreach (CameraView c in Views)
        {
            if (c.Clarity <= 0) continue;
            Color color = new(c.Rival ? Ui.Rival : Ui.Mate, c.Clarity), dark = new(0.1f, 0.13f, 0.17f, c.Clarity);
            if (c.Rival) DrawColoredPolygon(new[] { c.Position + new Vector2(0, -17), c.Position + new Vector2(17, 0), c.Position + new Vector2(0, 17), c.Position + new Vector2(-17, 0) }, color);
            else DrawCircle(c.Position, 15, color);
            DrawCircle(c.Position, 9, dark);
            if (c.On) DrawCircle(c.Position, 4, new Color(1, 1, 1, c.Clarity));
            if (c.Rival || c.Flight < 1) continue;
            DrawArc(c.Position, 20, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * c.Life, 32, color, 3);
            if (c.Mine) DrawArc(c.Position, SpyCamera.Range, 0, Mathf.Tau, 96, new Color(color, c.On ? 0.3f : 0.1f), 2);
        }
    }
}
