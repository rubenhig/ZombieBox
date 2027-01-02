using Godot;
using System;
using System.Linq;

/// <summary>Una partida contra bots en este ordenador: a qué, dónde y contra cuántos.</summary>
public partial class PracticeScreen : Control
{
    public Action<RoomSettings> Start { get; set; }

    // Se recuerda mientras el juego siga abierto.
    private static readonly RoomSettings Chosen = new() { Mode = GameMode.LastStanding, Bots = 5 };
    private VBoxContainer _sheet;
    private MapPreview _plan;
    private Label _where;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Ui.Overlay(this, "Practicar con bots", "Volver", QueueFree, primary: false);
        Crt screen = Ui.Put(this, new Crt("Plano de la caja", padding: 44), 48, 126, 1150, 930);
        _where = Ui.Write(screen.Glass, "", 42);
        screen.Glass.AddChild(_plan = new MapPreview(screen: true) { SizeFlagsVertical = SizeFlags.ExpandFill });
        Ui.Write(screen.Glass, "NO CUENTA PARA TUS ESTADÍSTICAS NI TUS LOGROS.", 32, Tone.Quiet);
        _sheet = Ui.Clipboard(this, 1238, 126, 640, 762, 14);
        Button start = Ui.Put(this, Ui.Button(null, "Empezar", () => Start(Chosen), primary: true), 1238, 916, 640, 140);
        start.AddThemeFontSizeOverride("font_size", 70);
        Show(Chosen);
    }

    private void Show(RoomSettings s)
    {
        _plan.Show(s.Map);
        _where.Text = s.Map == "" ? "MAPA AL AZAR" : s.MapTitle.ToUpper();
        Ui.Rebuild(_sheet, () =>
        {
            OrderSheet.Fill(_sheet, s, RoomSettings.Modes.Where(m => m != GameMode.Zombies), true, mode => Change(() => s.Mode = mode), map => Change(() => s.Map = map));
            Ui.Spring(_sheet);
            Ui.Stepper(_sheet, "Bots", $"{s.Bots}", step => Change(() => s.Bots += step));
        });
    }

    private void Change(Action what)
    {
        what();
        Chosen.Bots = Math.Clamp(Chosen.Bots, 1, Chosen.MaxPlayers - 1);
        Show(Chosen);
    }
}
