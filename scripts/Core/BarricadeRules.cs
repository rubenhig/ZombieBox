using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Dónde queda una barricada y dónde no puede ponerse. Geometría pura, igual en servidor y cliente.</summary>
public static class BarricadeRules
{
    public const float Length = 128, Thickness = 24, BarrelSize = 48;
    private const float Reach = 72, Snap = 32, BodyRadius = 20;
    /// <summary>Un hueco menor que un jugador es peor que ninguno: se encajaría en él.</summary>
    private const float MinGap = 2 * BodyRadius + 4;
    /// <summary>A esta distancia tiene que haber forma de rodearla.</summary>
    private const float DetourRange = 320;

    /// <summary>Delante del jugador, en horizontal o vertical y encajada en la cuadrícula.</summary>
    public static Rect2 Place(Vector2 position, float aim, Item item = Item.Barricade)
    {
        Vector2 forward = Vector2.FromAngle(aim);
        Vector2 center = ((position + forward * Reach) / Snap).Round() * Snap;
        Vector2 size = Mathf.Abs(forward.X) > Mathf.Abs(forward.Y) ? new Vector2(Thickness, Length) : new Vector2(Length, Thickness);
        if (item == Item.Barrel) size = new Vector2(BarrelSize, BarrelSize);
        return new Rect2(center - size / 2, size);
    }

    /// <summary>Si choca con algo por poco o deja un hueco inútil, la mueve al sitio más cercano que encaje.</summary>
    public static Rect2 Slide(Rect2 rect, Rect2 bounds, IReadOnlyList<Rect2> obstacles, IReadOnlyList<Vector2> bodies)
    {
        Vector2 along = rect.Size.Y > rect.Size.X ? Vector2.Down : Vector2.Right, across = new(along.Y, along.X);
        foreach (int side in new[] { 0, 1, -1 })
            foreach (int steps in new[] { 0, 1, -1, 2, -2 })
            {
                var moved = new Rect2(rect.Position + (along * steps + across * side) * Snap, rect.Size);
                if (IsClear(moved, bounds, obstacles, bodies)) return moved;
            }
        return rect;
    }

    private static float Gap(Rect2 a, Rect2 b) => new Vector2(
        Mathf.Max(0, Mathf.Max(a.Position.X - b.End.X, b.Position.X - a.End.X)),
        Mathf.Max(0, Mathf.Max(a.Position.Y - b.End.Y, b.Position.Y - a.End.Y))).Length();

    private static bool IsClear(Rect2 rect, Rect2 bounds, IReadOnlyList<Rect2> obstacles, IEnumerable<Vector2> bodies) =>
        bounds.Encloses(rect) && !obstacles.Any(o => o.Intersects(rect) || Gap(o, rect) is > 0 and < MinGap) && !bodies.Any(b => b.Clamp(rect.Position, rect.End).DistanceTo(b) < BodyRadius);

    /// <summary>
    /// ¿Cabe? No puede pisar paredes, otras barricadas ni a nadie, cerrar del todo un paso ni
    /// dejar una parte del mapa sin salida.
    /// </summary>
    public static bool Fits(Rect2 rect, Rect2 bounds, IReadOnlyList<Rect2> obstacles, IEnumerable<Vector2> bodies)
    {
        if (!IsClear(rect, bounds, obstacles, bodies)) return false;

        List<Vector2I> front = Beside(rect, 1), back = Beside(rect, -1);
        var before = new Grid(bounds, obstacles);
        front.RemoveAll(p => !before.Free(p));
        back.RemoveAll(p => !before.Free(p));
        if (front.Count == 0 || back.Count == 0) return true; // pegada a una pared: no separa nada

        var after = new Grid(bounds, obstacles.Append(rect).ToList());
        var around = new Rect2(rect.GetCenter(), Vector2.Zero).Grow(DetourRange);
        HashSet<Vector2I> near = after.Reach(front, around);
        if (!back.All(p => !after.Free(p) || near.Contains(p))) return false;

        HashSet<Vector2I> reachable = after.Reach(front, bounds);
        return before.Reach(front, bounds).All(p => reachable.Contains(p) || !after.Free(p));
    }

    /// <summary>Puntos de la cuadrícula a uno de los dos lados largos.</summary>
    private static List<Vector2I> Beside(Rect2 rect, int side)
    {
        bool vertical = rect.Size.Y > rect.Size.X;
        var center = (Vector2I)(rect.GetCenter() / Snap).Round();
        return Enumerable.Range(-1, 3).Select(i => center + (vertical ? new Vector2I(2 * side, i) : new Vector2I(i, 2 * side))).ToList();
    }

    /// <summary>Puntos cada 32 px en los que cabe un jugador.</summary>
    private class Grid
    {
        private readonly bool[,] _free;
        private readonly Vector2I _from;

        public Grid(Rect2 bounds, IReadOnlyList<Rect2> obstacles)
        {
            _from = (Vector2I)(bounds.Position / Snap).Ceil();
            Vector2I size = (Vector2I)(bounds.End / Snap).Floor() - _from + Vector2I.One;
            _free = new bool[size.X, size.Y];
            for (int x = 0; x < size.X; x++) for (int y = 0; y < size.Y; y++) _free[x, y] = true;
            foreach (Rect2 o in obstacles)
            {
                Rect2 blocked = o.Grow(BodyRadius);
                Vector2I a = (Vector2I)(blocked.Position / Snap).Ceil() - _from, b = (Vector2I)(blocked.End / Snap).Floor() - _from;
                for (int x = Mathf.Max(0, a.X); x <= Mathf.Min(size.X - 1, b.X); x++)
                    for (int y = Mathf.Max(0, a.Y); y <= Mathf.Min(size.Y - 1, b.Y); y++) _free[x, y] = false;
            }
        }

        public bool Free(Vector2I p)
        {
            p -= _from;
            return p.X >= 0 && p.Y >= 0 && p.X < _free.GetLength(0) && p.Y < _free.GetLength(1) && _free[p.X, p.Y];
        }

        public HashSet<Vector2I> Reach(IEnumerable<Vector2I> starts, Rect2 within)
        {
            var seen = new HashSet<Vector2I>(starts.Where(Free).Take(1));
            var queue = new Queue<Vector2I>(seen);
            while (queue.TryDequeue(out Vector2I p))
                foreach (Vector2I step in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                    if (Free(p + step) && within.HasPoint((Vector2)(p + step) * Snap) && seen.Add(p + step)) queue.Enqueue(p + step);
            return seen;
        }
    }
}
