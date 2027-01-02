using System;

/// <summary>
/// Junta en un solo gesto los avisos seguidos de la rueda. Un giro en un Mac manda decenas, y siguen llegando por
/// inercia al soltar. El gesto cambia de arma una vez, con el primer aviso, y dura hasta que hay un silencio o se
/// gira al revés. Lo que empieza siendo zoom no acaba cambiando de arma, aunque se suelte antes la tecla.
/// </summary>
public class WheelGesture
{
    public enum Use { Nothing, Weapon, Zoom }

    /// <summary>
    /// Segundos sin avisos que acaban un gesto. Los de la inercia llegan cada 8 o 16 ms, algo más separados al final;
    /// dos pasos de rueda dados a propósito, a más de dos décimas.
    /// </summary>
    public const double Silence = 0.2;
    /// <summary>
    /// Cuánto hay que girar al revés para que cuente. Un paso de rueda es 1, y 0,3 en un Mac; un temblor del dedo o
    /// de una rueda sin pasos, unas centésimas.
    /// </summary>
    public const float Turn = 0.1f;
    /// <summary>Con el dedo en una superficie, lo que hay que arrastrar para que no sea un roce.</summary>
    public const float Touch = 0.15f;

    private double _last = double.MinValue;
    private float _sum, _back;
    private bool _done;
    private int _way;

    /// <summary>Qué está haciendo este gesto.</summary>
    public Use Now { get; private set; }

    /// <param name="time">En segundos.</param>
    /// <param name="amount">Cuánto gira: más de cero, hacia arriba.</param>
    /// <param name="use">Qué haría un gesto que empezara ahora.</param>
    /// <param name="finger">Viene de un dedo en una superficie y no de una rueda.</param>
    /// <returns>Si hay que cambiar de arma.</returns>
    public bool Read(double time, float amount, Use use, bool finger = false)
    {
        if (amount == 0) return false;
        int way = Math.Sign(amount);
        bool starts = time - _last > Silence;
        _last = time;
        // Pulsar Ctrl a medio gesto lo convierte en zoom; soltarlo no lo convierte en otra cosa.
        if (use == Use.Zoom && Now != Use.Zoom) starts = true;
        if (!starts)
        {
            _back = way == _way ? 0 : _back + Math.Abs(amount);
            if (_back >= Turn && Now == Use.Weapon) starts = true;
        }
        if (starts) (Now, _way, _sum, _back, _done) = (use, way, 0, 0, false);
        if (Now != Use.Weapon || _done) return false;
        _sum += way == _way ? Math.Abs(amount) : 0;
        return _done = !finger || _sum >= Touch;
    }
}
