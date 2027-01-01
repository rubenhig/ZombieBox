using Godot;
using System.Collections.Generic;

/// <summary>Colores y suelo de un mapa en 3D.</summary>
/// <param name="Floor">0 losas, 1 tablones, 2 baldosas.</param>
/// <param name="Bricks">Paredes de ladrillo, o de paneles con una franja.</param>
public record MapTheme(int Floor, Color FloorA, Color FloorB, Color Side, Color Top, Color Stripe, Color Lamp, bool Bricks)
{
    public Color Edge { get; init; } = new("a9bcc2");
    /// <summary>De qué son los bloques sueltos, que no tocan el borde del mapa: cajas de madera o contenedores, y de qué colores.</summary>
    public bool Crates { get; init; }
    public Color[] Blocks { get; init; } = { new("4d6f76"), new("9a5d44"), new("6f7650"), new("a58a55") };

    private static readonly Color Warm = new("ffb057"), Cold = new("7fc8ff"), Green = new("8dffb0");
    private static readonly Dictionary<string, MapTheme> All = new()
    {
        ["warehouse"] = new(0, new("8b8177"), new("6b635d"), new("6d6f78"), new("464851"), new("e0922f"), Warm, false),
        ["market"] = new(2, new("a07a5c"), new("7f5f4b"), new("9a6450"), new("5c4a47"), new("d9b04a"), new("ffa04a"), true) { Edge = new("d8bd98"), Crates = true, Blocks = new[] { new Color("9c7853"), new Color("7f6049"), new Color("ab8a62") } },
        ["offices"] = new(1, new("9c7050"), new("7b563e"), new("6c8684"), new("4b5a5b"), new("e0c070"), new("ffc77a"), false) { Blocks = new[] { new Color("55707a"), new Color("7d6a8a"), new Color("8a6a4a") } },
        ["patio"] = new(1, new("96694a"), new("75513b"), new("8a6157"), new("524e54"), new("d98a3a"), Warm, true) { Edge = new("cdbfae"), Crates = true, Blocks = new[] { new Color("9c7853"), new Color("7f6049"), new Color("ab8a62") } },
        ["corridors"] = new(2, new("7c7b80"), new("5c5c64"), new("646b80"), new("494d5b"), new("e0603a"), new("ff9a5a"), false),
        ["crossing"] = new(0, new("7c7a69"), new("605f54"), new("866a52"), new("54504c"), new("d9a23a"), Warm, true) { Edge = new("cfc6b0") },
        [MapInfo.Laboratory] = new(2, new("76827f"), new("58666a"), new("647880"), new("47545b"), new("59d9a0"), new("ffb765"), false) { Edge = new("aacfca") },
    };

    public static MapTheme For(string map) => All.TryGetValue(map, out MapTheme theme) ? theme : All["warehouse"];
}
