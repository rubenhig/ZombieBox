using Godot;
using System;
using System.Collections.Generic;

/// <summary>De qué es un suelo. Los mismos números que en floor.gdshader.</summary>
public enum Ground { Slabs, Planks, Tiles, Carpet, Grass, Cobbles, Concrete, Plates, Checker, Gravel }

/// <summary>Cómo son las paredes de un mapa. Los mismos números que en wall.gdshader.</summary>
public enum WallKind { Bricks, Panels, Facade, Station }

/// <summary>Un suelo: de qué es y sus dos tonos.</summary>
public record Floor3D(Ground Kind, Color A, Color B);

/// <summary>El decorado de un mapa en 3D: colores, suelos y en qué se convierten sus bloques.</summary>
public record MapTheme(Color Side, Color Top, Color Stripe, Color Lamp, WallKind Walls)
{
    public Color Edge { get; init; } = new("a9bcc2");
    /// <summary>Hasta MaxFloors suelos. El primero es el de todo el mapa; los otros, donde digan las zonas.</summary>
    public Floor3D[] Floors { get; init; }
    /// <summary>Los mismos que en floor.gdshader.</summary>
    public const int MaxFloors = 14;
    /// <summary>Qué suelo va en qué casillas. Si se pisan, manda la última.</summary>
    public (Rect2I Cells, int Floor)[] Zones { get; init; } = Array.Empty<(Rect2I, int)>();
    /// <summary>En qué se convierten los bloques sueltos, que no tocan el borde del mapa.</summary>
    public Prop[] Props { get; init; } = { Prop.Crates };
    /// <summary>
    /// Qué es cada bloque, por casillas, cuando importa dónde está: el mostrador del bar va en el bar. Con esto no se
    /// usa Props, y las paredes que no salgan aquí se quedan como paredes.
    /// </summary>
    public (Rect2I Cells, Prop Kind)[] Blocks { get; init; } = Array.Empty<(Rect2I, Prop)>();
    /// <summary>Líneas pintadas en el suelo, en casillas: pasos de cebra, andenes, plazas de garaje.</summary>
    public (Rect2 Cells, Color Color)[] Lines { get; init; } = Array.Empty<(Rect2, Color)>();
    /// <summary>Colores de las cajas de madera.</summary>
    public Color[] Crates { get; init; } = { new("9c7853"), new("7f6049"), new("ab8a62") };

    // Lo pintado y lo tirado por el suelo.
    public Color Ink { get; init; } = new("d8c9a4");
    public Color Grime { get; init; } = new("2a211b");
    /// <summary>Una franja pintada alrededor de cada bloque.</summary>
    public bool Lanes { get; init; }
    public string[] Words { get; init; } = { "PLATÓ 3", "TOMA 12" };
    /// <summary>Cuántas casillas junto a las paredes llevan papeles, de qué color y de qué tamaño.</summary>
    public float Litter { get; init; } = 0.03f;
    public Color LitterTint { get; init; } = new("a59f8e");
    public Vector2 LitterSize { get; init; } = new(10, 14);

    private static readonly Color Warm = new("ffa04a");
    private static Floor3D F(Ground kind, string a, string b) => new(kind, new Color(a), new Color(b));
    private static (Rect2I, int) Z(int floor, int x, int y, int w, int h) => (new Rect2I(x, y, w, h), floor);

