using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Qué se ve desde un punto, según las paredes. Lo usan el servidor, para no enviar rivales
/// ocultos, y el cliente, para dibujar la niebla. Es geometría pura: no necesita físicas.
/// </summary>
public class VisibilityMap
{
    /// <summary>
    /// El servidor da por visible a alguien un poco antes de que asome: lo que se tarda en
    /// recorrer unos 150 ms. Si no, aparecería de golpe.
    /// </summary>
    public const float PeekMargin = 65;
    private const float Far = 6000;

    /// <summary>Paredes del mapa, sin contar las puertas.</summary>
    public IReadOnlyList<Rect2> Walls { get; }
    private Rect2[] _walls;
    private Vector2[] _corners;

    private Rect2[] _doors = Array.Empty<Rect2>();
    /// <summary>Puertas cerradas.</summary>
    public Rect2[] Doors { get => _doors; set { _doors = value; Rebuild(); } }
    private Rect2[] _low = Array.Empty<Rect2>();
    /// <summary>Lo que estorba el paso pero no la vista: los bidones.</summary>
    public Rect2[] Low { get => _low; set { _low = value; Version++; } }
    /// <summary>Cambia cada vez que lo hace lo que tapa o estorba.</summary>
    public int Version { get; private set; }

    public VisibilityMap(IEnumerable<Rect2> walls)
    {
        Walls = walls.ToArray();
        Rebuild();
    }

    private void Rebuild()
    {
        Version++;
        _ground = null;
        _walls = Walls.Concat(_doors).ToArray();
        _corners = _walls.SelectMany(r => new[] { r.Position, r.End, new Vector2(r.End.X, r.Position.Y), new Vector2(r.Position.X, r.End.Y) }).Distinct().ToArray();
    }

    /// <summary>Las paredes que hay ahora, con las puertas cerradas.</summary>
    public IReadOnlyList<Rect2> Standing => _walls;
    public bool HasWalls => _walls.Length > 0;

    /// <summary>Sin LINQ: al cambiar algo se pregunta por todas las casillas, y con una cadena de bidones eso pasa muchas veces seguidas.</summary>
    public bool IsInsideWall(Vector2 point, float margin = 0)
    {
        foreach (Rect2 r in _walls) if (r.Grow(margin).HasPoint(point)) return true;
        foreach (Rect2 r in _low) if (r.Grow(margin).HasPoint(point)) return true;
        return false;
    }

    // --- El suelo que se pisa ---

    /// <summary>Hasta dónde llega el mapa, o null si no tiene límites.</summary>
    public Rect2? Floor { get; init; }
    /// <summary>De qué trozo de suelo es cada casilla, o 0 si es pared. Se calcula al preguntarlo y se olvida si cambia una puerta.</summary>
    private int[] _ground;

    /// <summary>
    /// Si se puede ir andando de un sitio a otro con las puertas que hay cerradas ahora. Lo de fuera del mapa, los
    /// huecos sellados y las zonas sin abrir no se alcanzan. Los bidones no cuentan: cada uno los ve caer en su tick.
    /// </summary>
    public bool AreConnected(Vector2 a, Vector2 b)
    {
        if (Floor is not { } floor) return true;
        _ground ??= FindGround(floor);
        int from = GroundAt(floor, a);
        return from > 0 && from == GroundAt(floor, b);
    }

    private int GroundAt(Rect2 floor, Vector2 at)
    {
        if (!floor.HasPoint(at)) return 0;
        Vector2I cell = (Vector2I)((at - floor.Position) / TextLevel.Cell).Floor();
        return _ground[cell.Y * Columns(floor) + cell.X];
    }

    private static int Columns(Rect2 floor) => Mathf.CeilToInt(floor.Size.X / TextLevel.Cell);

