using Godot;
using System.Collections.Generic;

/// <summary>Una cámara, desde que se lanza hasta que se apaga del todo.</summary>
public class SpyCamera
{
    /// <summary>Hasta dónde ve, y desde dónde la oyen los rivales.</summary>
    public const float Range = 320, BeepRange = 220;
    /// <summary>Lo que dura, lo que la apaga una cegadora y cada cuánto pita.</summary>
    public const int LifeTicks = 2400, BlindTicks = 300, BeepTicks = 75;
    /// <summary>A qué distancia le da una bala.</summary>
    public const float Size = 18;

    public int Id;
    /// <summary>En un cliente, 0 si es de un rival: no se sabe de cuál.</summary>
    public int Owner;
    public Vector2 From, Position;
    /// <summary>Cuándo sale de la mano, cuándo cae y empieza a ver, y cuándo deja de existir.</summary>
    public int StartTick, OnTick, EndTick = int.MaxValue;
    /// <summary>Hasta cuándo está cegada.</summary>
    public int BlindUntil;
    /// <summary>Cliente: el hueco del que ha salido, si aún no lo ha confirmado el servidor.</summary>
    public int Slot;
    /// <summary>La han roto: no se ha acabado sola.</summary>
    public bool Broken;
    /// <summary>Servidor: lo último que se ha contado de ella a cada uno.</summary>
    public readonly Dictionary<int, CameraNews> Told = new();

    public bool IsOver(float tick) => tick >= EndTick;
    public bool IsOn(float tick) => tick >= OnTick && tick >= BlindUntil && !IsOver(tick);
    /// <summary>Le toca pitar. Cada una a su ritmo.</summary>
    public bool BeepsAt(int tick) => IsOn(tick) && (tick - OnTick) % BeepTicks == 0;

    /// <summary>De 0 a 1, cuánto lleva de vuelo.</summary>
    public float ProgressAt(float tick) => Mathf.Clamp((tick - StartTick) / Mathf.Max(1, OnTick - StartTick), 0, 1);
    public Vector2 InFlight(float tick) => From.Lerp(Position, ProgressAt(tick));

    /// <summary>Por dónde mira: en redondo. Lo que ve lo dice Sight, como con las personas.</summary>
    public Eyes Eyes => EyesAt(Position);
    public static Eyes EyesAt(Vector2 position) => new(position, 0, Range) { IsCamera = true };
}

/// <summary>Lo que sabe alguien de una cámara. De la de un rival, ni de quién es ni cuándo se acaba.</summary>
public readonly record struct CameraNews(int Owner, int EndTick, int BlindUntil, bool Broken)
{
    /// <summary>Era de los míos y ya no lo es: que la olvide.</summary>
    public static readonly CameraNews Forget = new(0, 0, 0, false);
    public static CameraNews ForSide(SpyCamera c) => new(c.Owner, c.EndTick, c.BlindUntil, c.Broken);
    public static CameraNews ForRival(SpyCamera c, int tick) => new(0, c.IsOver(tick) ? c.EndTick : int.MaxValue, c.BlindUntil, c.Broken);
}

/// <summary>Las cámaras de la partida: una por jugador. Solo reglas, sin dibujo ni red.</summary>
public class CameraField
{
    private readonly List<SpyCamera> _all = new();
    private readonly System.Random _random = new();
    public IReadOnlyList<SpyCamera> All => _all;
    /// <summary>El equipo de alguien, o 0 si va por libre o ya no está.</summary>
    public System.Func<int, int> TeamOf { get; set; } = _ => 0;

    /// <summary>Las de cada uno y los suyos en un tick. Se preguntan muchas veces, y entre medias no cambian.</summary>
    private readonly Dictionary<int, List<SpyCamera>> _sides = new();
    private readonly Dictionary<int, int> _teams = new();
    private float _sidesTick;

    private List<SpyCamera> SideOf(int player, float tick)
    {
        if (tick != _sidesTick) OwnersChanged();
        _sidesTick = tick;
        if (_sides.TryGetValue(player, out List<SpyCamera> side)) return side;
        int team = Team(player);
        return _sides[player] = _all.FindAll(c => c.Owner != 0 && (c.Owner == player || team != 0 && Team(c.Owner) == team));
    }

