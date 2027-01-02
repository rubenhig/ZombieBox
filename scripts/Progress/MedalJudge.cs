using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Servidor: decide las medallas con lo que ya se guarda de la partida. Apunta los daños y las bajas de los
/// últimos segundos y lo demás lo mira solo cuando alguien cae, así que no cuesta nada en cada tick.
/// </summary>
public class MedalJudge
{
    /// <summary>Lo que se recuerda de una pelea, y a partir de cuándo un impacto ya es de otra.</summary>
    private const int Memory = 300, FightGap = 180;
    private const int SightWindow = 60, StillWindow = 30, Step = 3;

    private readonly record struct Blow(int Tick, Player By, Player To, int Amount);

    public Func<int> Tick { get; set; } = () => 0;
    public Sight Sight { get; set; } = new();
    public Func<Player, float> SightRange { get; set; } = _ => 0;
    /// <summary>Dónde estaba alguien en un tick reciente y hacia dónde miraba, o null si no estaba.</summary>
    public Func<Player, int, (Vector2 Position, float Rotation)?> Track { get; set; } = (_, _) => null;
    /// <summary>Si el primero guardaba él solo una zona en la que estaba el segundo.</summary>
    public Func<Player, Player, bool> GuardsAlone { get; set; } = (_, _) => false;
    /// <summary>De quién es la cámara que le descubrió al primero dónde estaba el segundo, o null.</summary>
    public Func<Player, Player, Player> LookoutFor { get; set; } = (_, _) => null;
    /// <summary>Alguien ha ganado medallas: sus posiciones en Medal.All.</summary>
    public Action<Player, int[]> Won { get; set; } = (_, _) => { };

    private readonly List<Blow> _blows = new();
    private readonly List<Blow> _kills = new();
    private readonly Dictionary<Player, int> _streaks = new();
    private readonly Dictionary<Player, int[]> _won = new();
    private bool _blood;

    public void MatchStarted()
    {
        _blood = false;
        _blows.Clear();
        _kills.Clear();
        _streaks.Clear();
        _won.Clear();
    }

    /// <summary>Se ha ido: lo que hizo y lo que le hicieron ya no cuenta para nadie.</summary>
    public void Left(Player player)
    {
        _blows.RemoveAll(b => b.By == player || b.To == player);
        _kills.RemoveAll(k => k.By == player || k.To == player);
        _streaks.Remove(player);
    }

    /// <summary>Cuántas lleva alguien de cada una.</summary>
    public int[] Of(Player player) => _won.GetValueOrDefault(player) ?? new int[Medal.All.Length];

    private static bool AreRivals(Player a, Player b) => a != null && b != null && a != b && !a.IsMate(b);

    /// <summary>Llamar antes que a Killed si el daño ha sido mortal.</summary>
    public void Hurt(Player victim, DamageInfo damage)
    {
        int now = Tick();
        _blows.RemoveAll(b => now - b.Tick > Memory);
        if (AreRivals(damage.Attacker, victim)) _blows.Add(new Blow(now, damage.Attacker, victim, damage.Amount));
    }

    public void Killed(Player victim, DamageInfo damage)
    {
        int now = Tick(), victimStreak = _streaks.GetValueOrDefault(victim);
        _streaks.Remove(victim);
        _kills.RemoveAll(k => now - k.Tick > Memory);
        if (AreRivals(damage.Attacker, victim))
        {
            Player killer = damage.Attacker;
            if (killer.IsAlive) _streaks[killer] = _streaks.GetValueOrDefault(killer) + 1;
            KillFacts facts = Facts(now, killer, victim, damage, victimStreak);
            _blood = true;
            _kills.Add(new Blow(now, killer, victim, 0));
            Give(killer, Enumerable.Range(0, Medal.All.Length).Where(i => Medal.All[i].Won?.Invoke(facts) == true).ToArray());
            // Su propia cámara no cuenta: premia ayudar a otro.
            if (LookoutFor(killer, victim) is { } lookout && lookout.IsMate(killer)) Give(lookout, Medal.Lookout);
        }
        // Lo que le quitaron en esta vida no cuenta para la siguiente.
        _blows.RemoveAll(b => b.To == victim);
    }

    /// <summary>Una que no es por una baja.</summary>
    public void Give(Player player, string id) => Give(player, new[] { Medal.IndexOf(id) });

