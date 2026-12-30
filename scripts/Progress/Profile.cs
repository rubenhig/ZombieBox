using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Lo que ha conseguido quien juega. Con cuenta es lo que dice el backend, que solo lo aprende de los
/// servidores de partida. Sin ella se guarda en este ordenador, donde cualquiera podría cambiarlo.
/// </summary>
public static class Profile
{
    // Ni las pruebas ni un bot que juega solo ganan nada para quien usa este ordenador.
    private static string Path => _account ? null : LaunchOptions.Probe != null ? $"user://profile-{LaunchOptions.Probe}-{LaunchOptions.Port}.cfg" : LaunchOptions.Bot ? null : "user://profile.cfg";

    private static bool _account;
    private class Stats
    {
        public int Matches { get; set; }
        public int Wins { get; set; }
        public int Kills { get; set; }
        public int Zombies { get; set; }
        public int Wave { get; set; }
        public int Rescues { get; set; }
        public Dictionary<string, long> Achievements { get; set; } = new();
    }

    /// <summary>Pasa a enseñar lo de la cuenta.</summary>
    /// <param name="json">Lo guardado en el backend, o null si aún no hay nada.</param>
    public static void UseAccount(string json)
    {
        _account = true;
        Clear();
        Stats s = json == null ? new() : System.Text.Json.JsonSerializer.Deserialize<Stats>(json, Online.Json);
        foreach (var (id, when) in s.Achievements) if (Achievement.IndexOf(id) >= 0) Achievements[id] = DateTimeOffset.FromUnixTimeSeconds(when).LocalDateTime.ToString("dd-MM-yyyy");
        (Counters["matches"], Counters["wins"], Counters["kills"], Counters["zombies"], Counters["wave"], Counters["rescues"]) = (s.Matches, s.Wins, s.Kills, s.Zombies, s.Wave, s.Rescues);
    }

    private static readonly Dictionary<string, string> Achievements = new();
    private static readonly Dictionary<string, int> Counters = new();
    /// <summary>Con cada compañero: cuántas veces lo he reanimado y cuántas él a mí.</summary>
    public static Dictionary<string, Vector2I> Mates { get; } = new();

    static Profile() => Load();

    public static bool Has(string achievement) => achievement == null || Achievements.ContainsKey(achievement);
    public static int Count => Achievement.All.Count(a => Has(a.Id));
    /// <summary>Cuándo se consiguió.</summary>
    public static string DateOf(string achievement) => Achievements.GetValueOrDefault(achievement, "");
    public static int Get(string counter) => Counters.GetValueOrDefault(counter);

    /// <summary>True si es nuevo.</summary>
    public static bool Earn(string achievement)
    {
        if (Achievement.IndexOf(achievement) < 0 || !Achievements.TryAdd(achievement, DateTime.Now.ToString("dd-MM-yyyy"))) return false;
        Save();
        return true;
    }

    public static void Rescue(string mate, bool byMe)
    {
        Mates[mate] = Mates.GetValueOrDefault(mate) + (byMe ? new Vector2I(1, 0) : new Vector2I(0, 1));
        Save();
    }

    /// <summary>Suma una partida terminada.</summary>
    public static void Finished(Player me, bool zombies, bool won, int wave)
    {
        if (_account) return; // lo apunta el servidor
        void Add(string counter, int n) => Counters[counter] = Get(counter) + n;
        Add("matches", 1);
        Add(zombies ? "zombies" : "kills", me.Kills);
        if (won) Add("wins", 1);
        Counters["wave"] = Math.Max(Get("wave"), wave);
        Save();
    }

    public static void Clear()
    {
        Achievements.Clear();
        Counters.Clear();
        Mates.Clear();
    }

    /// <summary>Lo guardado en este ordenador.</summary>
    public static void Load()
    {
        _account = false;
        Clear();
        var file = new ConfigFile();
        if (Path == null || file.Load(Path) != Error.Ok) return;
        foreach (string id in Keys(file, "achievements")) if (Achievement.IndexOf(id) >= 0) Achievements[id] = file.GetValue("achievements", id).AsString();
        foreach (string id in Keys(file, "counters")) Counters[id] = file.GetValue("counters", id).AsInt32();
        // Los nombres los escribe la gente: van como valor y no como clave.
        foreach (string id in Keys(file, "mates")) if (file.GetValue("mates", id).AsGodotArray() is { Count: 3 } m) Mates[m[0].AsString()] = new Vector2I(m[1].AsInt32(), m[2].AsInt32());
    }

    private static string[] Keys(ConfigFile file, string section) => file.HasSection(section) ? file.GetSectionKeys(section) : Array.Empty<string>();

    private static void Save()
    {
        if (Path == null) return;
        var file = new ConfigFile();
        foreach (var (id, date) in Achievements) file.SetValue("achievements", id, date);
        foreach (var (id, n) in Counters) file.SetValue("counters", id, n);
        int i = 0;
        foreach (var (name, n) in Mates) file.SetValue("mates", $"m{i++}", new Godot.Collections.Array { name, n.X, n.Y });
        file.Save(Path);
    }
}
