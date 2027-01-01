using Godot;
using System;
using System.Linq;

/// <summary>Una partida contra bots en este ordenador: a qué, dónde y contra cuántos.</summary>
public partial class PracticeScreen : Control
{
    public Action<RoomSettings> Start { get; set; }

    // Se recuerda mientras el juego siga abierto.
    private static readonly RoomSettings Chosen = new() { Mode = GameMode.LastStanding, Bots = 5 };
    private VBoxContainer _choices;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        VBoxContainer page = Ui.Overlay(this, "Practicar con bots", "Volver", QueueFree);
        _choices = Ui.Column(page, 14);
        _choices.SizeFlagsVertical = SizeFlags.ExpandFill;
        Button start = Ui.Button(page, "EMPEZAR", () => Start(Chosen), primary: true);
        start.CustomMinimumSize = new Vector2(0, 78);
        start.AddThemeFontSizeOverride("font_size", 32);
        Show(Chosen);
    }

    private void Show(RoomSettings s)
    {
        Ui.Clear(_choices);
        RoomPage.Choices(_choices, s, RoomSettings.Modes.Where(m => m != GameMode.Zombies), true, mode => Change(() => s.Mode = mode), map => Change(() => s.Map = map));
        Ui.Spring(_choices);
        HBoxContainer bots = Ui.Row(_choices, 12);
        Ui.Label(bots, "Bots", 22, Ui.Muted);
        Ui.Small(bots, " ‹ ", () => Change(() => s.Bots--));
        Ui.Label(bots, $"{s.Bots}", 24, null, HorizontalAlignment.Center).CustomMinimumSize = new Vector2(60, 0);
        Ui.Small(bots, " › ", () => Change(() => s.Bots++));
        Ui.Label(bots, "No cuenta para tus estadísticas ni tus logros.", 18, Ui.Muted);
    }

    private void Change(Action what)
    {
        what();
        Chosen.Bots = Math.Clamp(Chosen.Bots, 1, Chosen.MaxPlayers - 1);
        Show(Chosen);
    }
}
