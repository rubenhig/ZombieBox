using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// La repetición en 3D, desde los ojos de quien te eliminó. Ocupa el mismo escenario: mientras dura se
/// esconden los de la partida y se ponen estos dos. Así no hay otro mapa ni otra cámara que dibujar, y
/// cerrada no cuesta nada. Solo sabe lo que manda el servidor en Replay; el tiempo lo lleva ReplayView.
/// </summary>
public partial class Replay3D : Node3D
{
    private const float TraceHeight = Space3D.GunHeight, GhostClarity = 0.4f, BloodSeconds = 0.6f, BlastSeconds = 0.7f;
    private static readonly Color Fire = new("ffb347"), Hot = new("fff0c0"), Bullet = new("ffe08a"), Blood = new("c4262a");

    public View3D View { get; set; }
    /// <summary>Si es ella la que se está viendo.</summary>
    public bool On { get; private set; }
    /// <summary>Lo que veía quien disparó: paredes y mirada. Hace de luz, como en la partida.</summary>
    public FogOverlay Fog { get; private set; }
    public VisibilityMap Map { get; private set; }
    /// <summary>A dónde mira la cámara y cuánto se acerca.</summary>
    public Vector2 Center { get; private set; }
    public float Zoom { get; private set; } = 1;

    /// <summary>Por dónde va, en ticks, y segundos desde el final. Los pone ReplayView.</summary>
    public float Tick { get; set; }
    public float After { get; set; }
    /// <summary>De 0 a 1, cuánto veía a la víctima.</summary>
    public float Seen { get; private set; }
    public Vector2 KillerAt { get; private set; }
    public Vector2 VictimAt { get; private set; }

    /// <summary>
    /// Nubes de humo en un tick: dónde, de qué radio y desde hace cuántos ticks. Vacío hasta que lleguen en
    /// Replay: entonces basta con ponerlo aquí y en Fog, que es quien sabe lo que tapan.
    /// </summary>
    public Func<Replay, float, IEnumerable<(Vector2 At, float Radius, float Age)>> Smokes { get; set; } = (_, _) => Array.Empty<(Vector2, float, float)>();

    /// <summary>Un disparo ya medido: hasta dónde llega, cuándo y si da al otro.</summary>
    private record Flight(ReplayShot Shot, WeaponData Weapon, float Length, float Arrives, bool Hits);

    private readonly Dictionary<(CharacterModel, bool), Character3D> _bodies = new();
    private readonly List<(ReplayBlock Block, MeshInstance3D Node)> _blocks = new();
    private Flight[] _flights = Array.Empty<Flight>();
    private Flight _last;
    private Replay _replay;
    private Character3D _killer, _victim;
    private ShaderMaterial _prop;
    private Batch3D[] _batches;
    private Batch3D _streaks, _dots, _waves, _shadows, _rings, _splats, _chunks, _puffs;
    private float _shown;
    private int _standing = -1;
    private bool _fell;

    /// <summary>El disparo que acabó con él, o null si fue una explosión.</summary>
    public WeaponData Cause => _last?.Weapon;

    public override void _Ready()
    {
        Visible = false;
        ProcessPriority = 8; // antes que su niebla y que View3D
        SetProcess(false);
        Batch3D Batch(Mesh mesh, string shader, int shape, int capacity)
        {
            ShaderMaterial material = View.Material(shader);
            if (shape >= 0) material.SetShaderParameter("shape", shape);
            var batch = new Batch3D(mesh, material, capacity);
            AddChild(batch);
            return batch;
        }
        var sheet = new PlaneMesh { Size = Vector2.One };
        _batches = new[]
        {
            _shadows = Batch(sheet, "stain", 2, 4), _rings = Batch(sheet, "stain", 1, 4), _splats = Batch(sheet, "stain", 0, 4),
            _chunks = Batch(new BoxMesh { Size = Vector3.One }, "prop", -1, 120), _puffs = Batch(sheet, "puff", -1, 400),
            _streaks = Batch(sheet, "glow", 0, 200), _dots = Batch(sheet, "glow", 1, 200), _waves = Batch(sheet, "glow", 2, 4),
        };
        _prop = View.Material("prop");
        _prop.SetShaderParameter("readable", 1);

        Fog = new FogOverlay { Name = "ReplayFog", Visible = false, VisibilityLayer = View.Session.Fog.VisibilityLayer, SightRange = () => View.Session.Fog.SightRange() };
        View.Session.GetNode("World").AddChild(Fog);
        Fog.ProcessPriority = 9;
        Fog.ProcessMode = ProcessModeEnum.Disabled;
    }

