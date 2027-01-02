using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Cómo usa un bot las cegadoras: dónde tira la suya y cuándo se aparta de la de un rival.</summary>
public class BotFlashes
{
    /// <summary>Lo que tarda en reaccionar a una que ve venir: de 0,3 a 0,6 s, como una persona. A veces llega tarde.</summary>
    public const int FastestTicks = 18, SlowestTicks = 36;

    private readonly Random _rng;
    /// <summary>Cuándo se da cuenta de cada una de las que ha visto.</summary>
    private readonly Dictionary<Flash, int> _noticed = new();

    public BotFlashes(Random rng) => _rng = rng;

    /// <summary>
    /// A dónde tirarla para cegar a alguien que no ve pero sabe por dónde anda, por encima de lo que haya en medio,
    /// o null si no merece la pena: muy cerca o muy lejos, o si cae donde una pared lo protege.
    /// </summary>
    public static Vector2? Landing(VisibilityMap map, Vector2 from, Vector2 rival)
    {
        Vector2 offset = rival - from;
        if (offset.Length() is < 200 or > 700) return null;
        Vector2 landing = GadgetRules.Landing(map, from, offset.Angle(), offset.Length());
        return landing.DistanceTo(from) >= 120 && landing.DistanceTo(rival) <= Flash.Radius * 0.8f && map.LineOfSight(landing, rival) ? landing : null;
    }

    /// <summary>La cegadora de la que se está apartando, o null.</summary>
    /// <param name="seen">Las que sabe que existen y lo cegarían.</param>
    public Flash Dodging(int tick, IEnumerable<Flash> seen, Vector2 position, VisibilityMap map)
    {
        foreach (Flash old in _noticed.Keys.Where(f => tick > f.PopTick).ToList()) _noticed.Remove(old);
        foreach (Flash f in seen.Where(f => tick <= f.PopTick))
        {
            if (!_noticed.TryGetValue(f, out int at)) _noticed[f] = at = tick + _rng.Next(FastestTicks, SlowestTicks + 1);
            if (tick >= at && f.Position.DistanceTo(position) < Flash.Radius + 40 && map.LineOfSight(f.Position, position)) return f;
        }
        return null;
    }
}
