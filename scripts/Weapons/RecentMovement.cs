using System;
using System.Linq;

/// <summary>
/// Cuánto se ha movido un jugador en los últimos 200 ms, de 0 a 1. Sale solo de sus comandos, uno por
/// tick: no le afectan los choques, las correcciones ni reaparecer en otro sitio. Si el servidor tuvo que
/// inventarse un comando perdido, la diferencia con el cliente desaparece sola en esos 200 ms.
/// </summary>
public class RecentMovement
{
    public const int Ticks = 12;

    private readonly float[] _amounts = new float[Ticks];
    private int _last;

    public float Average => _amounts.Sum() / Ticks;

    /// <param name="amount">Lo que pide el comando de ese tick: 0 quieto, 1 corriendo.</param>
    public void Add(int tick, float amount)
    {
        // Al ajustar el reloj el cliente puede saltarse ticks; el servidor repite en ellos el comando anterior.
        // Un hueco mayor es una pausa entre partidas: no queda nada que contar.
        int skipped = tick - _last - 1;
        float before = _amounts[_last % Ticks];
        if (skipped >= Ticks) Array.Clear(_amounts);
        else for (int t = _last + 1; t < tick; t++) _amounts[t % Ticks] = before;
        _amounts[tick % Ticks] = amount;
        _last = tick;
    }
}
