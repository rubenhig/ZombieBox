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

    static PlayerSettings() => Load();

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        Name = file.GetValue(Section, "name", Name).AsString();
        Address = file.GetValue(Section, "address", Address).AsString();
        Port = file.GetValue(Section, "port", Port).AsInt32();
        Volume = Mathf.Clamp(file.GetValue("audio", "volume", Volume).AsSingle(), 0, 1);
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "name", Name);
        file.SetValue(Section, "address", Address);
        file.SetValue(Section, "port", Port);
        file.SetValue("audio", "volume", Volume);
        file.Save(Path);
    }
}
