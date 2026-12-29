using Godot;
using System;
using System.Linq;

/// <summary>Lo que quiere hacer el jugador en este instante, venga del dispositivo que venga.</summary>
public struct ControlState
{
    public Vector2 Move;
    /// <summary>Dirección de apuntado. Cero significa "mantener la anterior".</summary>
    public Vector2 Aim;
    public bool Fire;
    public bool SwitchWeapon;
}

/// <summary>Origen de los controles. Un mando o un bot solo tienen que implementar esto.</summary>
public interface IControlSource
{
    ControlState Read(Player player);
}

public class KeyboardMouseControls : IControlSource
{
    public ControlState Read(Player player)
    {
        Vector2 toCursor = player.GetGlobalMousePosition() - player.GlobalPosition;
        return new ControlState
        {
            Move = Input.GetVector("move_left", "move_right", "move_up", "move_down"),
            Aim = toCursor.LengthSquared() > 1f ? toCursor.Normalized() : Vector2.Zero,
            Fire = Input.IsActionPressed("shoot"),
            SwitchWeapon = Input.IsActionJustPressed("switch_weapon"),
        };
    }
}

/// <summary>
/// Jugador automático para pruebas (--bot). Se mueve sin parar, apunta al enemigo más
/// cercano y dispara. Con --bot-peaceful no dispara y va hacia los enemigos.
/// </summary>
public class BotControls : IControlSource
{
    private readonly Random _rng = new();
    private readonly bool _peaceful;
    private Vector2 _direction = Vector2.Right;
    /// <summary>Lo activan las pruebas para pedir un cambio de arma.</summary>
    public bool SwitchWeapon { get; set; }
    private int _framesLeft;
    private int _frame;

    public BotControls(bool peaceful) => _peaceful = peaceful;

    public ControlState Read(Player player)
    {
        _frame++;
        if (--_framesLeft <= 0)
        {
            _framesLeft = _rng.Next(15, 50);
            // Vuelve hacia el centro si se aleja, para no salirse del mapa.
            Vector2 toCenter = new Vector2(960, 540) - player.GlobalPosition;
            _direction = toCenter.Length() > 350
                ? toCenter.Normalized()
                : Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau));
        }

        var target = player.GetTree().GetNodesInGroup("enemies").OfType<Node2D>()
            .OrderBy(e => e.GlobalPosition.DistanceSquaredTo(player.GlobalPosition)).FirstOrDefault();
        // El bot pacífico se deja atrapar, para que la partida de prueba acabe siempre pronto.
        if (_peaceful && target != null) _direction = (target.GlobalPosition - player.GlobalPosition).Normalized();
        Vector2 aim = target != null ? (target.GlobalPosition - player.GlobalPosition).Normalized() : _direction;

        bool switchNow = SwitchWeapon;
        SwitchWeapon = false;
        return new ControlState { Move = _direction, Aim = aim, Fire = !_peaceful && target != null && _frame % 20 < 10, SwitchWeapon = switchNow };
    }
}
