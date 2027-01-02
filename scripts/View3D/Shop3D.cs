using Godot;
using System.Linq;

/// <summary>Las mallas de lo que se compra en Zombies y de las trampillas por las que salen. Cuándo se ven lo dice Props3D.</summary>
public static class Shop3D
{
    private static readonly Color Wood = new("8a5a2b"), Plank = new("b98246"), Iron = new("3b434d"), Steel = new("aab4bf"), Cream = new("f6ead2"), Violet = new("5a468f"), Brass = new("e0b04a");
    private const float BoardTilt = 0.95f; // lo tumbado que está el tablero de las armas

    private static Vector3 Units(float x, float y, float z) => new Vector3(x, y, z) / Space3D.PixelsPerUnit;

    public static Mesh Build(Station s) => s.Kind switch
    {
        StationKind.Door => Door(s.Area.Size),
        StationKind.Weapon => Rack(),
        StationKind.Perk => Machine(PerkInfo.All.First(p => (int)p.Perk == s.Value)),
        _ => Chest(),
    };

    /// <summary>De tablones con herrajes y un candado. Algo más alta que las paredes: se ve que no es una.</summary>
    private static Mesh Door(Vector2 size)
    {
        var box = new BoxBuilder();
        bool tall = size.Y > size.X;
        float length = Mathf.Max(size.X, size.Y);
        var turn = new Basis(Vector3.Up, tall ? Mathf.Pi / 2 : 0);
        void Add(float along, float y, float across, float l, float h, float w, Color color, float lean = 0) =>
            box.Add(turn * Units(along, y, across), Units(l, h, w), color, turn * new Basis(Vector3.Back, lean));
        int planks = Mathf.Max(2, Mathf.RoundToInt(length / 20));
        float each = length / planks;
        for (int i = 0; i < planks; i++) Add(-length / 2 + each * (i + 0.5f), 22 + i % 3, 0, each - 2, 44 + i % 3 * 2, 18, i % 2 == 0 ? Plank : Plank.Darkened(0.14f));
        foreach (float y in new[] { 11f, 35f }) Add(0, y, 0, length, 6, 22, Iron);
        Add(0, 47.5f, 0, length, 4, 9, Wood);
        foreach (float end in new[] { -1f, 1f }) Add(end * (length / 2 - 4), 26, 0, 8, 52, 27, Wood.Darkened(0.2f));
        // Candado a los dos lados y cadena por encima.
        foreach (float side in new[] { -1f, 1f })
        {
            Add(0, 22, side * 14, 16, 14, 5, Brass);
            Add(0, 32, side * 13, 10, 8, 3, Steel);
            Add(0, 22, side * 16.6f, 4, 7, 1, Iron);
        }
        for (int i = -1; i <= 1; i++) Add(0, 50.5f, i * 9, i == 0 ? 5 : 8, 3, 9, Steel);
        return box.Commit();
    }

    /// <summary>Una caja de madera con un tablero inclinado para el arma.</summary>
    private static Mesh Rack()
    {
        var box = new BoxBuilder();
        box.Add(Units(0, 9, 0), Units(50, 18, 34), Plank.Darkened(0.08f));
        foreach (float x in new[] { -23f, 23f }) box.Add(Units(x, 9.5f, 0), Units(6, 19.5f, 36), Wood);
        box.Add(Units(0, 9, 17), Units(50, 5, 2), Wood);
        var lean = new Basis(Vector3.Right, -BoardTilt);
        Vector3 at = Units(0, 30, -2);
        box.Add(at, Units(70, 40, 4), new Color("2d3a44"), lean);
        foreach (float y in new[] { -20f, 20f }) box.Add(at + lean * Units(0, y, 1), Units(74, 4, 6), Cream, lean);
        foreach (float x in new[] { -35f, 35f }) box.Add(at + lean * Units(x, 0, 1), Units(4, 40, 6), Cream, lean);
        return box.Commit();
    }

    /// <summary>Dónde descansa el arma en su tablero: de lado, con el cañón hacia la derecha.</summary>
    public static Transform3D OnRack(float lift)
    {
        var lean = new Basis(Vector3.Right, -BoardTilt);
        return new Transform3D(lean * new Basis(Vector3.Up, Mathf.Pi / 2) * Basis.FromScale(Vector3.One * 1.25f), Units(0, 30, -2) + lean * Units(-13, -3, 8 + lift));
    }

