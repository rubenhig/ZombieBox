using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Mapa escrito como texto en el inspector: # pared, S aparición, Z trampilla de enemigos, del 1 al 9
/// una puerta, X un bidón, letras minúsculas y B las tiendas (ver Shop), cualquier otra cosa suelo.
/// Se ve también en el editor.
/// </summary>
[Tool]
public partial class TextLevel : Level
{
    public const int Cell = 64;
    private static readonly Color WallFill = new(0.23f, 0.25f, 0.29f), WallEdge = new(0.62f, 0.74f, 0.76f);

    /// <summary>La madera, algo más apagada para que resalten los personajes.</summary>
    private static readonly Color FloorTint = new(0.78f, 0.77f, 0.8f);

    private string _layout = "";
    [Export(PropertyHint.MultilineText)]
    public string Layout
    {
        get => _layout;
        set { _layout = value; QueueRedraw(); }
    }
    /// <summary>Los sitios con nombre, para avisarse, uno por línea y en casillas: «el bar: x y ancho alto».</summary>
    [Export(PropertyHint.MultilineText)] public string Places { get; set; } = "";
    [Export] public Texture2D Tiles { get; set; }
    [Export] public Vector2I FloorTile { get; set; } = new(14, 3);

    /// <summary>Los sitios con nombre y lo que ocupan, en píxeles.</summary>
    public IReadOnlyList<(string Name, Rect2 Area)> NamedPlaces => _places ??= (
        from line in Places.Split('\n')
        let parts = line.Split(':')
        where parts.Length == 2
        let n = parts[1].Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray()
        select (parts[0].Trim(), new Rect2(n[0] * Cell, n[1] * Cell, n[2] * Cell, n[3] * Cell))).ToList();
    private List<(string Name, Rect2 Area)> _places;

    /// <summary>Cómo se llama ese sitio, o null si no tiene nombre.</summary>
    public string PlaceAt(Vector2 at) => NamedPlaces.FirstOrDefault(p => p.Area.HasPoint(at)).Name;

    private string[] Rows => _layout.Split('\n').Select(r => r.TrimEnd()).Where(r => r.Length > 0).ToArray();

    public override IReadOnlyList<Vector2> PlayerSpawns => _spawns ??= Find('S');
    public override IReadOnlyList<Vector2> EnemySpawns => _hatches ??= Find('Z');
    private List<Vector2> _spawns, _hatches;

    public override Rect2? Bounds
    {
        get { string[] rows = Rows; return new Rect2(0, 0, rows.Max(r => r.Length) * Cell, rows.Length * Cell); }
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint()) return;
        var body = new StaticBody2D { Name = "Walls", CollisionLayer = 1, CollisionMask = 0 };
        foreach (Rect2 r in WallRects())
            body.AddChild(new CollisionShape2D { Position = r.GetCenter(), Shape = new RectangleShape2D { Size = r.Size } });
        AddChild(body);

        // Las paredes van sobre la niebla: siempre se ven.
        var walls = new Node2D { Name = "WallsView", ZIndex = FogOverlay.Layer + 1 };
        walls.Draw += () => DrawWalls(walls);
        AddChild(walls);
    }

    private const int MaxDoors = 9;
    private StaticBody2D _doors;

    public override IReadOnlyList<Vector2> Marks(char mark) => Find(mark);

    public override Rect2? DoorArea(int door)
    {
        List<Vector2> cells = Find((char)('1' + door));
        return cells.Count == 0 ? null : cells.Select(c => new Rect2(c, Vector2.Zero).Grow(Cell / 2f)).Aggregate((a, b) => a.Merge(b));
    }

    public override void SetDoors(int open)
    {
        Rect2[] closed = Enumerable.Range(0, MaxDoors).Where(d => (open & 1 << d) == 0).Select(DoorArea).OfType<Rect2>().ToArray();
        _doors?.QueueFree();
        _doors = null;
        if (closed.Length > 0)
        {
            _doors = new StaticBody2D { CollisionLayer = 1, CollisionMask = 0 };
            foreach (Rect2 r in closed) _doors.AddChild(new CollisionShape2D { Position = r.GetCenter(), Shape = new RectangleShape2D { Size = r.Size } });
            AddChild(_doors);
        }
        Visibility.Doors = closed;
    }

    protected override IEnumerable<Rect2> Walls() => WallRects();

    private List<Vector2> Find(char mark)
    {
        var result = new List<Vector2>();
        string[] rows = Rows;
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == mark) result.Add(new Vector2(x + 0.5f, y + 0.5f) * Cell);
        return result;
    }

    /// <summary>
    /// Paredes unidas en rectángulos grandes. Con una caja por celda, los personajes se
    /// engancharían en las juntas.
    /// </summary>
    public List<Rect2> WallRects()
    {
        string[] rows = Rows;
        var used = new HashSet<Vector2I>();
        var result = new List<Rect2>();
        bool Free(int x, int y) => y < rows.Length && x < rows[y].Length && rows[y][x] == '#' && !used.Contains(new Vector2I(x, y));

        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (!Free(x, y)) continue;
                int w = 1, h = 1;
                while (Free(x + w, y)) w++;
                while (Enumerable.Range(x, w).All(i => Free(i, y + h))) h++;
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) used.Add(new Vector2I(x + i, y + j));
                result.Add(new Rect2(x * Cell, y * Cell, w * Cell, h * Cell));
            }
        return result;
    }

    public override void _Draw()
    {
        string[] rows = Rows;
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '#' && Tiles != null)
                    DrawTextureRectRegion(Tiles, new Rect2(x * Cell, y * Cell, Cell, Cell), new Rect2(FloorTile * Cell, new Vector2(Cell, Cell)), FloorTint);
        foreach (Vector2 hatch in EnemySpawns) DrawHatch(hatch);
        if (Engine.IsEditorHint()) DrawWalls(this);
    }

    private void DrawHatch(Vector2 center)
    {
        DrawCircle(center, 27, new Color(0.13f, 0.1f, 0.1f));
        DrawArc(center, 27, 0, Mathf.Tau, 32, WallEdge.Darkened(0.45f), 4);
        for (int x = -16; x <= 16; x += 8)
        {
            float half = Mathf.Sqrt(25 * 25 - x * x);
            DrawLine(center + new Vector2(x, -half), center + new Vector2(x, half), WallEdge.Darkened(0.55f), 3);
        }
    }

    private void DrawWalls(CanvasItem target)
    {
        string[] rows = Rows;
        bool Wall(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length && rows[y][x] == '#';
        foreach (Rect2 r in WallRects()) target.DrawRect(r, WallFill);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (!Wall(x, y)) continue;
                const int e = 6;
                if (!Wall(x, y - 1) && y > 0) target.DrawRect(new Rect2(x * Cell, y * Cell, Cell, e), WallEdge);
                if (!Wall(x, y + 1) && y < rows.Length - 1) target.DrawRect(new Rect2(x * Cell, (y + 1) * Cell - e, Cell, e), WallEdge);
                if (!Wall(x - 1, y) && x > 0) target.DrawRect(new Rect2(x * Cell, y * Cell, e, Cell), WallEdge);
                if (!Wall(x + 1, y) && x < rows[y].Length - 1) target.DrawRect(new Rect2((x + 1) * Cell - e, y * Cell, e, Cell), WallEdge);
            }
    }
}
