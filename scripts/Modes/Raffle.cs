using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un mapa y para cuánta gente tiene buen tamaño.</summary>
public record MapInfo(string Id, string Title, string Path, int MinPlayers, int MaxPlayers)
{
    public const string Warehouse = "warehouse", Laboratory = "laboratory";

    /// <summary>Los de jugador contra jugador: los que entran en el sorteo.</summary>
    public static readonly MapInfo[] Versus =
    {
        new(Warehouse, "Almacén", "res://scenes/modes/Warehouse.tscn", 3, 8),
        new("market", "Mercado", "res://scenes/modes/Mercado.tscn", 3, 8),
        new("offices", "Oficinas", "res://scenes/modes/Oficinas.tscn", 3, 8),
        new("street", "Calle Mayor", "res://scenes/modes/CalleMayor.tscn", 4, 8),
        new("station", "Estación", "res://scenes/modes/Estacion.tscn", 4, 8),
        new("patio", "Patio", "res://scenes/modes/Patio.tscn", 2, 4),
        new("corridors", "Pasillos", "res://scenes/modes/Pasillos.tscn", 2, 4),
        new("crossing", "Cruce", "res://scenes/modes/Cruce.tscn", 2, 4),
    };
    /// <summary>Los de zombis, y uno abierto y sin paredes para medir.</summary>
    public static readonly MapInfo[] Coop = { new(Laboratory, "Laboratorio", "res://scenes/modes/Laboratorio.tscn", 1, 4) };
    private static readonly MapInfo Open = new("arena", "Arena", "res://scenes/modes/Arena01.tscn", 1, 8);

    public static MapInfo Get(string id) => Versus.Concat(Coop).Append(Open).FirstOrDefault(m => m.Id == id) ?? Versus[0];
}

/// <summary>A qué se juega: modo y mapa. Viaja en un solo texto para que lleguen siempre juntos.</summary>
public readonly record struct MatchSetup(string Mode, string Map)
{
    public override string ToString() => $"{Mode}/{Map}";
    public static MatchSetup Parse(string text) => new(text.Split('/')[0], text.Split('/')[^1]);
}

/// <summary>Elige a qué se juega. Solo el servidor; los demás reciben el resultado.</summary>
public static class Raffle
{
    public static readonly string[] Modes = { GameMode.Deathmatch, GameMode.LastStanding, GameMode.Teams, GameMode.CaptureFlag, GameMode.Domination, GameMode.KillConfirmed };

    /// <summary>Por equipos hacen falta dos contra dos, y que sean los mismos en cada lado.</summary>
    private static bool Fits(string mode, int players) => !GameMode.IsTeam(mode) || players >= 4 && players % 2 == 0;

    /// <param name="map">Si se da, solo se sortea el modo.</param>
    public static List<MatchSetup> Options(int players, string map = null) => (
        from mode in Modes
        where Fits(mode, players)
        from m in MapInfo.Versus
        where map != null ? m.Id == map : players >= m.MinPlayers && players <= m.MaxPlayers
        select new MatchSetup(mode, m.Id)).ToList();

    /// <summary>
    /// Primero el modo y luego el mapa, para que todos los modos salgan igual. No repite la última
    /// combinación, salvo que no haya otra.
    /// </summary>
    public static MatchSetup Pick(int players, MatchSetup last, Random random, string map = null)
    {
        List<MatchSetup> all = Options(Math.Clamp(players, 2, 8), map), options = all.Where(o => o != last).ToList();
        if (options.Count == 0) options = all;
        string[] modes = options.Select(o => o.Mode).Distinct().ToArray();
        string mode = modes[random.Next(modes.Length)];
        options = options.Where(o => o.Mode == mode).ToList();
        return options[random.Next(options.Count)];
    }
}
