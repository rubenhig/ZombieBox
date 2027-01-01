using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Qué trae cada oleada. Solo cuentas: ni nodos ni red.</summary>
public static class WavePlan
{
    /// <summary>Los que puede haber a la vez. El resto espera a que quede sitio.</summary>
    public const int MaxAlive = 40;

    /// <summary>Para uno solo, en las primeras: pocos, porque casi todas estrenan algo. Después, la fórmula.</summary>
    private static readonly float[] Early = { 6.5f, 7.5f, 9, 10, 11, 13, 17 };

    public static int Count(int wave, int players) =>
        (int)Math.Round((wave <= Early.Length ? Early[wave - 1] : 4 + 2.5 * wave) * (0.5 + 0.5 * Math.Max(1, players)));

    /// <summary>Si esa oleada trae un evento.</summary>
    public static bool HasEvent(int wave) => wave >= 3 && wave % 3 == 0;

    /// <summary>Si esa oleada trae un tema. Nunca a la vez que un evento.</summary>
    public static bool HasTheme(int wave) => wave >= 5 && wave % 3 == 2;

    /// <summary>Ticks entre una aparición y la siguiente.</summary>
    public static int Interval(int wave) => Math.Max(12, 60 - 3 * wave);

    /// <summary>Los enemigos de una oleada, por su posición en EnemyKind.All y en orden de aparición.</summary>
    public static List<int> Enemies(int wave, int players, Random random, WaveTheme theme = null)
    {
        // El que se estrena no puede faltar, tampoco en un tema.
        int[] fresh = Enumerable.Range(0, EnemyKind.All.Length).Where(k => EnemyKind.All[k].FromWave == wave).ToArray();
        int count = (int)Math.Round(Count(wave, players) * (theme?.Share ?? 1)) - fresh.Length;
        List<int> result = theme == null ? Mixed(wave, count, random) : Themed(theme, count, random);
        result.InsertRange(result.Count / 2, fresh);
        return result;
    }

    private static List<int> Mixed(int wave, int count, Random random)
    {
        int[] kinds = Enumerable.Range(0, EnemyKind.All.Length).Where(k => EnemyKind.All[k].FromWave <= wave).ToArray();
        int total = kinds.Sum(k => EnemyKind.All[k].Weight);
        var result = new List<int>();
        for (int i = count; i > 0; i--)
        {
            int pick = random.Next(total);
            result.Add(kinds.First(k => (pick -= EnemyKind.All[k].Weight) < 0));
        }
        return result;
    }

    /// <summary>Siempre en la misma proporción, para que el anuncio no mienta. Solo se baraja el orden.</summary>
    private static List<int> Themed(WaveTheme theme, int count, Random random)
    {
        int[] deck = theme.Mix.SelectMany(m => Enumerable.Repeat(m.Kind, m.Parts)).ToArray();
        int[] result = Enumerable.Range(0, count).Select(i => deck[i % deck.Length]).ToArray();
        random.Shuffle(result);
        return result.ToList();
    }
}
