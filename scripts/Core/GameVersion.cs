using Godot;

/// <summary>
/// Versión del juego (application/config/version en project.godot). Cliente y servidor deben
/// tener la misma: si no, los mensajes no se entenderían. Hay que subirla al publicar.
/// </summary>
public static class GameVersion
{
    public static string Current { get; } = LaunchOptions.FakeVersion ?? ProjectSettings.GetSetting("application/config/version").AsString();
}
