using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Lo pintado y lo tirado en el suelo de un mapa: números, flechas, franjas, manchas y papeles. Es plano y no
/// para nada. Sale del propio mapa, así que en cada partida está en el mismo sitio.
/// </summary>
public class FloorMarks
{
    private const float Cell = TextLevel.Cell, Lift = 0.35f;
    private enum Ink { Whole, Worn, Stain }

    private readonly SurfaceTool _tool = new();
    private readonly Func<int, int, bool> _solid;
    private readonly Vector2I _size;
    private readonly MapTheme _theme;
    private readonly Random _dice = new(7);

    public FloorMarks(Func<int, int, bool> solid, Vector2I size, MapTheme theme)
    {
        (_solid, _size, _theme) = (solid, size, theme);
        _tool.Begin(Mesh.PrimitiveType.Triangles);
    }

    private float Roll(float low, float high) => low + (float)_dice.NextDouble() * (high - low);

    private void Point(Vector2 at, Vector2 uv, Color color, Ink ink)
    {
        _tool.SetColor(color);
        _tool.SetNormal(Vector3.Up);
        _tool.SetUV(uv);
        _tool.SetUV2(new Vector2((int)ink, 0));
        _tool.AddVertex(Space3D.At(at, Lift));
    }

    private void Patch(Vector2 center, Vector2 size, float angle, Color color, Ink ink)
    {
        Vector2 P(float x, float y) => center + (new Vector2(x, y) * size / 2).Rotated(angle);
        foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, -1), (1, 1), (-1, 1) }) Point(P(x, y), new Vector2(x + 1, y + 1) / 2, color, ink);
    }

    private void Arrow(Vector2 at, float angle, Color color)
    {
        Patch(at - Vector2.Right.Rotated(angle) * 16, new Vector2(52, 13), angle, color, Ink.Worn);
        foreach (Vector2 p in new Vector2[] { new(8, -22), new(42, 0), new(8, 22) }) Point(at + p.Rotated(angle), Vector2.Zero, color, Ink.Worn);
    }

    private void Write(Vector2 at, string text, float size, float angle, Color color)
    {
        // Las letras como triángulos planos: salen nítidas y van en el mismo dibujo que lo demás.
        var mesh = new TextMesh { Text = text, FontSize = 64, PixelSize = size / 64f, Depth = 0, CurveStep = 4 };
        Godot.Collections.Array arrays = mesh.GetMeshArrays();
        if (arrays.Count == 0) return;
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        foreach (int i in order.Length > 0 ? order : Enumerable.Range(0, points.Length).ToArray())
            Point(at + new Vector2(points[i].X, -points[i].Y).Rotated(angle), Vector2.Zero, color, Ink.Worn);
    }

    /// <summary>Casillas con sitio alrededor.</summary>
    private bool Clear(Vector2I c, int room)
    {
        for (int y = -room; y <= room; y++) for (int x = -room; x <= room; x++) if (_solid(c.X + x, c.Y + y)) return false;
        return true;
    }

    /// <param name="lanes">Los bloques que llevan una franja pintada alrededor.</param>
    public ArrayMesh Build(IEnumerable<Rect2> lanes, IReadOnlyList<Vector2> keepClear)
    {
        Color paint = new(_theme.Ink, 0.5f);
        var open = new List<Vector2I>();
        for (int y = 1; y < _size.Y - 1; y++) for (int x = 1; x < _size.X - 1; x++) if (!_solid(x, y)) open.Add(new Vector2I(x, y));
        open = open.OrderBy(_ => _dice.Next()).ToList();

        // Manchas grandes y suaves, para que el suelo no sea todo igual.
        foreach (Vector2I c in open.Take(open.Count / 16))
            Patch(((Vector2)c + new Vector2(Roll(0, 1), Roll(0, 1))) * Cell, Vector2.One * Roll(70, 190), Roll(0, 6), new Color(_theme.Grime, Roll(0.14f, 0.34f)), Ink.Stain);

        if (_theme.Lanes)
            foreach (Rect2 r in lanes)
            {
                Rect2 o = r.Grow(15);
                Vector2 m = o.GetCenter();
                foreach (int s in new[] { -1, 1 })
                {
                    Patch(new Vector2(m.X, m.Y + s * o.Size.Y / 2), new Vector2(o.Size.X + 5, 5), 0, paint, Ink.Worn);
                    Patch(new Vector2(m.X + s * o.Size.X / 2, m.Y), new Vector2(5, o.Size.Y - 5), 0, paint, Ink.Worn);
                }
            }

        // Números y flechas, repartidos y donde caben enteros.
        var used = new List<Vector2>(keepClear);
        int number = 0;
        foreach (Vector2I c in open.Where(c => Clear(c, 1)))
        {
            Vector2 at = ((Vector2)c + Vector2.One / 2) * Cell;
            if (used.Any(u => u.DistanceTo(at) < 6.2f * Cell)) continue;
            used.Add(at);
            if (number % 3 == 2) Arrow(at, _dice.Next(4) * Mathf.Pi / 2, paint);
            else Write(at, _theme.Words.Length > 0 && number % 6 == 4 ? _theme.Words[number / 6 % _theme.Words.Length] : $"{number * 7 % 90 + 3:00}", number % 6 == 4 ? 34 : 92, 0, paint);
            number++;
        }

        // Marcas de cinta en cruz, como las que dicen a un actor dónde ponerse.
        foreach (Vector2I c in open.Skip(open.Count / 3).Take(open.Count / 55))
        {
            Vector2 at = ((Vector2)c + Vector2.One / 2) * Cell;
            if (used.Any(u => u.DistanceTo(at) < 100)) continue;
            float turn = Roll(0, 1.5f);
            foreach (float a in new[] { turn, turn + Mathf.Pi / 2 }) Patch(at, new Vector2(24, 4.5f), a, new Color(_theme.Ink, 0.6f), Ink.Whole);
        }

        // Papeles y restos, sobre todo junto a las paredes.
        foreach (Vector2I c in open.Where(c => !Clear(c, 1)).Take((int)(open.Count * _theme.Litter)))
            for (int i = _dice.Next(1, 4); i > 0; i--)
                Patch(((Vector2)c + new Vector2(Roll(0.15f, 0.85f), Roll(0.15f, 0.85f))) * Cell, _theme.LitterSize * Roll(0.8f, 1.1f), Roll(0, 6), new Color(_theme.LitterTint.Darkened(Roll(0, 0.25f)), 0.85f), Ink.Whole);
        return _tool.Commit();
    }
}
