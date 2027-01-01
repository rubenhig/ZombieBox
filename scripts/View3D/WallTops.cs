using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Cuánta luz de la mirada le toca al tejado de cada pared. Cada bloque suelto se ilumina entero, según
/// cuánto se ve de los lados que dan a quien mira; los muros largos, por tramos. Solo depende de las
/// paredes y de la mirada, así que no dice nada de nadie.
/// </summary>
public class WallTops
{
    private const int Cell = TextLevel.Cell, Loose = 12;
    private const float Reach = 2.2f, Settle = 14; // casillas que se reparten un tramo, y rapidez al cambiar
    private record struct Face(Vector2 At, Vector2 Out);
    /// <summary>Casillas que van juntas y las caras que cuentan para ellas, con su peso.</summary>
    private record Part(Vector2I[] Cells, (int Face, float Weight)[] Faces) { public float Lit; }

    private readonly List<Face> _faces = new();
    private readonly List<Part> _parts = new();
    private readonly List<(int To, int From)> _edges = new(); // huecos junto a un muro: toman su valor, para pasar suave de un tramo a otro
    private readonly float[] _seen, _toward;
    private readonly byte[] _data;
    private readonly Vector2I _size;
    private readonly ImageTexture _texture;
    public Texture2D Texture => _texture;

    public WallTops(HashSet<Vector2I> solid, Vector2I size)
    {
        _size = size;
        var left = new HashSet<Vector2I>(solid);
        while (left.Count > 0)
        {
            var group = new List<Vector2I> { left.First() };
            left.Remove(group[0]);
            var mine = new List<(int Face, Vector2I Cell)>();
            for (int i = 0; i < group.Count; i++)
                foreach (Vector2I way in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                {
                    Vector2I next = group[i] + way;
                    if (left.Remove(next)) group.Add(next);
                    if (solid.Contains(next) || next.X < 0 || next.Y < 0 || next.X >= size.X || next.Y >= size.Y) continue;
                    mine.Add((_faces.Count, group[i]));
                    _faces.Add(new Face(((Vector2)group[i] + Vector2.One / 2 + (Vector2)way * 0.56f) * Cell, way));
                }
            if (group.Count <= Loose) _parts.Add(new Part(group.ToArray(), mine.Select(f => (f.Face, 1f)).ToArray()));
            else
            {
                foreach (Vector2I cell in group)
                {
                    _parts.Add(new Part(new[] { cell }, mine.Select(f => (f.Face, Mathf.Exp(-(f.Cell - cell).LengthSquared() / (Reach * Reach)))).Where(f => f.Item2 > 0.02f).ToArray()));
                    foreach (Vector2I way in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                        if (cell + way is var beside && !solid.Contains(beside) && beside.X >= 0 && beside.Y >= 0 && beside.X < size.X && beside.Y < size.Y)
                            _edges.Add((beside.Y * size.X + beside.X, cell.Y * size.X + cell.X));
                }
            }
        }
        (_seen, _toward) = (new float[_faces.Count], new float[_faces.Count]);
        _data = new byte[size.X * size.Y];
        _image = Image.CreateFromData(size.X, size.Y, false, Image.Format.R8, _data);
        _texture = ImageTexture.CreateFromImage(_image);
    }
    private int _turn;
    private readonly Image _image; // siempre la misma: una por frame da trabajo al recolector

    /// <param name="clarity">Con qué claridad se mira hacia un punto, sin contar paredes.</param>
    public void Update(Vector2 eyes, VisibilityMap walls, Func<Vector2, float> clarity, float delta)
    {
        // Media lista en cada frame: la luz ya va suave de un valor a otro, y no se nota.
        _turn = 1 - _turn;
        for (int i = _turn; i < _faces.Count; i += 2)
        {
            Face f = _faces[i];
            Vector2 to = eyes - f.At;
            _toward[i] = to.Dot(f.Out) > 0 ? 1 : 0;
            if (_toward[i] == 0) { _seen[i] = 0; continue; }
            float clear = clarity(f.At);
            _seen[i] = clear > 0 && walls.LineOfSight(eyes, f.At) ? clear : 0;
        }
        float step = 1 - Mathf.Exp(-Settle * delta);
        bool changed = false;
        foreach (Part part in _parts)
        {
            float seen = 0, toward = 0;
            foreach (var (face, weight) in part.Faces) (seen, toward) = (seen + _seen[face] * weight, toward + _toward[face] * weight);
            part.Lit = Mathf.Lerp(part.Lit, toward > 0.001f ? seen / toward : 0, step);
            byte value = (byte)(part.Lit * 255);
            if (_data[part.Cells[0].Y * _size.X + part.Cells[0].X] == value) continue;
            changed = true;
            foreach (Vector2I c in part.Cells) _data[c.Y * _size.X + c.X] = value;
        }
        if (!changed) return;
        foreach (var (to, from) in _edges) _data[to] = _data[from];
        _image.SetData(_size.X, _size.Y, false, Image.Format.R8, _data);
        _texture.Update(_image);
    }
}