    public void Play(Replay replay, Level level, Player killer, Player victim)
    {
        _replay = replay;
        (Tick, After, _shown, _standing, _fell, _last, Seen, _ghost) = (0, 0, 0, -1, false, null, 1, 1);
        Map = new VisibilityMap(level.Visibility.Walls) { Doors = level.Visibility.Doors };
        Fog.Map = Map;
        foreach (ReplayBlock block in replay.Blocks)
        {
            var node = new MeshInstance3D { Mesh = block.Barrel ? Props3D.BarrelMesh() : Props3D.BarricadeMesh(), MaterialOverride = _prop, Position = Space3D.At(block.Rect.GetCenter()) };
            if (block.Rect.Size.Y > block.Rect.Size.X) node.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
            AddChild(node);
            _blocks.Add((block, node));
        }
        WeaponData[] weapons = killer.Weapons.Weapons;
        _flights = replay.Shots.Select(s => Measure(s, weapons[Mathf.Min(s.Weapon, weapons.Length - 1)])).ToArray();
        if (replay.BlastRadius <= 0) _last = Killing();

        (_killer, _victim) = (Dress(killer, true), Dress(victim, false));
        (KillerAt, VictimAt) = (replay.Killer[^1].Value.Position, replay.Victim[^1].Value.Position);
        (Center, Zoom) = (KillerAt, 1);
        Show(true);
    }

    public void Stop()
    {
        if (!On) return;
        foreach (var (_, node) in _blocks) node.QueueFree();
        _blocks.Clear();
        Show(false);
    }

    private void Show(bool on)
    {
        On = Visible = Fog.Visible = on;
        SetProcess(on);
        Fog.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        // Lo de la partida, que sigue su curso sin dibujarse.
        View.Session.Fog.Visible = View.Actors.Visible = View.Effects.Visible = View.Props.Visible = !on;
        foreach (Character3D body in _bodies.Values)
            if (!on || body != _killer && body != _victim) body.Shade(0, true, 0);
    }

    private Character3D Dress(Player player, bool killer)
    {
        CharacterModel model = CharacterModels.Skin(player.Skin);
        if (!_bodies.TryGetValue((model, killer), out Character3D body))
        {
            _bodies[(model, killer)] = body = new Character3D(model, false) { Paced = true };
            AddChild(body);
            foreach (ShaderMaterial material in body.Materials) View.Share(material);
        }
        body.Revive();
        int weapon = _replay.Shots.Where(s => s.ByKiller == killer).Select(s => s.Weapon).FirstOrDefault(player.Weapons.Index);
        body.Hold(player.Weapons.Weapons[Mathf.Min(weapon, player.Weapons.Weapons.Length - 1)]);
        return body;
    }

    // --- Las balas ---

    /// <summary>La sigue hasta la pared o hasta el otro, que se mueve mientras tanto.</summary>
    private Flight Measure(ReplayShot shot, WeaponData weapon)
    {
        Map.Extra = _replay.Blocks.Where(b => !b.Barrel && shot.Tick >= b.Built && shot.Tick < b.Gone).Select(b => b.Rect).ToArray();
        float perTick = weapon.BulletSpeed / Engine.PhysicsTicksPerSecond;
        Vector2 way = Vector2.FromAngle(shot.Angle);
        float length = Map.FreeDistance(shot.Position, way * perTick * weapon.LifetimeTicks);
        for (float ahead = 0; ahead < length; ahead += perTick / 2)
        {
            if (Replay.At(shot.ByKiller ? _replay.Victim : _replay.Killer, shot.Tick + ahead / perTick) is not { } other) continue;
            Vector2 to = other.Position - shot.Position;
            float along = to.Dot(way);
            if (along < ahead || along > ahead + perTick || Mathf.Abs(to.Cross(way)) > ProjectileSystem.PlayerRadius + 4) continue;
            return new Flight(shot, weapon, along, shot.Tick + along / perTick, true);
        }
        return new Flight(shot, weapon, length, shot.Tick + length / perTick, false);
    }

