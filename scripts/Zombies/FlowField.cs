using Godot;
using System.Collections.Generic;

/// <summary>
/// El camino más corto desde cualquier casilla hasta el objetivo más cercano. Se calcula una vez
/// para todos los enemigos, así que cuesta lo mismo con uno que con cincuenta.
/// </summary>
public class FlowField
{
    private const float Diagonal = 1.4142f;
    private static readonly Vector2I[] Around =
        { new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1) };

    private readonly Rect2 _bounds;
    private readonly int _width, _height;
    private readonly float[] _distance;
    private readonly bool[] _solid;
    private readonly VisibilityMap _map;
    private int _version = -1;

    public FlowField(VisibilityMap map, Rect2 bounds)
    {
        (_map, _bounds) = (map, bounds);
        (_width, _height) = ((int)(bounds.Size.X / TextLevel.Cell), (int)(bounds.Size.Y / TextLevel.Cell));
        _distance = new float[_width * _height];
        _solid = new bool[_width * _height];
    }

    private Vector2I CellOf(Vector2 position) => (Vector2I)((position - _bounds.Position) / TextLevel.Cell).Floor();
    private Vector2 Center(Vector2I cell) => _bounds.Position + (new Vector2(cell.X, cell.Y) + Vector2.One / 2) * TextLevel.Cell;
    private int Index(Vector2I c) => c.X >= 0 && c.Y >= 0 && c.X < _width && c.Y < _height ? c.Y * _width + c.X : -1;
    /// <summary>
    /// Las casillas cuyo centro cae dentro. De pared en pared y no de casilla en casilla: con los bidones de una
    /// cadena desapareciendo uno tras otro, preguntar por cada casilla a cada pared costaba varios milisegundos.
    /// </summary>
    private void Block(Rect2 wall)
    {
        Vector2I first = Inside(wall.Position), end = Inside(wall.End);
        for (int y = Mathf.Max(0, first.Y); y < Mathf.Min(_height, end.Y); y++)
            for (int x = Mathf.Max(0, first.X); x < Mathf.Min(_width, end.X); x++) _solid[y * _width + x] = true;
        Vector2I Inside(Vector2 edge) => (Vector2I)((edge - _bounds.Position) / TextLevel.Cell - Vector2.One / 2).Ceil();
    }

    private bool Open(Vector2I c) => Index(c) is >= 0 and var i && !_solid[i];

    /// <summary>En diagonal solo si no se roza una esquina.</summary>
    private bool CanStep(Vector2I from, Vector2I step) =>
        Open(from + step) && (step.X == 0 || step.Y == 0 || Open(from + new Vector2I(step.X, 0)) && Open(from + new Vector2I(0, step.Y)));

    public void Update(IEnumerable<Vector2> goals)
    {
        if (_version != _map.Version)
        {
            // Se ha abierto o cerrado algo: las paredes ya no son las mismas.
            _version = _map.Version;
            System.Array.Clear(_solid);
            foreach (Rect2 wall in _map.Standing) Block(wall);
            foreach (Rect2 low in _map.Low) Block(low);
        }
        System.Array.Fill(_distance, float.PositiveInfinity);
        var pending = new PriorityQueue<Vector2I, float>();
        foreach (Vector2 goal in goals)
        {
            Vector2I cell = CellOf(goal);
            if (!Open(cell)) continue;
            _distance[Index(cell)] = 0;
            pending.Enqueue(cell, 0);
        }
        while (pending.TryDequeue(out Vector2I cell, out float distance))
        {
            if (distance > _distance[Index(cell)]) continue;
            foreach (Vector2I step in Around)
            {
                if (!CanStep(cell, step)) continue;
                float next = distance + (step.X != 0 && step.Y != 0 ? Diagonal : 1);
                int i = Index(cell + step);
                if (next >= _distance[i]) continue;
                _distance[i] = next;
                pending.Enqueue(cell + step, next);
            }
        }
    }

    /// <summary>Casillas hasta el objetivo, o infinito si no se puede llegar.</summary>
    public float Distance(Vector2 from) => Index(CellOf(from)) is >= 0 and var i ? _distance[i] : float.PositiveInfinity;

    /// <summary>Hacia dónde ir, o cero si no hay camino.</summary>
    public Vector2 Direction(Vector2 from)
    {
        Vector2I cell = CellOf(from), best = cell;
        if (Index(cell) < 0) return Vector2.Zero;
        float least = _distance[Index(cell)];
        foreach (Vector2I step in Around)
            if ((CanStep(cell, step) || _solid[Index(cell)] && Open(cell + step)) && _distance[Index(cell + step)] < least) (best, least) = (cell + step, _distance[Index(cell + step)]);
        return best == cell ? Vector2.Zero : (Center(best) - from).Normalized();
    }
}
