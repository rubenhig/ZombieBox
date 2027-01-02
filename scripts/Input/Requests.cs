using System.Collections.Generic;

/// <summary>
/// Lo que se pide con un toque: cambiar de arma o recargar. Se apunta al llegar el aviso del teclado o de la rueda y
/// se da una sola vez. IsActionJustPressed solo vale en un tick y, al ajustar el reloj con el servidor, alguno no se
/// lee y otros se leen dos veces: el cambio se perdía o se deshacía.
/// </summary>
public class Requests
{
    /// <summary>Segundos que espera a que alguien lo recoja. Si estaba caído o en pausa, no se hace después.</summary>
    public const double Patience = 0.15;

    private readonly Dictionary<string, double> _asked = new();

    public void Ask(string what, double time) => _asked[what] = time;

    public bool Take(string what, double time) => _asked.Remove(what, out double asked) && time - asked <= Patience;
}
