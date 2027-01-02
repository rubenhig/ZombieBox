/// <summary>
/// Apuntar con el otro botón del ratón o con su tecla, manteniendo o alternando. Ese botón también cancela un
/// aparato o una marca: la pulsación con que se cancela no apunta después, hay que soltarlo y volver a pulsar.
/// </summary>
public class AimGesture
{
    private bool _on, _wanted, _button, _spent;

    /// <summary>Esta pulsación del botón es para cancelar lo que haya a medias. La que ya venía de apuntar, no.</summary>
    public bool Cancels => _button && _spent;

    /// <param name="button">El botón del ratón.</param>
    /// <param name="busy">Tiene un aparato en la mano o está marcando.</param>
    /// <param name="overPanel">El ratón está sobre un panel: el clic es para él.</param>
    /// <param name="toggles">Una pulsación empieza y otra lo deja.</param>
    /// <returns>Si quiere apuntar.</returns>
    public bool Read(bool button, bool key, bool busy, bool overPanel, bool toggles)
    {
        if (!button) _spent = false;
        else if (!_button && (busy || overPanel)) _spent = true;
        _button = button;

        bool wanted = key || button && !_spent;
        if (!toggles) _on = wanted;
        else if (wanted && !_wanted && !busy) _on = !_on;
        _wanted = wanted;
        return _on;
    }

    /// <summary>Ha caído: que no reaparezca apuntando.</summary>
    public void Clear() => _on = false;
}
