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
    private Label _mode, _map, _summary;
    private HFlowContainer _keys;
    private MapPreview _preview;
    private double _time;

    public void Bind(SessionSystem session) => _session = session;

    public override void _Ready()
    {
        Visible = false;
        Control root = Ui.Root(this);
        Ui.Desk(root);
        Crt screen = Ui.Put(root, new Crt("Siguiente partida", padding: 40), 260, 30, 1400, 790);
        HBoxContainer both = Ui.Row(screen.Glass, 40);
        both.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        VBoxContainer said = Ui.Column(both, 10);
        (said.SizeFlagsHorizontal, said.Alignment) = (Control.SizeFlags.ExpandFill, BoxContainer.AlignmentMode.Center);
        Ui.Write(said, "MODO", 32, Tone.Quiet);
        _mode = Ui.Write(said, "", 74).Wrap();
        _mode.CustomMinimumSize = new Vector2(0, 150); // dos líneas: que no salte al girar
        Ui.Write(said, "MAPA", 32, Tone.Quiet);
        _map = Ui.Write(said, "", 74).Stretch();
        both.AddChild(_preview = new MapPreview(screen: true) { CustomMinimumSize = new Vector2(620, 0) });
        _summary = Ui.Write(screen.Glass, "", 38, Tone.Loud, HorizontalAlignment.Center);

        VBoxContainer sheet = Ui.Manual(Ui.Put(root, new PanelContainer(), 260, 842, 1400, 214), "Tus teclas", 10, margin: 16);
        _keys = new HFlowContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, Alignment = FlowContainer.AlignmentMode.Center };
        _keys.AddThemeConstantOverride("h_separation", 30);
        _keys.AddThemeConstantOverride("v_separation", 10);
        sheet.AddChild(_keys);
    }

    public void Start()
    {
        _time = 0;
        Visible = true;
        ShowKeys(known: false);
    }

    /// <summary>Las de este modo. Salen de KeyMap: si cambia una acción, aquí también.</summary>
    /// <param name="known">Ya se sabe el modo: se añaden las que dependen de él.</param>
    private void ShowKeys(bool known)
    {
        Ui.Clear(_keys);
        void Add(string key, string what)
        {
            HBoxContainer one = Ui.Row(_keys, 10);
            one.AddChild(new KeyPicture(key, 22));
            Ui.Write(one, what, 23, Tone.Strong).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        }
        Add(KeyMap.MoveLabel, "Moverse");
        bool marks = known && (_session.Mode.HasTeams || _session.Setup.Mode == GameMode.Zombies);
        foreach (GameKey k in KeyMap.All.Where(k => k.Short != "" && !k.Action.StartsWith("gadget") && (k.Action != "mark" || marks) && (k.Action != KeyMap.Center || PlayerSettings.CameraMode == CameraMode.Manual))) Add(k.Action == "aim" ? $"{KeyMap.CancelClick} o {KeyMap.Label(k.Action)}" : KeyMap.Label(k.Action), k.Short);
        if (!known || _session.Mode.Equip(PlayerSettings.Gadgets) is not { FirstLeft: > 0 } mine) return;
        foreach (int slot in new[] { 1, 2 }.Where(slot => mine.Left(slot) > 0)) Add(KeyMap.Label($"gadget_{slot}"), $"{GadgetInfo.Title(mine[slot])}: toca y sale al cursor");
    }

    public override void _Process(double delta)
    {
        if (!Visible || _session?.Mode == null) return;
        double before = _time;
        _time += delta;
        MatchSetup setup = _session.Setup;
        Spin(_mode, ModeStopsAt, Raffle.Modes.Select(GameMode.TitleOf).ToArray(), GameMode.TitleOf(setup.Mode));
        Spin(_map, MapStopsAt, MapInfo.Versus.Select(m => m.Title).ToArray(), MapInfo.Get(setup.Map).Title);
        // Un espacio y no vacío, para que no cambie de tamaño al parar.
        _summary.Text = _time >= ModeStopsAt ? _session.Mode.Summary : " ";
        if (before < ModeStopsAt && _time >= ModeStopsAt) ShowKeys(known: true);
        _preview.Show(_time >= MapStopsAt ? setup.Map : null);
        foreach (double stop in new[] { ModeStopsAt, MapStopsAt })
            if (before < stop && _time >= stop) _session.Sound.Play("hit_marker");
    }

    private void Spin(Label label, double stopsAt, string[] names, string result)
    {
        double left = stopsAt - _time;
        // Cada vez más despacio: la raíz comprime los últimos cambios.
        label.Text = (left <= 0 ? result : names[(int)(Mathf.Sqrt((float)left) * 14) % names.Length]).ToUpper();
        label.ThemeTypeVariation = left <= 0 ? Tone.Loud : Tone.Quiet;
    }
}
