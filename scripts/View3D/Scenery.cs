using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>En qué se convierte un bloque suelto de pared. Crates lo dibuja wall.gdshader; lo demás, Scenery.</summary>
public enum Prop { Crates, Fruit, Awning, Container, Rack, Tarp, Desk, Hedge, Lockers, Tank, Bench, Barrier,
    // Calle Mayor (SceneryStreet.cs)
    Bus, Truck, Bread, Bar, Medicine, Vault, Barber, Paints, Bricks, Dumpster, Fountain, Mailboxes, Tyres,
    // Estación (SceneryStation.cs)
    Train, Turnstile, Tickets, Coffee, Basins, Luggage, Seats, Papers,
}

/// <summary>
/// El decorado de un mapa. Cada pieza ocupa exactamente lo que la pared que sustituye y su canto de arriba
/// queda a la misma altura: lo que se ve es lo que para las balas. Lo que va encima es bajo y pequeño.
/// </summary>
public partial class Scenery
{
    private const float High = Space3D.WallHeight, Cell = TextLevel.Cell;
    private readonly SceneryMesh _mesh;
    private readonly MapTheme _theme;
    private Random _dice;

    private static readonly Color Steel = new("59616b"), Dark = new("23272d"), Cream = new("ab9c82"), Card = new("a07a50"), Paper = new("c9c4b4"), Timber = new("9c7853"), Pale = new("b8946a");

    public Scenery(SceneryMesh mesh, MapTheme theme) => (_mesh, _theme) = (mesh, theme);

    private float Roll(float low, float high) => low + (float)_dice.NextDouble() * (high - low);
    private T Pick<T>(params T[] from) => from[_dice.Next(from.Length)];

    /// <summary>Levanta un grupo de casillas. Con la misma semilla sale siempre igual.</summary>
    public void Build(Prop prop, List<Vector2I> group)
    {
        _dice = new Random(group[0].X * 7919 + group[0].Y * 104729);
        foreach (Rect2 r in Split(group))
            switch (prop)
            {
                case Prop.Fruit: Fruit(r); break;
                case Prop.Awning: Awning(r); break;
                case Prop.Container: Container(r); break;
                case Prop.Rack: Rack(r); break;
                case Prop.Tarp: Tarp(r); break;
                case Prop.Desk: Desk(r); break;
                case Prop.Hedge: Hedge(r); break;
                case Prop.Lockers: Lockers(r); break;
                case Prop.Tank: Tank(r); break;
                case Prop.Bench: Bench(r); break;
                case Prop.Barrier: Barrier(r); break;
                case Prop.Bus: Bus(r); break;
                case Prop.Truck: Truck(r); break;
                case Prop.Bread: Bread(r); break;
                case Prop.Bar: Bar(r); break;
                case Prop.Medicine: Medicine(r); break;
                case Prop.Vault: Vault(r); break;
                case Prop.Barber: Barber(r); break;
                case Prop.Paints: Paints(r); break;
                case Prop.Bricks: Bricks(r); break;
                case Prop.Dumpster: Dumpster(r); break;
                case Prop.Fountain: Fountain(r); break;
                case Prop.Mailboxes: Mailboxes(r); break;
                case Prop.Tyres: Tyres(r); break;
                case Prop.Train: Train(r); break;
                case Prop.Turnstile: Turnstile(r); break;
                case Prop.Tickets: Tickets(r); break;
                case Prop.Coffee: Coffee(r); break;
                case Prop.Basins: Basins(r); break;
                case Prop.Luggage: Luggage(r); break;
                case Prop.Seats: Seats(r); break;
                case Prop.Papers: Papers(r); break;
            }
    }

