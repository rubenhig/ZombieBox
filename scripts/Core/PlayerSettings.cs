using Godot;

/// <summary>Lo que el jugador escribió la última vez en el menú. Se guarda en su ordenador.</summary>
public static class PlayerSettings
{
    // Las pruebas no deben pisar los ajustes de quien juega en este ordenador.
    private static string Path => LaunchOptions.Probe == null ? "user://settings.cfg" : $"user://settings-{LaunchOptions.Probe}-{LaunchOptions.Port}.cfg";
    private const string Section = "online";

    public static string Name { get; set; } = "";
    /// <summary>De 0 a 1.</summary>
    public static float Volume { get; set; } = 0.7f;
    public static bool Fullscreen { get; set; } = true;
    /// <summary>Si la cámara tiembla un poco al disparar, al recibir daño y con las explosiones.</summary>
    public static bool Shake { get; set; } = true;
    /// <summary>Cuánto acerca la cámara quien juega, de 1 a CameraRules.MaxZoom.</summary>
    public static float Zoom { get; set; } = 1;
    public static CameraMode CameraMode { get; set; } = CameraMode.Fixed;
    /// <summary>A qué velocidad se mueve la manual, en píxeles por segundo.</summary>
    public static float CameraSpeed { get; set; } = 900;
    public const float SlowestCamera = 400, FastestCamera = 1800;
    /// <summary>De la vista 3D, de 0, la mejor, a 3. Con -1 se ajusta sola (ver Quality).</summary>
    public static int Quality { get; set; } = -1;

    /// <summary>Las teclas y, para zurdos, disparar con el botón derecho. Tras cambiarlos hay que aplicarlos (ver KeyMap).</summary>
    public static KeyMap Keys { get; set; } = KeyMap.Default;
    public static bool SwapMouse { get; set; }
    /// <summary>Apuntar: se pulsa una vez para empezar y otra para dejarlo, sea el botón o la tecla.</summary>
    public static bool AimToggles { get; set; }

    /// <summary>Sube cuando cambian las teclas normales, para avisar a quien ya jugaba.</summary>
    private const int KeysVersion = 2;
    /// <summary>Jugó cuando las teclas eran otras y aún no ha leído el aviso. Hasta que se ponga en false se sigue recordando.</summary>
    public static bool KeysChanged { get; set; }

    public static Loadout Loadout { get; set; } = Loadout.Default;
    /// <summary>Los aparatos que lleva.</summary>
    public static GadgetSlots Gadgets { get; set; } = GadgetSlots.Default;
    /// <summary>El personaje que prefiere. Si otro ya lo tiene, el servidor le da uno libre.</summary>
    public static int Skin { get; set; }

    /// <summary>Rastro de las balas y título (ver Player).</summary>
    public static int Trail { get; set; }
    public static int Badge { get; set; }

    /// <summary>Dónde están las cuentas y las salas. No se elige en el juego: va con cada versión.</summary>
    public static string Backend => LaunchOptions.Backend ?? ProjectSettings.GetSettingWithOverride("application/config/backend").AsString();

    static PlayerSettings() => Load();

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok)
        {
            // Quien nunca tocó un ajuste no tiene este archivo, pero puede llevar tiempo jugando. Al nuevo se le
            // guarda ya, para no confundirlo con él la próxima vez.
            if (LaunchOptions.Probe != null || LaunchOptions.Server || LaunchOptions.Bot) return;
            KeysChanged = FileAccess.FileExists("user://session.cfg") || FileAccess.FileExists("user://profile.cfg");
            if (!KeysChanged) Save();
            return;
        }
        Name = file.GetValue(Section, "name", Name).AsString();
        Loadout = Loadout.FromSaved(file.GetValue("player", "loadout", Loadout.Pack()).AsInt32(), LoadoutScreen.Catalog);
        Gadgets = GadgetSlots.Unpack(file.GetValue("player", "gadgets", Gadgets.Pack()).AsInt32());
        // Quien guardó sus aparatos cuando solo había humo tiene vacío el segundo hueco.
        if (!Gadgets.IsValid) Gadgets = GadgetSlots.Default;
        Skin = Mathf.PosMod(file.GetValue("player", "skin", Skin).AsInt32(), CharacterSkins.Count);
        Trail = Mathf.Clamp(file.GetValue("player", "trail", 0).AsInt32(), 0, global::Trail.All.Length - 1);
        Badge = Mathf.Clamp(file.GetValue("player", "badge", 0).AsInt32(), 0, Achievement.All.Length);
        Volume = Mathf.Clamp(file.GetValue("audio", "volume", Volume).AsSingle(), 0, 1);
        Fullscreen = file.GetValue("video", "fullscreen", Fullscreen).AsBool();
        Shake = file.GetValue("video", "shake", Shake).AsBool();
        Quality = Mathf.Clamp(file.GetValue("video", "quality", Quality).AsInt32(), -1, global::Quality.All.Length - 1);
        Zoom = Mathf.Clamp(file.GetValue("camera", "zoom", Zoom).AsSingle(), 1, CameraRules.MaxZoom);
        CameraMode = (CameraMode)Mathf.Clamp(file.GetValue("camera", "mode", (int)CameraMode).AsInt32(), 0, 2);
        CameraSpeed = Mathf.Clamp(file.GetValue("camera", "speed", CameraSpeed).AsSingle(), SlowestCamera, FastestCamera);
        Keys = KeyMap.Load(file);
        AimToggles = file.GetValue("controls", "aim_toggles", file.GetValue("controls", "walk_toggles", AimToggles)).AsBool(); // antes, la de caminar
        SwapMouse = file.GetValue("controls", "swap_mouse", SwapMouse).AsBool();
        KeysChanged = file.GetValue("controls", "version", 1).AsInt32() < KeysVersion;
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "name", Name);
        file.SetValue("player", "loadout", Loadout.Pack());
        file.SetValue("player", "gadgets", Gadgets.Pack());
        file.SetValue("player", "skin", Skin);
        file.SetValue("player", "trail", Trail);
        file.SetValue("player", "badge", Badge);
        file.SetValue("audio", "volume", Volume);
        file.SetValue("video", "fullscreen", Fullscreen);
        file.SetValue("video", "quality", Quality);
        file.SetValue("video", "shake", Shake);
        file.SetValue("camera", "zoom", Zoom);
        file.SetValue("camera", "mode", (int)CameraMode);
        file.SetValue("camera", "speed", CameraSpeed);
        Keys.Save(file);
        file.SetValue("controls", "aim_toggles", AimToggles);
        file.SetValue("controls", "swap_mouse", SwapMouse);
        file.SetValue("controls", "version", KeysChanged ? 1 : KeysVersion);
        file.Save(Path);
    }

    /// <summary>Pone la ventana como se ha elegido. Las pruebas eligen la suya al arrancar.</summary>
    public static void ApplyWindow()
    {
        if (LaunchOptions.Probe != null || DisplayServer.GetName() == "headless") return;
        // En un Mac, llevar el ratón al borde sacaría la barra de menús y el Dock encima de la partida.
        DisplayServer.WindowMode full = OS.GetName() == "macOS" && CameraMode == CameraMode.Manual ? DisplayServer.WindowMode.ExclusiveFullscreen : DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(Fullscreen ? full : DisplayServer.WindowMode.Windowed);
        if (Fullscreen) return;
        Vector2I size = DisplayServer.ScreenGetUsableRect().Size * 4 / 5;
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(DisplayServer.ScreenGetUsableRect().GetCenter() - size / 2);
    }
}
