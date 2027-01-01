using Godot;
using System;
using System.Collections.Generic;

/// <summary>Aparatos: lo que se lleva además de las armas. Los números del 1 al 4 eran los objetos de antes y no se reutilizan.</summary>
public enum Gadget { None, Smoke = 5, Doll = 8 }

/// <summary>Lo que hay que saber de cada aparato para elegirlo.</summary>
public static class GadgetInfo
{
    /// <summary>Todos los que se pueden elegir de casa. Los que hay en cada modo los dice su GameMode; el muñeco es solo de Zombies.</summary>
    public static readonly Gadget[] All = { Gadget.Smoke };

    public static string Title(Gadget gadget) => gadget switch { Gadget.Smoke => "Humo", Gadget.Doll => "Muñeco", _ => "" };
    public static string Description(Gadget gadget) => gadget switch
    {
        Gadget.Smoke => "Corta la vista 8 segundos, pero no las balas",
        Gadget.Doll => "Su música atrae a los zombies 5 segundos y luego explota",
        _ => "",
    };
    /// <summary>Lo que ocupa donde cae, para enseñarlo al apuntar.</summary>
    public static float Radius(Gadget gadget) => gadget == Gadget.Doll ? Doll.Radius : Smoke.Radius;
}

/// <summary>Los dos huecos de un jugador y cuántos usos le quedan en cada uno. Viaja como un solo número.</summary>
public readonly record struct GadgetSlots(Gadget First, int FirstLeft, Gadget Second, int SecondLeft)
{
    /// <summary>Por ahora solo hay uno: el segundo hueco va vacío.</summary>
    public static readonly GadgetSlots Default = Full(Gadget.Smoke, Gadget.None);

    public static GadgetSlots Full(Gadget first, Gadget second, int uses = 1) => new(first, first == Gadget.None ? 0 : uses, second, second == Gadget.None ? 0 : uses);
    /// <summary>Lo elegido, adaptado a los aparatos de un modo: lo que allí no hay se cambia por el primero libre.</summary>
    public GadgetSlots Fit(Gadget[] available, int uses)
    {
        Gadget Or(Gadget chosen, Gadget other) => Array.IndexOf(available, chosen) >= 0 ? chosen : Array.Find(available, g => g != other);
        Gadget first = Or(First, Second);
        return Full(first, Or(Second, first), uses);
    }

    /// <param name="slot">1 o 2, como las teclas.</param>
    public Gadget this[int slot] => slot == 1 ? First : slot == 2 ? Second : Gadget.None;
    public int Left(int slot) => slot == 1 ? FirstLeft : slot == 2 ? SecondLeft : 0;
    public GadgetSlots Spend(int slot) => slot == 1 ? this with { FirstLeft = FirstLeft - 1 } : this with { SecondLeft = SecondLeft - 1 };

    public int Pack() => (int)First | FirstLeft << 4 | (int)Second << 8 | SecondLeft << 12;
    public static GadgetSlots Unpack(int packed) => new((Gadget)(packed & 15), packed >> 4 & 15, (Gadget)(packed >> 8 & 15), packed >> 12 & 15);

    /// <summary>Si se puede llevar a una partida. Lo comprueba el servidor: lo elige cada cliente.</summary>
    public bool IsValid => First != Second && IsKnown(First) && IsKnown(Second);
    private static bool IsKnown(Gadget gadget) => gadget == Gadget.None || Array.IndexOf(GadgetInfo.All, gadget) >= 0;
}

/// <summary>Dónde cae lo que se lanza. Igual en el servidor, que decide, y en el cliente, que lo enseña antes.</summary>
public static class GadgetRules
{
    /// <summary>Lo más lejos que se lanza.</summary>
    public const float MaxReach = 450;
    /// <summary>Ticks desde que se suelta hasta que hace algo. Da tiempo a que el aviso llegue a todos antes.</summary>
    public const int FlightTicks = 30;
    private const float WallMargin = 24;

    /// <summary>Hacia el cursor, sin pasar del alcance ni de la primera pared. En píxeles enteros, que es como viaja.</summary>
    public static Vector2 Landing(VisibilityMap map, Vector2 from, float aim, float distance)
    {
        Vector2 forward = Vector2.FromAngle(aim);
        float reach = Mathf.Clamp(distance, 0, MaxReach);
        return (from + forward * Mathf.Clamp(map.FreeDistance(from, forward * (reach + WallMargin)) - WallMargin, 0, reach)).Round();
    }
}
