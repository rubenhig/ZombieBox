using Godot;
using ZombieBox.Netcode;

/// <summary>Aplica el comando de un tick al personaje.</summary>
public partial class PlayerController : Node
{
    private Player _player;

    public override void _Ready() => _player = GetParent<Player>();

    /// <summary>
    /// Movimiento y giro. Lo usan igual el servidor y la predicción del cliente:
    /// cualquier diferencia entre ambos sería una corrección visible.
    /// </summary>
    public void Move(PlayerCommand command)
    {
        _player.Rotation = command.Aim;
        _player.Velocity = command.Move.LimitLength(1) * GameSettings.Current.PlayerSpeed;
        _player.MoveAndSlide();
    }

    /// <summary>Tick completo: moverse y usar el arma. Devuelve true si dispara.</summary>
    public bool Simulate(PlayerCommand command)
    {
        if (!_player.IsAlive) return false;
        Move(command);
        bool fired = _player.Weapons.Apply(command);
        _player.TickInvulnerability(fired);
        return fired;
    }
}