    /// <summary>
    /// El último que le dio. Las posiciones llegan redondeadas: si ninguno parece darle, el que le pasó más
    /// cerca, y se lleva hasta él.
    /// </summary>
    private Flight Killing()
    {
        Vector2 end = _replay.Victim[^1].Value.Position;
        int index = -1;
        float best = float.MaxValue;
        for (int i = 0; i < _flights.Length; i++)
        {
            ReplayShot shot = _flights[i].Shot;
            if (!shot.ByKiller) continue;
            Vector2 way = Vector2.FromAngle(shot.Angle), to = end - shot.Position;
            float miss = (_flights[i].Hits ? 0 : 200) + Mathf.Abs(to.Cross(way)) + Mathf.Abs(_flights[i].Arrives - Replay.Ticks) * 6;
            if (miss < best) (best, index) = (miss, i);
        }
        if (index < 0) return null;
        ReplayShot last = _flights[index].Shot;
        return _flights[index] = _flights[index] with { Length = last.Position.DistanceTo(end), Arrives = Replay.Ticks, Hits = true, Shot = last with { Angle = (end - last.Position).Angle() } };
    }

    // --- Cada frame ---

    public override void _Process(double delta)
    {
        if (Replay.At(_replay.Killer, Tick) is not { } killer) killer = _replay.Killer.First(k => k != null).Value;
        if (Replay.At(_replay.Victim, Tick) is not { } victim) victim = _replay.Victim.First(v => v != null).Value;
        float passed = (Tick - _shown) / Engine.PhysicsTicksPerSecond;
        (KillerAt, VictimAt) = (killer.Position, victim.Position);

        ShowBlocks();
        Fog.Held = (killer.Position, killer.Rotation);
        bool open = Map.CanSee(killer.Position, victim.Position, 0, ProjectileSystem.PlayerRadius);
        Seen = open ? Gaze.Clarity(killer.Position, killer.Rotation, victim.Position, Fog.SightRange()) : 0;

        Move(_killer, _replay.Killer, killer, passed);
        _killer.Shade(1, false, passed);
        foreach (Flight f in _flights)
        {
            if (Crossed(f.Shot.Tick)) (f.Shot.ByKiller ? _killer : _victim).Shoot();
            if (f.Hits && Crossed(f.Arrives)) (f.Shot.ByKiller ? _victim : _killer).TakeHit();
        }
        if (Tick < Replay.Ticks) Move(_victim, _replay.Victim, victim, passed);
        else if (!_fell)
        {
            _fell = true;
            _victim.Die();
        }
        // Cuando él no te veía, quedas como una sombra: se entiende qué sabía y qué no.
        _ghost = Mathf.MoveToward(_ghost, Mathf.Lerp(GhostClarity, 1, Seen), (float)delta * 4);
        _victim.Shade(_ghost, true, (float)delta);

        // Al final la cámara se arrima a los dos.
        float closing = Mathf.SmoothStep(Replay.Ticks - 70, Replay.Ticks, Tick);
        float apart = killer.Position.DistanceTo(victim.Position);
        Center = killer.Position.Lerp((killer.Position + victim.Position) / 2, closing);
        Zoom = Mathf.Lerp(1, Mathf.Clamp(780 / (apart + 320), 1, 1.55f), closing);

        foreach (Batch3D batch in _batches) batch.Begin();
        foreach (var (at, color, seen) in new[] { (killer.Position, Ui.Danger, 1f), (victim.Position, Ui.Good, _ghost) })
        {
            _shadows.Add(Space3D.Flat(0, Vector3.One * 92), Space3D.At(at, 0.8f), new Color(0, 0, 0, 0.8f * seen));
            _rings.Add(Space3D.Flat(0, Vector3.One * 66), Space3D.At(at, 1.5f), new Color(color, seen));
        }
        foreach (Flight f in _flights) Draw(f);
        if (Tick >= Replay.Ticks) DrawEnd();
        foreach (var (at, radius, age) in Smokes(_replay, Tick)) DrawSmoke(at, radius, age);
        foreach (Batch3D batch in _batches) batch.End();
        _shown = Tick;
    }
    private float _ghost = 1;