    /// <summary>Las formas en L se hacen con rectángulos, lo más largos posible.</summary>
    private static IEnumerable<Rect2> Split(List<Vector2I> group)
    {
        var left = new HashSet<Vector2I>(group);
        while (left.Count > 0)
        {
            Rect2I best = default;
            foreach (Vector2I c in left)
            {
                int w = 1, h = 1;
                while (left.Contains(c + new Vector2I(w, 0))) w++;
                while (Enumerable.Range(0, w).All(i => left.Contains(c + new Vector2I(i, h)))) h++;
                if (w * h > best.Area) best = new Rect2I(c, w, h);
                (w, h) = (1, 1);
                while (left.Contains(c + new Vector2I(0, h))) h++;
                while (Enumerable.Range(0, h).All(i => left.Contains(c + new Vector2I(w, i)))) w++;
                if (w * h > best.Area) best = new Rect2I(c, w, h);
            }
            for (int y = 0; y < best.Size.Y; y++) for (int x = 0; x < best.Size.X; x++) left.Remove(best.Position + new Vector2I(x, y));
            yield return new Rect2((Vector2)best.Position * Cell, (Vector2)best.Size * Cell);
        }
    }

    private static IEnumerable<Rect2> Cells(Rect2 r)
    {
        for (float y = r.Position.Y; y < r.End.Y; y += Cell) for (float x = r.Position.X; x < r.End.X; x += Cell) yield return new Rect2(x, y, Cell, Cell);
    }

    private Color Shade(Color c, float by = 0.08f) => SceneryMesh.Tint(c, Roll(-by, by));

    /// <summary>Recorre los cuatro costados a pasos iguales: dónde empieza cada tramo, hacia dónde sigue y hacia dónde mira.</summary>
    private static void Faces(Rect2 r, float step, float inset, Action<Vector2, Vector2, Vector2> each)
    {
        for (float x = r.Position.X; x < r.End.X - 1; x += step) { each(new(x, r.End.Y - inset), Vector2.Right, Vector2.Down); each(new(x, r.Position.Y + inset), Vector2.Right, Vector2.Up); }
        for (float y = r.Position.Y; y < r.End.Y - 1; y += step) { each(new(r.End.X - inset, y), Vector2.Down, Vector2.Right); each(new(r.Position.X + inset, y), Vector2.Down, Vector2.Left); }
    }

    /// <summary>Una chapa fina pegada a un costado: solo lo que se ve, la cara y el canto de arriba.</summary>
    private void Plate(Vector2 at, Vector2 along, Vector2 way, float from, float to, float low, float high, Color color, Stuff stuff = Stuff.Paint)
    {
        if (way.Y < 0) return;
        Vector2 a = at + along * from, b = at + along * to, o = way * 1.4f;
        Vector3 V(Vector2 p, float h) => new(p.X, h, p.Y);
        _mesh.Quad(V(way, 0), V(a + o, high), V(b + o, high), V(b + o, low), V(a + o, low), color, stuff);
        _mesh.Quad(Vector3.Up, V(a, high), V(b, high), V(b + o, high), V(a + o, high), color, stuff, true);
    }

    // --- Mercado ---

    private static readonly Color[] Harvest = { new("8c5a34"), new("6b332c"), new("5d6338"), new("8c763c"), new("50394a"), new("776b4c") };

    /// <summary>Un puesto de fruta: cajones hundidos, cada uno de una cosa.</summary>
    private void Fruit(Rect2 r)
    {
        Color wood = Shade(Timber);
        _mesh.Box(r, 0, High - 10, wood, Stuff.Planks);
        _mesh.Frame(r, 6, High - 10, High, Pale, Stuff.Wood);
        foreach (Rect2 c in Cells(r))
        {
            // Un listón entre cajón y cajón, en las dos direcciones.
            if (c.Position.X > r.Position.X) _mesh.Box(c.Position.X - 3, c.Position.Y + 3, c.Position.X + 3, c.End.Y - 3, High - 10, High - 0.5f, Pale, Stuff.Wood);
            if (c.Position.Y > r.Position.Y) _mesh.Box(c.Position.X + 3, c.Position.Y - 3, c.End.X - 3, c.Position.Y + 3, High - 10, High - 0.5f, Pale, Stuff.Wood);
            Color kind = Pick(Harvest);
            float size = Pick(6.2f, 7.4f, 9.5f), step = size * 1.75f;
            Rect2 tray = c.Grow(-8 - size * 0.5f);
            int across = Mathf.Max(2, Mathf.RoundToInt(tray.Size.X / step)) + 1;
            for (int y = 0; y < across; y++)
                for (int x = 0; x < across - y % 2; x++)
                {
                    if (_dice.Next(14) == 0) continue;
                    Vector2 at = tray.Position + new Vector2((x + y % 2 * 0.5f) / (across - 1), (float)y / (across - 1)) * tray.Size;
                    float middle = 1 - at.DistanceTo(c.GetCenter()) / 45; // algo más alto por el centro
                    _mesh.Blob(at + new Vector2(Roll(-1, 1), Roll(-1, 1)), High - 10 + middle * 3, size, size * 0.95f, Shade(kind, 0.14f), Stuff.Glossy, 6, Roll(0, 1));
                }
        }
        // La etiqueta del precio.
        _mesh.Turned(r.End - new Vector2(20, 12), new Vector2(17, 11), Roll(-0.2f, 0.2f), High, High + 1, Paper);
    }

