using Godot;

/// <summary>Los objetos de Calle Mayor: cada tienda tiene los suyos, para saber dónde estás de un vistazo.</summary>
public partial class Scenery
{
    private static readonly Color Brass = new("a98a4e"), Glass = new("3b4a50"), Marble = new("b9b3a4");

    /// <summary>Un autobús: ventanas por los lados y, en el techo, sus trampillas.</summary>
    private void Bus(Rect2 r)
    {
        Color green = new("4c6852");
        _mesh.Box(r.Grow(-1.5f), 5, 23, green, top: false);
        _mesh.Box(r.Grow(-2.5f), 23, 39, Glass, Stuff.Glossy, top: false);
        _mesh.Box(r.Grow(-1.5f), 39, High - 1, Cream);
        _mesh.Frame(r, 5, High - 5, High, green);
        Faces(r, 32, 2.5f, (at, along, way) => Plate(at, along, way, 0, 4, 23, 39, Cream));
        // Las ruedas, a ras de la chapa.
        foreach (float z in new[] { r.Position.Y + 38, r.End.Y - 44 }) _mesh.Box(r.Position.X, z - 13, r.End.X, z + 13, 0, 15, Dark, top: false);
        float middle = r.GetCenter().X;
        foreach (int side in new[] { -1, 1 })
        {
            _mesh.Box(middle + side * 42 - 2, r.Position.Y + 8, middle + side * 42 + 2, r.End.Y - 8, High - 1, High + 0.5f, green, open: false);
            _mesh.Box(middle + side * 44 - 7, r.End.Y - 1, middle + side * 44 + 7, r.End.Y + 0.5f, 12, 18, new Color("d9c896"), Stuff.Glow); // los faros
        }
        for (float z = r.Position.Y + 28; z < r.End.Y - 20; z += 33) _mesh.Box(middle - 38, z, middle + 38, z + 1.5f, High - 1, High - 0.4f, Cream.Darkened(0.25f), sides: false);
        _mesh.Box(middle - 17, r.Position.Y + 34, middle + 17, r.Position.Y + 58, High - 1, High + 2, Cream.Darkened(0.16f), open: false);
        _mesh.Box(middle - 12, r.Position.Y + 39, middle + 12, r.Position.Y + 53, High + 2, High + 2.4f, Steel, Stuff.Ribbed, false);
        _mesh.Box(middle - 15, r.End.Y - 72, middle + 15, r.End.Y - 46, High - 1, High + 1.5f, Cream.Lightened(0.15f), open: false);
        _mesh.Box(middle - 36, r.End.Y - 20, middle + 36, r.End.Y - 8, High - 1, High + 3, Dark, open: false); // el letrero
        for (int i = 0; i < 5; i++) _mesh.Box(middle - 28 + i * 12, r.End.Y - 16, middle - 20 + i * 12, r.End.Y - 12, High + 3, High + 3.3f, new Color("c9a24e"), open: false);
    }

    /// <summary>Un camión: la caja, con su lona, y la cabina al sur.</summary>
    private void Truck(Rect2 r)
    {
        Color cloth = new("8b7a57"), paint = new("6d4b45");
        float split = r.End.Y - 54;
        var box = new Rect2(r.Position, new Vector2(r.Size.X, split - 5 - r.Position.Y));
        var cab = new Rect2(r.Position.X, split, r.Size.X, 54);
        _mesh.Box(r.Grow(-6), 3, High - 5, Dark);
        _mesh.Box(box, 11, 19, Timber, Stuff.Wood, top: false);
        _mesh.Box(box.Grow(-1), 19, High - 0.5f, cloth, Stuff.Cloth);
        _mesh.Frame(box, 4, High - 5, High, cloth.Darkened(0.2f), Stuff.Cloth);
        // Las costillas que tensan la lona, y la cuerda de los lados.
        for (float z = box.Position.Y + 30; z < box.End.Y - 10; z += 32)
            _mesh.Box(box.Position.X + 4, z - 2.5f, box.End.X - 4, z + 2.5f, High - 0.5f, High + 1.5f, cloth.Lightened(0.14f), Stuff.Cloth, false);
        Faces(box, 16, 1, (at, along, way) => Plate(at, along, way, 7, 9, 17, 27, new Color("b5a585")));
        _mesh.Box(cab.Grow(-1), 5, 24, paint, top: false);
        _mesh.Box(cab.Grow(-2), 24, 40, Glass, Stuff.Glossy, top: false);
        _mesh.Box(cab, 40, High, paint);
        foreach (float x in new[] { cab.Position.X, cab.End.X - 5 }) _mesh.Box(x, cab.Position.Y, x + 5, cab.End.Y, 24, 40, paint, top: false);
        _mesh.Box(cab.Position.X + 12, cab.Position.Y + 14, cab.End.X - 12, cab.End.Y - 9, High, High + 0.5f, paint.Lightened(0.14f), open: false);
        for (int i = 0; i < 5; i++) _mesh.Box(cab.Position.X + 22 + i * 18, cab.End.Y - 7, cab.Position.X + 29 + i * 18, cab.End.Y - 3, High, High + 2.5f, new Color("c9a24e"), Stuff.Glossy, false);
        foreach (float x in new[] { cab.Position.X + 10, cab.End.X - 24 }) _mesh.Box(x, cab.End.Y - 1, x + 14, cab.End.Y + 0.5f, 12, 18, new Color("d9c896"), Stuff.Glow);
        foreach (float z in new[] { r.Position.Y + 34, r.End.Y - 27 }) _mesh.Box(r.Position.X, z - 13, r.End.X, z + 13, 0, 15, Dark, top: false);
    }