    private bool Crossed(float tick) => _shown < tick && Tick >= tick;

    /// <summary>Lo coloca y lo anima a su ritmo, con la velocidad que sale de su recorrido.</summary>
    private void Move(Character3D body, (Vector2 Position, float Rotation)?[] track, (Vector2 Position, float Rotation) now, float passed)
    {
        const float around = Replay.Step * 1.5f;
        Vector2 speed = Replay.At(track, Tick - around) is { } a && Replay.At(track, Tick + around) is { } b ? (b.Position - a.Position) / (2 * around) * Engine.PhysicsTicksPerSecond : Vector2.Zero;
        body.Pose(now.Position, now.Rotation, speed, false, passed);
    }

    private void ShowBlocks()
    {
        int standing = 0;
        for (int i = 0; i < _blocks.Count; i++)
        {
            bool up = Tick >= _blocks[i].Block.Built && Tick < _blocks[i].Block.Gone;
            _blocks[i].Node.Visible = up;
            if (up) standing = standing * 31 + i + 1;
        }
        if (standing == _standing) return;
        _standing = standing;
        Map.Extra = _blocks.Where(b => b.Node.Visible && !b.Block.Barrel).Select(b => b.Block.Rect).ToArray();
    }

    // Todo sale del tick, sin guardar nada entre frames: así vale a cualquier velocidad.

    private void Draw(Flight f)
    {
        if (Tick < f.Shot.Tick) return;
        float age = (Tick - f.Shot.Tick) / Engine.PhysicsTicksPerSecond + (Tick >= Replay.Ticks ? After : 0);
        Vector2 way = Vector2.FromAngle(f.Shot.Angle);
        float share = Mathf.Clamp((Tick - f.Shot.Tick) / Mathf.Max(f.Arrives - f.Shot.Tick, 0.01f), 0, 1), gone = f.Length * share;
        bool last = f == _last;
        Color color = f.Shot.ByKiller ? Bullet : new Color("9fd8ff");
        if (share < 1) Streak(f.Shot.Position, f.Shot.Angle, Mathf.Max(0, gone - 70), gone, 15, new Color(color, 1));
        // El camino queda dibujado un momento; el de la bala que acabó contigo, hasta el final.
        float trace = last ? 0.85f : 0.3f * Mathf.Max(0, 1 - age / 0.5f);
        if (trace > 0 && gone > 8)
        {
            Line(f.Shot.Position, f.Shot.Angle, gone, last ? 9 : 5, new Color(last ? new Color("ff5a3a") : color, trace));
            if (last) Line(f.Shot.Position, f.Shot.Angle, gone, 3, new Color(Hot, 0.8f));
        }
        if (age < 0.09f)
        {
            Basis facing = View.Camera.GlobalBasis;
            float size = 70 * (1 - age / 0.09f) / Space3D.PixelsPerUnit;
            Vector3 muzzle = Space3D.At(f.Shot.Position + way * 30, TraceHeight);
            _dots.Add(new Basis(facing.X * size * 1.5f, facing.Z, -facing.Y * size * 1.5f), muzzle, new Color(Fire, 1));
            _dots.Add(new Basis(facing.X * size * 0.7f, facing.Z, -facing.Y * size * 0.7f), muzzle, new Color(Hot, 1));
        }
        if (f.Hits && Tick >= f.Arrives) DrawBlood(f.Shot.Position + way * f.Length, f.Shot.Angle, (Tick - f.Arrives) / Engine.PhysicsTicksPerSecond + (Tick >= Replay.Ticks ? After : 0), f.Shot.Tick, last ? 22 : 9);
    }

