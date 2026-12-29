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
/// Jugador automático para pruebas (--bot). Se mueve sin parar y dispara al rival más
/// cercano que ve. Con --bot-peaceful no dispara y va hacia los enemigos.
/// </summary>
public class BotControls : IControlSource
{
    private const float FarDistance = 420, NearDistance = 200;

    private readonly Random _rng = new();
    private readonly bool _peaceful;
    private Vector2 _direction = Vector2.Right;
    private Vector2 _lastPosition;
    /// <summary>Lo activan las pruebas para pedir un cambio de arma.</summary>
    public bool SwitchWeapon { get; set; }
    private int _framesLeft;
    private int _frame;

    public BotControls(bool peaceful) => _peaceful = peaceful;

    public ControlState Read(Player player)
    {
        _frame++;
        bool stuck = player.Position.DistanceTo(_lastPosition) < 1;
        _lastPosition = player.Position;
        if (--_framesLeft <= 0 || stuck)
        {
            _framesLeft = _rng.Next(15, 50);
            _direction = Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau));
            // En el mapa sin paredes hay que volver al centro para no perderse.
            Vector2 toCenter = new Vector2(960, 540) - player.Position;
            if (player.GetNodeOrNull("Camera") == null && toCenter.Length() > 350) _direction = toCenter.Normalized();
        }

        CharacterBody2D target = FindTarget(player);
        bool switchNow = SwitchWeapon || !_peaceful && _rng.Next(600) == 0;
        SwitchWeapon = false;
        var state = new ControlState { Move = _direction, Aim = _direction, SwitchWeapon = switchNow };
        if (target == null) return state;

        Vector2 offset = target.Position - player.Position;
        float distance = offset.Length();
        if (_peaceful)
        {
            // Se deja atrapar, para que la partida de prueba acabe siempre pronto.
            if (target is Enemy) state.Move = _direction = offset.Normalized();
            state.Aim = offset;
            return state;
        }

        // Pelea a media distancia y anticipa el movimiento que ve en pantalla.
        float approach = distance > FarDistance ? 0.9f : distance < NearDistance ? -0.9f : 0;
        state.Move = (_direction + offset.Normalized() * approach).LimitLength(1);
        state.Aim = offset + target.Velocity * (distance / player.Weapons.Current.BulletSpeed);
        state.Fire = player.Weapons.Current.Automatic || _frame % 4 < 2;
        return state;
    }

    private static CharacterBody2D FindTarget(Player player)
    {
        var space = player.GetWorld2D().DirectSpaceState;
        bool InSight(Vector2 to) => space.IntersectRay(PhysicsRayQueryParameters2D.Create(player.Position, to, 1)).Count == 0;
        return player.GetTree().GetNodesInGroup("enemies").Concat(player.GetTree().GetNodesInGroup("players")).OfType<CharacterBody2D>()
            .Where(b => b != player && b.Visible && (b is not Player p || p.IsAlive && !player.IsQueuedForDeletion()))
            .OrderBy(b => b is Enemy ? 0 : 1).ThenBy(b => b.Position.DistanceSquaredTo(player.Position))
            .FirstOrDefault(b => InSight(b.Position));
    }
}
