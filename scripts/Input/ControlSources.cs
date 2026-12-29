using Godot;

/// <summary>Objetos que se colocan. Todos con el mismo gesto: una tecla para elegirlo y un clic.</summary>
public enum Item { None, Barricade, Decoy }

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
}

/// <summary>Origen de los controles. Un mando o un bot solo tienen que implementar esto.</summary>
public interface IControlSource
{
    ControlState Read(Player player);
}

public class KeyboardMouseControls : IControlSource
{
    private Item _holding;
    private bool _untilReleased;

    public ControlState Read(Player player)
    {
        Vector2 toCursor = player.GetGlobalMousePosition() - player.GlobalPosition;
        // Con el ratón sobre un panel, el click es para el panel.
        bool click = Input.IsActionPressed("shoot") && player.GetViewport().GuiGetHoveredControl() == null;
        if (!click) _untilReleased = false;
        foreach (Item item in new[] { Item.Barricade, Item.Decoy })
            if (Input.IsActionJustPressed(item == Item.Barricade ? "barricade" : "decoy")) _holding = _holding == item ? Item.None : item;
        if (player.Stock(_holding) == 0 || !player.IsAlive || Input.IsMouseButtonPressed(MouseButton.Right)) _holding = Item.None;
        Item holding = _holding;
        bool use = holding != Item.None && click && !_untilReleased && (holding != Item.Barricade || player.Input.PlacementFits);
        // El mismo clic que coloca no debe disparar después.
        if (use) (_holding, _untilReleased) = (Item.None, true);
        return new ControlState
        {
            Move = Input.GetVector("move_left", "move_right", "move_up", "move_down") * (Input.IsActionPressed("walk") ? Footsteps.WalkShare : 1),
            Aim = toCursor.LengthSquared() > 1f ? toCursor.Normalized() : Vector2.Zero,
            Fire = click && holding == Item.None && !_untilReleased,
            Holding = holding,
            Use = use,
            Reload = Input.IsActionJustPressed("reload"),
            SwitchWeapon = Input.IsActionJustPressed("switch_weapon"),
        };
    }
}
