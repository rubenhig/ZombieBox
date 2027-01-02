using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una explosión que provoca otras. Todas son de quien empezó la primera.</summary>
public class Chain
{
    /// <summary>Lo máximo que quita a cada jugador, entre todas sus explosiones: dos corazones.</summary>
    public const int MaxPlayerDamage = 67;

    private readonly Player _starter;
    private readonly Dictionary<Player, int> _taken = new();

    public Chain(Player starter) => _starter = starter;

    /// <summary>De quién es, o null si no la empezó nadie o ya se ha ido.</summary>
    public Player Starter => GodotObject.IsInstanceValid(_starter) && !_starter.IsQueuedForDeletion() ? _starter : null;
    /// <summary>Cuántas explosiones lleva.</summary>
    public int Links { get; set; }
    public int LastTick { get; set; }

    /// <summary>Lo que se le quita de verdad a alguien, sin pasar del límite. First, si es lo primero que le quita.</summary>
    public (int Amount, bool First) Take(Player victim, int damage)
    {
        int before = _taken.GetValueOrDefault(victim), amount = Math.Min(damage, MaxPlayerDamage - before);
        _taken[victim] = before + amount;
        return (amount, before == 0 && amount > 0);
    }
}

/// <summary>
/// Servidor: explosiones en cadena. Lo que revienta por otra explosión espera su turno, para que se vea
/// correr la cadena y ningún tick cargue con todas.
/// </summary>
public class ChainReactions
{
    /// <summary>De una explosión a la que provoca, y entre dos que esperan a la vez.</summary>
    public const int LinkTicks = 9, GapTicks = 4;
    /// <summary>Sin nada nuevo en este tiempo, la cadena ha acabado. Más que la mecha de un bidón.</summary>
    private const int QuietTicks = 50;
    /// <summary>Desde cuántas se anuncia y cuánto da cada una a quien la empezó.</summary>
    public const int FirstShown = 3, PointsPerLink = 25;

    private readonly record struct Waiting(int Tick, Vector2 At, WeaponData Weapon, Chain Chain);
    private readonly List<Waiting> _waiting = new();
    private readonly List<Chain> _alive = new();
    private readonly Dictionary<Barrel, Chain> _barrels = new();

    /// <summary>La de la explosión que está haciendo daño ahora mismo, o null.</summary>
    public Chain Current { get; private set; }
    /// <summary>La más larga, para las pruebas.</summary>
    public int Longest { get; private set; }

    /// <summary>La cadena ha crecido hasta una longitud que se anuncia.</summary>
    public Action<Chain> Grew { get; set; }
    public Action<Chain> Ended { get; set; }

    public static int Bonus(int links) => links < FirstShown ? 0 : links * PointsPerLink;

    public void Clear()
    {
        _waiting.Clear();
        _alive.Clear();
        _barrels.Clear();
    }

    /// <summary>Una explosión más. Lo que reviente mientras se ejecuta "damage" será de la misma cadena.</summary>
    public void Link(Chain chain, int tick, Action damage)
    {
        if (!_alive.Contains(chain)) _alive.Add(chain);
        chain.Links++;
        chain.LastTick = tick;
        Longest = Math.Max(Longest, chain.Links);
        (Chain before, Current) = (Current, chain);
        damage();
        Current = before;
        if (chain.Links >= FirstShown) Grew?.Invoke(chain);
    }

    /// <summary>Algo revienta por la explosión de ahora: le toca un poco después.</summary>
    public void Add(Vector2 at, WeaponData weapon, int tick)
    {
        int turn = tick + LinkTicks;
        if (_waiting.Count > 0) turn = Math.Max(turn, _waiting.Max(w => w.Tick) + GapTicks);
        _waiting.Add(new Waiting(turn, at, weapon, Current));
    }

    /// <summary>La explosión de ahora ha roto un bidón. Revienta él solo, al acabar su mecha.</summary>
    public void Lit(Barrel barrel) => _barrels[barrel] = Current;
    /// <summary>La cadena que rompió ese bidón, o null si fue un disparo.</summary>
    public Chain Of(Barrel barrel) => _barrels.Remove(barrel, out Chain chain) ? chain : null;

    /// <param name="explode">Hace una explosión de una cadena.</param>
    public void Step(int tick, Action<Vector2, WeaponData, Chain> explode)
    {
        foreach (Waiting w in _waiting.Where(w => w.Tick <= tick).ToList())
        {
            _waiting.Remove(w);
            explode(w.At, w.Weapon, w.Chain);
        }
        foreach (Chain c in _alive.Where(c => tick - c.LastTick > QuietTicks && _waiting.All(w => w.Chain != c) && !_barrels.ContainsValue(c)).ToList())
        {
            _alive.Remove(c);
            if (c.Links >= FirstShown) Ended?.Invoke(c);
        }
    }
}
