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
    /// <summary>Objeto que tiene en la mano, para enseñar dónde quedaría, y si lo usa ya.</summary>
    public Item Holding;
    public bool Use;
    /// <summary>Mantiene pulsado el botón de usar lo que tiene delante.</summary>
    public bool Interact;
}

/// <summary>Origen de los controles. Un mando o un bot solo tienen que implementar esto.</summary>
public interface IControlSource
{
    ControlState Read(Player player);
}

public class KeyboardMouseControls : IControlSource
{
    private Item _holding;
    private bool _untilReleased, _walkPressed, _walking;

    public ControlState Read(Player player)
    {
        Vector2 toCursor = (View3D.Current?.Cursor() ?? player.GetGlobalMousePosition()) - player.GlobalPosition;
        // Con el ratón sobre un panel, el click es para el panel.
        bool click = Input.IsActionPressed("shoot") && player.GetViewport().GuiGetHoveredControl() == null;
        if (!click) _untilReleased = false;
        for (int slot = 0; slot < 2; slot++)
            if (Input.IsActionJustPressed($"item_{slot + 1}")) _holding = _holding == player.Pockets[slot] ? Item.None : player.Pockets[slot];
        if (player.Pockets.Left(_holding) == 0 || !player.IsAlive || Input.IsMouseButtonPressed(KeyMap.CancelButton)) _holding = Item.None;
        Item holding = _holding;
        bool use = holding != Item.None && click && !_untilReleased && (!ItemInfo.IsSolid(holding) || player.Input.PlacementFits);
        // El mismo clic que coloca no debe disparar después.
        if (use) (_holding, _untilReleased) = (Item.None, true);

        bool walk = Input.IsActionPressed("walk");
        if (!PlayerSettings.WalkToggles) _walking = walk;
        else if (walk && !_walkPressed) _walking = !_walking;
        _walkPressed = walk;
        return new ControlState
        {
            Move = Input.GetVector("move_left", "move_right", "move_up", "move_down") * (_walking ? Footsteps.WalkShare : 1),
            Aim = toCursor.LengthSquared() > 1f ? toCursor.Normalized() : Vector2.Zero,
            Fire = click && holding == Item.None && !_untilReleased,
            Holding = holding,
            Use = use,
            Interact = Input.IsActionPressed("interact"),
            Reload = Input.IsActionJustPressed("reload"),
            SwitchWeapon = Input.IsActionJustPressed("switch_weapon"),
        };
    }
}