    /// <summary>Un trazo que se afila hacia atrás.</summary>
    private void Streak(Vector2 from, float angle, float tail, float head, float wide, Color color)
    {
        Vector2 way = Vector2.FromAngle(angle);
        float length = head - tail + 8;
        _streaks.Add(Space3D.Flat(angle, new Vector3(length, 1, wide)), Space3D.At(from + way * (head - length / 2), TraceHeight), color);
        _streaks.Add(Space3D.Flat(angle, new Vector3(length * 0.7f, 1, wide / 2)), Space3D.At(from + way * (head - length * 0.35f), TraceHeight + 0.5f), new Color(Colors.White, color.A));
        _dots.Add(Space3D.Flat(angle, new Vector3(64, 1, 40)), Space3D.At(from + way * head, 2), new Color(color, 0.16f));
    }

    /// <summary>Una línea pareja: varios trazos solapados, que cada uno se apaga por detrás.</summary>
    private void Line(Vector2 from, float angle, float length, float wide, Color color)
    {
        const float piece = 60;
        Vector2 way = Vector2.FromAngle(angle);
        for (float head = length; head > 0; head -= piece / 2)
        {
            float size = Mathf.Min(piece, head);
            _streaks.Add(Space3D.Flat(angle, new Vector3(size, 1, wide)), Space3D.At(from + way * (head - size / 2), TraceHeight - 0.5f), new Color(color, color.A * 0.6f));
        }
    }

    private void DrawBlood(Vector2 at, float angle, float age, int seed, int count)
    {
        if (age > BloodSeconds) return;
        var random = new Random(seed);
        float Between(float from, float to) => from + (float)random.NextDouble() * (to - from);
        for (int i = 0; i < count; i++)
        {
            Vector3 speed = (Space3D.Direction(angle + Between(-0.8f, 0.8f)) + Vector3.Up * Between(0, 0.9f)) * Between(50, 240);
            Vector3 place = new Vector3(at.X, TraceHeight, at.Y) + speed * age + Vector3.Down * 280 * age * age;
            float size = Between(2.5f, 6) * Mathf.Min(1, (1 - age / BloodSeconds) * 3);
            if (place.Y > 0) _chunks.Add(Basis.Identity.Scaled(Vector3.One * size / Space3D.PixelsPerUnit), place / Space3D.PixelsPerUnit, Blood.Lightened(Between(0, 0.15f)));
        }
    }

    private void DrawEnd()
    {
        float grown = Mathf.Min(1, 0.3f + After * 1.4f);
        _splats.Add(Space3D.Flat(0.6f, Vector3.One * 92 * grown), Space3D.At(VictimAt, 0.6f), new Color(Blood.Darkened(0.25f), 0.9f), 0.37f);
        if (_replay.BlastRadius <= 0) return;
        // El alcance se queda marcado: se ve por cuánto te pilló.
        float t = Mathf.Min(1, After / BlastSeconds);
        _waves.Add(Space3D.Flat(0, Vector3.One * _replay.BlastRadius * 2.1f * Mathf.Sqrt(t)), Space3D.At(_replay.BlastAt, 6), new Color(Fire, Mathf.Max(0.55f, 1 - t)));
        Basis facing = View.Camera.GlobalBasis;
        float size = _replay.BlastRadius * 2 * (1 - t) / Space3D.PixelsPerUnit;
        if (t < 1) _dots.Add(new Basis(facing.X * size, facing.Z, -facing.Y * size), Space3D.At(_replay.BlastAt, 22), new Color(Hot, 1 - t));
    }

    private void DrawSmoke(Vector2 at, float radius, float age)
    {
        Basis facing = View.Camera.GlobalBasis;
        // Bolas repartidas en espiral, que giran despacio. Dejan adivinar lo que hay dentro.
        const int count = 34;
        for (int i = 0; i < count; i++)
        {
            float far = Mathf.Sqrt((i + 0.5f) / count), turn = i * 2.4f + age * 0.004f * (i % 2 == 0 ? 1 : -1);
            float size = radius * (0.75f - 0.25f * far) * 1.3f / Space3D.PixelsPerUnit;
            Vector2 place = at + Vector2.FromAngle(turn) * radius * far * 0.82f;
            _puffs.Add(new Basis(facing.X * size, facing.Z * size, -facing.Y * size), Space3D.At(place, 16 + 26 * (1 - far) + i % 5 * 5), new Color(0.72f, 0.75f, 0.8f, 0.3f));
        }
    }
}
