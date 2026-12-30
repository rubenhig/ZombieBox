using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Cooperativo por oleadas: se pierde cuando no queda nadie en pie.</summary>
public class ZombiesMode : GameMode
{
    private const int FirstWaveSeconds = 5, RestSeconds = 6;
    /// <summary>Un corazón de los tres.</summary>
    public const int Heart = 34;
    /// <summary>Nadie sale del suelo más cerca que esto, si hay otro sitio.</summary>
    private const float SpawnDistance = 380;

    public override string Summary => "Aguantad juntos todas las oleadas que podáis";
    public override string DefaultMap => MapInfo.Laboratory;
    public override Loadout? FixedLoadout => new Loadout(0);
    /// <summary>Entre compañeros no hay daño. Las explosiones van aparte.</summary>
    public override bool CanHit(int shooter, Player victim) => ZombieBox.Netcode.ProjectileSystem.IsEnemy(shooter);
    public override bool IsOver => Session.AlivePlayers == 0;
    /// <summary>Todos en el mismo bando: comparten lo que ven.</summary>
    public override int TeamOf(Player player) => 1;
    public override bool MatesBlock => true;
    public override ScoreColumn[] Columns { get; } = { new("Bajas", p => p.Kills), new("Caídas", p => p.Deaths) };

    private GameStateManager State => Session.GameState;
    private int Now => Session.Netcode.Tick;
    private readonly Random _random = new();
    private readonly Queue<int> _waiting = new();
    private int _nextSpawn, _restUntil;

    public override void Begin()
    {
        _waiting.Clear();
        State.Wave = 0;
        Rest(FirstWaveSeconds);
    }

    public override void End()
    {
        _waiting.Clear();
        State.Resting = false;
    }

    private void Rest(int seconds)
    {
        State.Resting = true;
        _restUntil = Now + seconds * Engine.PhysicsTicksPerSecond;
    }

    public override void Tick()
    {
        if (LaunchOptions.Sandbox) return;
        if (State.Resting)
        {
            if (Now >= _restUntil) StartWave();
            return;
        }
        int alive = Session.Enemies.All.Count();
        if (_waiting.Count > 0)
        {
            if (Now < _nextSpawn || alive >= WavePlan.MaxAlive) return;
            _nextSpawn = Now + WavePlan.Interval(State.Wave);
            Session.SpawnEnemy(HatchFor(), _waiting.Dequeue());
        }
        else if (alive == 0) EndWave();
    }

    private void StartWave()
    {
        State.Resting = false;
        State.Wave = Math.Max(State.Wave + 1, LaunchOptions.Wave);
        // Quien cayó vuelve con la oleada, y con lo puesto.
        foreach (Player p in Session.Players.Where(p => !p.IsAlive).ToList()) p.Respawn(SpawnPosition(p), Engine.PhysicsTicksPerSecond * 2);
        foreach (int kind in WavePlan.Enemies(State.Wave, Session.Players.Count(), _random)) _waiting.Enqueue(kind);
        GD.Print($"ZombiesMode: Wave {State.Wave}, {_waiting.Count} enemies");
    }

    private void EndWave()
    {
        foreach (Player p in Session.Players.Where(p => p.IsAlive)) p.Health = Mathf.Min(p.Health + Heart, Player.MaxHealth);
        Rest(RestSeconds);
    }

    /// <summary>Una trampilla desde la que se pueda llegar a alguien. Mejor si nadie la tiene al lado.</summary>
    private Vector2 HatchFor()
    {
        Session.Enemies.Refresh();
        List<Vector2> reachable = Session.Level.EnemySpawns.Where(h => float.IsFinite(Session.Enemies.PathLength(h))).ToList();
        if (reachable.Count == 0) reachable = Session.Level.EnemySpawns.ToList();
        List<Vector2> players = Session.Players.Where(p => p.IsAlive).Select(p => p.Position).ToList();
        float Nearest(Vector2 hatch) => players.Count == 0 ? 0 : players.Min(p => p.DistanceTo(hatch));
        List<Vector2> far = reachable.Where(h => Nearest(h) > SpawnDistance).ToList();
        return far.Count > 0 ? far[_random.Next(far.Count)] : reachable.MaxBy(Nearest);
    }

    public override void EnemyKilled(Player attacker, Enemy enemy)
    {
        attacker.Kills++;
        attacker.Points += enemy.Kind.Points;
    }

    public override void PlayerDied(Player victim, DamageInfo damage) => victim.Deaths++;

    public override Player Spectated(Player dead) => Session.Players.FirstOrDefault(p => p.IsAlive) ?? dead;

    public override Vector2 SpawnPosition(Player player)
    {
        IReadOnlyList<Vector2> spawns = Session.Level.PlayerSpawns;
        return spawns[player.GetIndex() % spawns.Count];
    }

    public override Notice Notice(int tick, Player me) =>
        !State.Resting ? default : new Notice(State.Wave == 0 ? "Llegan los primeros. ¡Preparaos!" : $"Oleada {State.Wave} superada", false);
}