    /// <summary>El mostrador de la panadería: bandejas de barras y de hogazas.</summary>
    private void Bread(Rect2 r)
    {
        _mesh.Box(r.Grow(-1), 0, High - 9, new Color("8a5f42"), Stuff.Planks);
        _mesh.Frame(r, 6, High - 9, High, Pale, Stuff.Wood);
        foreach (Rect2 c in Cells(r))
        {
            Rect2 tray = c.Grow(-7);
            Vector2 m = c.GetCenter();
            _mesh.Box(tray, High - 9, High - 6, new Color("b5a68a"), Stuff.Cloth);
            float turn = _dice.Next(2) * Mathf.Pi / 2;
            if (_dice.Next(2) == 0)
                for (int i = 0; i < 4; i++)
                {
                    Vector2 at = m + new Vector2(0, -18 + i * 12).Rotated(turn);
                    Color crust = Shade(new Color("b07a3e"), 0.1f);
                    _mesh.Turned(at, new Vector2(44, 9), turn + Roll(-0.07f, 0.07f), High - 6, High - 0.5f, crust, Stuff.Card, false);
                    for (int cut = -1; cut <= 1; cut++) _mesh.Turned(at + new Vector2(cut * 12, 0).Rotated(turn), new Vector2(8, 2.2f), turn + 0.7f, High - 0.5f, High - 0.2f, crust.Lightened(0.35f), Stuff.Card, false);
                }
            else
                foreach (int x in new[] { -12, 12 })
                    foreach (int y in new[] { -12, 12 })
                    {
                        var at = m + new Vector2(x + Roll(-2, 2), y + Roll(-2, 2));
                        _mesh.Blob(at, High - 6, 11, 8, Shade(new Color("a06c38"), 0.12f), Stuff.Card, 8, Roll(0, 1));
                        _mesh.Turned(at, new Vector2(11, 2), Roll(0, 3), High + 1.5f, High + 2.3f, new Color("d3b684"), Stuff.Card, false);
                    }
        }
    }