    private int[] FindGround(Rect2 floor)
    {
        int width = Columns(floor), height = Mathf.CeilToInt(floor.Size.Y / TextLevel.Cell), found = 0;
        var ground = new int[width * height];
        for (int i = 0; i < ground.Length; i++)
        {
            Vector2 center = floor.Position + new Vector2(i % width + 0.5f, i / width + 0.5f) * TextLevel.Cell;
            if (Array.Exists(_walls, w => w.HasPoint(center))) ground[i] = -1;
        }
        var pending = new Stack<int>();
        for (int first = 0; first < ground.Length; first++)
        {
            if (ground[first] != 0) continue;
            found++;
            pending.Push(first);
            while (pending.TryPop(out int i))
            {
                if (ground[i] != 0) continue;
                ground[i] = found;
                if (i % width > 0) pending.Push(i - 1);
                if (i % width < width - 1) pending.Push(i + 1);
                if (i >= width) pending.Push(i - width);
                if (i < ground.Length - width) pending.Push(i + width);
            }
        }
        return ground;
    }

    /// <summary>Los tramos de esa línea en los que hay pared, de 0 a 1 y sin ordenar. El que llega hasta el final no tiene salida.</summary>
    /// <param name="margin">Lo que se agranda cada una. Con las que están más cerca que eso del principio, solo hasta él.</param>
    public void Crossed(Vector2 from, Vector2 delta, float margin, List<(float Enter, float Exit)> into)
    {
        into.Clear();
        foreach (Rect2 wall in _walls)
        {
            Rect2 r = wall.Grow(Math.Clamp(from.DistanceTo(from.Clamp(wall.Position, wall.End)) - 0.5f, 0, margin));
            float enter = 0, exit = 1;
            if (Clip(from.X, delta.X, r.Position.X, r.End.X, ref enter, ref exit) && Clip(from.Y, delta.Y, r.Position.Y, r.End.Y, ref enter, ref exit))
                into.Add((enter, exit < 1 ? exit : float.PositiveInfinity)); // sigue más allá de la línea
        }
    }

    /// <summary>Entre qué dos fracciones de esa línea hay paredes: dónde empieza la primera y dónde acaba la última. Null si no hay ninguna.</summary>
    public (float First, float Last)? WallsBetween(Vector2 from, Vector2 to)
    {
        (float first, float last) = (1, 0);
        foreach (Rect2 r in _walls)
        {
            float enter = 0, exit = 1;
            if (Clip(from.X, to.X - from.X, r.Position.X, r.End.X, ref enter, ref exit) && Clip(from.Y, to.Y - from.Y, r.Position.Y, r.End.Y, ref enter, ref exit)) (first, last) = (Math.Min(first, enter), Math.Max(last, exit));
        }
        return last > 0 ? (first, last) : null;
    }

    public bool LineOfSight(Vector2 from, Vector2 to)
    {
        foreach (Rect2 r in _walls) if (Hit(r, from, to - from) < 1) return false; // con una basta
        return true;
    }

    /// <summary>Si en esa línea estorba un bidón a algo de ese radio.</summary>
    public bool LowBetween(Vector2 from, Vector2 to, float radius)
    {
        Vector2 delta = to - from;
        foreach (Rect2 low in _low)
        {
            Rect2 r = low.Grow(radius);
            // Quien ya lo toca puede apartarse de él.
            if (r.HasPoint(from) && delta.Dot(low.GetCenter() - from) <= 0) continue;
            float enter = 0, exit = 1;
            if (Clip(from.X, delta.X, r.Position.X, r.End.X, ref enter, ref exit) && Clip(from.Y, delta.Y, r.Position.Y, r.End.Y, ref enter, ref exit)) return true;
        }
        return false;
    }

    /// <summary>Cuánto se puede avanzar en esa dirección sin tocar una pared, como mucho lo que mide.</summary>
    public float FreeDistance(Vector2 from, Vector2 delta) => delta.Length() * Math.Min(1, FirstHit(from, delta));

