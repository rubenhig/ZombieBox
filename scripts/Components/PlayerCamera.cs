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
    /// <summary>Cuánto se adelanta respecto al personaje en este frame, en píxeles del mapa, sin contar los bordes.</summary>
    public Vector2 Lead { get; private set; }
    public SessionSystem Session { get; set; }

    private const float FollowSeconds = 0.2f, AimSeconds = 0.12f, CenterSeconds = 0.06f, PushSeconds = 0.05f;
    /// <summary>Moverse más que esto de golpe es aparecer en otro sitio.</summary>
    private const float Jump = 300;
    private Vector2 _wanted, _followed, _speed; // la que sigue al ratón
    private Vector2 _aimWanted, _aimed, _aimSpeed; // lo que añade apuntar con el arma, con cualquiera de ellas
    /// <summary>La manual: dónde se ha dejado.</summary>
    public Vector2 Placed { get; private set; }
    private Vector2 _push; // el empujón de la manual, que arranca y frena con suavidad
    private bool _centering, _aiming, _wasAlive;
    private Vector2 _eyes;

    private const double SaveAfter = 0.5; // segundos quieto: no se escribe en el disco a cada aviso
    private double _saveIn;

    public override void _Ready() => ProcessPriority = 1; // después del HUD y de las sacudidas, y antes de View3D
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
        Move((float)delta);
    }

    private void Move(float delta)
    {
        Player me = Session.Viewed;
        if (me == null || me != Session.LocalPlayer || Session.Level == null) { Center(); return; } // al seguir a un compañero, a él
        var keyboard = me.Input.Controls as KeyboardMouseControls; // un bot no tiene ratón
        Vector2 eyes = Session.Fog.Eyes;
        if (me.IsAlive && !_wasAlive || eyes.DistanceTo(_eyes) > Jump) Center();
        (_wasAlive, _eyes) = (me.IsAlive, eyes);

        // En la pausa, caído o eligiendo un mensaje de la rueda, el ratón está a otra cosa: se queda como estaba.
        bool free = _aiming && me.IsAlive && HasFocus && keyboard is { Marks.Wheel: null };
        Vector2 mouse = View3D.Current?.Mouse ?? GetViewport().GetMousePosition(), screen = GetViewport().GetVisibleRect().Size;
        CameraMode mode = PlayerSettings.CameraMode;

        if (mode != CameraMode.Follow) _wanted = Vector2.Zero;
        else if (free) _wanted = CameraRules.Follow(mouse.Clamp(Vector2.Zero, screen), HomeOnScreen(eyes, screen), Zoom);
        _followed = CameraRules.Approach(_followed, _wanted, ref _speed, FollowSeconds, delta);

        Vector2 way = mode == CameraMode.Manual && free ? CameraRules.Edge(mouse, screen) : Vector2.Zero;
        _push = _push.Lerp(way, 1 - Mathf.Exp(-delta / PushSeconds));
        if (way == Vector2.Zero && _push.Length() < 0.01f) _push = Vector2.Zero;
        if (mode != CameraMode.Manual || free && Input.IsActionJustPressed(KeyMap.Center)) _centering = true;
        if (way != Vector2.Zero) _centering = false;
        if (_centering) (Placed, _push) = (Placed.Length() < 0.5f ? Vector2.Zero : Placed * Mathf.Exp(-delta / CenterSeconds), Vector2.Zero);
        else if (_push != Vector2.Zero) Placed = CameraRules.Push(Placed, _push * PlayerSettings.CameraSpeed * delta / Zoom, Zoom, lead => CenterOf(eyes + lead) - eyes);

        float reach = me.Weapons.Current.AimReach;
        if (!me.Input.Aiming) _aimWanted = Vector2.Zero;
        else if (keyboard == null) _aimWanted = Vector2.FromAngle(me.Rotation) * reach / Zoom;
        else if (free) _aimWanted = CameraRules.Aimed(View3D.Current?.FromHome ?? (mouse - HomeOnScreen(eyes, screen)) / (GameSettings.Current.CameraZoom * Zoom), reach, Zoom);
        _aimed = CameraRules.Approach(_aimed, _aimWanted, ref _aimSpeed, AimSeconds, delta);

        Lead = CameraRules.Add(CameraRules.Limit(_followed + Placed, Zoom), _aimed, reach, Zoom);
        // En 2D la mueve aquí, encima de las sacudidas; en 3D la lee View3D.
        if (View3D.Current == null && me.GetNodeOrNull<Camera2D>("Camera") is { } camera) camera.Offset += CenterOf(eyes + Lead) - CenterOf(eyes);
    }

    /// <summary>Encima del personaje, de golpe.</summary>
    private void Center() => (Lead, _wanted, _followed, _speed, _aimWanted, _aimed, _aimSpeed, Placed, _push) = (default, default, default, default, default, default, default, default, default);

    /// <summary>El centro de la vista si se mira a ese sitio: nunca más allá del mapa.</summary>
    private Vector2 CenterOf(Vector2 at) => View3D.Current?.CenterOf(at) ?? (Session.Level.Bounds is { } bounds ? ViewFrame.Within(at, bounds, Seen) : at);
    private Vector2 Seen => GetViewport().GetVisibleRect().Size / (GameSettings.Current.CameraZoom * Zoom);

    /// <summary>Dónde se dibuja el personaje sin adelantar la cámara hacia el cursor: junto al borde del mapa no es el centro.</summary>
    private Vector2 HomeOnScreen(Vector2 eyes, Vector2 screen) => View3D.Current?.Home ?? (eyes - CenterOf(eyes + Placed)) * GameSettings.Current.CameraZoom * Zoom + screen / 2;

    // --- El ratón ---

    /// <summary>Las pruebas dibujan sin ventana a la vista, y nunca la tienen.</summary>
    private bool HasFocus => LaunchOptions.Offscreen || GetWindow().HasFocus();

    /// <summary>
    /// Cómo debe estar el ratón. Con la cámara manual no puede salirse de la ventana mientras se juega; en la pausa, en
    /// los menús y al cambiar de programa, sí. Lo pregunta el HUD en cada frame.
    /// </summary>
    /// <param name="aiming">Se está jugando y no hay ningún panel debajo.</param>
    /// <param name="playing">La partida está en marcha y sin pausa.</param>
    public Input.MouseModeEnum MouseMode(bool aiming, bool playing)
    {
        _aiming = aiming;
        Holds = playing && PlayerSettings.CameraMode == CameraMode.Manual && HasFocus;
        bool held = Holds && !LaunchOptions.Offscreen; // una prueba no atrapa el ratón de quien use el ordenador
        return aiming ? held ? Input.MouseModeEnum.ConfinedHidden : Input.MouseModeEnum.Hidden : held ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
    }
    /// <summary>Si el ratón debe quedarse en la ventana.</summary>
    public bool Holds { get; private set; }

    public override void _Notification(int what)
    {
        // Sin esperar al HUD: en un Mac, un ratón retenido lo está para todo el sistema.
        if (what == NotificationWMWindowFocusOut && Input.MouseMode is Input.MouseModeEnum.Confined or Input.MouseModeEnum.ConfinedHidden) Input.MouseMode = Input.MouseModeEnum.Visible;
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
