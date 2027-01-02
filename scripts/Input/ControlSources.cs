using Godot;
using System.Collections.Generic;

/// <summary>Lo que quiere hacer el jugador en este instante, venga del dispositivo que venga.</summary>
public struct ControlState
{
    public Vector2 Move;
    /// <summary>Dirección de apuntado. Cero significa "mantener la anterior".</summary>
    public Vector2 Aim;
    public bool Fire;
    /// <summary>Apunta con el arma.</summary>
    public bool Aiming;
    /// <summary>Cambiar a la otra arma, o sacar la primera o la segunda (1 o 2).</summary>
    public bool SwitchWeapon;
    public int Weapon;
    public bool Reload;
    /// <summary>Hueco del aparato que está apuntando, 1 o 2, o 0; a qué distancia, y si lo lanza ya.</summary>
    public int Holding;
    public float Distance;
    public bool Throw;
    /// <summary>Acaba de pulsar el impulso.</summary>
    public bool Dash;
    /// <summary>Mantiene pulsado el botón de usar lo que tiene delante.</summary>
    public bool Interact;
    /// <summary>Marca para su equipo: un toque (Here) o un mensaje de la rueda, en qué sitio del mapa y qué tick veía al pulsar.</summary>
    public (MarkKind Kind, Vector2 Place, int SeenTick)? Mark;
}

/// <summary>Origen de los controles. Un mando o un bot solo tienen que implementar esto.</summary>
public interface IControlSource
{
    ControlState Read(Player player);
    /// <summary>El jugador ya no actúa: deja lo que tuviera a medias.</summary>
    void Cancel() { }
}

/// <summary>
/// Teclado y ratón. Un toque a la tecla de un aparato lo lanza al cursor; mantenerla enseña antes dónde cae, y sale
/// al soltarla o con el clic de disparar. El otro botón cancela; sin nada a medias, apunta con el arma (ver AimGesture).
/// </summary>
public class KeyboardMouseControls : IControlSource
{
    public MarkGesture Marks { get; } = new();

    private int _holding;
    private bool _untilReleased;
    private readonly AimGesture _aim = new();
    /// <summary>De las teclas que cuentan una vez por pulsación, las que ya estaban pulsadas al leerlas.</summary>
    private readonly HashSet<string> _down = new();
    private static readonly string[] Once = { "gadget_1", "gadget_2", "reload", "dash", "weapon_1", "weapon_2" };

    public ControlState Read(Player player)
    {
        // Lo que se lanza cae en el suelo, no a la altura de las armas: se señala justo donde va a caer.
        // Un toque muy corto ya está soltado al llegar aquí: cuenta que se acabe de pulsar.
        (bool first, bool second) = (IsNew("gadget_1"), IsNew("gadget_2"));
        Vector2 toCursor = ToCursor(player, _holding > 0 || first || second);
        // Con el ratón sobre un panel, el click es para el panel.
        bool overPanel = player.GetViewport().GuiGetHoveredControl() != null, click = Input.IsActionPressed(KeyMap.Shoot) && !overPanel;
        if (!click) _untilReleased = false;

        if (!player.Standing) _aim.Clear();
        bool aims = _aim.Read(Input.IsMouseButtonPressed(KeyMap.CancelButton), Input.IsActionPressed("aim"), _holding > 0 || Marks.IsHeld, overPanel, PlayerSettings.AimToggles);
        var state = new ControlState
        {
            Move = Input.GetVector("move_left", "move_right", "move_up", "move_down"),
            Aim = toCursor.LengthSquared() > 1f ? toCursor.Normalized() : Vector2.Zero,
            Distance = toCursor.Length(),
            Interact = Input.IsActionPressed("interact"),
            Reload = IsNew("reload"),
            Dash = IsNew("dash"),
            SwitchWeapon = PlayerCamera.Current?.TakeSwitch() == true,
            Weapon = IsNew("weapon_1") ? 1 : IsNew("weapon_2") ? 2 : 0,
        };
        ReadGadget(player, first, second, click, cancel: overPanel || _aim.Cancels, ref state);
        state.Mark = Marks.Read(Engine.GetPhysicsFrames(), MarkRules.CanMark(player) && Input.IsActionPressed("mark"), cancel: overPanel || _aim.Cancels, View3D.Current?.Mouse ?? player.GetViewport().GetMousePosition(), Input.IsActionPressed("mark") ? Pointed(player) : default, player.Input.SeenTick);
        if (Marks.Wheel != null) state.Aim = Vector2.Zero; // el ratón elige el mensaje: se sigue apuntando a donde estaba
        state.Aiming = aims && state.Holding == 0;
        state.Fire = click && state.Holding == 0 && !_untilReleased;
        return state;
    }

    /// <param name="ground">Al suelo, y no a la altura a la que vuelan las balas.</param>
    public static Vector2 ToCursor(Player player, bool ground) =>
        (View3D.Current is { } view ? ground ? view.Under(view.Mouse, 0) : view.Cursor() : player.GetGlobalMousePosition()) - player.GlobalPosition;

    /// <summary>A qué sitio del mapa se señala al marcar.</summary>
    private static Vector2 Pointed(Player player) => View3D.Current is { } view ? view.Pointed(view.Mouse) : player.GetGlobalMousePosition();

    /// <summary>
    /// Si se acaba de pulsar esa tecla. No basta con IsActionJustPressed: solo vale en un tick, y al ajustar el reloj
    /// con el servidor alguno no se lee y otros se leen dos veces.
    /// </summary>
    private bool IsNew(string action)
    {
        if (Input.IsActionPressed(action) || Input.IsActionJustPressed(action)) return _down.Add(action);
        _down.Remove(action);
        return false;
    }

    private void ReadGadget(Player player, bool first, bool second, bool click, bool cancel, ref ControlState state)
    {
        for (int slot = 1; slot <= 2; slot++)
            // Si ya disparaba, ese clic no cuenta para lanzar. Con el hueco vacío, la tecla no hace nada.
            if (player.Standing && player.Gadgets.Left(slot) > 0 && (slot == 1 ? first : second)) (_holding, _untilReleased) = (slot, click);
        if (_holding == 0) return;
        if (cancel || player.Gadgets.Left(_holding) == 0 || !player.Standing) { (_holding, _untilReleased) = (0, false); return; }

        state.Holding = _holding;
        bool released = !Input.IsActionPressed($"gadget_{_holding}");
        state.Throw = click && !_untilReleased || released;
        if (!state.Throw) return;
        // El mismo clic que lanza no debe disparar después. Si ya se disparaba y ha sido la tecla, la ráfaga sigue.
        (_holding, _untilReleased) = (0, click && !_untilReleased);
    }

    public void Cancel()
    {
        _holding = 0;
        _aim.Clear();
        _down.UnionWith(Once); // lo que se pulse mientras no se juega no cuenta al volver
    }
}
