using Godot;

/// <summary>La rueda del ratón y los gestos del panel táctil de quien juega en esta pantalla.</summary>
public partial class PlayerCamera : Node
{
    public static PlayerCamera Current { get; private set; }

    /// <summary>Cuánto vale el cambio de arma sin que nadie lo recoja: si estaba caído o en pausa, no cambia después.</summary>
    private const double Fresh = 0.15;

    private readonly WheelGesture _wheel = new();
    // Propio, y no el del sistema: si un frame tarda, los avisos llegan juntos y no debe parecer que ha habido un silencio.
    private double _clock;
    private double _switchedAt = double.MinValue;

    public override void _EnterTree() => Current = this;
    public override void _ExitTree() { if (Current == this) Current = null; }

    public override void _Process(double delta) => _clock += Mathf.Min(delta, 0.05);

    /// <summary>Si se ha pedido la otra arma con la rueda. Se dice una vez.</summary>
    public bool TakeSwitch()
    {
        bool asked = _clock - _switchedAt < Fresh;
        _switchedAt = double.MinValue;
        return asked;
    }

    public override void _Input(InputEvent @event)
    {
        if (Turned(@event) is not ({ } amount, var finger) || amount == 0) return;
        // Con el ratón sobre un panel, la rueda es para el panel.
        WheelGesture.Use use = GetViewport().GuiGetHoveredControl() != null ? WheelGesture.Use.Nothing : WheelGesture.Use.Weapon;
        if (_wheel.Read(_clock, amount, use, finger)) _switchedAt = _clock;
    }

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
