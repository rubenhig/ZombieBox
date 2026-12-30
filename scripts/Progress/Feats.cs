using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Servidor: reconoce en lo que pasa lo que merece un logro. No sabe de red ni de quién lo tiene ya.</summary>
public class Feats
{
    private const float FarDistance = 850;
    private const int Streak = 5;

    /// <summary>Alguien ha hecho algo digno de un logro.</summary>
    public Action<Player, string> Earned { get; set; } = (_, _) => { };

    private readonly Dictionary<Player, int> _alive = new(), _round = new();
    private bool _blood;

    public void MatchStarted()
    {
        _blood = false;
        _alive.Clear();
        RoundStarted();
    }

    public void RoundStarted() => _round.Clear();

    public void Killed(Player victim, DamageInfo damage)
    {
        _alive.Remove(victim);
        if (damage.Attacker is not { } killer || killer == victim) return;
        if (!_blood) Earned(killer, "first_blood");
        _blood = true;
        _round[killer] = _round.GetValueOrDefault(killer) + 1;
        if (killer.IsAlive)
        {
            if (killer.Health <= ZombiesMode.Heart) Earned(killer, "last_heart");
            if ((_alive[killer] = _alive.GetValueOrDefault(killer) + 1) == Streak) Earned(killer, "streak");
        }
        if (damage.Weapon is { BlastRadius: > 0 }) Earned(killer, "barrel");
        else if (killer.Position.DistanceTo(victim.Position) > FarDistance) Earned(killer, "far");
    }

    /// <param name="fullHealth">Con cuánta vida se empezó la ronda.</param>
    public void RoundWon(Player winner, int fullHealth)
    {
        Earned(winner, "round");
        if (_round.GetValueOrDefault(winner) == 0) Earned(winner, "clean_hands");
        if (winner.Health >= fullHealth) Earned(winner, "untouched");
    }

    public void WaveSurvived(int wave, IEnumerable<Player> standing)
    {
        if (wave is not (5 or 10 or 20)) return;
        foreach (Player p in standing.ToList()) Earned(p, $"wave{wave}");
    }

    public void Rescued(Player helper) => Earned(helper, helper.Downed ? "martyr" : "rescue");
}
