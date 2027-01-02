using Godot;
using System;
using System.Collections.Generic;
using ZombieBox.Netcode;

/// <summary>Aplica el comando de un tick al personaje.</summary>
public partial class PlayerController : Node
{
    /// <summary>Separación máxima por tick: algo más de lo que se anda, para que nadie atraviese a nadie.</summary>
    private const float MaxPushPerTick = 8;

    private Player _player;

    /// <summary>
    /// Dónde estaban los rivales en el tick que este jugador veía. Chocar con eso, y no con su
    /// posición actual, da el mismo resultado en el servidor y en la predicción.
    /// </summary>
    public Func<int, IEnumerable<(Vector2 Position, float Radius)>> RivalsAt { get; set; } = _ => Array.Empty<(Vector2, float)>();

    public override void _Ready() => _player = GetParent<Player>();

    /// <summary>Si las reglas dejan disparar en ese tick. Igual en el servidor y en su dueño.</summary>
    public Func<int, bool> CanShoot { get; set; } = _ => true;
    /// <summary>Y si dejan usar ese aparato.</summary>
    public Func<Gadget, int, bool> CanUse { get; set; } = (_, _) => true;

    /// <summary>
    /// Antes de moverse, en todos los ticks: cuánto se mueve y si apunta. Un impulso corta el apuntado desde que empieza
    /// hasta que acaba, diga lo que diga el comando; si se sigue pulsando, al caer vuelve a entrar poco a poco.
    /// </summary>
    public void Track(PlayerCommand command)
    {
        command.Aiming &= !_player.Dash.Covers(command, !_player.Downed);
        _player.Weapons.Track(command);
    }

    /// <summary>
    /// Movimiento y giro. Lo usan igual el servidor y la predicción del cliente:
    /// cualquier diferencia entre ambos sería una corrección visible.
    /// </summary>
    public void Move(PlayerCommand command)
    {
        _player.Rotation = command.Aim;
        Vector2 run = command.Move.LimitLength(1) * GameSettings.Current.PlayerSpeed * _player.SpeedShare * _player.Weapons.SpeedShareAt(command.Tick) * _player.Weapons.Aim.SpeedShareAt(command.Tick);
        _player.Velocity = _player.Dash.Velocity(command, !_player.Downed, run);
        Vector2 from = _player.Position;
        _player.MoveAndSlide();
        if (!_player.Downed && _player.Dash.IsActive(command.Tick)) RoundCorner(from, _player.Dash.MoveAt(command.Tick).Normalized());

        // A quien está en el suelo se le pasa por encima: con una horda encima no pararían de empujarlo.
        if (_player.Downed) return;
        float push = _player.Dash.IsActive(command.Tick) ? Mathf.Max(MaxPushPerTick, Dash.Step * 1.2f) : MaxPushPerTick; // ni con impulso
        foreach ((Vector2 rival, float radius) in RivalsAt(command.ViewTick))
        {
            float contact = ProjectileSystem.PlayerRadius + radius;
            Vector2 away = _player.Position - rival;
            float distance = away.Length();
            if (distance >= contact) continue;
            Vector2 direction = distance > 0.01f ? away / distance : Vector2.Right;
            _player.MoveAndCollide(direction * Mathf.Min(contact - distance, push)); // sin entrar en paredes
        }
    }

    /// <summary>
    /// Un impulso que roza una esquina no se para: se aparta lo justo hacia el lado libre y sigue. Gasta en apartarse lo
    /// mismo que habría avanzado, y siempre chocando, así que ni va más deprisa ni atraviesa nada. De frente a un muro no hay
    /// lado libre, y en diagonal ya resbala. Sale solo de la posición: la predicción lo repite igual.
    /// </summary>
    private void RoundCorner(Vector2 from, Vector2 way)
    {
        const float Look = 4;
        if ((_player.Position - from).Dot(way) > Dash.Step * 0.95f) return;
        Vector2 slid = _player.Position, side = way.Orthogonal();
        _player.Position = from;
        Transform2D here = _player.GlobalTransform;
        for (float aside = Look; aside <= GameSettings.Current.DashCorner; aside += Look)
            foreach (Vector2 off in new[] { side * aside, -side * aside })
            {
                // Tiene que caber al lado y, desde ahí, dejar atrás la esquina.
                if (_player.TestMove(here, off) || _player.TestMove(here.Translated(off), way * (ProjectileSystem.PlayerRadius + Dash.Step))) continue;
                float across = Mathf.Min(aside, Dash.Step);
                _player.MoveAndCollide(off / aside * across);
                _player.MoveAndCollide(way * (Dash.Step - across));
                _player.Velocity = (_player.Position - from) * 60;
                return;
            }
        _player.Position = slid;
    }

    /// <summary>Tick completo: moverse y usar el arma. Devuelve true si dispara.</summary>
    public bool Simulate(PlayerCommand command)
    {
        if (!_player.IsAlive) return false;
        Move(command);
        command.Fire &= CanShoot(command.Tick) && !_player.Downed && !_player.Dash.IsActive(command.Tick);
        bool fired = _player.Weapons.Apply(command);
        _player.TickInvulnerability(fired);
        return fired;
    }
}
