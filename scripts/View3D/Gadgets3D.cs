using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Los aparatos en 3D: la ayuda para apuntar, lo que va por el aire y el humo. Solo lee de GadgetSystem.</summary>
public partial class Gadgets3D : Node3D
{
    private static readonly Color ReadyColor = new("fff1cf"), Short = new("ffa62b"), NotYet = new("ff5a48"), Off = new("9aa3ad"), Band = new("e8e2d2");
    private const int MaxClouds = 16, WarmFrames = 8;
    private const float ShadowHeight = 1.2f, DashGap = 30, HandHeight = 39;

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    // Cada uso, las suyas: una marca que pasa de una cosa a otra sale un frame con la medida anterior.
    private Marks3D _marks, _landings;
    private Batch3D _clouds, _cloudTops, _dashes, _grenades, _shadows, _trail;
    private Batch3D[] _batches;
    private const int MaxCameras = 16;
    private const float CameraScale = 1.9f, WreckSeconds = 5;
    private Batch3D _flashes, _cameras, _dolls, _lights;
    private Reaches3D _reaches;
    private readonly List<Mark3D> _feet = new();
    private readonly List<(Vector2 At, float Age)> _wrecks = new();
    private int _watching; // las que van en este frame
    private float _fizz;
    private ShaderMaterial[] _smoke;
    private float _clock;
    private int _warming = WarmFrames;

    public override void _Ready()
    {
        ProcessPriority = 13;
        AddChild(_marks = new Marks3D { Name = "Marks", View = View });
        AddChild(_landings = new Marks3D { Name = "Landings", View = View });
        Batch3D Batch(Mesh mesh, string shader, int capacity, int order)
        {
            ShaderMaterial material = View.Material(shader);
            material.RenderPriority = order;
            var batch = new Batch3D(mesh, material, capacity);
            AddChild(batch);
            return batch;
        }
        var sheet = new PlaneMesh { Size = Vector2.One };
        _clouds = Batch(sheet, "smoke", MaxClouds, 1);
        _cloudTops = Batch(sheet, "smoke", MaxClouds, 1);
        _dashes = Batch(sheet, "dash", 64, 20);
        _shadows = Batch(sheet, "stain", 16, 2);
        _trail = Batch(sheet, "puff", 96, 2);
        _grenades = Batch(Guns3D.Thrown(Gadget.Smoke), "prop", 16, 0);
        _grenades.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        ((ShaderMaterial)_shadows.MaterialOverride).SetShaderParameter("shape", 2);
        ((ShaderMaterial)_grenades.MaterialOverride).SetShaderParameter("readable", 1);
        _smoke = new[] { (ShaderMaterial)_clouds.MaterialOverride, (ShaderMaterial)_cloudTops.MaterialOverride };
        _smoke[1].SetShaderParameter("on_walls", true);
        Texture3D puffs = Puffs();
        foreach (ShaderMaterial m in _smoke)
        {
            m.SetShaderParameter("near", SmokeField.Near);
            m.SetShaderParameter("puffs", puffs);
        }
        AddChild(_reaches = new Reaches3D { Name = "Reaches", View = View });
        _flashes = Batch(Guns3D.Thrown(Gadget.Flash), "prop", 16, 0);
        _cameras = Batch(Guns3D.Thrown(Gadget.Camera), "prop", MaxCameras, 0);
        _dolls = Batch(Guns3D.Thrown(Gadget.Doll), "prop", 8, 0);
        foreach (Batch3D thing in new[] { _flashes, _cameras, _dolls })
        {
            thing.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            ((ShaderMaterial)thing.MaterialOverride).SetShaderParameter("readable", 1);
        }
        _lights = Batch(sheet, "glow", 48, 21);
        ((ShaderMaterial)_lights.MaterialOverride).SetShaderParameter("shape", 1);
        _batches = new[] { _clouds, _cloudTops, _dashes, _shadows, _trail, _grenades, _flashes, _cameras, _dolls, _lights };
        Session.Cameras.Broke += Break;
        Session.GameState.RoundStarted += _wrecks.Clear;
    }

