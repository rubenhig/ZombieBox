using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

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

    private static (Rect2I, Prop) B(Prop kind, int x, int y, int w, int h) => (new Rect2I(x, y, w, h), kind);

    /// <summary>Barras iguales en fila: un paso de cebra, la raya discontinua de una calle.</summary>
    private static IEnumerable<(Rect2, Color)> Bars(Color color, int count, float x, float y, float w, float h, float stepX, float stepY)
    {
        for (int i = 0; i < count; i++) yield return (new Rect2(x + i * stepX, y + i * stepY, w, h), color);
    }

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
        ["street"] = new(new("ab8a5e"), new("5a4a40"), new("96573e"), new("ffa658"), WallKind.Facade)
        {
            Edge = new("dcc6a0"),
            Floors = new[]
            {
                F(Ground.Concrete, "625f5c", "54514f"), // la calzada
                F(Ground.Checker, "93836c", "6b5548"), // el portal
                F(Ground.Cobbles, "75695c", "5b5149"), // el callejón
                F(Ground.Checker, "b0906a", "97734f"), // la panadería
                F(Ground.Tiles, "87503d", "693f33"), // el bar
                F(Ground.Tiles, "9aa596", "7f9182"), // la farmacia
                F(Ground.Cobbles, "9c8a70", "82705a"), // la plaza
                F(Ground.Slabs, "a39c8c", "8b8474"), // el banco
                F(Ground.Checker, "a09c92", "6a7277"), // la peluquería
                F(Ground.Planks, "94704c", "765638"), // la ferretería
                F(Ground.Gravel, "8a6c4c", "6a5039"), // la obra
                F(Ground.Concrete, "7f7b74", "6e6a64"), // el garaje
                F(Ground.Slabs, "8d8271", "776c5d"), // las aceras
            },
            Zones = new[]
            {
                Z(12, 7, 8, 27, 2), Z(12, 7, 13, 27, 2), Z(6, 15, 8, 10, 7), Z(1, 0, 0, 8, 23), Z(11, 33, 0, 8, 23), Z(2, 8, 0, 25, 4),
                Z(3, 11, 3, 7, 6), Z(4, 18, 3, 6, 6), Z(5, 24, 3, 7, 6), Z(7, 10, 14, 6, 6), Z(8, 16, 14, 6, 6), Z(9, 22, 14, 8, 6), Z(10, 8, 19, 25, 4),
            },
            Blocks = new[]
            {
                B(Prop.Mailboxes, 3, 6, 2, 2), B(Prop.Tyres, 36, 15, 2, 2), B(Prop.Dumpster, 16, 1, 2, 1), B(Prop.Dumpster, 23, 2, 2, 1),
                B(Prop.Bread, 11, 3, 2, 1), B(Prop.Bread, 11, 4, 1, 2), B(Prop.Bread, 11, 8, 3, 1), B(Prop.Bar, 18, 6, 1, 2), B(Prop.Bar, 18, 8, 2, 1), B(Prop.Bar, 22, 8, 2, 1), B(Prop.Bar, 24, 4, 1, 2),
                B(Prop.Medicine, 24, 8, 3, 1), B(Prop.Medicine, 29, 3, 2, 1), B(Prop.Medicine, 30, 6, 1, 2), B(Prop.Medicine, 29, 8, 2, 1),
                B(Prop.Bus, 10, 10, 2, 3), B(Prop.Truck, 29, 10, 2, 3), B(Prop.Awning, 15, 9, 3, 1), B(Prop.Fountain, 21, 10, 2, 1), B(Prop.Hedge, 18, 12, 2, 1), B(Prop.Awning, 23, 13, 3, 1),
                B(Prop.Vault, 10, 14, 2, 1), B(Prop.Vault, 10, 15, 1, 2), B(Prop.Vault, 10, 19, 2, 1), B(Prop.Vault, 14, 14, 2, 1),
                B(Prop.Barber, 16, 14, 3, 1), B(Prop.Barber, 16, 17, 1, 2), B(Prop.Barber, 21, 14, 1, 1), B(Prop.Barber, 22, 15, 1, 2),
                B(Prop.Paints, 22, 14, 3, 1), B(Prop.Paints, 27, 14, 3, 1), B(Prop.Paints, 29, 17, 1, 2), B(Prop.Paints, 28, 19, 2, 1),
                B(Prop.Bricks, 16, 20, 2, 1), B(Prop.Barrier, 23, 21, 2, 1),
            },
            Lines = Bars(new("c9c0aa"), 2, 8.3f, 11.44f, 1.1f, 0.12f, 4.4f, 0).Concat(Bars(new("c9c0aa"), 2, 26.1f, 11.44f, 1.1f, 0.12f, 5.3f, 0))
                .Concat(Bars(new("c9c0aa"), 6, 13.2f, 10.1f, 1.5f, 0.28f, 0, 0.5f)).Concat(Bars(new("c9c0aa"), 6, 26.9f, 10.1f, 1.5f, 0.28f, 0, 0.5f))
                .Concat(Bars(new("c7a24c"), 4, 37.6f, 8, 2.3f, 0.09f, 0, 1.8f)).ToArray(),
            Ink = new("d9c9a2"), LitterTint = new("9a8a68"), LitterSize = new(11, 9), Litter = 0.07f,
        },
        ["station"] = new(new("a3a78e"), new("484c4a"), new("85877c"), new("ffd9a0"), WallKind.Station)
        {
            Edge = new("7fa08a"),
            Floors = new[]
            {
                F(Ground.Slabs, "666a68", "565a59"), // los andenes
                F(Ground.Checker, "9a957f", "56695c"), // el vestíbulo
                F(Ground.Carpet, "7c5a42", "6b4d3a"), // las taquillas
                F(Ground.Checker, "a58a68", "8c6650"), // la cafetería
                F(Ground.Tiles, "8ea3a0", "748a88"), // los aseos
                F(Ground.Plates, "6b706e", "575c5b"), // los tornos
                F(Ground.Planks, "7d5f48", "664c3a"), // el tren
                F(Ground.Slabs, "98927f", "827d6c"), // la salida
                F(Ground.Concrete, "82775c", "70664f"), // la consigna
                F(Ground.Carpet, "5f6f66", "54625a"), // la oficina
                F(Ground.Concrete, "77716a", "67625c"), // el almacén
                F(Ground.Planks, "a07c52", "83633f"), // la sala de espera
            },
            Zones = new[]
            {
                Z(1, 0, 0, 12, 9), Z(2, 12, 0, 9, 6), Z(3, 20, 0, 9, 6), Z(4, 30, 0, 11, 10), Z(5, 0, 9, 13, 5), Z(6, 13, 9, 15, 5), Z(7, 28, 10, 13, 4),
                Z(8, 0, 14, 11, 9), Z(9, 12, 17, 8, 6), Z(10, 20, 17, 9, 6), Z(11, 28, 14, 13, 9), Z(0, 12, 14, 16, 3),
            },
            Blocks = new[]
            {
                B(Prop.Papers, 5, 5, 1, 2), B(Prop.Seats, 9, 3, 1, 3), B(Prop.Tickets, 12, 3, 1, 3), B(Prop.Tickets, 13, 5, 1, 1), B(Prop.Tickets, 16, 5, 4, 1),
                B(Prop.Coffee, 20, 5, 5, 1), B(Prop.Coffee, 24, 2, 1, 2), B(Prop.Coffee, 27, 5, 2, 1), B(Prop.Coffee, 28, 3, 1, 2),
                B(Prop.Basins, 34, 3, 4, 1), B(Prop.Basins, 34, 6, 4, 1), B(Prop.Basins, 33, 9, 3, 1), B(Prop.Seats, 16, 7, 2, 1), B(Prop.Seats, 23, 15, 2, 1), B(Prop.Seats, 16, 16, 2, 1),
                B(Prop.Turnstile, 4, 9, 2, 1), B(Prop.Turnstile, 9, 8, 1, 3), B(Prop.Turnstile, 5, 13, 3, 1),
                B(Prop.Train, 13, 9, 2, 1), B(Prop.Train, 17, 9, 5, 1), B(Prop.Train, 24, 9, 4, 1), B(Prop.Train, 13, 10, 1, 3), B(Prop.Train, 27, 10, 1, 3),
                B(Prop.Train, 13, 13, 4, 1), B(Prop.Train, 19, 13, 5, 1), B(Prop.Train, 26, 13, 2, 1), B(Prop.Seats, 18, 11, 1, 1), B(Prop.Seats, 22, 11, 1, 1),
                B(Prop.Hedge, 31, 12, 1, 3), B(Prop.Hedge, 35, 13, 2, 1), B(Prop.Luggage, 3, 16, 4, 1), B(Prop.Luggage, 3, 19, 4, 1), B(Prop.Luggage, 10, 13, 1, 4),
                B(Prop.Desk, 12, 17, 1, 3), B(Prop.Desk, 13, 17, 1, 1), B(Prop.Desk, 16, 17, 4, 1), B(Prop.Desk, 16, 19, 1, 2),
                B(Prop.Rack, 21, 17, 4, 1), B(Prop.Rack, 27, 17, 2, 1), B(Prop.Rack, 28, 18, 1, 2), B(Prop.Seats, 31, 17, 1, 3), B(Prop.Seats, 35, 16, 1, 2),
            },
            // La banda amarilla del borde de los dos andenes.
            Lines = new[] { (new Rect2(13, 8.72f, 15, 0.14f), new Color("c9a548")), (new Rect2(13, 14.14f, 15, 0.14f), new Color("c9a548")) },
            Ink = new("d5cfb4"), LitterTint = new("b0aa96"), LitterSize = new(9, 6), Litter = 0.06f,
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
