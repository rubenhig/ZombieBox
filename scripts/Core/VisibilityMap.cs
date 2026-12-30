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

    /// <summary>Paredes del mapa, sin contar las que se añaden durante la partida.</summary>
    public IReadOnlyList<Rect2> Walls { get; }
    private Rect2[] _walls, _extra = Array.Empty<Rect2>();
    private Vector2[] _corners;

    /// <summary>Lo que tapa ahora además de las paredes: las barricadas en pie.</summary>
    public Rect2[] Extra { get => _extra; set { _extra = value; Rebuild(); } }
    private Rect2[] _doors = Array.Empty<Rect2>();
    /// <summary>Puertas cerradas.</summary>
    public Rect2[] Doors { get => _doors; set { _doors = value; Rebuild(); } }
    private Rect2[] _low = Array.Empty<Rect2>();
    /// <summary>Lo que estorba el paso pero no la vista: los bidones.</summary>
    public Rect2[] Low { get => _low; set { _low = value; Version++; } }
    /// <summary>Cambia cada vez que lo hace lo que tapa.</summary>
    public int Version { get; private set; }

    public VisibilityMap(IEnumerable<Rect2> walls)
    {
        Walls = walls.ToArray();
        Rebuild();
    }

    private void Rebuild()
    {
        Version++;
        _walls = Walls.Concat(_doors).Concat(_extra).ToArray();
        _corners = _walls.SelectMany(r => new[] { r.Position, r.End, new Vector2(r.End.X, r.Position.Y), new Vector2(r.Position.X, r.End.Y) }).Distinct().ToArray();
    }

    public bool HasWalls => _walls.Length > 0;

    public bool IsInsideWall(Vector2 point, float margin = 0) => _walls.Concat(_low).Any(r => r.Grow(margin).HasPoint(point));

    public bool LineOfSight(Vector2 from, Vector2 to) => FirstHit(from, to - from) >= 1;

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
        for (int v = -1; v <= 1; v++)
            for (int t = -1; t <= 1; t++)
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
