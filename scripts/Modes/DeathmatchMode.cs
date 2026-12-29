using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Todos contra todos. Gana quien más bajas tenga al acabar el tiempo o llegue antes al límite.</summary>
public class DeathmatchMode : GameMode
{
    private const int TicksPerSecond = 60;
    private const int InvulnerableTicks = 2 * TicksPerSecond;

    private readonly int _matchTicks = (LaunchOptions.MatchSeconds ?? 300) * TicksPerSecond;
    private readonly Dictionary<Player, int> _respawnAt = new();
    private int _elapsed;

    public override string LevelPath => "res://scenes/modes/Warehouse.tscn";
    public override bool CanHit(int shooter, Player victim) => true;
    public override int KillLimit { get; } = LaunchOptions.KillLimit ?? 15;
    public override int SecondsLeft => Mathf.CeilToInt((_matchTicks - _elapsed) / (float)TicksPerSecond);
    public override bool IsOver => _elapsed >= _matchTicks || Session.Players.Any(p => p.Kills >= KillLimit);

    public override void Begin()
    {
        _elapsed = 0;
        _respawnAt.Clear();
    }

    public override void Tick()
    {
        _elapsed++;
        foreach (Player player in _respawnAt.Keys.ToList())
        {
            if (!GodotObject.IsInstanceValid(player) || player.IsQueuedForDeletion()) _respawnAt.Remove(player);
            else if (_elapsed >= _respawnAt[player])
            {
                _respawnAt.Remove(player);
                Session.Log.Born(player, Session.Netcode.Tick);
                player.Respawn(SpawnPosition(player), InvulnerableTicks);
            }
        }
    }

    public override void PlayerDied(Player victim, DamageInfo damage)
    {
        victim.Deaths++;
        if (damage.Attacker != null && damage.Attacker != victim) damage.Attacker.Kills++;
        _respawnAt[victim] = _elapsed + Mathf.RoundToInt(GameSettings.Current.RespawnSeconds * TicksPerSecond);
    }

    /// <summary>El punto cuyo rival más cercano está más lejos.</summary>
    public override Vector2 SpawnPosition(Player player)
    {
        var rivals = Session.Players.Where(p => p != player && p.IsAlive).Select(p => p.Position).ToList();
        return Session.Level.PlayerSpawns
            .OrderByDescending(s => rivals.Count == 0 ? 0 : rivals.Min(r => r.DistanceSquaredTo(s)))
            .ThenBy(_ => GD.Randi()).First();
    }
}
