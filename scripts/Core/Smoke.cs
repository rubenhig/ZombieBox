using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Una granada de humo, desde que se lanza hasta que se deshace la nube.</summary>
public class Smoke
{
    public const float Radius = 130;
    /// <summary>Lo que tarda en crecer, lo que dura entera y lo que tarda en deshacerse.</summary>
    public const int GrowTicks = 20, FullTicks = 480, VanishTicks = 45;

    /// <summary>De 0 a 63, al azar: solo para dibujarla distinta. Un número de orden diría cuántas se han gastado.</summary>
    public int Id;
    public int Owner;
    /// <summary>De dónde sale y cuándo. En un cliente, desde donde la ve.</summary>
    public Vector2 From;
    public int StartTick;
    /// <summary>Dónde cae, y el tick en que empieza a salir el humo.</summary>
    public Vector2 Position;
    public int PopTick;
    /// <summary>Cliente: el hueco del que ha salido, si aún no lo ha confirmado el servidor.</summary>
    public int Slot;
    public const int Never = int.MaxValue;
    /// <summary>El tick en que una cegadora empieza a deshacerla antes de tiempo.</summary>
    public int ClearedTick = Never;
    /// <summary>Cliente: la ha lanzado un compañero. De un rival no se dice nada.</summary>
    public bool IsMates;
    /// <summary>Servidor: quién sabe que existe.</summary>
    public readonly HashSet<int> KnownBy = new();
    /// <summary>Servidor: le ha tapado la vista a alguien.</summary>
    public bool HasCut;
    /// <summary>Cliente: ya ha sonado al abrirse.</summary>
    public bool HasPopped;

    /// <summary>Lo que mide la nube en un tick. Es lo que tapa y también lo que se dibuja.</summary>
    public float RadiusAt(float tick) => Mathf.Min(RadiusAfter(tick - PopTick), tick < ClearedTick ? Radius : RadiusAfter(ClearedAge(tick)));
    /// <summary>La edad que aparenta desde que la deshace una cegadora.</summary>
    private float ClearedAge(float tick) => tick < ClearedTick ? 0 : GrowTicks + FullTicks + tick - ClearedTick;

    /// <param name="age">Ticks desde que se abrió.</param>
    public static float RadiusAfter(float age)
    {
        if (age <= 0 || age >= GrowTicks + FullTicks + VanishTicks) return 0;
        if (age < GrowTicks) return Radius * (1 - Mathf.Pow(1 - age / GrowTicks, 2));
        return Radius * (1 - Mathf.Pow(Faded(age), 2));
    }

    /// <summary>De 0 a 1, cuánto lleva de crecer y de deshacerse. Para dibujarla.</summary>
    public float GrownAt(float tick) => Mathf.Clamp((tick - PopTick) / GrowTicks, 0, 1);
    public float FadedAt(float tick) => Mathf.Max(Faded(tick - PopTick), Faded(ClearedAge(tick)));
    private static float Faded(float age) => Mathf.Clamp((age - GrowTicks - FullTicks) / VanishTicks, 0, 1);

    /// <summary>Es de una ronda anterior. El último tick de una es el mismo en que empieza la siguiente, y lo de ese tick es de la vieja.</summary>
    public bool IsBefore(int roundStart) => PopTick - GadgetRules.FlightTicks <= roundStart;
    public bool IsOver(float tick) => tick >= PopTick + GrowTicks + FullTicks + VanishTicks || ClearedTick != Never && tick >= ClearedTick + VanishTicks;

    /// <summary>Dónde va la granada en un tick del vuelo.</summary>
    public Vector2 InFlight(float tick) => From.Lerp(Position, ProgressAt(tick));
    /// <summary>De 0 a 1, cuánto lleva de vuelo.</summary>
    public float ProgressAt(float tick) => Mathf.Clamp((tick - StartTick) / Mathf.Max(1, PopTick - StartTick), 0, 1);