    /// <summary>Un puesto con toldo de rayas: la tela baja por los lados hasta el mostrador.</summary>
    private void Awning(Rect2 r)
    {
        Color strong = Pick(new Color("74382f"), new Color("525c3e"), new Color("735a34"), new Color("47545c"));
        _mesh.Box(r.Grow(-3), 0, High - 12, Shade(Timber), Stuff.Planks, top: false);
        bool wide = r.Size.X >= r.Size.Y;
        float length = wide ? r.Size.X : r.Size.Y, deep = wide ? r.Size.Y : r.Size.X;
        // A lo largo: de la altura de la pared a la cumbrera, y vuelta a bajar.
        Vector3 On(float along, float across, float up) => wide ? new(r.Position.X + along, up, r.Position.Y + across) : new(r.Position.X + across, up, r.Position.Y + along);
        int bands = Mathf.RoundToInt(length / 16);
        for (int i = 0; i < bands; i++)
        {
            float a = i * 16, b = a + 16;
            Color tone = i % 2 == 0 ? strong : Cream;
            foreach (bool first in new[] { true, false })
            {
                float rim = first ? 0 : deep, mid = deep / 2, sign = first ? -1 : 1;
                Vector3 lean = wide ? new(0, 1, sign * 0.3f) : new(sign * 0.3f, 1, 0), way = wide ? new(0, 0, sign) : new(sign, 0, 0);
                _mesh.Quad(lean.Normalized(), On(a, rim, High), On(b, rim, High), On(b, mid, High + 5), On(a, mid, High + 5), tone, Stuff.Cloth, false);
                _mesh.Quad(way, On(a, rim, High), On(b, rim, High), On(b - 1, rim, High - 13), On(a + 1, rim, High - 13), SceneryMesh.Tint(tone, -0.1f), Stuff.Cloth);
            }
        }
        foreach (float end in new[] { 0, length })
        {
            Vector3 way = (wide ? Vector3.Right : Vector3.Back) * (end == 0 ? -1 : 1);
            _mesh.Quad(way, On(end, 0, High), On(end, deep, High), On(end, deep, High - 13), On(end, 0, High - 13), SceneryMesh.Tint(strong, -0.1f), Stuff.Cloth);
        }
    }

    // --- Almacén ---

    private static readonly Color[] Rolled = { new("4d6f76"), new("9a5d44"), new("6f7650"), new("a58a55"), new("6b5a6e") };

    private void Container(Rect2 r)
    {
        Color paint = Shade(Pick(Rolled), 0.05f), rail = paint.Darkened(0.28f);
        bool wide = r.Size.X >= r.Size.Y;
        // Los largueros sobresalen de la chapa; las esquinas llevan su pieza de hierro.
        _mesh.Box(r.Grow(-2), 4, High - 1.5f, paint, Stuff.Ribbed);
        _mesh.Frame(r, 5, High - 5, High, rail);
        _mesh.Frame(r, 5, 0, 5, rail);
        foreach (Vector2 c in new[] { r.Position, new Vector2(r.End.X - 9, r.Position.Y), new Vector2(r.Position.X, r.End.Y - 9), r.End - new Vector2(9, 9) })
            _mesh.Box(new Rect2(c, new Vector2(9, 9)), 0, High + 0.6f, Steel);
        // Las puertas, en un extremo: dos hojas con sus barras.
        float across = wide ? r.Size.Y : r.Size.X;
        for (int i = 1; i <= 4; i++)
        {
            float at = across * i / 5;
            if (wide) _mesh.Box(r.End.X - 2, r.Position.Y + at - 1.5f, r.End.X, r.Position.Y + at + 1.5f, 5, High - 5, Cream);
            else _mesh.Box(r.Position.X + at - 1.5f, r.End.Y - 2, r.Position.X + at + 1.5f, r.End.Y, 5, High - 5, Cream);
        }
        // Una chapa lisa en el techo, y una franja de aviso al lado de las puertas.
        Vector2 label = new(Mathf.Min(r.Size.X - 22, 46), Mathf.Min(r.Size.Y - 22, 30));
        _mesh.Box(new Rect2(r.Position + Vector2.One * 11, label), High - 1, High - 0.5f, paint.Lightened(0.25f));
        for (int i = 0; i < 3; i++)
        {
            Vector2 at = wide ? new Vector2(r.End.X - 20 - i * 11, r.Position.Y + 10) : new Vector2(r.Position.X + 10, r.End.Y - 20 - i * 11);
            _mesh.Box(new Rect2(at, wide ? new Vector2(5, across - 20) : new Vector2(across - 20, 5)), High - 1, High - 0.4f, new Color("b99a3c"));
        }
    }

