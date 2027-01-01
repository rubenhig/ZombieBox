using Godot;
using System;
using System.Collections.Generic;

/// <summary>Los tiempos de un aparato, para saber cuándo vuelve.</summary>
/// <param name="EffectTicks">Desde que se lanza hasta que deja de hacer algo.</param>
/// <param name="Seconds">Lo que tarda en volver desde entonces, en los modos en que se reaparece. Un modo puede poner otro.</param>
public readonly record struct GadgetTiming(int EffectTicks, int Seconds)
{
    private static readonly Dictionary<Gadget, GadgetTiming> All = new()
    {
        [Gadget.Smoke] = new(GadgetRules.FlightTicks + Smoke.GrowTicks + Smoke.FullTicks + Smoke.VanishTicks, 30),
        [Gadget.Flash] = new(Flash.TotalTicks + Flash.BlindTicks, 30),
        [Gadget.Camera] = new(GadgetRules.FlightTicks + SpyCamera.LifeTicks, 40),
    };

    public static GadgetTiming Of(Gadget gadget) => All.TryGetValue(gadget, out GadgetTiming timing) ? timing : new(0, 30);
}

/// <summary>
/// La espera es del hueco: no la salta morir, cambiar de aparato ni salir y volver. Aquí, cómo se conserva.
/// Cuánto dura lo dice cada modo (ver GameMode.BackAt).
/// </summary>
public readonly partial record struct GadgetSlots
{
    /// <summary>No vuelve con el tiempo, sino con la siguiente ronda u oleada.</summary>
    public const int NextTurn = int.MaxValue;

    /// <summary>Tick en que vuelve cada hueco, o 0 si no espera nada.</summary>
    public int FirstBack { get; init; }
    public int SecondBack { get; init; }
    public int Back(int slot) => slot == 1 ? FirstBack : slot == 2 ? SecondBack : 0;

    /// <summary>Gasta uno.</summary>
    /// <param name="back">Tick en que volverá.</param>
    public GadgetSlots Spend(int slot, int back) => slot == 1 ? Spend(1) with { FirstBack = back } : Spend(2) with { SecondBack = back };

    /// <summary>Todo gastado, para quien no se sabe si acaba de usarlos.</summary>
    public GadgetSlots Spent(Func<Gadget, int> back) => this with
    {
        FirstLeft = 0, FirstBack = First == Gadget.None ? 0 : back(First), SecondLeft = 0, SecondBack = Second == Gadget.None ? 0 : back(Second),
    };

    /// <summary>Rellena los huecos a los que ya les toca.</summary>
    public GadgetSlots Refill(int tick, int uses)
    {
        GadgetSlots slots = this;
        if (FirstBack != 0 && tick >= FirstBack) slots = slots with { FirstLeft = First == Gadget.None ? 0 : uses, FirstBack = 0 };
        if (SecondBack != 0 && tick >= SecondBack) slots = slots with { SecondLeft = Second == Gadget.None ? 0 : uses, SecondBack = 0 };
        return slots;
    }

    /// <summary>
    /// Pasa a llevar otros, sin perder ninguna espera. Cada hueco se queda con la suya, salvo que un aparato
    /// cambie de hueco: entonces se la lleva, o bastaría con cruzarlos para tenerlo otra vez.
    /// </summary>
    public GadgetSlots Change(GadgetSlots full)
    {
        bool crossed = full.First != Gadget.None && full.First == Second || full.Second != Gadget.None && full.Second == First;
        GadgetSlots old = crossed ? new(Second, SecondLeft, First, FirstLeft) { FirstBack = SecondBack, SecondBack = FirstBack } : this;
        return full with
        {
            FirstLeft = old.FirstBack == 0 ? full.FirstLeft : Math.Min(old.FirstLeft, full.FirstLeft), FirstBack = old.FirstBack,
            SecondLeft = old.SecondBack == 0 ? full.SecondLeft : Math.Min(old.SecondLeft, full.SecondLeft), SecondBack = old.SecondBack,
        };
    }

    /// <summary>Su efecto ha acabado antes de tiempo (una cámara rota): la espera empieza ya.</summary>
    /// <param name="back">Tick en que volvería si el efecto acabara ahora.</param>
    public GadgetSlots EndEffect(Gadget gadget, int back)
    {
        if (gadget != Gadget.None && First == gadget && FirstBack != NextTurn) return this with { FirstBack = Math.Min(FirstBack, back) };
        if (gadget != Gadget.None && Second == gadget && SecondBack != NextTurn) return this with { SecondBack = Math.Min(SecondBack, back) };
        return this;
    }

    /// <summary>Lo que se lee bajo el icono mientras falta: «18 s», o lo que diga el modo.</summary>
    public string WaitText(int slot, int tick, string nextTurn) =>
        Left(slot) > 0 || Back(slot) == 0 ? "" : Back(slot) == NextTurn ? nextTurn : $"{Math.Max(1, Mathf.CeilToInt((Back(slot) - tick) / 60f))} s";
}

/// <summary>Servidor: lo que llevaba quien se ha ido, por si vuelve en la misma partida.</summary>
public class GadgetPockets
{
    private readonly Dictionary<string, GadgetSlots> _left = new();

    /// <summary>Otra partida, ronda u oleada: todos empiezan con todo.</summary>
    public void Clear() => _left.Clear();

    /// <param name="account">Su cuenta, o null si juega sin ella.</param>
    public void Leave(string account, GadgetSlots slots)
    {
        if (account != null) _left[account] = slots;
    }

    /// <summary>
    /// Con qué entra. Sin cuenta no se sabe si es alguien que acaba de gastarlos y ha vuelto: si la partida
    /// ya ha empezado, espera como si los hubiera usado.
    /// </summary>
    public GadgetSlots Enter(string account, GadgetSlots full, bool started, Func<Gadget, int> back)
    {
        if (account != null && _left.Remove(account, out GadgetSlots kept)) return kept.Change(full);
        return started && account == null ? full.Spent(back) : full;
    }
}
