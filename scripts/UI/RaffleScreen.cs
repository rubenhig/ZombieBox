using Godot;
using System.Linq;

/// <summary>
/// El sorteo: gira el modo, luego el mapa, y explica en una frase a qué se va a jugar. El resultado
/// ya lo ha decidido el servidor; aquí solo se enseña.
/// </summary>
public partial class RaffleScreen : CanvasLayer
{
    public const double Seconds = 6;
    private const double ModeStopsAt = 1.8, MapStopsAt = 3.4;

    private SessionSystem _session;
    private Label _mode, _map, _summary, _keys;
    private MapPreview _preview;
    private double _time;

    public void Bind(SessionSystem session) => _session = session;

    public override void _Ready()
    {
        Visible = false;
        VBoxContainer column = Ui.Dialog(Ui.Root(this), Ui.Background, 940);
        Ui.Label(column, "Siguiente partida", 26, Ui.Muted, HorizontalAlignment.Center);
        _mode = Ui.Title(column, "", 60, null, HorizontalAlignment.Center);
        _map = Ui.Title(column, "", 44, null, HorizontalAlignment.Center);
        var center = new CenterContainer();
        column.AddChild(center);
        center.AddChild(_preview = new MapPreview { CustomMinimumSize = new Vector2(420, 260) });
        _summary = Ui.Label(column, "", 26, null, HorizontalAlignment.Center);
        _keys = Ui.Label(column, "", 20, Ui.Muted, HorizontalAlignment.Center);
    }

    public void Start()
    {
        _time = 0;
        Visible = true;
    }

    private static string GadgetKeys(GadgetSlots mine) => string.Join(" · ", new[] { 1, 2 }.Where(slot => mine.Left(slot) > 0).Select(slot => $"{KeyMap.Label($"gadget_{slot}")} {GadgetInfo.Title(mine[slot]).ToLower()}"));

    public override void _Process(double delta)
    {
        if (!Visible || _session?.Mode == null) return;
        double before = _time;
        _time += delta;
        MatchSetup setup = _session.Setup;
        Spin(_mode, ModeStopsAt, Raffle.Modes.Select(GameMode.TitleOf).ToArray(), GameMode.TitleOf(setup.Mode));
        Spin(_map, MapStopsAt, MapInfo.Versus.Select(m => m.Title).ToArray(), MapInfo.Get(setup.Map).Title);
        bool done = _time >= MapStopsAt;
        // Un espacio y no vacío, para que el panel no cambie de tamaño al parar.
        _summary.Text = _time >= ModeStopsAt ? _session.Mode.Summary : " ";
        _keys.Text = $"{KeyMap.MoveLabel} moverse · {KeyMap.CancelClick.ToLower()} o {KeyMap.Label("aim")} apuntar · {KeyMap.Label("reload")} recargar · {KeyMap.Label("weapon_1")} y {KeyMap.Label("weapon_2")} armas{(_time >= ModeStopsAt && (_session.Mode.HasTeams || _session.Setup.Mode == GameMode.Zombies) ? $" · {KeyMap.Label("mark")} marcar" : "")}" + (_time >= ModeStopsAt && _session.Mode.Equip(PlayerSettings.Gadgets) is { FirstLeft: > 0 } mine ? $"\nUn toque lanza al cursor; mantén para ver dónde cae: {GadgetKeys(mine)}" : "\n ");
        _preview.Show(done ? setup.Map : null);
        foreach (double stop in new[] { ModeStopsAt, MapStopsAt })
            if (before < stop && _time >= stop) _session.Sound.Play("hit_marker");
    }

    private void Spin(Label label, double stopsAt, string[] names, string result)
    {
        double left = stopsAt - _time;
        // Cada vez más despacio: la raíz comprime los últimos cambios.
        label.Text = left <= 0 ? result : names[(int)(Mathf.Sqrt((float)left) * 14) % names.Length];
        label.Modulate = left <= 0 ? Ui.Accent : Ui.Muted;
    }
}