    /// <summary>
    /// Lo que se le cuenta a alguien, y desde dónde la ve él. Si ya se está deshaciendo, va en el mismo mensaje: en
    /// otro, podría llegar antes un snapshot y su humo taparía a alguien a quien el servidor ya ve.
    /// </summary>
    /// <param name="mates">Es de un compañero del que sabe todo.</param>
    public void Write(BinaryWriter w, int to, Vector2 from, int start, bool mates = false)
    {
        w.Write((ushort)Id);
        w.Write((short)Position.X);
        w.Write((short)Position.Y);
        w.Write(PopTick);
        w.Write(ClearedTick);
        w.Write((short)from.X);
        w.Write((short)from.Y);
        w.Write(start);
        w.Write((byte)(Owner == to ? 2 : mates ? 1 : 0));
    }

    public static Smoke Read(BinaryReader r, int me)
    {
        var smoke = new Smoke
        {
            Id = r.ReadUInt16(), Position = new Vector2(r.ReadInt16(), r.ReadInt16()), PopTick = r.ReadInt32(), ClearedTick = r.ReadInt32(),
            From = new Vector2(r.ReadInt16(), r.ReadInt16()), StartTick = r.ReadInt32(),
        };
        byte side = r.ReadByte();
        (smoke.Owner, smoke.IsMates) = (side == 2 ? me : 0, side == 1);
        return smoke;
    }

    /// <summary>Si la línea entre dos sitios toca la nube.</summary>
    public bool Touches(float tick, Vector2 a, Vector2 b)
    {
        float radius = RadiusAt(tick);
        return radius > 0 && Closest(Position, a, b).DistanceSquaredTo(Position) < radius * radius;
    }

    /// <summary>Como Geometry2D.GetClosestPointToSegment, sin pasar por el motor: se pregunta cientos de veces por frame.</summary>
    public static Vector2 Closest(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 way = b - a;
        float length = way.LengthSquared(), share = length < 1e-20f ? 0 : way.Dot(point - a) / length;
        return share <= 0 ? a : share >= 1 ? b : a + way * share;
    }

    /// <summary>
    /// Por dónde la ve alguien: lo más cercano y los dos lados, justo por fuera, que es donde ella misma no
    /// lo tapa. Desde dentro, donde está él.
    /// </summary>
    public IEnumerable<Vector2> Outline(float tick, Vector2 from)
    {
        float radius = RadiusAt(tick) + 3, distance = from.DistanceTo(Position);
        if (distance <= radius) return new[] { from };
        float toward = (from - Position).Angle(), side = Mathf.Acos(radius / distance);
        return new[] { 0, -side, side }.Select(turn => Position + Vector2.FromAngle(toward + turn) * radius);
    }
}

/// <summary>
/// El humo de la partida. Regla: si la línea entre dos personas toca humo, solo se ven a menos de
/// Near, y los dos por igual. Es geometría pura, la misma en servidor y cliente.
/// </summary>
public class SmokeField
{
    public const float Near = 80;
    /// <summary>En los últimos píxeles antes de Near se va perdiendo. Solo al dibujar.</summary>
    private const float Fade = 12;

    private readonly List<Smoke> _all = new();
    public IReadOnlyList<Smoke> All => _all;

    public void Add(Smoke smoke) => _all.Add(smoke);
    public void Remove(System.Predicate<Smoke> which) => _all.RemoveAll(which);

    /// <summary>El humo que corta esa línea, aunque estén cerca, o null.</summary>
    public Smoke Between(float tick, Vector2 a, Vector2 b)
    {
        foreach (Smoke s in _all) if (s.Touches(tick, a, b)) return s;
        return null;
    }

    /// <summary>Si el humo les deja verse.</summary>
    public bool IsClear(float tick, Vector2 a, Vector2 b) => a.DistanceTo(b) < Near || Between(tick, a, b) == null;

    /// <summary>De 0 a 1, para dibujar. Es 0 justo donde IsClear dice que no.</summary>
    public float Clarity(float tick, Vector2 a, Vector2 b) => Between(tick, a, b) == null ? 1 : Mathf.Clamp((Near - a.DistanceTo(b)) / Fade, 0, 1);
}
