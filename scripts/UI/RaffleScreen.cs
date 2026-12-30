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
    private static readonly string[] Modes = { GameMode.Deathmatch, GameMode.LastStanding };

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
        _mode = Ui.Label(column, "", 60, null, HorizontalAlignment.Center);
        _map = Ui.Label(column, "", 44, null, HorizontalAlignment.Center);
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

    public override void _Process(double delta)
    {
        if (!Visible || _session?.Mode == null) return;
        double before = _time;
        _time += delta;
        MatchSetup setup = _session.Setup;
        Spin(_mode, ModeStopsAt, Modes.Select(id => GameMode.TitleOf(id)).ToArray(), GameMode.TitleOf(setup.Mode));
        Spin(_map, MapStopsAt, MapInfo.Versus.Select(m => m.Title).ToArray(), MapInfo.Get(setup.Map).Title);
        bool done = _time >= MapStopsAt;
        // Un espacio y no vacío, para que el panel no cambie de tamaño al parar.
        _summary.Text = _time >= ModeStopsAt ? _session.Mode.Summary : " ";
        _keys.Text = "WASD moverse · Shift sin ruido · R recargar · Q cambiar de arma" + (_time >= ModeStopsAt && _session.Mode.ItemRefills > 0 ? "\n1 y 2, y clic: colocar tus objetos" : "\n ");
        _preview.Level = done ? _session.Level : null;
        _preview.QueueRedraw();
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

    /// <summary>El mapa en pequeño, para saber dónde se va a caer.</summary>
    private partial class MapPreview : Control
    {
        public Level Level;

        public override void _Draw()
        {
            if (Level?.Bounds is not { } bounds) return;
            float scale = Mathf.Min(Size.X / bounds.Size.X, Size.Y / bounds.Size.Y);
            Vector2 origin = (Size - bounds.Size * scale) / 2;
            DrawRect(new Rect2(origin, bounds.Size * scale), new Color("a87b4f"));
            foreach (Rect2 wall in Level.Visibility.Walls) DrawRect(new Rect2(origin + wall.Position * scale, wall.Size * scale), new Color("39404a"));
        }
    }
}