    private void Give(Player player, int[] medals)
    {
        if (medals.Length == 0) return;
        if (!_won.TryGetValue(player, out int[] counts)) _won[player] = counts = new int[Medal.All.Length];
        foreach (int i in medals) counts[i]++;
        Won(player, medals);
    }

    private KillFacts Facts(int now, Player killer, Player victim, DamageInfo damage, int victimStreak)
    {
        bool bullet = damage.Weapon is not { BlastRadius: > 0 };
        // Con una bala cuenta lo que tenía delante quien disparó: lo que se haya movido después, no.
        ShotInfo shot = damage.Shot ?? new ShotInfo(killer.Position, victim.Position, now, 0);
        int seen = now - shot.Rewind;
        float facing = Track(killer, shot.Tick)?.Rotation ?? killer.Rotation, distance = shot.Origin.DistanceTo(shot.SeenAt);
        int Ago(IEnumerable<Blow> blows) => blows.Select(b => now - b.Tick).DefaultIfEmpty(KillFacts.Never).Min();
        return new KillFacts
        {
            First = !_blood, Streak = _streaks.GetValueOrDefault(killer), VictimStreak = victimStreak, Health = killer.Health, Distance = distance,
            InSight = bullet && Sight.Clarity(seen, new Eyes(shot.Origin, facing, SightRange(killer), Blind: Sight.Blind.IsBlind(killer.PeerId, shot.Tick)), shot.SeenAt, Body) > 0,
            ThroughOwnSmoke = bullet && distance >= SmokeField.Near && Sight.Smokes.All.Any(s => s.Owner == killer.PeerId && s.Touches(seen, shot.Origin, shot.SeenAt)),
            Moved = Moved(shot.Tick, killer, shot.Origin),
            SeenBefore = SeenBefore(now, killer, victim),
            MateKilledAgo = Ago(_kills.Where(k => k.By == victim && k.To.IsMate(killer))),
            MateHurtAgo = Ago(_blows.Where(b => b.By == victim && b.To.IsAlive && b.To.IsMate(killer))),
            MateDamage = _blows.Where(b => b.To == victim && b.By.IsMate(killer)).Sum(b => b.Amount),
            AttackersBeaten = Beaten(killer, victim),
            GuardedZone = GuardsAlone(killer, victim),
        };
    }

    private const float Body = ZombieBox.Netcode.ProjectileSystem.PlayerRadius;

    /// <summary>Lo que se había alejado de ese sitio en el último medio segundo.</summary>
    private float Moved(int now, Player who, Vector2 from)
    {
        float most = 0;
        for (int t = now - StillWindow; t <= now; t += Step)
        {
            if (Track(who, t) is not { } at) return float.MaxValue;
            most = Mathf.Max(most, at.Position.DistanceTo(from));
        }
        return most;
    }

    /// <summary>
    /// Cuánto tuvo a la vista la víctima a quien la mató, antes de que le diera por primera vez en esta pelea.
    /// Solo cuentan sus propios ojos: los de sus compañeros dirían que hay alguien más mirando.
    /// </summary>
    private int SeenBefore(int now, Player killer, Player victim)
    {
        int first = _blows.Where(b => b.By == killer && b.To == victim && now - b.Tick <= FightGap).Select(b => b.Tick).DefaultIfEmpty(now).Min();
        int seen = 0;
        for (int t = first - SightWindow; t < first; t += Step)
        {
            // Si alguno acababa de aparecer, no hay sorpresa que premiar.
            if (Track(killer, t) is not { } him || Track(victim, t) is not { } me) return KillFacts.Never;
            if (Sight.Clarity(t, new Eyes(me.Position, me.Rotation, SightRange(victim), Blind: Sight.Blind.IsBlind(victim.PeerId, t)), him.Position, Body) > 0) seen += Step;
        }
        return seen;
    }

    /// <summary>Atacaban a la vez si esta víctima ya le había dado cuando cayó la otra.</summary>
    private int Beaten(Player killer, Player victim)
    {
        var hits = _blows.Where(b => b.To == killer).ToList();
        int started = hits.Where(b => b.By == victim).Select(b => b.Tick).DefaultIfEmpty(KillFacts.Never).Min();
        if (started == KillFacts.Never) return 0;
        return 1 + _kills.Where(k => k.By == killer && k.To != victim && k.Tick >= started && hits.Any(b => b.By == k.To && b.Tick <= k.Tick)).Select(k => k.To).Distinct().Count();
    }
}
