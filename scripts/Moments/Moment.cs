using Godot;
using System;
using System.Collections.Generic;

/// <summary>De parte de quién está lo que ha pasado, para quien juega. Se ve en el color y también en lo que dice.</summary>
public enum Side { Nobody, Ours, Theirs }

/// <summary>El dibujo de un aviso (ver MomentIcon).</summary>
public enum Sign { Cross, Flag, Zone, Tag, Crown, Wave, Star }

/// <summary>Algo que merece decirse en lo alto de la pantalla.</summary>
/// <param name="Weight">Lo que importa. Lo de más peso quita de en medio a lo demás; lo de igual o menos, espera.</param>
public readonly record struct Moment(int Weight, string Title, string Detail, Sign Sign, Side Side, string Sound, double Seconds)
{
    /// <summary>Lo que pasa a otros, lo de tu equipo o lo tuyo, y lo que da puntos.</summary>
    public const int Small = 1, Medium = 2, Great = 3;
}

/// <summary>
/// Qué ha cambiado en la partida, dicho para quien juega. Solo compara lo que el servidor ya ha replicado a todos, así
/// que no puede contar nada nuevo. Cuentas sueltas, sin nodos: las prueba MomentTest.
/// </summary>
public static class Moments
{
    /// <param name="holders">Quién lleva la bandera de cada equipo, antes y ahora.</param>
    /// <param name="returns">Segundos para que vuelva sola la que está en el suelo, antes y ahora.</param>
    /// <param name="name">El nombre de un jugador, por su número.</param>
    public static IEnumerable<Moment> Flags(int me, int team, (Vector2I Before, Vector2I Now) holders, (Vector2I Before, Vector2I Now) scores, (Vector2I Before, Vector2I Now) returns, Func<int, string> name)
    {
        if (team == 0) yield break;
        for (int i = 0; i < 2; i++)
        {
            bool ours = i == team - 1; // de quién es la bandera
            int before = holders.Before[i], now = holders.Now[i], other = 1 - i;
            if (before != 0 && now == 0 && scores.Now[other] > scores.Before[other])
            {
                string count = $"Vosotros {scores.Now[team - 1]}, rivales {scores.Now[2 - team]}";
                yield return ours ? new(Moment.Great, "Bandera perdida", $"{name(before)} la ha entregado. {count}", Sign.Flag, Side.Theirs, "flag_lost", 2.2)
                    : before == me ? new(Moment.Great, "¡Bandera entregada!", count, Sign.Flag, Side.Ours, "flag_scored", 2.4)
                    : new(Moment.Great, "¡Punto para tu equipo!", $"{name(before)} ha entregado la bandera. {count}", Sign.Flag, Side.Ours, "flag_scored", 2.2);
            }
            else if (now != 0 && now != before)
                yield return now == me ? new(Moment.Medium, "¡Tienes la bandera!", "Llévala a tu base", Sign.Flag, Side.Ours, "flag_taken", 1.8)
                    : ours ? new(Moment.Medium, "Os roban la bandera", $"La lleva {name(now)}", Sign.Flag, Side.Theirs, "flag_alarm", 1.8)
                    : new(Moment.Medium, $"{name(now)} tiene su bandera", "Ayúdale a volver", Sign.Flag, Side.Ours, "flag_taken", 1.6);
            else if (now == 0 && before == 0 && returns.Before[i] > 0 && returns.Now[i] == 0)
                yield return ours ? new(Moment.Small, "Bandera a salvo", "La vuestra ha vuelto a la base", Sign.Flag, Side.Ours, "zone_taken", 1.5)
                    : new(Moment.Small, "Su bandera vuelve a casa", "Hay que robarla otra vez", Sign.Flag, Side.Theirs, "zone_lost", 1.5);
        }
    }

    /// <param name="owners">De quién es cada zona, dos bits por zona.</param>
    /// <param name="mine">Si quien juega está en esa zona.</param>
    public static IEnumerable<Moment> Zones(int team, int before, int now, Func<int, bool> mine, IReadOnlyList<string> names)
    {
        if (team == 0) yield break;
        for (int z = 0; z < names.Count; z++)
        {
            int was = before >> z * 2 & 3, owner = now >> z * 2 & 3;
            if (owner == was || owner == 0) continue; // que quede libre ya se ve arriba, y enseguida será de alguien
            yield return owner != team ? new(Moment.Small, $"El rival toma la zona {names[z]}", "", Sign.Zone, Side.Theirs, "zone_lost", 1.4)
                : mine(z) ? new(Moment.Medium, $"¡Has tomado la zona {names[z]}!", "", Sign.Zone, Side.Ours, "zone_taken", 1.7)
                : new(Moment.Small, $"Zona {names[z]} vuestra", "", Sign.Zone, Side.Ours, "zone_taken", 1.4);
        }
    }

    public static Moment Wave(int wave, int kills) =>
        new(Moment.Great, $"Oleada {wave} superada", kills == 1 ? "1 baja tuya" : $"{kills} bajas tuyas", Sign.Wave, Side.Ours, "wave_done", 2.6);
}

/// <summary>Los avisos, de uno en uno: lo importante sale al momento y lo demás espera poco o no sale.</summary>
public class MomentQueue
{
    /// <summary>Lo mínimo que se ve uno si hay otro esperando, y lo que puede esperar: después ya es noticia vieja.</summary>
    private const double Least = 0.9, Stale = 2.5;
    private const int Room = 2;

    private readonly List<(Moment What, double Age)> _waiting = new();

    public Moment? Now { get; private set; }
    /// <summary>Segundos que lleva y que le quedan al de ahora.</summary>
    public double Age { get; private set; }
    public double Left { get; private set; }

    public void Clear()
    {
        _waiting.Clear();
        (Now, Left) = (null, 0);
    }

    /// <summary>True si sale ya.</summary>
    public bool Add(Moment what)
    {
        if (Now == null || what.Weight > Now.Value.Weight)
        {
            Show(what);
            return true;
        }
        _waiting.Add((what, 0));
        // Si no caben, sobra el de menos peso y, entre iguales, el más antiguo.
        if (_waiting.Count <= Room) return false;
        int least = 0;
        for (int i = 1; i < _waiting.Count; i++) if (_waiting[i].What.Weight < _waiting[least].What.Weight) least = i;
        _waiting.RemoveAt(least);
        return false;
    }

    private void Show(Moment what) => (Now, Age, Left) = (what, 0, what.Seconds);

    /// <summary>Pasa el tiempo. Devuelve el que acaba de salir, si sale alguno.</summary>
    public Moment? Step(double delta)
    {
        Age += delta;
        Left -= delta;
        for (int i = 0; i < _waiting.Count; i++) _waiting[i] = (_waiting[i].What, _waiting[i].Age + delta);
        _waiting.RemoveAll(w => w.Age > Stale);
        if (Left > 0 && (_waiting.Count == 0 || Age < Least)) return null;
        if (_waiting.Count == 0)
        {
            Now = null;
            return null;
        }
        int next = 0;
        for (int i = 1; i < _waiting.Count; i++) if (_waiting[i].What.Weight > _waiting[next].What.Weight) next = i;
        Moment what = _waiting[next].What;
        _waiting.RemoveAt(next);
        Show(what);
        return what;
    }
}