    /// <summary>Una máquina expendedora con el dibujo de lo que da: se reconoce sin leer y sin el color.</summary>
    private static Mesh Machine(PerkInfo perk)
    {
        var box = new BoxBuilder();
        Color color = perk.Color, deep = color.Darkened(0.45f);
        box.Add(Units(0, 3, 0), Units(48, 6, 40), Iron);
        box.Add(Units(0, 30, 0), Units(42, 50, 34), deep).Add(Units(0, 57, -1), Units(36, 8, 28), deep.Lightened(0.12f));
        foreach (float x in new[] { -19f, 19f }) box.Add(Units(x, 31, 1), Units(5, 52, 36), color.Darkened(0.15f));
        // El escaparate, con las botellas, y por donde cae.
        box.Add(Units(-4, 34, 17), Units(24, 30, 2), new Color("20303a"));
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < 3; i++) box.Add(Units(-11 + i * 7, 27 + row * 14, 18.2f), Units(4, 9, 2), i % 2 == 0 ? color.Lightened(0.25f) : Cream);
        box.Add(Units(12, 38, 17.5f), Units(5, 10, 2), Steel).Add(Units(0, 12, 17.5f), Units(26, 8, 2), new Color("14181c"));
        // El letrero, inclinado hacia quien mira.
        var lean = new Basis(Vector3.Right, -0.75f);
        Vector3 at = Units(0, 74, 2);
        box.Add(at, Units(44, 40, 5), Iron, lean).Add(at + lean * Units(0, 0, 1.5f), Units(39, 35, 4), Cream, lean);
        void Ink(float x, float y, float w, float h, float spin = 0, Color? paint = null) => box.Add(at + lean * Units(x, y, 4.5f), Units(w, h, 3 + spin * 0.1f), paint ?? deep, lean * new Basis(Vector3.Back, spin));
        switch (perk.Perk)
        {
            case Perk.Armor: // escudo
                Ink(0, 4, 22, 14);
                Ink(0, -3, 15.6f, 15.6f, Mathf.Pi / 4);
                Ink(0, 2, 4, 18, 0, Cream);
                break;
            case Perk.Hands: // dos flechas
                foreach (float x in new[] { -8f, 5f }) { Ink(x, 4, 16, 5, -0.8f); Ink(x, -5, 16, 5, 0.8f); }
                break;
            case Perk.Boots: // bota
                Ink(-4, 4, 11, 20);
                Ink(2, -7, 23, 9);
                Ink(1, -12.5f, 26, 3, 0, perk.Color);
                break;
            case Perk.Heavy: // bala
                Ink(0, -5, 13, 17);
                Ink(0, 5, 9.2f, 9.2f, Mathf.Pi / 4);
                Ink(0, -10, 17, 4);
                break;
            default: // cruz
                Ink(0, 0, 25, 8);
                Ink(0, 0, 8, 25);
                break;
        }
        return box.Commit();
    }

    private static Mesh Chest()
    {
        var box = new BoxBuilder();
        box.Add(Units(0, 13, 0), Units(64, 26, 40), Violet);
        var lid = new Basis(Vector3.Right, -0.5f);
        box.Add(Units(0, 36, -12), Units(66, 8, 42), Violet.Lightened(0.15f), lid);
        box.Add(Units(0, 27, 2), Units(56, 3, 32), new Color("ffe08a"));
        foreach (float x in new[] { -25f, 25f }) box.Add(Units(x, 13, 0), Units(7, 27, 43), Brass).Add(Units(x, 36.5f, -12), Units(7, 9.5f, 44), Brass, lid);
        box.Add(Units(0, 20, 21), Units(12, 12, 4), Brass).Add(Units(0, 19, 23), Units(3, 6, 2), Iron);
        return box.Commit();
    }

    /// <summary>El interrogante que flota sobre la caja.</summary>
    public static Mesh Question()
    {
        var box = new BoxBuilder();
        foreach (var (x, y, w, h) in new[] { (0f, 34f, 18f, 6f), (-8f, 29f, 6f, 8f), (8f, 26f, 6f, 14f), (3f, 18f, 12f, 6f), (0f, 13f, 6f, 9f), (0f, 2f, 7f, 7f) }) box.Add(Units(x, y, 0), Units(w, h, 7), Brass.Lightened(0.2f));
        return box.Commit();
    }

    /// <summary>La reja de hierro de una trampilla, sobre el hueco que pinta el suelo.</summary>
    public static Mesh Hatch()
    {
        var box = new BoxBuilder();
        for (int i = 0; i < 8; i++)
        {
            var turn = new Basis(Vector3.Up, i * Mathf.Pi / 4);
            box.Add(turn * Units(0, 3, 27), Units(24.5f, 6, 7), Iron.Lightened(0.14f), turn);
            box.Add(turn * Units(0, 6.5f, 27), Units(4, 2, 4), Steel, turn);
        }
        for (int i = -2; i <= 2; i++) box.Add(Units(i * 9.5f, 3, 0), Units(3.4f, 3, 50 - Mathf.Abs(i) * 6), Steel.Darkened(0.35f));
        box.Add(Units(0, 4, 0), Units(46, 3, 4), Steel.Darkened(0.25f));
        return box.Commit();
    }
}
