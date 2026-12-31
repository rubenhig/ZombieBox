using Godot;

/// <summary>
/// Versión del juego (application/config/version en project.godot). Cliente y servidor deben
/// tener la misma: si no, los mensajes no se entenderían. Al subirla en develop se publica sola (ver builds.yml).
/// </summary>
public static class GameVersion
{
    public static string Current { get; } = LaunchOptions.FakeVersion ?? ProjectSettings.GetSetting("application/config/version").AsString();
}
