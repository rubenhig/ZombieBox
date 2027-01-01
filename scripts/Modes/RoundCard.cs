using System;
using System.Linq;

/// <summary>
/// Una regla distinta durante una ronda. Son solo datos: para añadir una basta con ponerla en All,
/// siempre al final, porque por la red viaja su posición.
/// </summary>
public record RoundCard(string Id, string Title, string Description)
{
    /// <summary>Armas de todos, o null para que cada uno lleve las suyas.</summary>
    public Loadout? Loadout { get; init; }
    /// <summary>Cuántas veces se llenan los bolsillos.</summary>
    public int ItemRefills { get; init; } = 1;
    /// <summary>Hasta dónde se ve, o 0 sin límite.</summary>
    public float SightRange { get; init; }
    public int Health { get; init; } = Player.MaxHealth;
    /// <summary>Lo que dura la ronda respecto a una normal.</summary>
    public float Length { get; init; } = 1;

    private const int Shotgun = 2, Rifle = 3;

    /// <summary>La primera es una ronda normal.</summary>
    public static readonly RoundCard[] All =
    {
        new("none", "", ""),
        new("pistols", "Solo pistolas", "Nadie lleva otra arma") { Loadout = new Loadout(global::Loadout.Pistol) },
        new("dark", "A oscuras", "Solo ves lo que tienes cerca") { SightRange = 420 },
        new("bare", "Manos vacías", "Sin objetos: solo tus armas") { ItemRefills = 0 },
        new("double", "Doble ración", "El doble de objetos para todos") { ItemRefills = 2 },
        new("fast", "Con prisa", "La caja se cierra mucho antes") { Length = 0.6f },
        new("glass", "De cristal", "Todos empiezan con la mitad de vida") { Health = Player.MaxHealth / 2 },
        new("shotguns", "Escopetas", "Todos con escopeta: acércate o escóndete") { Loadout = new Loadout(Shotgun) },
        new("duel", "Duelo a distancia", "Todos con rifle: cada disparo cuenta") { Loadout = new Loadout(Rifle) },
    };
    public static RoundCard None => All[0];

    private const double Chance = 0.5;

    /// <summary>
    /// La de la siguiente ronda. La primera es siempre normal, para situarse, y nunca sale dos
    /// veces seguidas la misma.
    /// </summary>
    public static int Pick(int round, int last, Random random)
    {
        if (LaunchOptions.Card is { } id) return Math.Max(0, Array.FindIndex(All, c => c.Id == id));
        if (round == 0 || random.NextDouble() >= Chance) return 0;
        int[] options = Enumerable.Range(1, All.Length - 1).Where(i => i != last).ToArray();
        return options[random.Next(options.Length)];
    }
}
