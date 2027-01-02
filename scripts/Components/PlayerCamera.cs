using Godot;

/// <summary>
/// La cámara de quien juega en esta pantalla y los gestos que la mueven: la rueda y el panel táctil. Solo cambia lo
/// que se ve; la dibujan View3D y, en 2D, SessionSystem.
/// </summary>
public partial class PlayerCamera : Node
{
    public static PlayerCamera Current { get; private set; }

    private readonly WheelGesture _wheel = new();
    // Propio, y no el del sistema: si un frame tarda, los avisos llegan juntos y no debe parecer que ha habido un silencio.
    private double _clock;
    private readonly Requests _requests = new();
    private const string NextWeapon = "next_weapon";
    private static readonly string[] Taps = { "weapon_1", "weapon_2", "reload" };

    /// <summary>Cuánto se acerca en este frame. 1 es lo normal, y lo más lejos.</summary>
    public float Zoom { get; private set; } = PlayerSettings.Zoom;
    private const double SaveAfter = 0.5; // segundos quieto: no se escribe en el disco a cada aviso
    private double _saveIn;

    public override void _EnterTree() => Current = this;
    public override void _ExitTree()
    {
        if (Current == this) Current = null;
        if (_saveIn > 0) PlayerSettings.Save();
    }

    public override void _Process(double delta)
    {
        _clock += Mathf.Min(delta, 0.05);
        Zoom = CameraRules.Ease(Zoom, PlayerSettings.Zoom, (float)delta);
        if (_saveIn > 0 && (_saveIn -= delta) <= 0) PlayerSettings.Save();
    }

    private void SetZoom(float zoom)
    {
        if (zoom == PlayerSettings.Zoom) return;
        (PlayerSettings.Zoom, _saveIn) = (zoom, SaveAfter);
    }

    /// <summary>Si se ha pedido la otra arma con la rueda. Se dice una vez.</summary>
    public bool TakeSwitch() => Take(NextWeapon);
    /// <summary>Si se ha tocado la tecla de esa acción. Se dice una vez, sin perder ninguna (ver Requests).</summary>
    public bool Take(string action) => _requests.Take(action, _clock);

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventGesture gesture && IsTwin(gesture)) return;
        foreach (string tap in Taps) if (@event.IsActionPressed(tap)) _requests.Ask(tap, _clock);
        // Con el ratón sobre un panel, la rueda es para el panel.
        bool overPanel = GetViewport().GuiGetHoveredControl() != null;
        if (@event is InputEventMagnifyGesture pinch && !overPanel)
        {
            _wheel.Read(_clock, 1, WheelGesture.Use.Zoom); // y lo que los dedos arrastren de paso no cambia de arma
            SetZoom(Mathf.Clamp(PlayerSettings.Zoom * pinch.Factor, 1, CameraRules.MaxZoom));
        }
        if (Turned(@event) is not ({ } amount, var finger) || amount == 0) return;
        WheelGesture.Use use = overPanel ? WheelGesture.Use.Nothing : ZoomKey((InputEventWithModifiers)@event) ? WheelGesture.Use.Zoom : WheelGesture.Use.Weapon;
        if (_wheel.Read(_clock, amount, use, finger)) _requests.Ask(NextWeapon, _clock);
        if (_wheel.Now == WheelGesture.Use.Zoom) SetZoom(CameraRules.Zoomed(PlayerSettings.Zoom, amount));
    }

    /// <summary>Godot 4.5.1 entrega dos veces cada gesto de los dedos (Input::_parse_input_event_impl): el segundo no cuenta.</summary>
    private bool IsTwin(InputEventGesture gesture)
    {
        var said = (gesture.Position, (gesture as InputEventPanGesture)?.Delta, (gesture as InputEventMagnifyGesture)?.Factor);
        bool twin = said == _said;
        _said = twin ? default : said;
        return twin;
    }
    private (Vector2, Vector2?, float?) _said;

    /// <summary>Ctrl o, en un Mac, también Cmd: allí Ctrl y la rueda pueden ser la lupa del sistema. Si Ctrl es una tecla del juego, no.</summary>
    private static bool ZoomKey(InputEventWithModifiers e) => e.MetaPressed || e.CtrlPressed && PlayerSettings.Keys.ActionOf(Key.Ctrl) == null;

    /// <summary>
    /// Cuánto gira la rueda ese aviso, más de cero hacia arriba, y si es de un dedo. En un Mac, una rueda manda
    /// botones con una fracción (Factor), y el panel táctil y el Magic Mouse, arrastres (InputEventPanGesture). Con
    /// Shift, el Mac convierte la rueda en horizontal.
    /// </summary>
    public static (float? Amount, bool Finger) Turned(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true } b:
                float factor = b.Factor > 0 ? b.Factor : 1; // los sistemas que no lo dicen mandan cero
                return b.ButtonIndex switch
                {
                    MouseButton.WheelUp => (factor, false),
                    MouseButton.WheelDown => (-factor, false),
                    MouseButton.WheelLeft when b.ShiftPressed => (factor, false),
                    MouseButton.WheelRight when b.ShiftPressed => (-factor, false),
                    _ => (null, false),
                };
            case InputEventPanGesture p:
                return Mathf.Abs(p.Delta.Y) >= Mathf.Abs(p.Delta.X) ? (-p.Delta.Y, true) : p.ShiftPressed ? (-p.Delta.X, true) : (null, true);
            default: return (null, false);
        }
    }
}
