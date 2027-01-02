using Godot;

/// <summary>Los objetos de la Estación: el tren parado y lo que hay en cada sala.</summary>
public partial class Scenery
{
    private static readonly Color China = new("b9bdb6"), Mustard = new("a5853f");

    /// <summary>La carrocería del tren: se ve cortada, porque por dentro se anda.</summary>
    private void Train(Rect2 r)
    {
        Color paint = new("74403c");
        _mesh.Box(r.Grow(-3), 0, 6, Dark, top: false);
        _mesh.Box(r.Grow(-1), 6, 22, paint, top: false);
        _mesh.Box(r.Grow(-3), 22, 39, Glass, Stuff.Glossy, top: false);
        _mesh.Box(r.Grow(-1), 39, High - 1, Cream);
        _mesh.Frame(r, 6, High - 6, High, paint);
        Faces(r, 32, 3, (at, along, way) => { Plate(at, along, way, 0, 3.5f, 22, 39, Cream); Plate(at, along, way, 28.5f, 32, 22, 39, Cream); });
        // El techo: una tira de chapa con remaches, y un respiradero de vez en cuando.
        bool wide = r.Size.X >= r.Size.Y;
        _mesh.Box(wide ? r.GrowIndividual(-8, -22, -8, -22) : r.GrowIndividual(-22, -8, -22, -8), High - 1, High + 0.5f, new Color("7b7d79"), Stuff.Ribbed, false);
        int turn = 0;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            foreach (int side in new[] { -17, 17 })
                for (int i = -1; i <= 1; i++) _mesh.Box(new Rect2(m + (wide ? new Vector2(i * 21, side) : new Vector2(side, i * 21)) - Vector2.One * 1.2f, Vector2.One * 2.4f), High - 0.6f, High - 0.4f, Cream.Darkened(0.35f), open: false);
            if (turn++ % 2 != 0) continue;
            _mesh.Turned(m, wide ? new Vector2(30, 24) : new Vector2(24, 30), 0, High + 0.5f, High + 3.5f, Steel.Lightened(0.1f), open: false);
            for (int i = -1; i <= 1; i++) _mesh.Turned(m + (wide ? new Vector2(i * 8, 0) : new Vector2(0, i * 8)), wide ? new Vector2(3, 17) : new Vector2(17, 3), 0, High + 3.5f, High + 3.8f, Dark, open: false);
        }
    }

    /// <summary>Los tornos: acero, con su lector, la flecha verde y las tres aspas recogidas.</summary>
    private void Turnstile(Rect2 r)
    {
        Color steel = new("878d8c");
        _mesh.Box(r.Grow(-2), 0, High - 1, steel);
        _mesh.Frame(r, 4, High - 5, High, steel.Lightened(0.12f), Stuff.Glossy);
        _mesh.Frame(r, 3, 0, 5, Dark);
        Faces(r, 32, 2, (at, along, way) => { Plate(at, along, way, 0, 1.6f, 5, High - 5, steel.Darkened(0.4f)); Plate(at, along, way, 8, 24, 16, 30, Mustard); });
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            _mesh.Turned(At(-14, 0), Vector2.One * 24, 0, High - 1, High + 1.5f, Dark, Stuff.Glossy, false);
            Color go = new("6f9f6c");
            Vector2 tip = At(-14, 0);
            foreach (int s in new[] { -1, 1 }) _mesh.Turned(tip + new Vector2(s * 3.2f, -2), new Vector2(11, 3), s * 0.8f, High + 1.5f, High + 1.9f, go, Stuff.Glow, false);
            _mesh.Box(tip.X - 1.5f, tip.Y - 4, tip.X + 1.5f, tip.Y + 8, High + 1.5f, High + 1.8f, go, Stuff.Glow, false);
            for (int i = 0; i < 3; i++) _mesh.Turned(At(14, 0) + Vector2.Up.Rotated(i * Mathf.Tau / 3) * 7, new Vector2(4, 16), i * Mathf.Tau / 3, High - 1, High + 2, new Color("b2b6b2"), Stuff.Glossy, false);
            _mesh.Drum(At(14, 0), 5, High + 2, High + 3.5f, Steel, sides: 8, open: false);
        }
    }

    /// <summary>Las máquinas de billetes: una pantalla, las teclas y la ranura.</summary>
    private void Tickets(Rect2 r)
    {
        _mesh.Box(r.Grow(-2), 0, High - 1, Mustard);
        _mesh.Frame(r, 5, High - 6, High, Mustard.Darkened(0.25f));
        _mesh.Frame(r, 3, 0, 5, Dark);
        Faces(r, 64, 2, (at, along, way) =>
        {
            Plate(at, along, way, 0, 2, 5, High - 6, Dark);
            Plate(at, along, way, 12, 42, 25, 40, new Color("5d8078"), Stuff.Glow);
            Plate(at, along, way, 47, 55, 27, 38, Cream);
            Plate(at, along, way, 20, 46, 12, 17, Dark);
        });
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            _mesh.Box(m.X - 21, m.Y - 21, m.X + 21, m.Y + 1, High - 1, High + 1.5f, Dark, open: false);
            _mesh.Box(m.X - 18, m.Y - 18, m.X + 18, m.Y - 2, High + 1.5f, High + 1.9f, new Color("5d8078"), Stuff.Glow, false);
            for (int i = 0; i < 3; i++) _mesh.Box(m.X - 14, m.Y - 15 + i * 4.5f, m.X + 4 + i % 2 * 8, m.Y - 13 + i * 4.5f, High + 1.9f, High + 2.1f, Cream, open: false);
            for (int i = 0; i < 6; i++) _mesh.Box(new Rect2(m + new Vector2(-20 + i % 3 * 7, 6 + i / 3 * 7), Vector2.One * 5), High - 1, High + 0.8f, Cream, open: false);
            _mesh.Turned(m + new Vector2(13, 13), new Vector2(16, 9), Roll(-0.2f, 0.2f), High - 1, High + 0.6f, Paper, Stuff.Card, false); // un billete olvidado
        }
    }

    /// <summary>El mostrador de la cafetería: la máquina, las tazas y los platos.</summary>
    private void Coffee(Rect2 r)
    {
        _mesh.Box(r.Grow(-3), 0, High - 5, new Color("5e7468"), Stuff.Planks, top: false);
        _mesh.Box(r, High - 5, High, new Color("b08a62"), Stuff.Wood);
        bool wide = r.Size.X >= r.Size.Y;
        int turn = _dice.Next(2);
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            Vector2 Size(float x, float y) => wide ? new Vector2(x, y) : new Vector2(y, x);
            if (turn++ % 2 == 0)
            {
                _mesh.Turned(At(0, -9), Size(42, 24), 0, High, High + 4.5f, new Color("979c99"), Stuff.Glossy, false);
                _mesh.Turned(At(0, -12), Size(36, 11), 0, High + 4.5f, High + 5, Steel, open: false);
                for (int i = 0; i < 2; i++) _mesh.Drum(At(-9 + i * 18, 1), 3.5f, High + 4.5f, High + 5.2f, Dark, sides: 8, open: false);
            }
            else
            {
                _mesh.Drum(At(-11, -11), 12, High, High + 1.2f, China, sides: 12, open: false); // un bizcocho
                _mesh.Drum(At(-11, -11), 9, High + 1.2f, High + 4.5f, new Color("7a4e34"), Stuff.Card, 10, false);
                _mesh.Turned(At(16, -12), Size(13, 19), Roll(-0.2f, 0.2f), High, High + 0.5f, Paper, Stuff.Card, false);
            }
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = At(-13 + i * 25 + Roll(-3, 3), 18);
                _mesh.Drum(at, 7.5f, High, High + 0.8f, China, sides: 10, open: false);
                _mesh.Drum(at, 4.6f, High + 0.8f, High + 3.4f, China.Lightened(0.2f), sides: 8, open: false);
                _mesh.Drum(at, 3.5f, High + 3.4f, High + 3.7f, new Color("4e3022"), Stuff.Glossy, 8, false);
            }
        }
    }

    /// <summary>Los lavabos de los aseos.</summary>
    private void Basins(Rect2 r)
    {
        _mesh.Box(r.Grow(-3), 0, High - 6, new Color("6f8a88"), top: false);
        Faces(r, 16, 3, (at, along, way) => { Plate(at, along, way, 0, 1, 0, High - 6, China); });
        foreach (float low in new[] { 14f, 29f }) _mesh.Frame(r.Grow(-2), 2, low, low + 1, China);
        _mesh.Box(r, High - 6, High, China);
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            _mesh.Drum(At(0, 4), 20, High, High + 1.5f, China.Lightened(0.25f), Stuff.Glossy, 16, false);
            _mesh.Drum(At(0, 4), 16, High + 1.5f, High + 1.8f, new Color("7f9696"), Stuff.Glossy, 16, false);
            _mesh.Drum(At(0, 4), 2.5f, High + 1.8f, High + 2.1f, Dark, sides: 8, open: false);
            _mesh.Turned(At(0, -14), wide ? new Vector2(5, 20) : new Vector2(20, 5), 0, High + 1, High + 4.5f, new Color("8b918f"), Stuff.Glossy, false); // el grifo
            _mesh.Turned(At(24, -20), new Vector2(9, 6), Roll(-0.4f, 0.4f), High, High + 2, new Color("a59a6a"), open: false); // el jabón
        }
    }

    private static readonly Color[] Leather = { new("7a5138"), new("5e6a58"), new("6a4a50"), new("8a7448"), new("566470") };

    /// <summary>La consigna: taquillas amarillas con las maletas encima.</summary>
    private void Luggage(Rect2 r)
    {
        Cabinets(r, Mustard, 32);
        bool wide = r.Size.X >= r.Size.Y;
        foreach (Rect2 c in Cells(r))
        {
            Color skin = Shade(Pick(Leather));
            float angle = (wide ? 0 : Mathf.Pi / 2) + Roll(-0.25f, 0.25f);
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + new Vector2(x, y).Rotated(angle);
            _mesh.Turned(m, new Vector2(44, 31), angle, High - 1, High + 4, skin, Stuff.Card, false);
            foreach (int x in new[] { -12, 12 }) _mesh.Turned(At(x, 0), new Vector2(4, 31.6f), angle, High - 1, High + 4.5f, skin.Darkened(0.4f), open: false);
            _mesh.Turned(At(0, 17.5f), new Vector2(13, 4), angle, High, High + 3, Dark, open: false); // el asa
            _mesh.Turned(At(0, Roll(-7, 7)), new Vector2(10, 7), angle + 0.2f, High + 4, High + 4.3f, Pick(Paper, new Color("b0924a"), new Color("7d9a86")), Stuff.Card, false); // la etiqueta
        }
    }

    /// <summary>Asientos de espera, espalda contra espalda.</summary>
    private void Seats(Rect2 r)
    {
        Color shell = Pick(new Color("a07c3c"), new Color("5f7a62"));
        bool wide = r.Size.X >= r.Size.Y;
        _mesh.Box(r.Grow(-5), 0, High - 4, Dark, top: false);
        _mesh.Frame(r, 3, High - 7, High - 1, Steel);
        _mesh.Box(r.Grow(-3), High - 5, High - 4, Dark, sides: false);
        foreach (Rect2 c in Cells(r))
        {
            Vector2 m = c.GetCenter();
            Vector2 At(float x, float y) => m + (wide ? new Vector2(x, y) : new Vector2(y, x));
            Vector2 Size(float x, float y) => wide ? new Vector2(x, y) : new Vector2(y, x);
            foreach (int side in new[] { -1, 1 })
                foreach (int x in new[] { -16, 16 })
                {
                    Color tone = Shade(shell, 0.05f);
                    _mesh.Turned(At(x, side * 19), Size(28, 25), 0, 30, High, tone);
                    _mesh.Turned(At(x, side * 20), Size(20, 15), 0, High, High + 0.3f, tone.Darkened(0.16f), open: false);
                    _mesh.Turned(At(x, side * 4), Size(28, 6), 0, High - 4, High + 4, tone.Lightened(0.14f), open: false); // el respaldo
                }
        }
    }

    /// <summary>El quiosco de prensa del vestíbulo.</summary>
    private void Papers(Rect2 r)
    {
        Color wood = new("4f6656");
        Color[] covers = { new("8f5a46"), new("5b7280"), new("a5803c"), new("5f7a58"), new("7a5a70"), new("b0a68e") };
        _mesh.Box(r.Grow(-3), 0, High - 2, wood, Stuff.Planks);
        _mesh.Frame(r, 5, High - 6, High, wood.Lightened(0.12f), Stuff.Wood);
        Faces(r, 21.333f, 3, (at, along, way) =>
        {
            foreach (float low in new[] { 6f, 24f })
            {
                Plate(at, along, way, 3, 18.5f, low, low + 15, Shade(Pick(covers)), Stuff.Card);
                Plate(at + way * 0.4f, along, way, 4.5f, 17, low + 10, low + 13, Paper, Stuff.Card);
            }
        });
        foreach (Rect2 c in Cells(r))
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 3; x++)
                {
                    Vector2 at = c.GetCenter() + new Vector2(-17 + x * 17, -12 + y * 24);
                    float turn = Roll(-0.08f, 0.08f), top = High + Roll(-0.5f, 2);
                    _mesh.Turned(at, new Vector2(14, 20), turn, High - 2, top, Shade(Pick(covers)), Stuff.Card);
                    _mesh.Turned(at + new Vector2(0, -6), new Vector2(11, 4), turn, top, top + 0.3f, Paper, Stuff.Card, false);
                }
    }
}
