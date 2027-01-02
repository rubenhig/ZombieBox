using Godot;
using System;
using System.Collections.Generic;

/// <summary>De qué está hecha una pieza del decorado. El número va en la opacidad del color y lo lee scenery.gdshader.</summary>
public enum Stuff { Paint, Wood, Ribbed, Leaves, Cloth, Glossy, Glow, Card, Planks }

/// <summary>
/// Junta muchas piezas sencillas en una sola malla con un solo material: todo el decorado de un mapa es un
/// dibujo. Las medidas van en píxeles del juego: X y Z son el suelo, Y es la altura.
/// </summary>
public class SceneryMesh
{
    private readonly List<Vector3> _points = new(), _normals = new();
    private readonly List<Color> _colors = new();
    private readonly List<Vector2> _uvs = new(), _info = new();
    /// <summary>Si ese punto cae dentro de una pared. Sirve para saber qué caras dan a la calle.</summary>
    private readonly Func<Vector2, bool> _inside;

    public SceneryMesh(Func<Vector2, bool> inside) => _inside = inside;
    public int Triangles => _points.Count / 3;
    /// <summary>Lo más fino que esto es como una pegatina: sin canto.</summary>
    private const float Flat = 0.55f;

    public static Color Tint(Color c, float by) => by >= 0 ? c.Lightened(by) : c.Darkened(-by);

    private void Point(Vector3 at, Vector3 normal, Color color, Vector2 uv, bool open)
    {
        _points.Add(at / Space3D.PixelsPerUnit);
        _normals.Add(normal);
        _colors.Add(color);
        _uvs.Add(uv);
        _info.Add(new Vector2(open ? 1 : 0, 0));
    }

    private static Color With(Color color, Stuff stuff) => new(color, (int)stuff / 16f);

    public void Quad(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Stuff stuff, bool? open = null)
    {
        // La cámara mira siempre desde el sur y no gira: lo que da al norte no se ve nunca.
        if (normal.Z < -0.99f) return;
        Vector3 center = (a + c) / 2;
        // Las caras que dan al suelo del mapa reciben la niebla de delante; las de dentro, la luz del tejado.
        bool outer = open ?? (Mathf.Abs(normal.Y) < 0.7f && !_inside(new Vector2(center.X, center.Z) + new Vector2(normal.X, normal.Z).Normalized() * 9));
        color = With(color, stuff);
        float wide = a.DistanceTo(b), tall = b.DistanceTo(c);
        float shift = Mathf.PosMod(a.X * 3.1f + a.Z * 1.7f, 97);
        // La veta, a lo largo del lado más largo.
        Vector2 U(float x, float y) => wide >= tall ? new Vector2(x + shift, y) : new Vector2(y + shift, x);
        bool flip = (b - a).Cross(c - a).Dot(normal) > 0;
        void P(Vector3 p, float x, float y) => Point(p, normal, color, U(x, y), outer);
        void A() => P(a, 0, 0);
        void B() => P(b, wide, 0);
        void C() => P(c, wide, tall);
        void D() => P(d, 0, tall);
        if (flip) { A(); C(); B(); A(); D(); C(); }
        else { A(); B(); C(); A(); C(); D(); }
    }