    /// <summary>
    /// Bultos redondos en tres dimensiones, que encajan al repetirse: lo lejos que queda cada sitio del punto más
    /// cercano de una rejilla desordenada, a dos tamaños. Se hace una vez, en unos milisegundos.
    /// </summary>
    private static Texture3D Puffs()
    {
        const int size = 32;
        var random = new Random(7);
        var data = new float[size * size * size];
        foreach (var (cells, share) in new[] { (4, 0.72f), (8, 0.28f) })
        {
            var points = new Vector3[cells, cells, cells];
            for (int i = 0; i < points.Length; i++) points[i / cells / cells, i / cells % cells, i % cells] = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
            for (int i = 0; i < data.Length; i++)
            {
                Vector3 at = (new Vector3(i % size, i / size % size, i / size / size) + Vector3.One / 2) / size * cells;
                var cell = (Vector3I)at;
                float nearest = 1;
                for (int k = 0; k < 27; k++)
                {
                    Vector3I c = cell + new Vector3I(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1);
                    Vector3 point = c + points[Mathf.PosMod(c.X, cells), Mathf.PosMod(c.Y, cells), Mathf.PosMod(c.Z, cells)];
                    nearest = Mathf.Min(nearest, point.DistanceSquaredTo(at));
                }
                data[i] += share * (1 - Mathf.Sqrt(nearest));
            }
        }
        float least = data.Min(), most = data.Max();
        byte[] bytes = data.Select(v => (byte)(255 * (v - least) / (most - least))).ToArray();
        var layers = new Godot.Collections.Array<Image>();
        for (int z = 0; z < size; z++) layers.Add(Image.CreateFromData(size, size, false, Image.Format.R8, bytes[(z * size * size)..((z + 1) * size * size)]));
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.R8, size, size, size, false, layers);
        return texture;
    }

    /// <summary>Por dónde va un lanzamiento: sale de la mano, sube y cae al suelo. Si hay paredes en medio, les pasa por encima.</summary>
    private readonly record struct Path(Vector2 From, Vector2 To, float Rise, bool Over, bool Drops)
    {
        private const float Floor = 5, Clearance = Space3D.WallHeight + 14, Highest = 190;

        public static Path Between(VisibilityMap map, Vector2 from, Vector2 to, bool drops = false)
        {
            var path = new Path(from, to, Mathf.Clamp(from.DistanceTo(to) * 0.24f, 14, 95), drops, drops);
            if (map.WallsBetween(from, to) is not { } walls) return path;
            path = path with { Over = true };
            // Lo que tiene que subir para librar la primera y la última.
            foreach (float t in new[] { walls.First, walls.Last })
                if (path.Shape(t) > 0.02f) path = path with { Rise = Mathf.Min(Highest, Mathf.Max(path.Rise, (Clearance - path.Base(t)) / path.Shape(t))) };
            return path;
        }

        private float Base(float t) => Mathf.Lerp(Drops ? Floor : HandHeight, Floor, t);
        /// <summary>De 0 a 1. Por encima de una pared sube y baja más deprisa; lo que solo se ve caer viene ya de arriba.</summary>
        private float Shape(float t) => Drops ? 1 - Mathf.Pow(t, 4) : Over ? 1 - Mathf.Pow(Mathf.Abs(2 * t - 1), 5) : Mathf.Sin(t * Mathf.Pi);

        public Vector3 At(float t) => Space3D.At(From.Lerp(To, t), Base(t) + Shape(t) * Rise);
    }

    /// <summary>Si se dibuja lo que hay en el aire o a punto de caer ahí: lo de un rival, solo donde alcanza la vista.</summary>
    private bool Shows(Vector2 at, bool ours) => ours || Session.Effects.InSight(at);

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        foreach (ShaderMaterial m in _smoke) m.SetShaderParameter("clock", _clock);
        foreach (Batch3D batch in _batches) batch.Begin();
        _marks.Begin((float)delta);
        _landings.Begin((float)delta);
        _reaches.Begin((float)delta);
        if (_warming > 0 && Session.Level != null)
        {
            // Todo una vez bajo el suelo: así el primer humo no da un tirón (ver Warmup).
            _warming--;
            Vector2 at = View.Frame.GetCenter();
            DrawCloud(new CloudView(at, 60, 1, 0, 0), 90);
            _marks.Show(new Mark(MarkShape.Circle, at, Vector2.One * 40, ReadyColor), 90);
            Dash(Space3D.At(at, -40), Vector3.Right, 20, 6, ReadyColor);
            _trail.Add(Basis.Identity, Space3D.At(at, -40), Band);
            _shadows.Add(Basis.Identity, Space3D.At(at, -40), Colors.Black);
            foreach (Batch3D thing in new[] { _grenades, _flashes, _cameras, _dolls, _lights }) thing.Add(Basis.Identity, Space3D.At(at, -60), Colors.White);
        }
        IEnumerable<CloudView> clouds = View.Replay.On ? View.Replay.Clouds : Session.Gadgets.Clouds;
        foreach (CloudView c in clouds) DrawCloud(c);
        TellWalls(clouds);
        _watching = 0;
        if (!View.Replay.On)
        {
            foreach (FlightView f in Session.Gadgets.Flights) DrawFlight(f);
            foreach (FlightView f in Session.Dolls.Flights)
            {
                Throw(_dolls, f.From, f.To, f.Position, f.Progress, 9, 1.25f);
                _landings.Show(new Mark(MarkShape.Circle, f.To, Vector2.One * Doll.Radius, new Color(Ui.Danger, 0.4f + 0.4f * f.Progress), Fill: 0.12f, Edge: 4, Dashes: 18));
            }
            DrawFlashes(Session.Gadgets.Flashes);
            DrawCameras((float)delta);
            if (Session.Gadgets.Aiming() is { } aim) DrawAim(aim);
        }
        int pings = 0;
        if (!View.Replay.On) foreach (MarkView m in Session.Marks.All) DrawPing(m, pings++);
        for (int i = pings; i < _pings.Count; i++) _pings[i].Visible = false;
        for (int i = _watching; i < _feet.Count; i++) _feet[i].Visible = false;
        _reaches.End();
        _marks.End();
        _landings.End();
        foreach (Batch3D batch in _batches) batch.End();
    }

    /// <summary>Las más cercanas, para los costados de las paredes (ver smoked.gdshaderinc).</summary>
    private void TellWalls(IEnumerable<CloudView> clouds)
    {
        int count = 0;
        foreach (CloudView c in clouds)
            if (count < _onWalls.Length) _onWalls[count++] = new Vector4(c.Position.X, c.Position.Y, c.Radius, 1 - c.Faded * 0.3f);
        if (count == 0 && _told == 0) return;
        _told = count;
        foreach (ShaderMaterial material in View.MapMaterials)
        {
            material.SetShaderParameter(CloudCount, count);
            if (count > 0) material.SetShaderParameter(CloudList, _onWalls);
        }
    }
    private readonly Vector4[] _onWalls = new Vector4[8];
    private int _told;
    private static readonly StringName CloudCount = "cloud_count", CloudList = "clouds";

    private void DrawCloud(CloudView c, float depth = 0)
    {
        // La niebla ya cuenta como dentro los 3 píxeles de fuera: si aquí no, la nube se oscurecería de golpe al cruzar el borde.
        float away = View.Replay.On ? View.Replay.KillerAt.DistanceTo(c.Position) : Session.Viewed != null ? Session.Fog.Eyes.DistanceTo(c.Position) : float.MaxValue;
        float within = 1 - Mathf.SmoothStep(c.Radius + 3, c.Radius + 10, away);
        // Un poco mayor que la regla, para que quepa su sombra en el suelo. El color le lleva los datos al sombreador.
        Basis size = Space3D.Flat(0, Vector3.One * c.Radius * 2.7f);
        var data = new Color(c.Radius / 256, c.Grown, c.Faded, within);
        _clouds.Add(size, Space3D.At(c.Position, 1.4f - depth), data, c.Seed);
        _cloudTops.Add(size, Space3D.At(c.Position, Space3D.WallHeight + 0.6f - depth), data, c.Seed);
    }

    private void DrawFlight(FlightView f)
    {
        if (Shows(f.Position, f.Ours)) Throw(_grenades, f.From, f.To, f.Position, f.Progress, 15, 1.5f, f.Drops);
        if (!Shows(f.To, f.Ours)) return;
        // Dónde va a caer y cuánto falta: el relleno llega al borde justo al abrirse.
        _landings.Show(new Mark(MarkShape.Circle, f.To, Vector2.One * Smoke.Radius, new Color(Band, 0.7f + 0.3f * f.Progress), Fill: 0.24f, Edge: 4, Dashes: 18, Progress: f.Progress));
    }

    /// <summary>Algo por el aire: dando vueltas, con su sombra y una estela corta.</summary>
    private void Throw(Batch3D thing, Vector2 from, Vector2 to, Vector2 position, float progress, float spins, float scale, bool drops = false)
    {
        Path path = Path.Between(Session.Level.Visibility, from, to, drops);
        Vector3 at = path.At(progress);
        float angle = (to - from).Angle(), high = Mathf.Sin(progress * Mathf.Pi);
        var turn = new Basis(Vector3.Up, -angle) * new Basis(Vector3.Forward, progress * spins);
        thing.Add(turn.Scaled(Vector3.One * scale), at, Colors.White);
        _shadows.Add(Space3D.Flat(0, Vector3.One * (38 + 22 * high)), Space3D.At(position, ShadowHeight), new Color(0, 0, 0, 0.9f - 0.35f * high));
        // Una estela corta, para seguirla con la vista.
        Basis facing = View.Camera.GlobalBasis;
        for (int i = 1; i <= 9; i++)
        {
            float back = progress - i * 0.028f;
            if (back < 0) break;
            float size = (20 + i * 2.5f) / Space3D.PixelsPerUnit;
            _trail.Add(new Basis(facing.X * size, facing.Z * size, -facing.Y * size), path.At(back), new Color(1.6f, 1.5f, 1.35f, 0.75f * (1 - i / 10f)));
        }
    }

    // --- Cegadoras ---

    private void DrawFlashes(FlashSystem flashes)
    {
        foreach (FlashView f in flashes.Flights)
        {
            Color color = f.Harmless ? TeamLook.Paint(TeamLook.Own) : Ui.Accent;
            if (f.Progress < 1)
            {
                if (Shows(f.Position, f.Ours)) Throw(_flashes, f.From, f.To, f.Position, f.Progress, 19, 1.5f, f.Drops);
                continue;
            }
            if (!Shows(f.To, f.Ours)) continue;
            // En el suelo: hasta dónde va a cegar y un aro que se cierra. Parpadea cada vez más deprisa.
            _flashes.Add(new Basis(Vector3.Up, f.To.X).Scaled(Vector3.One * 1.5f), Space3D.At(f.To, 7), Colors.White);
            _reaches.Show(new Reach(f.To, Flash.Radius, new Color(color, 0.5f + 0.4f * f.Fuse), 0.1f, 4, Rays: true), Session.Level.Visibility);
            _landings.Show(new Mark(MarkShape.Circle, f.To, Vector2.One * (16 + 44 * (1 - f.Fuse)), color, Fill: 0.2f, Edge: 4.5f));
            float blink = Mathf.PosMod(f.Fuse * (3 + 4 * f.Fuse), 1) < 0.5f ? 1 : 0.25f;
            _lights.Add(Space3D.Flat(0, Vector3.One * 54), Space3D.At(f.To, 20), new Color(color, 0.7f * blink));
        }
        foreach (FlashPopView p in flashes.Pops)
        {
            // Sin destello: un aro que se abre y hollín oscuro que se va.
            float grown = Mathf.Sqrt(p.Age), left = 1 - p.Age, radius = p.Drowned ? Smoke.Radius : p.Radius;
            _landings.Show(new Mark(MarkShape.Circle, p.Position, Vector2.One * Mathf.Max(8, radius * grown), new Color(p.Drowned ? Band : Ui.Accent, 0.8f * left), Fill: 0.1f, Edge: 7));
            Basis facing = View.Camera.GlobalBasis;
            for (int i = 0; i < 12; i++)
            {
                Vector2 at = p.Position + Vector2.FromAngle(i * 2.4f) * (12 + i * 7) * grown;
                float size = (34 + 46 * grown) / Space3D.PixelsPerUnit;
                _trail.Add(new Basis(facing.X * size, facing.Z * size, -facing.Y * size), Space3D.At(at, 16 + 40 * grown), new Color(0.1f, 0.095f, 0.11f, 0.75f * left * left));
            }
        }
    }

    // --- Cámaras ---

    /// <summary>Las de los míos enseñan lo que ven y lo que les queda. De la de un rival solo se ve que está ahí.</summary>
    private void DrawCameras(float delta)
    {
        foreach (CameraView c in Session.Cameras.Views)
        {
            if (c.Clarity < 0.3f) continue;
            if (c.Flight < 1)
            {
                Throw(_cameras, c.From, c.To, c.Position, c.Flight, 12, CameraScale * 0.8f);
                continue;
            }
            int kind = c.Rival ? TeamLook.Rival : TeamLook.Own;
            Color color = TeamLook.Paint(kind);
            // Encendida gira despacio, como si buscara; apagada se queda con la cabeza caída.
            Basis pose = c.On ? new Basis(Vector3.Up, _clock * 0.9f + c.Id) : new Basis(Vector3.Up, c.Id) * new Basis(Vector3.Right, 0.55f);
            _cameras.Add(pose.Scaled(Vector3.One * CameraScale), Space3D.At(c.Position), c.On ? Colors.White : new Color(0.45f, 0.47f, 0.52f));
            _shadows.Add(Space3D.Flat(0, Vector3.One * 62), Space3D.At(c.Position, ShadowHeight), new Color(0, 0, 0, 0.7f));
            Foot().Show(c.Position, kind, c.On ? color : Off, c.Rival ? 0 : c.Life, c.On ? color : Off);
            if (c.On) _lights.Add(Space3D.Flat(0, Vector3.One * 40), Space3D.At(c.Position, 50), new Color(color, 0.45f + 0.35f * Mathf.Sin(_clock * 5 + c.Id)));
            else if ((_fizz += delta) > 0.35f)
            {
                _fizz = 0;
                View.Effects.Crackle(c.Position, 40, 4, 0);
            }
            if (c.Rival) continue;
            _reaches.Show(new Reach(c.Position, SpyCamera.Range, new Color(c.On ? color : Off, c.Mine ? 0.85f : 0.55f), c.On ? 0.17f : 0.06f, c.Mine ? 3.5f : 2.5f, Waves: c.On), Session.Level.Visibility);
        }
        // Las rotas se quedan un momento en el suelo.
        for (int i = _wrecks.Count - 1; i >= 0; i--)
        {
            var (at, age) = _wrecks[i];
            if ((age += delta) > WreckSeconds) { _wrecks.RemoveAt(i); continue; }
            _wrecks[i] = (at, age);
            if (!Session.Effects.InSight(at) || Session.Effects.Clarity(at) < 0.3f) continue;
            _cameras.Add((new Basis(Vector3.Up, at.X) * new Basis(Vector3.Right, 1.45f * Mathf.Min(1, age * 5))).Scaled(Vector3.One * CameraScale), Space3D.At(at, 5 - 40 * Mathf.Max(0, age - WreckSeconds + 0.5f)), new Color(0.3f, 0.3f, 0.33f));
        }
    }

    // --- Marcas del equipo ---

    public const float PingRadius = 40;
    private readonly List<Mark3D> _pings = new();

    /// <summary>Un aro con una cortina de luz, que se cierra al aparecer y se vacía con el tiempo. Lo que dice lo escribe MarkOverlay.</summary>
    private void DrawPing(MarkView m, int i)
    {
        if (i == _pings.Count)
        {
            var made = new Mark3D(View, PingRadius, 7, 60, 0.2f);
            AddChild(made);
            _pings.Add(made);
        }
        Color color = MarkOverlay.ColorOf(m.Kind);
        _pings[i].Show(m.Position, m.Kind is MarkKind.Enemy or MarkKind.Danger ? TeamLook.Rival : TeamLook.Own, color, m.Life);
        _pings[i].Scale = Vector3.One * Mathf.Lerp(2.4f, 1, MarkOverlay.Arrived(m));
    }

    private Mark3D Foot()
    {
        if (_watching == _feet.Count)
        {
            var foot = new Mark3D(View, 30, 7, 0, 0.18f);
            AddChild(foot);
            _feet.Add(foot);
        }
        return _feet[_watching++];
    }

    private void Break(SpyCamera camera)
    {
        // Quien la ve romperse, la ve. Si es propia y está lejos, lo cuenta el HUD.
        _wrecks.Add((camera.Position, 0));
        View.Effects.Crackle(camera.Position, 30, 16, 10);
    }

    private void Dash(Vector3 at, Vector3 along, float length, float wide, Color color)
    {
        Vector3 up = View.Camera.GlobalBasis.Z, side = up.Cross(along).Normalized();
        _dashes.Add(new Basis(along * length / Space3D.PixelsPerUnit, up, side * wide / Space3D.PixelsPerUnit), at, color, length / wide);
    }

    /// <summary>Una cruz de cara a la cámara.</summary>
    private void Cross(Vector3 at, Color color)
    {
        Basis facing = View.Camera.GlobalBasis;
        foreach (int side in new[] { -1, 1 }) Dash(at, (facing.X + facing.Y * side).Normalized(), 38, 11, color);
    }

    private void DrawAim(AimView aim)
    {
        Color color = aim.Ready ? ReadyColor : NotYet;
        _marks.Show(new Mark(MarkShape.Circle, aim.From, Vector2.One * aim.Reach, new Color(color, 0.5f), Fill: 0.05f, Edge: 2.5f));
        // El humo ocupa todo su círculo; lo que ve una cámara y lo que alcanza una cegadora se para en las paredes.
        if (aim.Gadget is Gadget.Flash or Gadget.Camera)
        {
            _reaches.Show(new Reach(aim.To, aim.Radius, color, aim.Ready ? 0.2f : 0.1f, 4.5f, Waves: aim.Gadget == Gadget.Camera && aim.Ready, Rays: aim.Gadget == Gadget.Flash), Session.Level.Visibility);
            _marks.Show(new Mark(MarkShape.Circle, aim.To, Vector2.One * 26, color, Fill: 0.3f, Edge: 3.5f, Hatched: !aim.Ready));
        }
        else _marks.Show(new Mark(MarkShape.Circle, aim.To, Vector2.One * aim.Radius, color, Fill: 0.26f, Edge: 4.5f, Hatched: !aim.Ready));
        _marks.Show(new Mark(MarkShape.Circle, aim.To, Vector2.One * 9, color, Fill: 1, Edge: 9));
        // Donde se señala no puede caer: una cruz encima. El arco lleva a donde cae de verdad.
        if (aim.Blocked) Cross(Space3D.At(aim.Wanted, Space3D.WallHeight + 6), Short);

        Path path = Path.Between(Session.Level.Visibility, aim.From, aim.To);
        // Detrás de una pared, el suelo queda medio tapado: un poste señala el sitio desde arriba.
        if (path.Over) Pole(aim.To, color);
        float length = aim.From.DistanceTo(aim.To);
        if (length < 40) return;
        // Trazos que corren hacia donde cae.
        float step = DashGap / length, start = Mathf.PosMod(_clock * 1.6f, 1) * step;
        for (float t = start + 24 / length; t < 1 - 8 / length; t += step)
        {
            Vector3 at = path.At(t), next = path.At(Mathf.Min(1, t + 0.01f));
            float shown = Mathf.Min(1, Mathf.Min((t * length - 20) / 30, (1 - t) * length / 20));
            Dash(at, (next - at).Normalized(), 19, 8.5f, new Color(color, Mathf.Clamp(shown, 0, 1)));
        }
    }

    /// <summary>Del suelo hasta por encima de las paredes, con una punta que mira hacia abajo.</summary>
    private void Pole(Vector2 at, Color color)
    {
        const float top = Space3D.WallHeight + 34;
        Dash(Space3D.At(at, top / 2 + 6), Vector3.Up, top - 12, 5, new Color(color, 0.9f));
        Basis facing = View.Camera.GlobalBasis;
        foreach (int side in new[] { -1, 1 }) Dash(Space3D.At(at, 16) + facing.X * side * 7 / Space3D.PixelsPerUnit, (Vector3.Up + facing.X * side * 0.9f).Normalized(), 22, 6, color);
    }
}
