using Godot;
using System;
using System.Collections.Generic;
using ZombieBox.Netcode;

/// <summary>
/// El impulso de un jugador: un salto corto hacia donde se mueve, y una espera. Es una PRUEBA (#194): el GDD dice que no
/// hay. Sus números están en GameSettings. Se guarda en qué tick empezó cada uno, y no cuánto falta, porque el cliente
/// repite movimientos pasados al corregirse. Lo simulan igual el servidor, con sus propios ticks, y la predicción.
/// </summary>
public class Dash
{
    private static GameSettings Rules => GameSettings.Current;
    private static int InTicks(float seconds) => Mathf.RoundToInt(seconds * 60);

    public static int Ticks => Math.Max(1, InTicks(Rules.DashSeconds));
    public static int LandingTicks => InTicks(Rules.DashLandingSeconds);
    public static int CooldownTicks => Math.Max(Ticks + LandingTicks, InTicks(Rules.DashCooldown));
    /// <summary>Lo que avanza en un tick.</summary>
    public static float Step => Rules.DashDistance / Ticks;

    /// <summary>Ticks desde el último, cuando no hay ninguno.</summary>
    public const int Never = 0x7FFF;
    /// <summary>Más de lo que puede durar la espera.</summary>
    private const int Memory = 1800;

    /// <summary>En qué tick empezó cada uno y qué movimiento se pedía, tal como viaja.</summary>
    private readonly List<(int Tick, Vector2 Move)> _starts = new();

    private (int Tick, Vector2 Move)? Last(int tick)
    {
        (int Tick, Vector2 Move)? last = null;
        foreach (var start in _starts) if (start.Tick <= tick && (last == null || start.Tick > last.Value.Tick)) last = start;
        return last;
    }

    /// <summary>Cuántos ticks hace que empezó el último, o Never.</summary>
    public int Ago(int tick) => Last(tick) is { } last ? Math.Min(tick - last.Tick, Never) : Never;
    /// <summary>En el aire: no se dispara ni se lanza nada.</summary>
    public bool IsActive(int tick) => Ago(tick) < Ticks;
    public int WaitLeft(int tick) => Math.Max(0, CooldownTicks - Ago(tick));
    public bool IsReady(int tick) => WaitLeft(tick) == 0;
    /// <summary>Hacia dónde va o fue el último, como lo pidió el comando.</summary>
    public Vector2 MoveAt(int tick) => Last(tick)?.Move ?? Vector2.Zero;

    private bool Begins(in PlayerCommand command, bool allowed) => command.Dash && allowed && command.Move != Vector2.Zero && IsReady(command.Tick);
    /// <summary>Si en el tick de este comando va a estar en el aire, también si es justo el que lo empieza.</summary>
    public bool Covers(in PlayerCommand command, bool allowed) => allowed && (IsActive(command.Tick) || Begins(command, allowed));

    /// <summary>
    /// La velocidad en el tick de este comando, empezando uno si lo pide y se puede. Parado no hay hacia dónde: no
    /// se gasta. Al caer se corre menos un momento, para que encadenarlos no sea la forma de ir más deprisa.
    /// </summary>
    /// <param name="run">A la que iría sin él.</param>
    public Vector2 Velocity(in PlayerCommand command, bool allowed, Vector2 run)
    {
        int tick = command.Tick;
        // Al repetir, los de después se vuelven a decidir.
        for (int i = _starts.Count - 1; i >= 0; i--) if (_starts[i].Tick >= tick || _starts[i].Tick < tick - Memory) _starts.RemoveAt(i);
        if (Begins(command, allowed)) _starts.Add((tick, command.Move));
        if (!allowed) return run; // ha caído en pleno salto
        int ago = Ago(tick);
        return ago < Ticks ? MoveAt(tick).Normalized() * Step * 60 : ago < Ticks + LandingTicks ? run * Rules.DashLandingShare : run;
    }

    /// <summary>
    /// Servidor: lo que le queda por avanzar. Ya no puede echarse atrás, así que esto sí se sabe; a quien solo corre
    /// hay que suponérselo (ver LookAhead). Se para en las paredes, para no contar lo que hay al otro lado.
    /// </summary>
    /// <param name="delay">Los ticks que lleva su pantalla por delante.</param>
    public Vector2I Ahead(int tick, int delay, Vector2 from, VisibilityMap walls)
    {
        Vector2 step = MoveAt(tick).Normalized() * Step, at = from;
        for (int left = Math.Min(delay, Ticks - 1 - Ago(tick)); left > 0 && !walls.IsInsideWall(at + step, ProjectileSystem.PlayerRadius - 1); left--) at += step;
        return (Vector2I)(at - from).LimitLength(sbyte.MaxValue - 1).Round(); // viaja en un byte por eje
    }

    /// <summary>
    /// Dueño: el que tiene el servidor en ese tick. Si se perdió el comando, allí no empezó o empezó más tarde.
    /// </summary>
    public void Correct(int tick, int ago, Vector2 move)
    {
        if (Ago(tick) == ago) return;
        _starts.RemoveAll(s => s.Tick <= tick);
        if (ago < Never) _starts.Add((tick - ago, move));
    }

    /// <summary>Reaparece: listo otra vez. A su dueño se lo dice el servidor.</summary>
    public void Clear() => _starts.Clear();
}