    private int Team(int id) => _teams.TryGetValue(id, out int team) ? team : _teams[id] = TeamOf(id);

    /// <summary>Ha cambiado de quién es alguna.</summary>
    public void OwnersChanged()
    {
        _sides.Clear();
        _teams.Clear();
    }

    public void Add(SpyCamera camera)
    {
        _all.Add(camera);
        OwnersChanged();
    }
    public SpyCamera Find(int id) => _all.Find(c => c.Id == id);
    public void Remove(System.Predicate<SpyCamera> which)
    {
        if (_all.RemoveAll(which) > 0) OwnersChanged();
    }

    /// <summary>Si una es suya o de los suyos.</summary>
    public bool IsSide(int player, SpyCamera camera, float tick) => SideOf(player, tick).Contains(camera);

    /// <summary>Un número al azar que no esté en uso. Seguidos dirían a los rivales cuántas se han puesto.</summary>
    private int NewId()
    {
        int id;
        do id = _random.Next(1, ushort.MaxValue + 1); while (Find(id) != null);
        return id;
    }

    /// <summary>Servidor: pone una y apaga la que tuviera antes.</summary>
    public SpyCamera Throw(int owner, Vector2 from, Vector2 to, int startTick, int tick)
    {
        EndOf(owner, tick);
        int on = tick + GadgetRules.FlightTicks;
        var camera = new SpyCamera { Id = NewId(), Owner = owner, From = from.Round(), Position = to, StartTick = startTick, OnTick = on, EndTick = on + SpyCamera.LifeTicks };
        Add(camera);
        return camera;
    }

    /// <summary>Apaga para siempre las de alguien.</summary>
    public void EndOf(int owner, int tick)
    {
        foreach (SpyCamera c in _all) if (c.Owner == owner && !c.IsOver(tick)) c.EndTick = tick;
    }

    /// <summary>Las encendidas de alguien y de los suyos: lo que ven ellas lo sabe él.</summary>
    public IEnumerable<SpyCamera> Of(int player, float tick)
    {
        foreach (SpyCamera c in SideOf(player, tick)) if (c.IsOn(tick)) yield return c;
    }

    /// <summary>Un trozo del camino de una bala: rompe las de los rivales que toque. En el aire, no.</summary>
    public List<SpyCamera> Shoot(int shooter, Vector2 from, Vector2 to, int tick) =>
        Break(tick, c => Geometry2D.GetClosestPointToSegment(c.Position, from, to).DistanceTo(c.Position) <= SpyCamera.Size && !IsSide(shooter, c, tick));

    /// <summary>Una explosión rompe las que tenga a tiro, sean de quien sean.</summary>
    public List<SpyCamera> Blast(Vector2 at, float radius, VisibilityMap walls, int tick) => Break(tick, c => Reaches(c, at, radius, walls));

    private List<SpyCamera> Break(int tick, System.Predicate<SpyCamera> which)
    {
        List<SpyCamera> broken = _all.FindAll(c => tick >= c.OnTick && !c.IsOver(tick) && which(c));
        foreach (SpyCamera c in broken) (c.EndTick, c.Broken) = (tick, true);
        return broken;
    }

    /// <summary>Una cegadora que estalla ahí: apaga un rato las que alcance sin pared ni humo en medio, sean de quien sean. Devuelve cuántas.</summary>
    public int Blind(Vector2 at, float radius, Sight sight, int tick)
    {
        List<SpyCamera> reached = _all.FindAll(c => !c.IsOver(tick) && c.Position.DistanceTo(at) <= radius && sight.IsOpen(tick, at, c.Position, 0));
        foreach (SpyCamera c in reached) c.BlindUntil = tick + SpyCamera.BlindTicks;
        return reached.Count;
    }

    private static bool Reaches(SpyCamera c, Vector2 at, float radius, VisibilityMap walls) => c.Position.DistanceTo(at) <= radius && walls.LineOfSight(at, c.Position);
}