    /// <summary>Un trozo de tapa, mirando hacia arriba.</summary>
    private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, Stuff stuff, bool? open)
    {
        bool outer = open ?? !_inside(new Vector2(a.X, a.Z));
        foreach (Vector3 p in new[] { a, b, c }) Point(p, Vector3.Up, With(color, stuff), new Vector2(p.X, p.Z), outer);
    }

    /// <summary>Una caja sin la cara de abajo.</summary>
    public void Box(float x0, float z0, float x1, float z1, float low, float high, Color color, Stuff stuff = Stuff.Paint, bool? open = null, bool sides = true, bool top = true)
    {
        Vector3 V(float x, float y, float z) => new(x, y, z);
        if (top) Quad(Vector3.Up, V(x0, high, z0), V(x1, high, z0), V(x1, high, z1), V(x0, high, z1), color, stuff, open);
        if (!sides || high - low < Flat) return;
        Quad(Vector3.Back, V(x0, high, z1), V(x1, high, z1), V(x1, low, z1), V(x0, low, z1), color, stuff, open);
        Quad(Vector3.Forward, V(x1, high, z0), V(x0, high, z0), V(x0, low, z0), V(x1, low, z0), color, stuff, open);
        Quad(Vector3.Right, V(x1, high, z1), V(x1, high, z0), V(x1, low, z0), V(x1, low, z1), color, stuff, open);
        Quad(Vector3.Left, V(x0, high, z0), V(x0, high, z1), V(x0, low, z1), V(x0, low, z0), color, stuff, open);
    }

    public void Box(Rect2 r, float low, float high, Color color, Stuff stuff = Stuff.Paint, bool? open = null, bool sides = true, bool top = true)
        => Box(r.Position.X, r.Position.Y, r.End.X, r.End.Y, low, high, color, stuff, open, sides, top);

    /// <summary>Un marco: el borde de un rectángulo.</summary>
    public void Frame(Rect2 r, float thick, float low, float high, Color color, Stuff stuff = Stuff.Paint)
    {
        (Vector2 a, Vector2 b) = (r.Position, r.End);
        Box(a.X, a.Y, b.X, a.Y + thick, low, high, color, stuff);
        Box(a.X, b.Y - thick, b.X, b.Y, low, high, color, stuff);
        Box(a.X, a.Y + thick, a.X + thick, b.Y - thick, low, high, color, stuff);
        Box(b.X - thick, a.Y + thick, b.X, b.Y - thick, low, high, color, stuff);
    }

    /// <summary>Una caja girada, para lo que se deja caer encima de algo.</summary>
    public void Turned(Vector2 center, Vector2 size, float angle, float low, float high, Color color, Stuff stuff = Stuff.Paint, bool? open = null)
    {
        Vector2 x = Vector2.Right.Rotated(angle) * size.X / 2, y = Vector2.Down.Rotated(angle) * size.Y / 2;
        Vector2[] c = { center - x - y, center + x - y, center + x + y, center - x + y };
        Vector3 V(Vector2 p, float h) => new(p.X, h, p.Y);
        Quad(Vector3.Up, V(c[0], high), V(c[1], high), V(c[2], high), V(c[3], high), color, stuff, open);
        if (high - low < Flat) return;
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = c[i], b = c[(i + 1) % 4], way = ((a + b) / 2 - center).Normalized();
            Quad(V(way, 0), V(a, high), V(b, high), V(b, low), V(a, low), color, stuff, open);
        }
    }

    /// <summary>Un montículo redondo: fruta, hojas, sacos.</summary>
    public void Blob(Vector2 at, float low, float radius, float tall, Color color, Stuff stuff, int sides = 6, float turn = 0)
    {
        color = With(color, stuff);
        var rings = new[] { (Far: 1f, Up: 0f), (Far: 0.72f, Up: 0.68f), (Far: 0f, Up: 1f) };
        (Vector3 At, Vector3 Normal) On(int ring, int i)
        {
            Vector2 way = Vector2.Right.Rotated(turn + i * Mathf.Tau / sides);
            var (far, up) = rings[ring];
            return (new Vector3(at.X + way.X * radius * far, low + tall * up, at.Y + way.Y * radius * far), new Vector3(way.X * far, 0.25f + up, way.Y * far).Normalized());
        }
        void P((Vector3 At, Vector3 Normal) p) => Point(p.At, p.Normal, color, new Vector2(p.At.X, p.At.Z), false);
        for (int i = 0; i < sides; i++)
        {
            var (a, b, c, d, tip) = (On(1, i), On(1, i + 1), On(0, i + 1), On(0, i), On(2, i));
            P(a); P(c); P(b); P(a); P(d); P(c);
            P(tip); P(a); P(b);
        }
    }

    /// <summary>Un bidón o un bote.</summary>
    public void Drum(Vector2 at, float radius, float low, float high, Color color, Stuff stuff = Stuff.Paint, int sides = 12, bool? open = null)
    {
        for (int i = 0; i < sides; i++)
        {
            Vector2 a = Vector2.Right.Rotated(i * Mathf.Tau / sides), b = Vector2.Right.Rotated((i + 1) * Mathf.Tau / sides), way = (a + b).Normalized();
            Vector3 V(Vector2 p, float h) => new(at.X + p.X * radius, h, at.Y + p.Y * radius);
            if (high - low >= Flat) Quad(new Vector3(way.X, 0, way.Y), V(a, high), V(b, high), V(b, low), V(a, low), color, stuff, open);
            Triangle(new Vector3(at.X, high, at.Y), V(a, high), V(b, high), color, stuff, open);
        }
    }

    public ArrayMesh Commit()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _info.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
