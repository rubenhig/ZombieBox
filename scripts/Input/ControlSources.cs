using Godot;

/// <summary>Lo que quiere hacer el jugador en este instante, venga del dispositivo que venga.</summary>
public struct ControlState
{
    public Vector2 Move;
    /// <summary>Dirección de apuntado. Cero significa "mantener la anterior".</summary>
    public Vector2 Aim;
    public bool Fire;
    public bool SwitchWeapon;
    public bool Reload;
    /// <summary>Está eligiendo dónde poner la barricada, y la coloca.</summary>
    public bool Placing, Place;
}

/// <summary>Origen de los controles. Un mando o un bot solo tienen que implementar esto.</summary>
public interface IControlSource
{
    ControlState Read(Player player);
}

public class KeyboardMouseControls : IControlSource
{
    private bool _placing, _untilReleased;

    public ControlState Read(Player player)
    {
        Vector2 toCursor = player.GetGlobalMousePosition() - player.GlobalPosition;
        // Con el ratón sobre un panel, el click es para el panel.
        bool click = Input.IsActionPressed("shoot") && player.GetViewport().GuiGetHoveredControl() == null;
        if (!click) _untilReleased = false;
        if (Input.IsActionJustPressed("barricade")) _placing = !_placing;
        if (player.Barricades == 0 || !player.IsAlive || Input.IsMouseButtonPressed(MouseButton.Right)) _placing = false;
        bool place = _placing && click && !_untilReleased && player.Input.PlacementFits;
        // El mismo clic que coloca no debe disparar después.
        if (place) (_placing, _untilReleased) = (false, true);
        return new ControlState
        {
            Move = Input.GetVector("move_left", "move_right", "move_up", "move_down"),
            Aim = toCursor.LengthSquared() > 1f ? toCursor.Normalized() : Vector2.Zero,
            Fire = click && !_placing && !_untilReleased,
            Placing = _placing,
            Place = place,
            Reload = Input.IsActionJustPressed("reload"),
            SwitchWeapon = Input.IsActionJustPressed("switch_weapon"),
        };
    }
}
