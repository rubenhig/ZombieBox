using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Qué trae cada oleada. Solo cuentas: ni nodos ni red.</summary>
public static class WavePlan
{
    /// <summary>Los que puede haber a la vez. El resto espera a que quede sitio.</summary>
    public const int MaxAlive = 40;

    public static int Count(int wave, int players) => (int)Math.Round((4 + 2.5 * wave) * (0.5 + 0.5 * Math.Max(1, players)));

    /// <summary>Si esa oleada trae un evento.</summary>
    public static bool HasEvent(int wave) => wave >= 3 && wave % 3 == 0;

    /// <summary>Ticks entre una aparición y la siguiente.</summary>
    public static int Interval(int wave) => Math.Max(12, 60 - 3 * wave);

    /// <summary>Los enemigos de una oleada, por su posición en EnemyKind.All y en orden de aparición.</summary>
    public static List<int> Enemies(int wave, int players, Random random)
    {
        int[] kinds = Enumerable.Range(0, EnemyKind.All.Length).Where(k => EnemyKind.All[k].FromWave <= wave).ToArray();
        int total = kinds.Sum(k => EnemyKind.All[k].Weight);
        var result = new List<int>();
        for (int i = Count(wave, players); i > 0; i--)
        {
            int pick = random.Next(total);
            result.Add(kinds.First(k => (pick -= EnemyKind.All[k].Weight) < 0));
        }
        // El que se estrena no puede faltar.
        foreach (int fresh in kinds.Where(k => EnemyKind.All[k].FromWave == wave && !result.Contains(k)))
            result[result.Count / 2] = fresh;
        return result;
    }
}
