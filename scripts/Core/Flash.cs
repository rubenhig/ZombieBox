using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Una cegadora, desde que se lanza hasta que estalla. Todo va en ticks anunciados: cada uno la ve caer y
/// estallar en el tick que lleva su propio personaje, así que girarse a tiempo en pantalla es girarse a tiempo.
/// </summary>
public class Flash
{
    public const float Radius = 350;
    /// <summary>Lo que tarda en estallar una vez en el suelo, lo que ciega y cuánto hacia atrás cuenta haberla mirado.</summary>
    public const int FuseTicks = 30, BlindTicks = 72, LookBackTicks = 12;
    /// <summary>Ticks desde que se lanza hasta que estalla.</summary>
    public const int TotalTicks = GadgetRules.FlightTicks + FuseTicks;

    public int Owner;
    /// <summary>Servidor: el equipo de quien la lanzó, que puede haberse ido cuando estalle. 0 si no hay equipos.</summary>
    public int Team;
    /// <summary>Cliente: es mía o de un compañero. Las de los compañeros no ciegan.</summary>
    public bool IsMine, IsMates;
    /// <summary>Cliente: solo se ha contado el final de la caída.</summary>
    public bool Drops;
    public Vector2 From, Position;
    public int StartTick, PopTick;
    public int LandTick => PopTick - FuseTicks;
    /// <summary>Servidor: quién sabe que existe.</summary>
    public readonly HashSet<int> KnownBy = new();
    public bool HasLanded, HasPopped;
    /// <summary>Cliente: el hueco del que ha salido, si aún no lo ha confirmado el servidor.</summary>
    public int Slot;

    /// <summary>Es de una ronda anterior (ver Smoke.IsBefore).</summary>
    public bool IsBefore(int roundStart) => PopTick - TotalTicks <= roundStart;

    /// <summary>No ciega a los compañeros de quien la lanzó. A él, sí.</summary>
    public bool Spares(int id, int team) => id != Owner && Team != 0 && team == Team;

    public Vector2 InFlight(float tick) => From.Lerp(Position, ProgressAt(tick));
    /// <summary>De 0 a 1, cuánto lleva de vuelo.</summary>
    public float ProgressAt(float tick) => Mathf.Clamp((tick - StartTick) / Mathf.Max(1, LandTick - StartTick), 0, 1);

    /// <summary>Los humos en los que estalla: los deshace y no ciega. Se sabe desde que cae, porque todo está anunciado.</summary>
    public IEnumerable<Smoke> Drowning(SmokeField smokes) => smokes.All.Where(s => s.RadiusAt(PopTick) > Position.DistanceTo(s.Position));

    /// <summary>
    /// Si ciega a alguien: está a su alcance, nada la tapa cuando estalla y la ha tenido en la mitad de delante en
    /// algún momento de los últimos 200 ms. No basta con mirar el instante: un programa se giraría justo entonces.
    /// </summary>
    public bool Blinds(Sight sight, EyesTrail trail)
    {
        if (trail == null || !trail.TryGet(PopTick, out Eyes now) || now.Position.DistanceTo(Position) > Radius) return false;
        if (Drowning(sight.Smokes).Any() || !sight.IsOpen(PopTick, now.Position, Position, 0)) return false;
        for (int tick = PopTick - LookBackTicks; tick <= PopTick; tick++)
            if (trail.TryGet(tick, out Eyes then) && then.IsInFront(Position)) return true;
        return false;
    }
}

/// <summary>Dónde estaba y hacia dónde miraba alguien en los últimos ticks.</summary>
public class EyesTrail
{
    private readonly CircularBuffer<Eyes> _past = new(32);
    public void Record(int tick, Vector2 position, float facing) => _past.Add((uint)tick, new Eyes(position, facing));
    public bool TryGet(int tick, out Eyes eyes)
    {
        eyes = default;
        return tick >= 0 && _past.TryGet((uint)tick, out eyes);
    }
}

/// <summary>Quién está cegado y hasta cuándo. En el servidor manda; en el cliente es lo que él cuenta, más lo que uno mismo prevé.</summary>
public class BlindField
{
    /// <summary>Hasta dónde ve un cegado: lo que se nota siempre, que es más de lo que mata la escopeta de un disparo.</summary>
    public static float Near => GameSettings.Current.VisionNear;
    /// <summary>En los últimos píxeles antes de Near se va perdiendo. Solo al dibujar.</summary>
    private const float Fade = 12;
    /// <summary>Lo que tarda la pantalla en oscurecerse y en aclararse después. Solo al dibujar: al acabar ya se ve todo.</summary>
    private const float DarkenTicks = 4, RecoverTicks = 24;

    private readonly Dictionary<int, (int From, int Until)> _all = new();

    public void Set(int id, int from, int until)
    {
        // Dos seguidas se suman: cuenta la que acabe más tarde.
        if (_all.TryGetValue(id, out var now) && now.Until >= from) (from, until) = (Mathf.Min(from, now.From), Mathf.Max(until, now.Until));
        _all[id] = (from, until);
    }

    /// <summary>Cliente: en ese tick el servidor dice que no lo está. Lo previsto que aún no ha llegado se mantiene.</summary>
    public void Deny(int id, int tick)
    {
        if (_all.TryGetValue(id, out var now) && now.Until > tick && tick >= now.Until - Flash.BlindTicks) _all.Remove(id);
    }

    public bool IsBlind(int id, float tick) => _all.TryGetValue(id, out var b) && tick >= b.From && tick < b.Until;
    public int Left(int id, int tick) => IsBlind(id, tick) ? _all[id].Until - tick : 0;
    public IEnumerable<int> Blinded(float tick) => _all.Where(b => tick >= b.Value.From && tick < b.Value.Until).Select(b => b.Key);

    /// <summary>De 0 a 1, lo oscura que se ve su pantalla.</summary>
    public float Strength(int id, float tick) => !_all.TryGetValue(id, out var b) ? 0
        : Mathf.Min(Mathf.Clamp((tick - b.From) / DarkenTicks, 0, 1), 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp((tick - b.Until) / RecoverTicks, 0, 1)));

    /// <summary>Si un cegado ve algo a esa distancia. Es exacto: no se adelanta nada.</summary>
    public static bool Reaches(Vector2 eyes, Vector2 target) => eyes.DistanceTo(target) <= Near;
    /// <summary>De 0 a 1, para dibujar. Es 0 justo donde Reaches dice que no.</summary>
    public static float Clarity(Vector2 eyes, Vector2 target) => Mathf.Clamp((Near - eyes.DistanceTo(target)) / Fade, 0, 1);

    public void Forget(float tick)
    {
        foreach (int id in _all.Where(b => tick > b.Value.Until + RecoverTicks).Select(b => b.Key).ToList()) _all.Remove(id);
    }
    public void Clear() => _all.Clear();
}
