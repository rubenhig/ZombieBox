using Godot;
using System;
using ZombieBox.Netcode;

/// <summary>
/// Apuntar: más lento, más preciso y viendo más lejos hacia el cursor. Lo calculan igual el servidor y su dueño a
/// partir de los comandos. Se guarda en qué ticks se apuntaba, y no «cuánto llevo», porque el cliente repite
/// movimientos pasados al corregirse. Los números están en GameSettings.
///
/// Las dos cuentas son distintas a propósito. Frenar cuenta todos los ticks apuntados de los últimos 0,15 s; la
/// precisión, solo los seguidos hasta ahora. Así nunca hay más precisión que lentitud, y alternar muy deprisa
/// frena sin dar nada.
/// </summary>
public class Steadiness
{
    /// <summary>Lo que cabe en lo que envía el servidor (ver Bits).</summary>
    public const int MaxTicks = 15;
    /// <summary>Ticks que tarda en entrar del todo, y en irse.</summary>
    public static int Ticks => Math.Clamp(Mathf.RoundToInt(GameSettings.Current.AimSeconds * 60), 1, MaxTicks);

    private readonly CircularBuffer<bool> _aimed = new(256);
    private int _last = -1;

    private bool At(int tick) => tick >= 0 && _aimed.TryGet((uint)tick, out bool aimed) && aimed;

    /// <summary>Hay que llamarlo en todos los ticks, también sin apuntar.</summary>
    public void Track(int tick, bool aiming)
    {
        // Al ajustar el reloj el cliente puede saltarse ticks; el servidor repite en ellos el comando anterior.
        if (At(_last) && tick - _last <= MaxTicks) for (int t = _last + 1; t < tick; t++) _aimed.Add((uint)t, true);
        _aimed.Add((uint)tick, aiming);
        _last = tick;
    }

    public bool IsOn(int tick) => At(tick);

    /// <summary>De 0 a 1, cuánto frena en ese tick y cuánto más lejos se ve.</summary>
    public float Slowness(int tick)
    {
        int count = 0, ticks = Ticks;
        for (int i = 0; i < ticks; i++) if (At(tick - i)) count++;
        return count / (float)ticks;
    }

    /// <summary>De 0 a 1, cuánta precisión da en ese tick. Nunca más que Slowness.</summary>
    public float Precision(int tick)
    {
        int count = 0, ticks = Ticks;
        while (count < ticks && At(tick - count)) count++;
        return count / (float)ticks;
    }

    /// <summary>Parte de la velocidad que queda en ese tick.</summary>
    public float SpeedShareAt(int tick) => Mathf.Lerp(1, GameSettings.Current.AimSpeedShare, Slowness(tick));

    /// <summary>Parte de la dispersión que queda ahora mismo.</summary>
    /// <param name="gain">De 0 a 1, cuánto la aprovecha (ver WeaponData.AimGain).</param>
    public float SpreadShare(float gain) => Mathf.Lerp(1, GameSettings.Current.AimSpreadShare, Precision(_last) * gain);

    /// <summary>Servidor: los últimos ticks hasta ese, uno por bit, para su dueño.</summary>
    public ushort Bits(int tick)
    {
        int bits = 0;
        for (int i = 0; i < MaxTicks; i++) if (At(tick - i)) bits |= 1 << i;
        return (ushort)bits;
    }

    /// <summary>
    /// Dueño: lo que ha contado el servidor hasta ese tick. Si se perdió el comando en que empezaba o acababa, sin
    /// esto cada lado frenaría distinto y habría una corrección por snapshot hasta que se pasara.
    /// </summary>
    public void Correct(int tick, ushort bits)
    {
        for (int i = 0; i < MaxTicks && i <= tick; i++) if (At(tick - i) != ((bits >> i & 1) != 0)) _aimed.Add((uint)(tick - i), (bits >> i & 1) != 0);
    }
}