    /// <summary>Una estantería de hierro con cajas de cartón. Por los lados se ven los dos estantes.</summary>
    private void Rack(Rect2 r)
    {
        Color iron = new("85583a"), post = new("3f5a72");
        _mesh.Box(r.Grow(-5), 0, High - 9, Card.Darkened(0.35f), Stuff.Card);
        foreach (float low in new[] { 2f, 19f }) _mesh.Frame(r.Grow(-1), 3, low, low + 4, iron);
        _mesh.Frame(r, 4, High - 5, High, iron);
        foreach (Rect2 c in Cells(r))
        {
            foreach (Vector2 p in new[] { c.Position, new Vector2(c.End.X - 5, c.Position.Y), new Vector2(c.Position.X, c.End.Y - 5), c.End - Vector2.One * 5 })
                if (!r.Grow(-6).HasPoint(p + Vector2.One * 2.5f)) _mesh.Box(new Rect2(p, Vector2.One * 5), 0, High, post);
            // Dos o tres cajas por hueco, arriba; y las caras de las de abajo.
            bool split = _dice.Next(2) == 0;
            Rect2 inner = c.Grow(-7);
            for (int i = 0; i < 2; i++)
            {
                Rect2 box = split ? new Rect2(inner.Position + new Vector2(0, i * 26), new Vector2(50, 24)) : new Rect2(inner.Position + new Vector2(i * 26, 0), new Vector2(24, 50));
                if (_dice.Next(8) == 0) continue;
                box = box.Grow(-Roll(0, 2.5f));
                float top = High - Roll(0.5f, 5);
                Color card = Shade(Pick(Card, Card, new Color("8d7f6a"), new Color("7c6a58")), 0.1f);
                _mesh.Box(box, High - 9, top, card, Stuff.Card);
                // La cinta de embalar.
                Vector2 mid = box.GetCenter();
                _mesh.Box(split ? new Rect2(box.Position.X, mid.Y - 2, box.Size.X, 4) : new Rect2(mid.X - 2, box.Position.Y, 4, box.Size.Y), top, top + 0.3f, card.Lightened(0.28f), sides: false);
            }
            foreach (float low in new[] { 6f, 23f })
                for (int i = 0; i < 2; i++)
                {
                    float tall = Roll(8, 12), a = 8 + i * 25, b = a + Roll(18, 23);
                    Color card = Shade(Card, 0.12f);
                    _mesh.Box(c.Position.X + a, c.Position.Y + 3, c.Position.X + b, c.End.Y - 3, low, low + tall, card, Stuff.Card, top: false);
                    _mesh.Box(c.Position.X + 3, c.Position.Y + a, c.End.X - 3, c.Position.Y + b, low, low + tall, card, Stuff.Card, top: false);
                }
        }
    }

