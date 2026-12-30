using Godot;

/// <summary>Lo que el jugador escribió la última vez en el menú. Se guarda en su ordenador.</summary>
public static class PlayerSettings
{
    // Las pruebas no deben pisar los ajustes de quien juega en este ordenador.
    private static string Path => LaunchOptions.Probe == null ? "user://settings.cfg" : $"user://settings-{LaunchOptions.Probe}-{LaunchOptions.Port}.cfg";
    private const string Section = "online";

    public static string Name { get; set; } = "";
    public static string Address { get; set; } = "127.0.0.1";
    public static int Port { get; set; } = 7777;
    /// <summary>De 0 a 1.</summary>
    public static float Volume { get; set; } = 0.7f;

    public static Loadout Loadout { get; set; } = Loadout.Default;
    /// <summary>Los dos objetos que lleva.</summary>
    public static Pockets Items { get; set; } = Pockets.Default;
    /// <summary>El personaje que prefiere. Si otro ya lo tiene, el servidor le da uno libre.</summary>
    public static int Skin { get; set; }

    /// <summary>Rastro de las balas y título (ver Player).</summary>
    public static int Trail { get; set; }
    public static int Badge { get; set; }

    /// <summary>Dónde están las cuentas y las salas.</summary>
    public static string Backend { get; set; } = DefaultBackend;
    public static string DefaultBackend => LaunchOptions.Backend ?? ProjectSettings.GetSetting("application/config/backend", "http://127.0.0.1:7350").AsString();

    static PlayerSettings() => Load();

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        Name = file.GetValue(Section, "name", Name).AsString();
        Address = file.GetValue(Section, "address", Address).AsString();
        Backend = LaunchOptions.Backend ?? file.GetValue(Section, "backend", Backend).AsString();
        Port = file.GetValue(Section, "port", Port).AsInt32();
        Loadout = Loadout.Unpack(file.GetValue("player", "loadout", Loadout.Pack()).AsInt32());
        if (!Loadout.IsValid(LoadoutScreen.Catalog)) Loadout = Loadout.Default;
        Items = Pockets.Unpack(file.GetValue("player", "items", Items.Pack()).AsInt32());
        if (!Items.IsValid) Items = Pockets.Default;
        Skin = Mathf.PosMod(file.GetValue("player", "skin", Skin).AsInt32(), CharacterSkins.Count);
        Trail = Mathf.Clamp(file.GetValue("player", "trail", 0).AsInt32(), 0, global::Trail.All.Length - 1);
        Badge = Mathf.Clamp(file.GetValue("player", "badge", 0).AsInt32(), 0, Achievement.All.Length);
        Volume = Mathf.Clamp(file.GetValue("audio", "volume", Volume).AsSingle(), 0, 1);
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "name", Name);
        file.SetValue(Section, "address", Address);
        file.SetValue(Section, "port", Port);
        // Solo si se ha cambiado: así, si el oficial se muda, el juego lo sigue.
        if (Backend != DefaultBackend) file.SetValue(Section, "backend", Backend);
        file.SetValue("player", "loadout", Loadout.Pack());
        file.SetValue("player", "items", Items.Pack());
        file.SetValue("player", "skin", Skin);
        file.SetValue("player", "trail", Trail);
        file.SetValue("player", "badge", Badge);
        file.SetValue("audio", "volume", Volume);
        file.Save(Path);
    }
}
