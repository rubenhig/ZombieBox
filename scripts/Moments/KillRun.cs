using System;

/// <summary>Las bajas seguidas de quien juega, para que cada una suene y se diga un poco más que la anterior.</summary>
public class KillRun
{
    /// <summary>Segundos entre dos bajas para que cuenten como una misma jugada.</summary>
    public const double Together = 4;
    /// <summary>Lo que sube la nota con cada baja sin morir, en semitonos. Una escala sin roces: suena bien con cualquier otra cosa.</summary>
    private static readonly int[] Scale = { 0, 2, 4, 7, 9, 12 };

    private double _last = double.MinValue;

    /// <summary>Bajas desde la última muerte, y las de esta jugada.</summary>
    public int Streak { get; private set; }
    public int Burst { get; private set; }
    /// <summary>La mejor racha y la mejor jugada de la partida.</summary>
    public int BestStreak { get; private set; }
    public int BestBurst { get; private set; }

    public void Add(double now)
    {
        Streak++;
        Burst = now - _last <= Together ? Burst + 1 : 1;
        _last = now;
        (BestStreak, BestBurst) = (Math.Max(BestStreak, Streak), Math.Max(BestBurst, Burst));
    }

    /// <summary>Empieza otra partida.</summary>
    public void Restart()
    {
        Died();
        BestStreak = BestBurst = 0;
    }

    public void Died() => (Streak, Burst, _last) = (0, 0, double.MinValue);

    /// <summary>A qué velocidad suena la nota de esta baja, de 1 a 2. Llega arriba en la sexta y ahí se queda.</summary>
    public float Pitch => MathF.Pow(2, Scale[Math.Clamp(Streak - 1, 0, Scale.Length - 1)] / 12f);

    /// <summary>Cómo se llama la jugada, o vacío si es una baja suelta.</summary>
    public string Title => Named(Burst);
    public static string Named(int burst) => burst switch { < 2 => "", 2 => "Doble baja", 3 => "Triple baja", 4 => "Cuádruple baja", _ => $"{burst} bajas seguidas" };
}