    private static readonly Dictionary<string, MapTheme> All = new()
    {
        ["market"] = new(new("9a6450"), new("5c4a47"), new("d9b04a"), new("ff9a48"), WallKind.Bricks)
        {
            Edge = new("d8bd98"), Props = new[] { Prop.Fruit, Prop.Awning, Prop.Crates, Prop.Awning, Prop.Fruit },
            // Baldosas; una plaza en el centro y, por fuera, la calle adoquinada.
            Floors = new[] { F(Ground.Tiles, "a07a5c", "7f5f4b"), F(Ground.Checker, "a88462", "7a5444"), F(Ground.Cobbles, "8a7560", "6c5a4c") },
            Zones = new[] { Z(2, 0, 0, 40, 4), Z(2, 0, 19, 40, 4), Z(2, 0, 0, 4, 23), Z(2, 36, 0, 4, 23), Z(1, 12, 7, 16, 9) },
            Words = new[] { "MERCADO", "TOMA 12" }, LitterTint = new("6f6a3c"), LitterSize = new(11, 7), Litter = 0.09f,
        },
        ["warehouse"] = new(new("6d6f78"), new("464851"), new("e0922f"), Warm, WallKind.Panels)
        {
            Props = new[] { Prop.Container, Prop.Rack, Prop.Container, Prop.Tarp, Prop.Rack, Prop.Crates },
            Floors = new[] { F(Ground.Slabs, "8b8177", "6b635d"), F(Ground.Concrete, "8f8779", "7a7266"), F(Ground.Plates, "74736f", "5d5d5c") },
            Zones = new[] { Z(1, 12, 3, 18, 17), Z(2, 1, 10, 7, 9), Z(2, 30, 7, 9, 6) },
            Ink = new("cfa548"), Lanes = true, Words = new[] { "CARGA", "PLATÓ 2" }, LitterTint = new("8a6e4c"), LitterSize = new(15, 11), Litter = 0.05f,
        },
        ["offices"] = new(new("6c8684"), new("4b5a5b"), new("e0c070"), new("ffc77a"), WallKind.Panels)
        {
            Props = new[] { Prop.Desk },
            Floors = new[] { F(Ground.Planks, "9c7050", "7b563e"), F(Ground.Carpet, "75706a", "67625e"), F(Ground.Carpet, "7d6558", "6d584e") },
            Zones = new[] { Z(1, 0, 0, 10, 8), Z(2, 10, 0, 10, 8), Z(1, 20, 0, 10, 8), Z(2, 30, 0, 10, 8), Z(2, 0, 15, 9, 8), Z(1, 9, 15, 10, 8), Z(2, 19, 15, 10, 8), Z(1, 29, 15, 11, 8) },
            Words = new[] { "PLANTA 4", "TOMA 9" }, Ink = new("cdbf9e"), LitterTint = new("bdb7a6"), Litter = 0.16f,
        },
        ["patio"] = new(new("8a6157"), new("524e54"), new("d98a3a"), Warm, WallKind.Bricks)
        {
            Edge = new("cdbfae"), Props = new[] { Prop.Hedge },
            Floors = new[] { F(Ground.Cobbles, "96806a", "77624f"), F(Ground.Grass, "66683c", "51552f"), F(Ground.Planks, "96694a", "75513b") },
            Zones = new[] { Z(1, 1, 1, 8, 4), Z(1, 16, 1, 8, 4), Z(1, 1, 12, 8, 4), Z(1, 16, 12, 8, 4), Z(2, 9, 5, 7, 7) },
            Words = new[] { "PATIO", "TOMA 5" }, LitterTint = new("7c5a30"), LitterSize = new(8, 6), Litter = 0.2f,
        },
        ["corridors"] = new(new("646b80"), new("494d5b"), new("e0603a"), new("ff9a5a"), WallKind.Panels)
        {
            Props = new[] { Prop.Lockers },
            Floors = new[] { F(Ground.Tiles, "7c7b80", "5c5c64"), F(Ground.Checker, "8a857c", "635f62"), F(Ground.Concrete, "7d7569", "6b6459") },
            Zones = new[] { Z(1, 8, 4, 13, 9), Z(2, 0, 0, 7, 6), Z(2, 22, 0, 7, 6), Z(2, 0, 11, 7, 6), Z(2, 22, 11, 7, 6) },
            Words = new[] { "SALIDA", "ALA B" }, Ink = new("c9b47c"), Litter = 0.12f,
        },
        ["crossing"] = new(new("866a52"), new("54504c"), new("d9a23a"), Warm, WallKind.Bricks)
        {
            Edge = new("cfc6b0"), Props = new[] { Prop.Barrier, Prop.Hedge },
            // Dos calles que se cruzan, con aceras en las esquinas.
            Floors = new[] { F(Ground.Slabs, "8a8272", "6e675a"), F(Ground.Concrete, "66625c", "57534e"), F(Ground.Cobbles, "8a7c68", "6d6152") },
            Zones = new[] { Z(1, 0, 7, 27, 3), Z(1, 10, 0, 7, 17), Z(2, 6, 4, 4, 3), Z(2, 17, 4, 4, 3), Z(2, 6, 10, 4, 3), Z(2, 17, 10, 4, 3) },
            Words = new[] { "STOP", "TOMA 7" }, Litter = 0.06f,
        },
        [MapInfo.Laboratory] = new(new("647880"), new("47545b"), new("59d9a0"), new("ffb765"), WallKind.Panels)
        {
            Edge = new("aacfca"), Props = new[] { Prop.Tank, Prop.Bench },
            Floors = new[] { F(Ground.Tiles, "76827f", "58666a"), F(Ground.Concrete, "7c8481", "69726f"), F(Ground.Plates, "66706f", "525c5e") },
            Zones = new[] { Z(1, 12, 1, 21, 9), Z(2, 1, 10, 10, 15), Z(1, 34, 11, 10, 15) },
            Words = new[] { "SUJETOS", "NO TOCAR" }, Ink = new("a9c0a8"), Litter = 0.08f,
        },
    };

    public static MapTheme For(string map) => All.TryGetValue(map, out MapTheme theme) ? theme : All["warehouse"];
}
