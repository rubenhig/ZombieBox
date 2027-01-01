using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// El mapa levantado en 3D a partir de las paredes del nivel. La luz de las lámparas y la
/// distancia a las paredes se calculan una vez y van en dos texturas: no cuesta nada al jugar.
/// </summary>
public partial class Map3D : Node3D
{
    private const int Cell = TextLevel.Cell, LightTexel = 16, WallTexel = 4;
    private const float LampReach = 430, LampSpacing = 7.2f;
    /// <summary>El valor más alto que cabe en la textura de luz. El mismo que en common.gdshaderinc.</summary>
    private const float LampRange = 2.5f;

    public Rect2 Area { get; private set; }
    public Texture2D LampLight { get; private set; }
    public Texture2D WallDistance { get; private set; }
    public WallTops Tops { get; private set; }

    private readonly HashSet<Vector2I> _solid = new();
    private VisibilityMap _walls;
    private MapTheme _theme;
    private Vector2I _size;

    /// <summary>Los que necesitan la niebla y la luz (ver View3D.Share).</summary>
    public List<ShaderMaterial> Materials { get; } = new();

    public void Build(Level level, string map)
    {
        _walls = level.Visibility;
        _theme = MapTheme.For(map);
        Area = level.Bounds ?? new Rect2(0, 0, 1920, 1088);
        _size = new Vector2I(Mathf.CeilToInt(Area.Size.X / Cell), Mathf.CeilToInt(Area.Size.Y / Cell));
        foreach (Rect2 wall in _walls.Walls)
            for (int y = Mathf.RoundToInt(wall.Position.Y / Cell); y < Mathf.RoundToInt(wall.End.Y / Cell); y++)
                for (int x = Mathf.RoundToInt(wall.Position.X / Cell); x < Mathf.RoundToInt(wall.End.X / Cell); x++) _solid.Add(new Vector2I(x, y));

        List<(Vector2 At, Vector2 Out)> lamps = PlaceLamps();
        LampLight = BakeLamps(lamps);
        WallDistance = MeasureWalls();
        Tops = new WallTops(_solid, _size);

        ShaderMaterial floor = Space3D.Material("floor");
        floor.SetShaderParameter("style", _theme.Floor);
        floor.SetShaderParameter("tone_a", _theme.FloorA);
        floor.SetShaderParameter("tone_b", _theme.FloorB);
        floor.SetShaderParameter("detail", Texture(_theme.Floor switch { 1 => "wood", 2 => "tiles", _ => "concrete" }));
        Materials.Add(floor);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = Area.Size / Space3D.PixelsPerUnit }, MaterialOverride = floor,
            Position = Space3D.At(Area.GetCenter()), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        if (level is TextLevel)
        {
            ShaderMaterial hatch = Space3D.Material("hatch");
            Materials.Add(hatch);
            foreach (Vector2 at in level.EnemySpawns)
                AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * 60 / Space3D.PixelsPerUnit }, MaterialOverride = hatch, Position = Space3D.At(at, 0.6f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            ShaderMaterial iron = Space3D.Material("prop");
            iron.SetShaderParameter("readable", 1);
            Materials.Add(iron);
            var grates = new Batch3D(Shop3D.Hatch(), iron, level.EnemySpawns.Count);
            AddChild(grates);
            grates.Begin();
            foreach (Vector2 at in level.EnemySpawns) grates.Add(Basis.Identity, Space3D.At(at), Colors.White);
            grates.End();
        }

