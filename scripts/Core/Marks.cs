using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Lo que dice una marca. Los de Danger en adelante los elige el jugador en la rueda; los demás los decide el servidor.</summary>
public enum MarkKind : byte { Here, Enemy, Goal, Fallen, Gadget, Danger, Help, Attack, Coming }

/// <summary>Una marca tal como la recibe un equipo.</summary>
/// <param name="What">Cómo se llama lo señalado, o vacío.</param>
public readonly record struct TeamMark(int Author, MarkKind Kind, Vector2 Position, int Born, string What = "")
{
    public const int LifeTicks = 300;

    /// <summary>De 1, recién puesta, a 0.</summary>
    public float LifeAt(float tick) => Mathf.Clamp(1 - (tick - Born) / LifeTicks, 0, 1);
    public bool IsOver(float tick) => tick >= Born + LifeTicks;

    /// <summary>Lo que se escribe a su lado.</summary>
    public string Text => Kind switch
    {
        MarkKind.Enemy => "Enemigo",
        MarkKind.Goal => What == "" ? "Ve a esto" : $"Ve a esto: {What}",
        MarkKind.Fallen => $"{What} necesita ayuda",
        MarkKind.Gadget => What,
        MarkKind.Danger => "Peligro",
        MarkKind.Help => "Ayuda",
        MarkKind.Attack => "Atacad",
        MarkKind.Coming => "Voy",
        _ => "Aquí",
    };

    /// <summary>Si conviene que se oiga más.</summary>
    public bool IsUrgent => Kind is MarkKind.Enemy or MarkKind.Fallen or MarkKind.Danger or MarkKind.Help;
}

/// <summary>Algo que se puede señalar y que el jugador ya conoce.</summary>
public readonly record struct MarkSpot(Vector2 Position, float Reach, MarkKind Kind, string What = "");

/// <summary>Las reglas de las marcas, sin red ni pantalla.</summary>
public static class MarkRules
{
    /// <summary>Lo que se perdona al apuntar a un rival, además de lo que mide.</summary>
    public const float AimMargin = 28;
    /// <summary>Por debajo de esto un rival apenas se distingue: no cuenta como visto.</summary>
    public const float ClearEnough = 0.3f;

    /// <summary>A quien se veía 0,05 s antes también se le señala: en la pantalla aún no ha dado tiempo a perderlo.</summary>
    public const int GlimpseTicks = 3;

    /// <summary>Lo que se retrocede como mucho: lo mismo que con una bala, y lo que puede durar un toque.</summary>
    public const int MaxRewindTicks = ZombieBox.Netcode.ProjectileSystem.MaxRewindTicks + MarkGesture.HoldTicks;
    public static int Rewound(int seenTick, int now) => Math.Clamp(seenTick, now - MaxRewindTicks, now);

    /// <summary>
    /// Qué ha señalado un toque. De los rivales hay que pasar solo los que ve: si hay uno escondido, sale
    /// «aquí», igual que si no hubiera nadie.
    /// </summary>
    public static (MarkKind Kind, Vector2 Position, string What) Pointed(Vector2 at, IEnumerable<(Vector2 Position, float Radius)> seenRivals, IEnumerable<MarkSpot> spots)
    {
        var rivals = seenRivals.Where(r => r.Position.DistanceTo(at) <= r.Radius + AimMargin).ToList();
        if (rivals.Count > 0) return (MarkKind.Enemy, rivals.MinBy(r => r.Position.DistanceSquaredTo(at)).Position, "");
        var near = spots.Where(s => s.Position.DistanceTo(at) <= s.Reach).ToList();
        if (near.Count == 0) return (MarkKind.Here, at, "");
        // Un compañero caído, antes que lo que haya a su lado.
        MarkSpot spot = near.OrderBy(s => s.Kind == MarkKind.Fallen ? 0 : 1).ThenBy(s => s.Position.DistanceSquaredTo(at)).First();
        return (spot.Kind, spot.Position, spot.What);
    }

    /// <summary>
    /// Con qué ojos se señala: los suyos, los de sus compañeros y los de las cámaras del equipo. Cegado, solo
    /// los suyos y de cerca, igual que en su pantalla.
    /// </summary>
    public static List<Eyes> EyesFor(Eyes mine, IEnumerable<Eyes> mates, IEnumerable<Eyes> cameras)
    {
        var eyes = new List<Eyes> { mine };
        if (!mine.Blind) eyes.AddRange(mates.Concat(cameras));
        return eyes;
    }

    /// <summary>Si alguno de esos ojos lo ve de verdad, sin adelantarse a que asome.</summary>
    public static bool Sees(Sight sight, int tick, IEnumerable<Eyes> eyes, Vector2 at, float radius) => eyes.Any(e => sight.Clarity(tick, e, at, radius) > ClearEnough);

    /// <summary>Lo que un cliente puede pedir: un toque, sin decir qué es, o uno de los mensajes de la rueda.</summary>
    public static bool CanAsk(MarkKind kind) => kind == MarkKind.Here || kind is >= MarkKind.Danger and <= MarkKind.Coming;

    public static bool IsInside(Vector2 at, Rect2? map) => at.IsFinite() && (map ?? new Rect2(-8192, -8192, 16384, 16384)).HasPoint(at);

    /// <summary>
    /// Solo quien está vivo y tiene equipo. Un muerto mira con los ojos de otro, también de un rival en
    /// Último en pie: si pudiera marcar, contaría lo que los suyos no saben.
    /// </summary>
    public static bool CanMark(Player player) => player is { IsAlive: true, Team: not 0 };
}

/// <summary>Cuántas marcas puede poner alguien: tres cada cinco segundos.</summary>
public class MarkLimit
{
    public const int Most = 3, Ticks = 300;
    private readonly Queue<int> _last = new();

    /// <summary>Apunta una y dice si cabe. Las que no caben no cuentan.</summary>
    public bool Take(int tick)
    {
        while (_last.Count > 0 && tick - _last.Peek() >= Ticks) _last.Dequeue();
        if (_last.Count >= Most) return false;
        _last.Enqueue(tick);
        return true;
    }
}
