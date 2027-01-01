using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Los aparatos en 3D: la ayuda para apuntar, lo que va por el aire y el humo. Solo lee de GadgetSystem.</summary>
public partial class Gadgets3D : Node3D
{
    private static readonly Color ReadyColor = new("fff1cf"), Short = new("ffa62b"), NotYet = new("ff5a48"), Band = new("e8e2d2");
    private const int MaxClouds = 16, WarmFrames = 8;
    private const float ShadowHeight = 1.2f, DashGap = 30, HandHeight = 39;

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    // Cada uso, las suyas: una marca que pasa de una cosa a otra sale un frame con la medida anterior.
    private Marks3D _marks, _landings;
    private Batch3D _clouds, _cloudTops, _dashes, _grenades, _shadows, _trail;
    private Batch3D[] _batches;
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
        _batches = new[] { _clouds, _cloudTops, _dashes, _shadows, _trail, _grenades };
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

    /// <summary>Por dónde va un lanzamiento: sale de la mano, sube y cae al suelo.</summary>
    private static Vector3 Arc(Vector2 from, Vector2 to, float t)
    {
        float rise = Mathf.Clamp(from.DistanceTo(to) * 0.24f, 14, 95);
        return Space3D.At(from.Lerp(to, t), Mathf.Lerp(HandHeight, 5, t) + Mathf.Sin(t * Mathf.Pi) * rise);
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        foreach (ShaderMaterial m in _smoke) m.SetShaderParameter("clock", _clock);
        foreach (Batch3D batch in _batches) batch.Begin();
        _marks.Begin((float)delta);
        _landings.Begin((float)delta);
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
            _grenades.Add(Basis.Identity, Space3D.At(at, -40), Colors.White);
        }
        IEnumerable<CloudView> clouds = View.Replay.On ? View.Replay.Clouds : Session.Gadgets.Clouds;
        foreach (CloudView c in clouds) DrawCloud(c);
        TellWalls(clouds);
        if (!View.Replay.On)
        {
            foreach (FlightView f in Session.Gadgets.Flights) DrawFlight(f);
            if (Session.Gadgets.Aiming() is { } aim) DrawAim(aim);
        }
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
        Vector3 at = Arc(f.From, f.To, f.Progress);
        float angle = (f.To - f.From).Angle(), high = f.Height;
        var turn = new Basis(Vector3.Up, -angle) * new Basis(Vector3.Forward, f.Progress * 15);
        _grenades.Add(turn.Scaled(Vector3.One * 1.5f), at, Colors.White);
        _shadows.Add(Space3D.Flat(0, Vector3.One * (38 + 22 * high)), Space3D.At(f.Position, ShadowHeight), new Color(0, 0, 0, 0.9f - 0.35f * high));
        // Una estela corta, para seguirla con la vista.
        Basis facing = View.Camera.GlobalBasis;
        for (int i = 1; i <= 9; i++)
        {
            float back = f.Progress - i * 0.028f;
            if (back < 0) break;
            float size = (20 + i * 2.5f) / Space3D.PixelsPerUnit;
            _trail.Add(new Basis(facing.X * size, facing.Z * size, -facing.Y * size), Arc(f.From, f.To, back), new Color(1.6f, 1.5f, 1.35f, 0.75f * (1 - i / 10f)));
        }
        // Dónde va a caer y cuánto falta: el relleno llega al borde justo al abrirse.
        _landings.Show(new Mark(MarkShape.Circle, f.To, Vector2.One * Smoke.Radius, new Color(Band, 0.7f + 0.3f * f.Progress), Fill: 0.24f, Edge: 4, Dashes: 18, Progress: f.Progress));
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
        Color color = !aim.Ready ? NotYet : aim.Blocked ? Short : ReadyColor;
        _marks.Show(new Mark(MarkShape.Circle, aim.From, Vector2.One * aim.Reach, new Color(aim.Ready ? ReadyColor : NotYet, 0.5f), Fill: 0.05f, Edge: 2.5f));
        _marks.Show(new Mark(MarkShape.Circle, aim.To, Vector2.One * aim.Radius, color, Fill: 0.26f, Edge: 4.5f, Hatched: !aim.Ready));
        _marks.Show(new Mark(MarkShape.Circle, aim.To, Vector2.One * 9, color, Fill: 1, Edge: 9));
        // Una pared lo acorta: una cruz donde choca y, más allá, adónde se quería.
        if (aim.Blocked) Cross(Space3D.At(aim.To + (aim.Wanted - aim.To).Normalized() * 18, 24), color);
        if (aim.Ready && aim.Blocked) _marks.Show(new Mark(MarkShape.Circle, aim.Wanted, Vector2.One * 22, new Color(color, 0.75f), Fill: 0, Edge: 3.5f, Dashes: 6));

        float length = aim.From.DistanceTo(aim.To);
        if (length < 40) return;
        // Trazos que corren hacia donde cae.
        float step = DashGap / length, start = Mathf.PosMod(_clock * 1.6f, 1) * step;
        for (float t = start + 24 / length; t < 1 - 8 / length; t += step)
        {
            Vector3 at = Arc(aim.From, aim.To, t), next = Arc(aim.From, aim.To, Mathf.Min(1, t + 0.01f));
            float shown = Mathf.Min(1, Mathf.Min((t * length - 20) / 30, (1 - t) * length / 20));
            Dash(at, (next - at).Normalized(), 19, 8.5f, new Color(color, Mathf.Clamp(shown, 0, 1)));
        }
    }
}
