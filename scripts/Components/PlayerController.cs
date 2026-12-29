using Godot;
using ZombieBox.Netcode;

/// <summary>Aplica el comando de un tick al personaje.</summary>
public partial class PlayerController : Node
{
    private Player _player;
    private bool _wasFiring;

    public override void _Ready() => _player = GetParent<Player>();

    /// <summary>
    /// Movimiento y giro. Lo usan igual el servidor y la predicción del cliente:
    /// cualquier diferencia entre ambos sería una corrección visible.
    /// </summary>
    public void Move(PlayerCommand command)
    {
        _player.Rotation = command.Aim;
        _player.Velocity = command.Move.LimitLength(1) * _player.Speed;
        _player.MoveAndSlide();
    }

    /// <summary>Tick completo de un jugador. Solo servidor.</summary>
    /// <param name="received">False si el comando no llegó: se mueve, pero no actúa.</param>
    public void Simulate(PlayerCommand command, bool received)
    {
        if (!_player.IsAlive) return;

        Move(command);
        if (!received) return;

        if (command.SwitchWeapon) _player.SwitchWeapon();

        // La pistola dispara una vez por pulsación; la metralleta, mientras se mantiene.
        bool triggered = _player.CurrentWeapon == WeaponType.MachineGun ? command.Fire : command.Fire && !_wasFiring;
        _wasFiring = command.Fire;
        if (triggered) _player.TryFire(command.Tick, Vector2.FromAngle(command.Aim));
    }
}
