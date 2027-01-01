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
        _walls = Walls.Concat(_doors).ToArray();
        _corners = _walls.SelectMany(r => new[] { r.Position, r.End, new Vector2(r.End.X, r.Position.Y), new Vector2(r.Position.X, r.End.Y) }).Distinct().ToArray();
    }

    public bool HasWalls => _walls.Length > 0;

    /// <summary>Sin LINQ: al cambiar algo se pregunta por todas las casillas, y con una cadena de bidones eso pasa muchas veces seguidas.</summary>
    public bool IsInsideWall(Vector2 point, float margin = 0)
    {
        foreach (Rect2 r in _walls) if (r.Grow(margin).HasPoint(point)) return true;
        foreach (Rect2 r in _low) if (r.Grow(margin).HasPoint(point)) return true;
        return false;
    }

    public bool LineOfSight(Vector2 from, Vector2 to) => FirstHit(from, to - from) >= 1;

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

    /// <summary>Contorno de lo visible desde un punto, en orden de ángulo.</summary>
    public List<Vector2> Polygon(Vector2 origin)
    {
        const float epsilon = 0.0004f;
        var angles = new List<float>(_corners.Length * 3 + 8);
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

        var points = new List<Vector2>(angles.Count);
        foreach (float a in angles)
        {
            Vector2 ray = Vector2.FromAngle(a) * Far;
            points.Add(origin + ray * Math.Min(1, FirstHit(origin, ray)));
        }
        return points;
    }

    /// <summary>Fracción del recorrido en que se toca la primera pared, o infinito.</summary>
    private float FirstHit(Vector2 from, Vector2 delta)
    {
        float best = float.PositiveInfinity;
        foreach (Rect2 r in _walls)
        {
            float enter = 0, exit = 1;
            if (Clip(from.X, delta.X, r.Position.X, r.End.X, ref enter, ref exit) &&
                Clip(from.Y, delta.Y, r.Position.Y, r.End.Y, ref enter, ref exit) && enter < best)
                best = enter;
        }
        return best < 1 ? best : float.PositiveInfinity;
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
