using Godot;
using System;

/// <summary>Argumentos de arranque: todo lo que va detrás de "--".</summary>
public static class LaunchOptions
{
    private static readonly string[] Args = OS.GetCmdlineUserArgs();

    public static bool Server => Has("--server");
    public static bool SinglePlayer => Has("--single-player");
    /// <summary>Se conecta sin pasar por el menú: --connect 127.0.0.1 (o --client-test).</summary>
    public static string Connect => Value("--connect") ?? (Has("--client-test") ? "127.0.0.1" : null);
    public static int Port => int.TryParse(Value("--port"), out int port) ? port : 7777;
    public static bool Bot => Has("--bot");
    public static bool BotPeaceful => Has("--bot-peaceful");
    /// <summary>Prueba de integración que debe ejecutar este proceso (ver tools/integration.sh).</summary>
    public static string Probe => Value("--probe");

    private static bool Has(string name) => Array.IndexOf(Args, name) >= 0;

    private static string Value(string name)
    {
        int i = Array.IndexOf(Args, name);
        return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
    }
}
