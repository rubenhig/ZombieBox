using Godot;
using System;
using System.Net.Http;
using System.Threading.Tasks;

/// <summary>
/// Avisa si en la web hay una versión más nueva y lleva a descargarla: con versiones distintas no se
/// puede jugar juntos. Al desarrollar no mira nada. Sin conexión, no dice nada.
/// </summary>
public partial class UpdateNotice : Button
{
    private static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 1024 };
    private static string Web => LaunchOptions.Web ?? ProjectSettings.GetSetting("application/config/web").AsString();

    public override async void _Ready()
    {
        Visible = false;
        this.On(Surface.Manual);
        ThemeTypeVariation = Look.MainKey;
        AddThemeFontSizeOverride("font_size", 25);
        // Arriba, encima del monitor.
        (Position, Size) = (new Vector2(248, 6), new Vector2(800, 66));
        Pressed += () => OS.ShellOpen(Web);
        if (LaunchOptions.Web == null && !OS.HasFeature("template")) return;
        string latest = await Latest();
        if (IsInstanceValid(this) && IsNewer(latest, GameVersion.Current)) Tell(latest);
    }

    public void Tell(string latest)
    {
        Text = $"Hay una versión nueva, la {latest}. Pulsa para descargarla";
        Visible = true;
        GD.Print($"UpdateNotice: {latest}");
    }

    private static async Task<string> Latest()
    {
        try { return (await Http.GetStringAsync(Web + "version.txt")).Trim(); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return ""; }
    }

    public static bool IsNewer(string latest, string current) =>
        Version.TryParse(latest, out Version a) && Version.TryParse(current, out Version b) && a > b;
}