    /// <summary>La barra del bar: madera oscura, grifos, botellas y vasos.</summary>
    private void Bar(Rect2 r)
    {
        _mesh.Box(r.Grow(-3), 0, High - 5, new Color("553a2c"), Stuff.Planks, top: false);
        _mesh.Box(r, High - 5, High, new Color("6e452e"), Stuff.Wood);
        _mesh.Frame(r.Grow(-5), 2, High, High + 0.8f, Brass, Stuff.Glossy);
        _mesh.Frame(r.Grow(-1), 2, 7, 10, Brass);
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            for (int i = 0; i < 4; i++)
            {
                Vector2 at = At(-21 + i * 8, -14);
                _mesh.Drum(at, 3.4f, High, High + 4, Pick(new Color("4e6a48"), new Color("6b4a2c"), new Color("8a8468")), Stuff.Glossy, 6, false);
                _mesh.Drum(at, 1.5f, High + 4, High + 5, Cream, sides: 4, open: false);
            }
            _mesh.Turned(At(17, -12), wide ? new Vector2(18, 9) : new Vector2(9, 18), 0, High, High + 4, Brass, Stuff.Glossy, false); // los grifos
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = At(-14 + i * 26 + Roll(-4, 4), Roll(6, 15));
                _mesh.Turned(at, Vector2.One * 13, Roll(0, 3), High, High + 0.4f, Cream, Stuff.Card, false);
                _mesh.Drum(at, 4.6f, High + 0.4f, High + 3.5f, new Color("c39a48"), Stuff.Glossy, 8, false);
                _mesh.Drum(at, 3.4f, High + 3.5f, High + 3.9f, Paper, sides: 6, open: false);
            }
        }
    }

    /// <summary>El mostrador de la farmacia: blanco, con cajitas ordenadas y la cruz verde.</summary>
    private void Medicine(Rect2 r)
    {
        Color white = new("b4b9b0"), green = new("4f8a66");
        _mesh.Box(r.Grow(-2), 0, High - 7, white, top: false);
        _mesh.Box(r.Grow(-1), 17, 25, green, top: false);
        _mesh.Box(r.Grow(-5), High - 8, High - 7, white.Darkened(0.35f), sides: false);
        _mesh.Frame(r, 6, High - 7, High, white.Lightened(0.15f));
        int turn = _dice.Next(2);
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            if (turn++ % 2 == 0)
            {
                _mesh.Box(c.Grow(-9), High - 7, High - 1, white.Lightened(0.25f));
                _mesh.Box(m.X - 17, m.Y - 6, m.X + 17, m.Y + 6, High - 1, High + 1, green, Stuff.Glossy, false);
                _mesh.Box(m.X - 6, m.Y - 17, m.X + 6, m.Y + 17, High - 1, High + 1, green, Stuff.Glossy, false);
                continue;
            }
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 4; x++)
                {
                    if (_dice.Next(9) == 0) continue;
                    Vector2 at = m + new Vector2(-19.5f + x * 13, -16 + y * 16);
                    Color card = Shade(Pick(Paper, Paper, new Color("7f9c8c"), new Color("a59a6a"), new Color("7d8f99")));
                    _mesh.Box(at.X - 5, at.Y - 6.5f, at.X + 5, at.Y + 6.5f, High - 7, High - Roll(0.5f, 3), card, Stuff.Card);
                }
        }
    }

    /// <summary>El banco: mármol, con la puerta de la cámara y los lingotes.</summary>
    private void Vault(Rect2 r)
    {
        _mesh.Box(r.Grow(-2), 0, High - 6, new Color("6a7068"), top: false);
        _mesh.Box(r, High - 6, High, Marble);
        _mesh.Frame(r.Grow(-5), 1.5f, High, High + 0.4f, Brass);
        Faces(r, 32, 2, (at, along, way) => Plate(at, along, way, 5, 27, 9, High - 11, new Color("7f857b")));
        int turn = 0;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            if (turn++ % 2 == 0)
            {
                _mesh.Drum(m, 23, High, High + 1.5f, Steel, sides: 16, open: false);
                _mesh.Drum(m, 18, High + 1.5f, High + 2.5f, new Color("8b9190"), Stuff.Glossy, 16, false);
                for (int i = 0; i < 3; i++) _mesh.Turned(m, new Vector2(30, 3), i * Mathf.Pi / 3, High + 2.5f, High + 3.5f, Brass, Stuff.Glossy, false);
                _mesh.Drum(m, 5, High + 3.5f, High + 4.5f, Dark, sides: 8, open: false);
                continue;
            }
            for (int i = 0; i < 6; i++) _mesh.Box(new Rect2(m + new Vector2(-19 + i % 2 * 20, -17 + i / 2 * 12), new Vector2(17, 8)), High, High + 3.5f, Shade(new Color("b0924a")), Stuff.Glossy, false);
        }
    }

    /// <summary>La peluquería: el canto a rayas del poste, con espejos, peines y botes.</summary>
    private void Barber(Rect2 r)
    {
        Color[] pole = { new("8a4640"), new("b8b09c"), new("4a5f78"), new("b8b09c") };
        _mesh.Box(r.Grow(-2), 0, High - 1, new Color("9d978a"));
        int band = 0;
        Faces(r, 16, 2, (at, along, way) =>
        {
            Color tone = pole[band++ / 2 % 4];
            Plate(at, along, way, 0, 16, 5, High - 6, tone);
            // El mismo color dobla por el canto de arriba.
            _mesh.Box(new Rect2(at + way * 2, Vector2.Zero).Expand(at + along * 16 - way * 5), High - 6, High, tone);
        });
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            Vector2 Size(float x, float y) => wide ? new Vector2(x, y) : new Vector2(y, x);
            _mesh.Turned(At(0, -9), Size(40, 17), 0, High - 1, High + 1, Brass, open: false);
            _mesh.Turned(At(0, -9), Size(35, 12), 0, High + 1, High + 1.4f, new Color("a9bcbc"), Stuff.Glossy, false); // el espejo
            _mesh.Turned(At(-9, 12), Size(20, 4), Roll(-0.3f, 0.3f), High - 1, High + 0.5f, Dark, open: false); // el peine
            for (int i = 0; i < 2; i++) _mesh.Drum(At(9 + i * 9, 12), 3.4f, High - 1, High + 4, Pick(pole[0], pole[2], new Color("7d9a86")), Stuff.Glossy, 6, false);
        }
    }

    private static readonly Color[] Tints = { new("a5803c"), new("5f7a58"), new("8f5a46"), new("5b7280"), new("b0a68e"), new("7a5a70") };

    /// <summary>La ferretería: estantes llenos de botes de pintura abiertos.</summary>
    private void Paints(Rect2 r)
    {
        Color iron = new("6d6350");
        _mesh.Box(r.Grow(-4), 0, High - 9, iron.Darkened(0.4f));
        foreach (float low in new[] { 1f, 20f }) _mesh.Frame(r.Grow(-1), 3, low, low + 3, iron);
        _mesh.Frame(r, 4, High - 5, High, iron.Lightened(0.15f));
        Faces(r, 21.333f, 4, (at, along, way) =>
        {
            foreach (float low in new[] { 4f, 23f })
            {
                Plate(at, along, way, 3, 18, low, low + 13, Steel.Lightened(0.15f));
                Plate(at + way * 0.5f, along, way, 3, 18, low + 3, low + 9, Shade(Pick(Tints)));
            }
        });
        foreach (Rect2 c in Cells(r))
            foreach (int x in new[] { -13, 13 })
                foreach (int y in new[] { -13, 13 })
                {
                    Vector2 at = c.GetCenter() + new Vector2(x, y);
                    float top = High - Roll(0, 2);
                    _mesh.Drum(at, 11.5f, High - 9, top, new Color("8d928f"), Stuff.Glossy, 10);
                    _mesh.Drum(at, 9, top, top + 0.4f, Shade(Pick(Tints)), Stuff.Glossy, 10);
                }
    }

    // --- La calle y la obra ---

    /// <summary>Palés de ladrillos.</summary>
    private void Bricks(Rect2 r)
    {
        Color clay = new("94664c");
        _mesh.Box(r, 0, 6, Timber, Stuff.Wood, top: false);
        _mesh.Box(r.Grow(-2), 6, High - 2, clay.Darkened(0.45f));
        for (float low = 7; low < High - 5; low += 8.6f) _mesh.Frame(r, 4, low, Mathf.Min(low + 7.2f, High), Shade(clay));
        foreach (Rect2 c in Cells(r))
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 2; x++)
                {
                    if (_dice.Next(12) == 0) continue;
                    _mesh.Box(new Rect2(c.Position + new Vector2(2 + x * 31, 2 + y * 15.2f), new Vector2(29, 13.4f)), High - 2, High, Shade(clay, 0.13f), Stuff.Card);
                }
        foreach (Rect2 c in Cells(r)) _mesh.Box(c.GetCenter().X - 2, r.Position.Y, c.GetCenter().X + 2, r.End.Y, 4, High + 0.6f, Dark); // los flejes
    }

    /// <summary>Un contenedor de basura, con sus dos tapas y una bolsa encima.</summary>
    private void Dumpster(Rect2 r)
    {
        Color paint = new("55614a");
        _mesh.Box(r.Grow(-2), 5, High - 3, paint, Stuff.Ribbed, top: false);
        _mesh.Box(r.Grow(-8), 0, 5, Dark, top: false);
        _mesh.Frame(r, 4, High - 6, High, paint.Lightened(0.1f));
        foreach (Rect2 c in Cells(r))
        {
            _mesh.Box(c.Grow(-4), High - 3, High - 0.5f, Shade(new Color("3f4740"), 0.06f));
            for (int i = 0; i < 3; i++) _mesh.Box(c.Position.X + 14 + i * 16, c.Position.Y + 10, c.Position.X + 18 + i * 16, c.End.Y - 10, High - 0.5f, High + 0.6f, new Color("4d564d"), open: false);
            _mesh.Box(c.GetCenter().X - 9, c.End.Y - 8, c.GetCenter().X + 9, c.End.Y - 5, High - 0.5f, High + 2, Steel, open: false);
        }
        _mesh.Blob(r.Position + new Vector2(38, 27), High - 0.5f, 15, 5, Dark.Lightened(0.06f), Stuff.Glossy, 8, 0.4f);
        _mesh.Blob(r.Position + new Vector2(41, 25), High + 3.5f, 3.5f, 2, new Color("8c7b4a"), Stuff.Cloth, 5);
    }

    /// <summary>La fuente de la plaza.</summary>
    private void Fountain(Rect2 r)
    {
        Color stone = new("a2957f"), water = new("4d7473");
        _mesh.Box(r.Grow(-2), 0, High - 7, stone.Darkened(0.14f), top: false);
        _mesh.Frame(r, 9, High - 7, High, stone);
        _mesh.Box(r.Grow(-8), High - 7, High - 6, water, Stuff.Glossy, sides: false);
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            _mesh.Drum(m, 17, High - 6, High - 5.5f, water.Lightened(0.14f), Stuff.Glossy, 14);
            _mesh.Drum(m, 13.5f, High - 5.5f, High - 5.2f, water, Stuff.Glossy, 14);
            _mesh.Drum(m, 8.5f, High - 6, High + 1, stone, sides: 10);
            _mesh.Drum(m, 6, High + 1, High + 1.4f, water.Lightened(0.3f), Stuff.Glossy, 10, false);
            _mesh.Drum(m, 2, High + 1.4f, High + 4.5f, stone.Lightened(0.15f), sides: 6, open: false);
        }
    }

    /// <summary>Los buzones del portal: puertas pequeñas, y las cartas y paquetes que nadie recoge.</summary>
    private void Mailboxes(Rect2 r)
    {
        Cabinets(r, new Color("8c744c"), 16);
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            _mesh.Turned(m + new Vector2(Roll(-9, 9), Roll(-10, 0)), new Vector2(Roll(20, 30), Roll(16, 24)), Roll(0, 3), High - 1, High + 3.5f, Shade(Card, 0.1f), Stuff.Card, false);
            for (int i = 0; i < 4; i++) _mesh.Turned(m + new Vector2(Roll(-20, 20), Roll(-18, 20)), new Vector2(15, 9), Roll(0, 3), High - 0.6f, High - 0.2f + i * 0.25f, Shade(Paper, 0.06f), Stuff.Card, false);
        }
    }

    /// <summary>Los neumáticos del garaje, en su jaula.</summary>
    private void Tyres(Rect2 r)
    {
        Color rubber = new("34363a"), iron = new("a08544");
        _mesh.Box(r.Grow(-6), 0, High - 8, Dark);
        foreach (float low in new[] { 1f, 22f }) _mesh.Frame(r, 3, low, low + 3, iron);
        _mesh.Frame(r, 4, High - 4, High, iron);
        Faces(r, 32, 3, (at, along, way) =>
        {
            Plate(at, along, way, 0, 3, 0, High - 4, iron);
            foreach (float low in new[] { 5f, 26f }) Plate(at - way * 2, along, way, 5, 30, low, low + 14, rubber);
        });
        foreach (Rect2 c in Cells(r))
            foreach (int x in new[] { -14, 14 })
                foreach (int y in new[] { -14, 14 })
                {
                    Vector2 at = c.GetCenter() + new Vector2(x, y);
                    _mesh.Drum(at, 13.5f, High - 8, High - 1, Shade(rubber, 0.05f), sides: 12);
                    _mesh.Drum(at, 7.5f, High - 1, High - 0.6f, new Color("7c7f7e"), sides: 10);
                    _mesh.Drum(at, 3, High - 0.6f, High - 0.3f, Dark, sides: 6);
                }
    }
}
