using Godot;
using System;
using System.Collections.Generic;

/// <summary>Aparatos: lo que se lleva además de las armas. Los números del 1 al 4 eran los objetos de antes y no se reutilizan.</summary>
public enum Gadget { None, Smoke = 5, Flash = 6, Camera = 7, Doll = 8 }

/// <summary>Lo que hay que saber de cada aparato para elegirlo.</summary>
public static class GadgetInfo
{
    /// <summary>Los que se pueden elegir en «Personalizar». Los que hay en cada modo los dice su GameMode; el muñeco es solo de Zombies.</summary>
    public static readonly Gadget[] All = { Gadget.Smoke, Gadget.Flash, Gadget.Camera };

    public static string Title(Gadget gadget) => gadget switch { Gadget.Smoke => "Humo", Gadget.Flash => "Cegadora", Gadget.Camera => "Cámara", Gadget.Doll => "Muñeco", _ => "" };
    public static string Description(Gadget gadget) => gadget switch
    {
        Gadget.Smoke => "Corta la vista 8 segundos, pero no las balas",
        Gadget.Flash => "Quien la tenga delante solo ve lo que tiene al lado durante un momento. Dale la espalda",
        Gadget.Camera => "Vigila un sitio 40 segundos: ves a quien pase cerca",
        Gadget.Doll => "Su música atrae a los zombies 5 segundos y luego explota",
        _ => "",
    };
    /// <summary>Lo que ocupa o a lo que afecta, para enseñarlo al apuntar.</summary>
    public static float Radius(Gadget gadget) => gadget switch { Gadget.Flash => Flash.Radius, Gadget.Camera => SpyCamera.Range, Gadget.Doll => Doll.Radius, _ => Smoke.Radius };
}

/// <summary>Los dos huecos de un jugador y cuántos usos le quedan en cada uno. Viaja como un solo número.</summary>
public readonly partial record struct GadgetSlots(Gadget First, int FirstLeft, Gadget Second, int SecondLeft)
{
    public static readonly GadgetSlots Default = Full(Gadget.Smoke, Gadget.Flash);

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

    public bool Has(Gadget gadget) => First == gadget || Second == gadget;

    /// <summary>Si se puede elegir: dos distintos de los que hay. Lo comprueba el servidor, que no se fía de cada cliente.</summary>
    public bool IsValid => First != Second && Array.IndexOf(GadgetInfo.All, First) >= 0 && Array.IndexOf(GadgetInfo.All, Second) >= 0;

    /// <summary>Elige otro: sustituye al que se eligió hace más tiempo. Si ya lo lleva, cambian de tecla.</summary>
    public GadgetSlots Pick(Gadget gadget) => Full(Second, Has(gadget) ? First : gadget);
}

/// <summary>Dónde cae lo que se lanza. Igual en el servidor, que decide, y en el cliente, que lo enseña antes.</summary>
public static class GadgetRules
{
    /// <summary>Lo más lejos que se lanza.</summary>
    public const float MaxReach = 450;
    /// <summary>Ticks desde que se suelta hasta que hace algo. Da tiempo a que el aviso llegue a todos antes.</summary>
    public const int FlightTicks = 30;
    private const float WallMargin = 24;

    /// <summary>Lo que ve caer quien no sabe de dónde sale, y desde qué distancia.</summary>
    public const int FallTicks = 12;
    private const float FallDistance = 150;
    /// <summary>El final de un vuelo de mentira: misma dirección, pero lo mismo de largo venga de donde venga.</summary>
    public static Vector2 Falling(Vector2 from, Vector2 to, float ticksLeft) => (to + (from - to).Normalized() * FallDistance * Mathf.Clamp(ticksLeft / FallTicks, 0, 1)).Round();

    /// <summary>Hacia el cursor, sin pasar del alcance ni de la primera pared. En píxeles enteros, que es como viaja.</summary>
    public static Vector2 Landing(VisibilityMap map, Vector2 from, float aim, float distance)
    {
        Vector2 forward = Vector2.FromAngle(aim);
        float reach = Mathf.Clamp(distance, 0, MaxReach);
        return (from + forward * Mathf.Clamp(map.FreeDistance(from, forward * (reach + WallMargin)) - WallMargin, 0, reach)).Round();
    }
}