        // Lo de fuera, para que el mapa no flote en lo negro.
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = Vector2.One * 400 }, Position = Space3D.At(Area.GetCenter(), -4), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = _theme.Top.Darkened(0.72f), Roughness = 1 },
        });
        if (_solid.Count == 0) return;
        ShaderMaterial walls = Space3D.Material("wall");
        walls.SetShaderParameter("side", _theme.Side);
        walls.SetShaderParameter("top", _theme.Top);
        walls.SetShaderParameter("edge", _theme.Edge);
        walls.SetShaderParameter("stripe", _theme.Stripe);
        walls.SetShaderParameter("height", Space3D.WallHeight);
        walls.SetShaderParameter("pattern", _theme.Bricks ? 0 : 1);
        walls.SetShaderParameter("wood", Texture("wood"));
        walls.SetShaderParameter("coat", Texture("plaster"));
        Materials.Add(walls);
        AddChild(new MeshInstance3D { Mesh = WallMesh(), MaterialOverride = walls });
        AddLampBodies(lamps);
    }

    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://assets/textures/surfaces/{name}_color.jpg");

    private bool Solid(int x, int y) => _solid.Contains(new Vector2I(x, y));
    private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < _size.X && y < _size.Y;

    private ArrayMesh WallMesh()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Dictionary<Vector2I, Color> blocks = PaintBlocks();
        Color paint = Colors.White;
        void Quad(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            foreach (Vector3 p in new[] { a, b, c, a, c, d })
            {
                tool.SetColor(paint);
                tool.SetNormal(normal);
                tool.AddVertex(p);
            }
        }
        const float h = Space3D.WallHeight;
        foreach (Vector2I cell in _solid)
        {
            paint = blocks.GetValueOrDefault(cell, Colors.White);
            Vector2 a = cell * Cell, c = a + Vector2.One * Cell, b = new(c.X, a.Y), d = new(a.X, c.Y);
            Quad(Vector3.Up, Space3D.At(a, h), Space3D.At(b, h), Space3D.At(c, h), Space3D.At(d, h));
            foreach (var (way, from, to) in new[] { (Vector2I.Down, d, c), (Vector2I.Up, b, a), (Vector2I.Right, c, b), (Vector2I.Left, a, d) })
            {
                if (Solid(cell.X + way.X, cell.Y + way.Y)) continue;
                Quad(new Vector3(way.X, 0, way.Y), Space3D.At(from, h), Space3D.At(to, h), Space3D.At(to), Space3D.At(from));
            }
        }
        return tool.Commit();
    }

    /// <summary>Los grupos de paredes que no tocan el borde se visten de contenedores o cajas, cada uno de un color.</summary>
    private Dictionary<Vector2I, Color> PaintBlocks()
    {
        var paint = new Dictionary<Vector2I, Color>();
        var seen = new HashSet<Vector2I>();
        foreach (Vector2I start in _solid.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            if (!seen.Add(start)) continue;
            var group = new List<Vector2I> { start };
            for (int i = 0; i < group.Count; i++)
                foreach (Vector2I way in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                    if (_solid.Contains(group[i] + way) && seen.Add(group[i] + way)) group.Add(group[i] + way);
            if (group.Count > 12 || group.Any(c => c.X == 0 || c.Y == 0 || c.X == _size.X - 1 || c.Y == _size.Y - 1)) continue;
            Color color = _theme.Blocks[(start.X * 7 + start.Y * 3) % _theme.Blocks.Length];
            foreach (Vector2I c in group) paint[c] = new Color(color, _theme.Crates ? 0.75f : 0.5f);
        }
        return paint;
    }

    // --- Lámparas ---

    /// <summary>En las paredes y bien repartidas. Salen del mapa, así que en cada partida están en el mismo sitio.</summary>
    private List<(Vector2 At, Vector2 Out)> PlaceLamps()
    {
        var spots = new List<(Vector2 At, Vector2 Out, float Order)>();
        foreach (Vector2I cell in _solid)
            foreach (Vector2I way in new[] { Vector2I.Down, Vector2I.Left, Vector2I.Right })
            {
                Vector2I front = cell + way;
                if (!Inside(front.X, front.Y) || Solid(front.X, front.Y)) continue;
                // Primero las que miran a la cámara, y después en un orden revuelto pero fijo.
                float shuffle = Mathf.PosMod(Mathf.Sin(cell.X * 12.9898f + cell.Y * 78.233f + way.X) * 43758.547f, 1);
                spots.Add(((Vector2)cell * Cell + Vector2.One * Cell / 2 + (Vector2)way * Cell / 2, way, shuffle + (way == Vector2I.Down ? 0 : 0.6f)));
            }
        var chosen = new List<(Vector2 At, Vector2 Out)>();
        foreach (var spot in spots.OrderBy(s => s.Order))
            if (chosen.All(c => c.At.DistanceTo(spot.At) > LampSpacing * Cell)) chosen.Add((spot.At, spot.Out));
        return chosen;
    }

    private ImageTexture BakeLamps(List<(Vector2 At, Vector2 Out)> lamps)
    {
        int w = Mathf.CeilToInt(Area.Size.X / LightTexel), h = Mathf.CeilToInt(Area.Size.Y / LightTexel);
        var light = new float[w * h];
        Color color = _theme.Lamp;
        foreach (var (at, way) in lamps)
        {
            // Desde varios puntos, para que la sombra tenga el borde suave.
            Vector2[] sources = new[] { -14f, -5f, 5f, 14f }.Select(s => at + way * 10 + way.Orthogonal() * s).ToArray();
            Vector2I low = ToTexel(at - Vector2.One * LampReach), high = ToTexel(at + Vector2.One * LampReach);
            for (int y = Math.Max(0, low.Y); y <= Math.Min(h - 1, high.Y); y++)
                for (int x = Math.Max(0, low.X); x <= Math.Min(w - 1, high.X); x++)
                {
                    Vector2 point = Area.Position + new Vector2(x + 0.5f, y + 0.5f) * LightTexel;
                    float far = point.DistanceTo(at);
                    if (far >= LampReach || _walls.Walls.Any(r => r.HasPoint(point))) continue;
                    float reach = 1 - far / LampReach, strength = reach * reach / (1 + far * far / (125f * 125f)) * 1.7f;
                    light[y * w + x] += strength * sources.Count(s => _walls.LineOfSight(s, point)) / sources.Length;
                }
        }
        var image = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = light[y * w + x] / LampRange;
                image.SetPixel(x, y, new Color(Math.Min(1, l * color.R), Math.Min(1, l * color.G), Math.Min(1, l * color.B)));
            }
        return ImageTexture.CreateFromImage(Spread(image, w, h));

        Vector2I ToTexel(Vector2 p) => (Vector2I)((p - Area.Position) / LightTexel).Floor();
    }

    /// <summary>Lleva la luz un punto dentro de las paredes: al leerla junto al borde no se mezcla con lo negro de dentro.</summary>
    private static Image Spread(Image image, int w, int h)
    {
        var result = (Image)image.Duplicate();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (image.GetPixel(x, y).Luminance > 0) continue;
                Color best = Colors.Black;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (x + dx >= 0 && y + dy >= 0 && x + dx < w && y + dy < h && image.GetPixel(x + dx, y + dy) is var c && c.Luminance > best.Luminance) best = c;
                result.SetPixel(x, y, best);
            }
        return result;
    }

    private void AddLampBodies(List<(Vector2 At, Vector2 Out)> lamps)
    {
        var bulbs = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = _theme.Lamp.Lerp(Colors.White, 0.35f) };
        var metal = new StandardMaterial3D { AlbedoColor = new Color("23272d"), Roughness = 0.6f };
        foreach (var (at, way) in lamps)
        {
            var size = way.X != 0 ? new Vector3(7, 9, 26) : new Vector3(26, 9, 7);
            Add(new Vector3(size.X + 5, 5, size.Z + 5), at + way * 3, Space3D.WallHeight - 9, metal);
            Add(size, at + way * 4, Space3D.WallHeight - 16, bulbs);
        }
        void Add(Vector3 size, Vector2 at, float height, Material material) => AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size / Space3D.PixelsPerUnit }, Position = Space3D.At(at, height), MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    // --- Distancia a las paredes ---

    /// <summary>Con signo y hasta 64 px: fuera, para la sombra de contacto; dentro, para el borde claro.</summary>
    private ImageTexture MeasureWalls()
    {
        int w = Mathf.CeilToInt(Area.Size.X / WallTexel), h = Mathf.CeilToInt(Area.Size.Y / WallTexel);
        var data = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var point = new Vector2(x + 0.5f, y + 0.5f) * WallTexel;
                var cell = new Vector2I((int)point.X / Cell, (int)point.Y / Cell);
                bool solid = Solid(cell.X, cell.Y);
                float best = 64;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        Vector2I other = cell + new Vector2I(dx, dy);
                        // Fuera del mapa cuenta como pared: el canto de fuera no se ve.
                        if ((Solid(other.X, other.Y) || !Inside(other.X, other.Y)) == solid) continue;
                        Vector2 low = other * Cell;
                        best = Math.Min(best, point.DistanceTo(point.Clamp(low, low + Vector2.One * Cell)));
                    }
                data[y * w + x] = (byte)Math.Clamp(127.5f + (solid ? -best : best) * 255 / 128f, 0, 255);
            }
        return ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, Image.Format.R8, data));
    }
}
