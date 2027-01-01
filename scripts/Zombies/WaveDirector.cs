using System;

/// <summary>Lo apurado que está un jugador, de 0 a 1. Solo lo sabe el servidor.</summary>
public class Tension
{
    /// <summary>Por cada corazón perdido y por cada baja de cerca.</summary>
    private const float PerHeart = 0.4f, PerCloseKill = 0.08f;
    /// <summary>Lo que tarda en irse del todo, en ticks, sin enemigos cerca.</summary>
    private const float CoolTicks = 10 * 60;
    /// <summary>A esta distancia un enemigo está cerca, y una baja es de cerca.</summary>
    public const float Near = 500, CloseKill = 220;

    public float Value { get; private set; }
    private int _health;
    private bool _downed;

    public void KilledClose() => Add(PerCloseKill);

    /// <summary>Un tick. Lo que ha perdido lo saca de la vida que tenía en el anterior.</summary>
    public void Step(int health, bool downed, bool enemiesNear)
    {
        if (downed && !_downed) Value = 1;
        else if (!downed && health < _health) Add(PerHeart * (_health - health) / ZombiesMode.Heart);
        else if (!enemiesNear) Add(-1 / CoolTicks);
        (_health, _downed) = (health, downed);
    }

    private void Add(float amount) => Value = Math.Clamp(Value + amount, 0, 1);
}

/// <summary>
/// Decide cuándo salen los de una oleada: por grupos hasta que alguien está apurado; entonces espera
/// a que lo resuelvan y deja un respiro. Cuántos y cuáles son es cosa de WavePlan. Ninguna espera
/// depende solo de los jugadores, así que siempre acaban saliendo todos.
/// </summary>
public class WaveDirector
{
    public const int Smallest = 6, Largest = 12;
    public const float Peak = 0.75f, Relieved = 0.35f;
    private const int Second = 60;
    public const int MostHold = 12 * Second, LeastCalm = 8 * Second, MostCalm = 12 * Second;
    /// <summary>Si quedan tan pocos y nadie está apurado, el siguiente grupo no espera más que esto.</summary>
    private const int Few = 2, LeastGap = 2 * Second;

    private enum Phase { Build, Hold, Calm }

    private readonly Random _random;
    private Phase _phase;
    private int _until, _last, _gap, _largest;
    /// <summary>En esta subida ya ha salido alguno: con la tensión por las nubes, al menos uno por vuelta.</summary>
    private bool _released;

    public WaveDirector(Random random) => _random = random;

    public void Start(int wave, int players, int tick)
    {
        _gap = Math.Max(3, 9 - wave / 3) * Second;
        _largest = Math.Clamp(3 + wave + players, Smallest, Largest);
        Build(tick);
    }

    private void Build(int tick) => (_phase, _last, _released) = (Phase.Build, tick - _gap, false);

    /// <summary>Un tick. Devuelve cuántos salen ahora, casi siempre ninguno.</summary>
    /// <param name="waiting">Los que faltan por salir.</param>
    /// <param name="tension">La del jugador más apurado.</param>
    public int Step(int tick, int waiting, int alive, float tension)
    {
        switch (_phase)
        {
            case Phase.Build when _released && tension >= Peak:
                (_phase, _until) = (Phase.Hold, tick + MostHold);
                return 0;
            case Phase.Build when tick - _last >= (_released && alive <= Few ? LeastGap : _gap):
                int group = _random.Next(Smallest, _largest + 1);
                if (waiting - group < Smallest / 2) group = waiting; // que no queden dos sueltos para el final
                if (waiting == 0 || alive + group > WavePlan.MaxAlive) return 0;
                (_last, _released) = (tick, true);
                return group;
            case Phase.Hold when tick >= _until || tension <= Relieved || alive == 0:
                (_phase, _until) = (Phase.Calm, tick + _random.Next(LeastCalm, MostCalm + 1));
                return 0;
            case Phase.Calm when tick >= _until:
                Build(tick);
                return 0;
            default:
                return 0;
        }
    }
}