    /// <summary>Un palé tapado con una lona atada.</summary>
    private void Tarp(Rect2 r)
    {
        Color cloth = Shade(Pick(new Color("5d6b52"), new Color("56697a"), new Color("7a6a55")));
        _mesh.Box(r, 0, 5, Timber, Stuff.Wood, top: false);
        _mesh.Box(r.Grow(-1), 5, High, cloth, Stuff.Cloth);
        _mesh.Frame(r, 3, High - 3, High, cloth.Lightened(0.15f), Stuff.Cloth);
        Color rope = new("b5a585");
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            if (r.Size.X >= r.Size.Y) _mesh.Box(m.X - 1.5f, r.Position.Y, m.X + 1.5f, r.End.Y, 4, High + 0.8f, rope);
            else _mesh.Box(r.Position.X, m.Y - 1.5f, r.End.X, m.Y + 1.5f, 4, High + 0.8f, rope);
        }
    }

    // --- Oficinas ---

    private void Desk(Rect2 r)
    {
        _mesh.Box(r.Grow(-3), 0, High - 4, new Color("5d5650"), Stuff.Planks, top: false);
        _mesh.Box(r, High - 4, High, new Color("a5825c"), Stuff.Wood);
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            float turn = (wide ? 0 : Mathf.Pi / 2) + Roll(-0.08f, 0.08f);
            Vector2 At(float x, float y) => m + new Vector2(x, y).Rotated(turn);
            _mesh.Turned(At(0, -2), new Vector2(34, 24), turn, High, High + 0.6f, new Color("4a5a58"), Stuff.Cloth, false); // el vade
            _mesh.Turned(At(0, 2), new Vector2(27, 9), turn, High + 0.6f, High + 2, new Color("b5b0a2"), open: false); // el teclado
            _mesh.Turned(At(0, 2), new Vector2(24, 6), turn, High + 2, High + 2.3f, new Color("77736a"), open: false);
            _mesh.Turned(At(0, -14), new Vector2(30, 5), turn, High, High + 5, Dark, open: false); // el monitor, tumbado
            for (int i = 0; i < 3; i++) _mesh.Turned(At(Pick(-23, 23) + Roll(-2, 2), Roll(-12, 14)), new Vector2(11, 15), turn + Roll(-0.5f, 0.5f), High, High + 0.5f + i * 0.3f, Shade(Paper, 0.05f), open: false);
            _mesh.Drum(At(22, -17), 3.5f, High, High + 4, Pick(new Color("8c4a3a"), Cream), sides: 8, open: false);
        }
    }

    // --- Patio ---

    private void Hedge(Rect2 r)
    {
        Color stone = Shade(new Color("94826e"), 0.05f);
        _mesh.Box(r.Grow(-2), 0, High - 7, stone.Darkened(0.12f), top: false);
        _mesh.Frame(r, 7, High - 7, High, stone);
        _mesh.Box(r.Grow(-6), High - 9, High - 8, new Color("3a2d22"), sides: false);
        Color leaf = Shade(new Color("4c5a30"), 0.08f);
        for (float y = r.Position.Y + 15; y <= r.End.Y - 14; y += 11.4f)
            for (float x = r.Position.X + 15; x <= r.End.X - 14; x += 11.4f)
                _mesh.Blob(new Vector2(x + Roll(-3, 3), y + Roll(-3, 3)), High - 9, Roll(8, 11), Roll(8, 12), Shade(leaf, 0.16f), Stuff.Leaves, 7, Roll(0, 1));
        for (int i = 0; i < r.Area / 1500; i++)
            _mesh.Blob(new Vector2(Roll(r.Position.X + 13, r.End.X - 13), Roll(r.Position.Y + 13, r.End.Y - 13)), High - 1, 2.6f, 4, Pick(new Color("b9a98a"), new Color("a06a5a")), Stuff.Paint, 5);
    }

    // --- Pasillos ---

    private void Lockers(Rect2 r)
    {
        Cabinets(r, Pick(new Color("5a6a80"), new Color("6a7466"), new Color("7c6250")), 32);
        // Algo olvidado encima.
        foreach (Rect2 c in Cells(r))
            if (_dice.Next(3) == 0) _mesh.Turned(c.GetCenter() + new Vector2(Roll(-9, 9), Roll(-9, 9)), new Vector2(26, 18), Roll(0, 3), High - 1, High + 3, Shade(Card, 0.1f), Stuff.Card, false);
    }

    /// <summary>Un mueble de puertas iguales por los cuatro lados.</summary>
    private void Cabinets(Rect2 r, Color paint, float door)
    {
        _mesh.Box(r.Grow(-2), 0, High - 1, paint);
        _mesh.Frame(r, 4, High - 4, High, paint.Lightened(0.16f));
        _mesh.Frame(r, 3, 0, 4, Dark);
        float s = door / 32;
        // Cada puerta, con su rejilla y su cierre, por los cuatro lados.
        Faces(r, door, 2, (at, along, way) =>
        {
            Plate(at, along, way, 0, 1.6f, 4, High - 4, paint.Darkened(0.45f));
            for (int i = 0; i < 3; i++) Plate(at, along, way, 9 * s, 23 * s, 27 + i * 3, 28.4f + i * 3, paint.Darkened(0.5f));
            Plate(at, along, way, 25 * s, 28 * s, 15, 21, Cream);
        });
        // Por arriba, la junta entre una y otra.
        bool wide = r.Size.X >= r.Size.Y;
        for (float a = door; a < (wide ? r.Size.X : r.Size.Y); a += door)
            _mesh.Box(wide ? new Rect2(r.Position.X + a - 1, r.Position.Y + 4, 2, r.Size.Y - 8) : new Rect2(r.Position.X + 4, r.Position.Y + a - 1, r.Size.X - 8, 2), High - 1, High - 0.6f, paint.Darkened(0.4f), sides: false);
    }

    // --- Laboratorio ---

    private void Tank(Rect2 r)
    {
        Color steel = new("6b777b"), liquid = new("3f8a68");
        _mesh.Box(r.Grow(-3), 8, High - 8, liquid.Darkened(0.35f), Stuff.Glossy);
        _mesh.Box(r.Grow(-6), High - 8, High - 7, liquid.Darkened(0.45f), Stuff.Glow, sides: false);
        _mesh.Frame(r, 3, 0, 9, steel);
        _mesh.Frame(r, 6, High - 8, High, steel);
        foreach (Rect2 c in Cells(r))
        {
            if (c.Position.X > r.Position.X) _mesh.Box(c.Position.X - 3, r.Position.Y, c.Position.X + 3, r.End.Y, 8, High - 1, steel);
            if (c.Position.Y > r.Position.Y) _mesh.Box(r.Position.X, c.Position.Y - 3, r.End.X, c.Position.Y + 3, 8, High - 1, steel);
            // Burbujas y una tapa redonda con su tornillo.
            for (int i = 0; i < 6; i++) _mesh.Blob(c.GetCenter() + new Vector2(Roll(-21, 21), Roll(-21, 21)), High - 7, Roll(2, 4.5f), 2, liquid.Lightened(0.25f), Stuff.Glossy, 6);
            _mesh.Drum(c.GetCenter(), 11, High - 7, High - 1, steel.Darkened(0.15f));
            _mesh.Drum(c.GetCenter(), 4, High - 1, High + 1, Dark, sides: 6);
        }
    }

    private void Bench(Rect2 r)
    {
        _mesh.Box(r.Grow(-3), 0, High - 4, new Color("5a6a6c"), Stuff.Paint, top: false);
        _mesh.Box(r, High - 4, High, new Color("98a09c"));
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            _mesh.Turned(m + new Vector2(Roll(-12, 12), Roll(-10, 10)), new Vector2(15, 20), Roll(0, 3), High, High + 0.5f, Paper, open: false);
            _mesh.Box(m.X - 24, m.Y - 22, m.X + 2, m.Y - 12, High, High + 3, Steel, open: false);
            for (int i = 0; i < 4; i++) _mesh.Drum(new Vector2(m.X - 20 + i * 6, m.Y - 17), 2.2f, High + 3, High + 5, Pick(new Color("4f9a76"), new Color("a5783a"), new Color("7a5a86")), Stuff.Glossy, 6, false);
            _mesh.Drum(m + new Vector2(18, Roll(-16, 16)), 7, High, High + 1.5f, new Color("7fa09a"), Stuff.Glossy, 10, false);
        }
    }

    // --- Cruce ---

    /// <summary>Un muro de obra, de hormigón, con la franja de aviso por los lados.</summary>
    private void Barrier(Rect2 r)
    {
        Color stone = Shade(new Color("908a7e"), 0.05f);
        _mesh.Box(r, 0, 18, stone.Darkened(0.15f));
        _mesh.Box(r.Grow(-1.5f), 18, 32, Cream, top: false);
        _mesh.Box(r, 32, High, stone);
        foreach (Rect2 c in Cells(r))
        {
            for (int i = 0; i < 2; i++)
            {
                float a = 6 + i * 32;
                _mesh.Box(c.Position.X + a, r.Position.Y + 1, c.Position.X + a + 15, r.End.Y - 1, 18, 32, new Color("9a4a34"), top: false);
                _mesh.Box(r.Position.X + 1, c.Position.Y + a, r.End.X - 1, c.Position.Y + a + 15, 18, 32, new Color("9a4a34"), top: false);
            }
            // La junta y los dos ganchos para la grúa.
            if (c.Position.X > r.Position.X) _mesh.Box(c.Position.X - 1, r.Position.Y + 2, c.Position.X + 1, r.End.Y - 2, High, High + 0.3f, stone.Darkened(0.5f), sides: false);
            if (c.Position.Y > r.Position.Y) _mesh.Box(r.Position.X + 2, c.Position.Y - 1, r.End.X - 2, c.Position.Y + 1, High, High + 0.3f, stone.Darkened(0.5f), sides: false);
            foreach (int x in new[] { -14, 14 }) _mesh.Box(c.GetCenter().X + x - 5, c.GetCenter().Y - 1.5f, c.GetCenter().X + x + 5, c.GetCenter().Y + 1.5f, High, High + 2, new Color("5a4438"));
        }
    }

    // --- El plató ---

    /// <summary>Un foco de plató en la pared: el cuerpo, las aletas y la bombilla.</summary>
    public void Spotlight(Vector2 at, Vector2 way, Color light)
    {
        float turn = way.Angle();
        Vector2 side = way.Orthogonal();
        _mesh.Turned(at - way * 3, new Vector2(14, 22), turn, High - 13, High + 3, Dark, open: true);
        _mesh.Turned(at + way * 4.5f, new Vector2(1.6f, 18), turn, High - 12, High - 2, light.Lerp(Colors.White, 0.35f), Stuff.Glow, true);
        foreach (int s in new[] { -1, 1 }) _mesh.Turned(at + way * 7 + side * s * 12, new Vector2(8, 1.5f), turn + s * 0.5f, High - 13, High, Dark, open: true);
        _mesh.Turned(at + way * 7, new Vector2(7, 24), turn, High + 1, High + 2.5f, Dark, open: true);
        // El cable, que se va por encima de la pared.
        _mesh.Turned(at - way * 22, new Vector2(26, 2), turn, High, High + 1.2f, Dark, open: false);
    }

    /// <summary>Quien mira: una cámara pequeña, con su piloto rojo.</summary>
    public void Watcher(Vector2 at, Vector2 way, float turn)
    {
        float angle = way.Angle() + turn;
        Vector2 to = Vector2.Right.Rotated(angle);
        _mesh.Turned(at - way * 9, new Vector2(9, 9), way.Angle(), High, High + 1.5f, Steel, open: true);
        _mesh.Turned(at - way * 3, new Vector2(17, 8), angle, High + 1, High + 7, Cream, open: true);
        _mesh.Turned(at - way * 3 + to * 9, new Vector2(2.5f, 6), angle, High + 1.5f, High + 6, Dark, Stuff.Glossy, true);
        _mesh.Turned(at - way * 3 - to * 5, new Vector2(2.6f, 2.6f), angle, High + 7, High + 8, new Color("d8402c"), Stuff.Glow, true);
    }

    /// <summary>Un cable por el suelo, pegado con cinta: fino y plano, no para nada.</summary>
    public void Cable(Vector2 from, Vector2 to, float sag)
    {
        Vector2 last = from, side = (to - from).Orthogonal().Normalized();
        for (int i = 1; i <= 10; i++)
        {
            float t = i / 10f;
            Vector2 next = from.Lerp(to, t) + side * Mathf.Sin(t * Mathf.Pi * 2) * sag;
            _mesh.Turned((last + next) / 2, new Vector2(last.DistanceTo(next) + 1, 2.6f), (next - last).Angle(), 0, 1.4f, new Color("2c2927"), open: true);
            last = next;
        }
    }
}
