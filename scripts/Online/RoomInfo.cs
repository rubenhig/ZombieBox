using System.Collections.Generic;
using System.Linq;

/// <summary>Lo que se juega en una sala (ver src/rules.ts en el backend, que es quien decide qué vale).</summary>
public class RoomSettings
{
    public string Mode { get; set; } = GameMode.Deathmatch;
    /// <summary>Vacío: al azar.</summary>
    public string Map { get; set; } = "";
    public int Score { get; set; }
    public int Minutes { get; set; }
    public int Bots { get; set; }
    public bool IsPublic { get; set; }

    public static readonly string[] Modes = { GameMode.Deathmatch, GameMode.Teams, GameMode.CaptureFlag, GameMode.Domination, GameMode.KillConfirmed, GameMode.LastStanding, GameMode.Zombies };
    /// <summary>Qué hay que alcanzar para ganar y de cuánto en cuánto se cambia.</summary>
    public (string Title, int Step) Goal => Mode switch
    {
        GameMode.LastStanding => ("Rondas para ganar", 1),
        GameMode.CaptureFlag => ("Capturas para ganar", 1),
        GameMode.Domination => ("Puntos para ganar", 25),
        GameMode.KillConfirmed => ("Placas para ganar", 5),
        _ => ("Bajas para ganar", 5),
    };
    /// <summary>De qué va, en una frase.</summary>
    public string Summary => Mode switch
    {
        GameMode.Teams => "Dos equipos que comparten lo que ven. Gana el que más elimine.",
        GameMode.CaptureFlag => "Roba la bandera rival y llévala a tu base, con la tuya en casa.",
        GameMode.Domination => "Tres zonas. Tomadlas y aguantad: dan un punto por segundo.",
        GameMode.KillConfirmed => "Cada baja deja una placa. Solo cuenta si la recogéis.",
        GameMode.LastStanding => "Una vida por ronda y la caja se encoge. Gana quien quede en pie.",
        GameMode.Zombies => "Todos juntos contra las oleadas. Hasta cuatro jugadores.",
        _ => "Todos contra todos. Gana quien más elimine.",
    };
    public MapInfo[] Maps => Mode == GameMode.Zombies ? MapInfo.Coop : MapInfo.Versus;
    public string MapTitle => Map == "" ? "Al azar" : MapInfo.Get(Map).Title;
    public int MaxPlayers => Mode == GameMode.Zombies ? 4 : 8;

    /// <summary>Los argumentos de una práctica sin conexión contra Bots rivales. Lo demás, como viene en cada modo.</summary>
    public Dictionary<string, string> Practice() => new()
    {
        ["--practice"] = "",
        ["--mode"] = Mode,
        ["--map"] = Map != "" ? Map : Maps[System.Random.Shared.Next(Maps.Length)].Id,
        ["--bots"] = (Bots + 1).ToString(),
    };
}

public class RoomMember
{
    public string User { get; set; }
    public string Name { get; set; }
    public int Team { get; set; }
}

/// <summary>La sala tal como la cuenta el backend.</summary>
public class RoomInfo
{
    public string Id { get; set; }
    public string Code { get; set; } = "";
    /// <summary>lobby, starting o playing.</summary>
    public string Phase { get; set; } = "lobby";
    public RoomSettings Settings { get; set; } = new();
    public string Leader { get; set; } = "";
    public List<RoomMember> Members { get; set; } = new();
}

/// <summary>Una sala abierta a cualquiera, en la lista.</summary>
public class OpenRoom
{
    public string Code { get; set; }
    public string Mode { get; set; }
    public string Map { get; set; }
    public string Host { get; set; }
    public string Phase { get; set; }
    public int Players { get; set; }
    public int Max { get; set; }
}

/// <summary>Lo que la sala encarga a un servidor de partida.</summary>
public class Job
{
    public string Room { get; set; }
    public string Match { get; set; }
    public RoomSettings Settings { get; set; } = new();
    public string Map { get; set; }
    public List<string> Players { get; set; } = new();

    /// <summary>Los mismos argumentos con los que se lanzaría a mano un servidor así.</summary>
    public Dictionary<string, string> Options() => new()
    {
        ["--mode"] = Settings.Mode,
        ["--map"] = Map,
        ["--bots"] = Settings.Bots.ToString(),
        ["--min-players"] = Settings.Mode == GameMode.Zombies ? "1" : "2",
        [Settings.Mode == GameMode.LastStanding ? "--rounds" : "--kill-limit"] = Settings.Score.ToString(),
        ["--match-seconds"] = (Settings.Minutes * 60).ToString(),
    };
}

/// <summary>Cómo le ha ido a alguien, para sus estadísticas.</summary>
public class PlayerResult
{
    public string User { get; set; }
    public bool Won { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Wave { get; set; }
    public HashSet<string> Achievements { get; set; } = new();
    public Dictionary<string, int> Rescued { get; set; } = new();
}
