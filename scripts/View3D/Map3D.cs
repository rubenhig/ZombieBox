using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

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
        Floor3D[] floors = Enumerable.Range(0, MapTheme.MaxFloors).Select(i => _theme.Floors[Math.Min(i, _theme.Floors.Length - 1)]).ToArray();
        floor.SetShaderParameter("styles", floors.Select(f => (int)f.Kind).ToArray());
        floor.SetShaderParameter("tones_a", floors.Select(f => f.A).ToArray());
        floor.SetShaderParameter("tones_b", floors.Select(f => f.B).ToArray());
        floor.SetShaderParameter("zones", ZoneMap());
        foreach (var (slot, name) in new[] { ("concrete", "concrete"), ("planks", "wood"), ("tiles", "tiles") }) floor.SetShaderParameter(slot, Texture(name));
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
        (Dictionary<Vector2I, Color> crates, List<(Prop Kind, List<Vector2I> Cells)> props) = Dress();
        ShaderMaterial walls = Space3D.Material("wall");
        walls.SetShaderParameter("side", _theme.Side);
        walls.SetShaderParameter("top", _theme.Top);
        walls.SetShaderParameter("edge", _theme.Edge);
        walls.SetShaderParameter("stripe", _theme.Stripe);
        walls.SetShaderParameter("height", Space3D.WallHeight);
        walls.SetShaderParameter("pattern", (int)_theme.Walls);
        walls.SetShaderParameter("wood", Texture("wood"));
        walls.SetShaderParameter("coat", Texture("plaster"));
        Materials.Add(walls);
        HashSet<Vector2I> dressed = props.SelectMany(p => p.Cells).ToHashSet();
        AddChild(new MeshInstance3D { Mesh = WallMesh(_solid.Where(c => !dressed.Contains(c)), crates), MaterialOverride = walls });
        // La sombra de los bloques vestidos es la de la pared de siempre: más barata, y dice lo que de verdad tapa.
        if (dressed.Count > 0)
            AddChild(new MeshInstance3D
            {
                Mesh = WallMesh(dressed, crates, false), CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
                MaterialOverride = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            });
        if (level is TextLevel) Decorate(level, lamps, props);
    }

    /// <summary>Qué suelo va en cada casilla.</summary>
    private ImageTexture ZoneMap()
    {
        var data = new byte[_size.X * _size.Y];
        foreach (var (cells, floor) in _theme.Zones)
            for (int y = Math.Max(0, cells.Position.Y); y < Math.Min(_size.Y, cells.End.Y); y++)
                for (int x = Math.Max(0, cells.Position.X); x < Math.Min(_size.X, cells.End.X); x++) data[y * _size.X + x] = (byte)floor;
        return ImageTexture.CreateFromImage(Image.CreateFromData(_size.X, _size.Y, false, Image.Format.R8, data));
    }

    /// <summary>El decorado y lo pintado en el suelo: dos dibujos en total.</summary>
    private void Decorate(Level level, List<(Vector2 At, Vector2 Out)> lamps, List<(Prop Kind, List<Vector2I> Cells)> props)
    {
        var mesh = new SceneryMesh(at => Solid(Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Y / Cell)));
        var scenery = new Scenery(mesh, _theme);
        foreach (var (kind, cells) in props) scenery.Build(kind, cells);
        foreach (var (at, way) in lamps) scenery.Spotlight(at, way, _theme.Lamp);
        foreach (var (at, way, turn) in PlaceWatchers(lamps)) scenery.Watcher(at, way, turn);
        foreach (var (from, to, sag) in PlaceCables(lamps)) scenery.Cable(from, to, sag);
        ShaderMaterial set = Space3D.Material("scenery");
        set.SetShaderParameter("edge", _theme.Edge);
        set.SetShaderParameter("height", Space3D.WallHeight);
        set.SetShaderParameter("wood", Texture("wood"));
        set.SetShaderParameter("coat", Texture("plaster"));
        Materials.Add(set);
        AddChild(new MeshInstance3D { Mesh = mesh.Commit(), MaterialOverride = set, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        ShaderMaterial marking = Space3D.Material("marking");
        marking.RenderPriority = -10; // debajo de la sangre y de todo lo demás
        Materials.Add(marking);
        IEnumerable<Rect2> blocks = _walls.Walls.Where(w => w.Position.X > 0 && w.Position.Y > 0 && w.End.X < Area.End.X && w.End.Y < Area.End.Y && w.Area <= 12 * Cell * Cell);
        ArrayMesh marks = new FloorMarks((x, y) => !Inside(x, y) || Solid(x, y), _size, _theme).Build(blocks, level.EnemySpawns.ToList(), ((TextLevel)level).NamedPlaces,
            DominationMode.SpotsOf(level.PlayerSpawns, level.Visibility));
        AddChild(new MeshInstance3D { Mesh = marks, MaterialOverride = marking, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>Las cámaras de quien mira: en las paredes, lejos de los focos y entre sí.</summary>
    private List<(Vector2 At, Vector2 Out, float Turn)> PlaceWatchers(List<(Vector2 At, Vector2 Out)> lamps)
    {
        var chosen = new List<(Vector2 At, Vector2 Out, float Turn)>();
        foreach (var spot in Spots(5.1f))
            if (lamps.All(l => l.At.DistanceTo(spot.At) > 2.2f * Cell) && chosen.All(c => c.At.DistanceTo(spot.At) > 9 * Cell))
                chosen.Add((spot.At, spot.Out, (spot.Order * 7 % 1 - 0.5f) * 1.2f));
        return chosen;
    }

    /// <summary>De foco a foco, por el suelo, cuando no hay paredes en medio.</summary>
    private List<(Vector2 From, Vector2 To, float Sag)> PlaceCables(List<(Vector2 At, Vector2 Out)> lamps)
    {
        var cables = new List<(Vector2, Vector2, float)>();
        for (int i = 0; i < lamps.Count; i++)
            for (int j = i + 1; j < lamps.Count; j++)
            {
                Vector2 a = lamps[i].At + lamps[i].Out * 6, b = lamps[j].At + lamps[j].Out * 6, side = (b - a).Orthogonal().Normalized() * 30;
                if (a.DistanceTo(b) > 9.5f * Cell || cables.Count >= lamps.Count / 3) continue;
                if (_walls.LineOfSight(a, b) && _walls.LineOfSight(a + lamps[i].Out * 30 + side, b + lamps[j].Out * 30 + side) && _walls.LineOfSight(a + lamps[i].Out * 30 - side, b + lamps[j].Out * 30 - side)) cables.Add((a, b, 18));
            }
        return cables;
    }

    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://assets/textures/surfaces/{name}_color.jpg");

    private bool Solid(int x, int y) => _solid.Contains(new Vector2I(x, y));
    private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < _size.X && y < _size.Y;

    private ArrayMesh WallMesh(IEnumerable<Vector2I> cells, Dictionary<Vector2I, Color> blocks, bool tops = true)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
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
        foreach (Vector2I cell in cells)
        {
            paint = blocks.GetValueOrDefault(cell, Colors.White);
            Vector2 a = cell * Cell, c = a + Vector2.One * Cell, b = new(c.X, a.Y), d = new(a.X, c.Y);
            if (tops) Quad(Vector3.Up, Space3D.At(a, h), Space3D.At(b, h), Space3D.At(c, h), Space3D.At(d, h));
            foreach (var (way, from, to) in new[] { (Vector2I.Down, d, c), (Vector2I.Up, b, a), (Vector2I.Right, c, b), (Vector2I.Left, a, d) })
            {
                if (Solid(cell.X + way.X, cell.Y + way.Y)) continue;
                Quad(new Vector3(way.X, 0, way.Y), Space3D.At(from, h), Space3D.At(to, h), Space3D.At(to), Space3D.At(from));
            }
        }
        return tool.Commit();
    }

    /// <summary>Los grupos de paredes que no tocan el borde se visten: cajas de madera, que dibuja la propia pared, o una pieza del decorado.</summary>
    private (Dictionary<Vector2I, Color> Crates, List<(Prop Kind, List<Vector2I> Cells)> Props) Dress()
    {
        var crates = new Dictionary<Vector2I, Color>();
        var props = new List<(Prop Kind, List<Vector2I> Cells)>();
        var seen = new HashSet<Vector2I>();
        int turn = 0;
        void Dressed(Prop kind, List<Vector2I> group)
        {
            if (kind != Prop.Crates) { props.Add((kind, group)); return; }
            Color color = _theme.Crates[(group[0].X * 7 + group[0].Y * 3) % _theme.Crates.Length];
            foreach (Vector2I c in group) crates[c] = new Color(color, 0.75f);
        }
        foreach (var (area, kind) in _theme.Blocks)
            if (_solid.Where(c => area.HasPoint(c)).OrderBy(c => c.Y).ThenBy(c => c.X).ToList() is { Count: > 0 } group) Dressed(kind, group);
        if (_theme.Blocks.Length > 0) return (crates, props);
        foreach (Vector2I start in _solid.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            if (!seen.Add(start)) continue;
            var group = new List<Vector2I> { start };
            for (int i = 0; i < group.Count; i++)
                foreach (Vector2I way in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                    if (_solid.Contains(group[i] + way) && seen.Add(group[i] + way)) group.Add(group[i] + way);
            if (group.Count > 12 || group.Any(c => c.X == 0 || c.Y == 0 || c.X == _size.X - 1 || c.Y == _size.Y - 1)) continue;
            // Por turnos, para que dos vecinos no salgan iguales.
            Dressed(_theme.Props[turn++ % _theme.Props.Length], group);
        }
        return (crates, props);
    }

    // --- Lámparas ---

    /// <summary>En las paredes y bien repartidas. Salen del mapa, así que en cada partida están en el mismo sitio.</summary>
    private List<(Vector2 At, Vector2 Out)> PlaceLamps()
    {
        var chosen = new List<(Vector2 At, Vector2 Out)>();
        foreach (var spot in Spots(0))
            if (chosen.All(c => c.At.DistanceTo(spot.At) > LampSpacing * Cell)) chosen.Add((spot.At, spot.Out));
        return chosen;
    }

    /// <summary>Todos los trozos de pared donde cabe colgar algo, en un orden revuelto pero siempre igual.</summary>
    private IEnumerable<(Vector2 At, Vector2 Out, float Order)> Spots(float seed)
    {
        var spots = new List<(Vector2 At, Vector2 Out, float Order)>();
        foreach (Vector2I cell in _solid)
            foreach (Vector2I way in new[] { Vector2I.Down, Vector2I.Left, Vector2I.Right })
            {
                Vector2I front = cell + way;
                if (!Inside(front.X, front.Y) || Solid(front.X, front.Y)) continue;
                // Primero las que miran a la cámara.
                float shuffle = Mathf.PosMod(Mathf.Sin(cell.X * 12.9898f + cell.Y * 78.233f + way.X + seed) * 43758.547f, 1);
                spots.Add(((Vector2)cell * Cell + Vector2.One * Cell / 2 + (Vector2)way * Cell / 2, way, shuffle + (way == Vector2I.Down ? 0 : 0.6f)));
            }
        return spots.OrderBy(s => s.Order);
    }

    private ImageTexture BakeLamps(List<(Vector2 At, Vector2 Out)> lamps)
    {
        int w = Mathf.CeilToInt(Area.Size.X / LightTexel), h = Mathf.CeilToInt(Area.Size.Y / LightTexel);
        var light = new float[w * h];
        Color color = _theme.Lamp;
        // Desde varios puntos, para que la sombra tenga el borde suave.
        var spots = lamps.Select(l => (l.At, Sources: new[] { -14f, -5f, 5f, 14f }.Select(s => l.At + l.Out * 10 + l.Out.Orthogonal() * s).ToArray())).ToArray();
        // Son solo cuentas: una fila por núcleo.
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 point = Area.Position + new Vector2(x + 0.5f, y + 0.5f) * LightTexel;
                if (_walls.Walls.Any(r => r.HasPoint(point))) continue;
                foreach (var (at, sources) in spots)
                {
                    float far = point.DistanceTo(at);
                    if (far >= LampReach) continue;
                    float reach = 1 - far / LampReach, strength = reach * reach / (1 + far * far / (125f * 125f)) * 1.7f;
                    light[y * w + x] += strength * sources.Count(s => _walls.LineOfSight(s, point)) / sources.Length;
                }
            }
        });
        var image = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = light[y * w + x] / LampRange;
                image.SetPixel(x, y, new Color(Math.Min(1, l * color.R), Math.Min(1, l * color.G), Math.Min(1, l * color.B)));
            }
        return ImageTexture.CreateFromImage(Spread(image, w, h));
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

    // --- Distancia a las paredes ---

    /// <summary>Con signo y hasta 64 px: fuera, para la sombra de contacto; dentro, para el borde claro.</summary>
    private ImageTexture MeasureWalls()
    {
        int w = Mathf.CeilToInt(Area.Size.X / WallTexel), h = Mathf.CeilToInt(Area.Size.Y / WallTexel);
        var data = new byte[w * h];
        Parallel.For(0, h, y =>
        {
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
        });
        return ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, Image.Format.R8, data));
    }
}