    /// <summary>
    /// ¿Puede alguien en "viewer" ver parte de un cuerpo en "target"? Prueba también a los
    /// lados de ambos, a la distancia indicada, porque asomarse es moverse de lado.
    /// </summary>
    public bool CanSee(Vector2 viewer, Vector2 target, float viewerMargin, float targetMargin)
    {
        if (!HasWalls || LineOfSight(viewer, target)) return true;
        Vector2 side = (target - viewer).Normalized().Orthogonal();
        int viewers = viewerMargin > 0 ? 1 : 0, targets = targetMargin > 0 ? 1 : 0;
        for (int v = -viewers; v <= viewers; v++)
            for (int t = -targets; t <= targets; t++)
                if (LineOfSight(viewer + side * v * viewerMargin, target + side * t * targetMargin)) return true;
        return false;
    }

    // Para Polygon, que se pide en cada frame: así no da trabajo al recolector.
    private readonly List<float> _angles = new();
    private (float Away, Rect2 Wall)[] _nearest = Array.Empty<(float, Rect2)>();

    /// <summary>Contorno de lo visible desde un punto, en orden de ángulo.</summary>
    /// <param name="points">Donde se deja, o null para una lista nueva.</param>
    public List<Vector2> Polygon(Vector2 origin, List<Vector2> points = null)
    {
        const float epsilon = 0.0004f;
        List<float> angles = _angles;
        angles.Clear();
        foreach (Vector2 corner in _corners)
        {
            float a = (corner - origin).Angle();
            angles.Add(Mathf.Wrap(a - epsilon, -Mathf.Pi, Mathf.Pi));
            angles.Add(a);
            angles.Add(Mathf.Wrap(a + epsilon, -Mathf.Pi, Mathf.Pi));
        }
        // Para que ningún sector abarque demasiado aunque haya pocas paredes.
        for (int i = 0; i < 8; i++) angles.Add(-Mathf.Pi + i * Mathf.Pi / 4);
        angles.Sort();

        // Las paredes, de cerca a lejos: cada rayo para en cuanto las que quedan están más allá de la que ya toca.
        if (_nearest.Length != _walls.Length) _nearest = new (float, Rect2)[_walls.Length];
        for (int i = 0; i < _walls.Length; i++) _nearest[i] = (origin.DistanceTo(origin.Clamp(_walls[i].Position, _walls[i].End)), _walls[i]);
        Array.Sort(_nearest, (a, b) => a.Away.CompareTo(b.Away));

        points ??= new List<Vector2>(angles.Count);
        points.Clear();
        foreach (float a in angles)
        {
            Vector2 ray = Vector2.FromAngle(a) * Far;
            float best = float.PositiveInfinity;
            foreach (var (away, wall) in _nearest)
            {
                if (away > best * Far + 1) break;
                best = Math.Min(best, Hit(wall, origin, ray));
            }
            points.Add(origin + ray * Math.Min(1, best));
        }
        return points;
    }

    /// <summary>Fracción del recorrido en que se toca la primera pared, o infinito.</summary>
    private float FirstHit(Vector2 from, Vector2 delta)
    {
        float best = float.PositiveInfinity;
        foreach (Rect2 r in _walls) best = Math.Min(best, Hit(r, from, delta));
        return best < 1 ? best : float.PositiveInfinity;
    }

    /// <summary>Fracción del recorrido en que se entra en esa pared, o infinito.</summary>
    private static float Hit(Rect2 r, Vector2 from, Vector2 delta)
    {
        float enter = 0, exit = 1;
        return Clip(from.X, delta.X, r.Position.X, r.End.X, ref enter, ref exit) && Clip(from.Y, delta.Y, r.Position.Y, r.End.Y, ref enter, ref exit) ? enter : float.PositiveInfinity;
    }

    private static bool Clip(float from, float delta, float min, float max, ref float enter, ref float exit)
    {
        if (Mathf.Abs(delta) < 1e-6f) return from > min && from < max;
        float a = (min - from) / delta, b = (max - from) / delta;
        if (a > b) (a, b) = (b, a);
        enter = Math.Max(enter, a);
        exit = Math.Min(exit, b);
        return enter < exit;
    }
}
