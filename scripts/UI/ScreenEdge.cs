using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Dónde va la flecha de algo que no cabe en la pantalla.</summary>
public static class ScreenEdge
{
    private const float Step = 8, Nearest = 200;

    /// <summary>Una punta larga y con muesca: se sabe adónde mira aunque esté girada.</summary>
    public static void DrawArrow(CanvasItem on, Vector2 at, float angle, float scale, Color color)
    {
        on.DrawSetTransform(at, angle, Vector2.One * scale);
        on.DrawColoredPolygon(new Vector2[] { new(46, 0), new(-19, -24), new(-8, 0), new(-19, 24) }, new Color(Ui.Background, color.A));
        on.DrawColoredPolygon(new Vector2[] { new(38, 0), new(-14, -17), new(-4, 0), new(-14, 17) }, color);
    }

    /// <summary>En el borde, en esa dirección. Si ahí hay algo escrito, más adentro: la dirección no cambia.</summary>
    /// <param name="target">Dónde caería en la pantalla, aunque sea fuera.</param>
    /// <param name="half">Medio tamaño de lo que se dibuja, para que quepa entero.</param>
    /// <param name="taken">Lo que no se puede tapar.</param>
    public static Vector2 Place(Vector2 screen, Vector2 target, Vector2 half, IEnumerable<Rect2> taken)
    {
        Vector2 center = screen / 2, toward = target - center, room = center - half;
        Vector2 at = center + toward * Mathf.Min(room.X / Mathf.Max(1, Mathf.Abs(toward.X)), room.Y / Mathf.Max(1, Mathf.Abs(toward.Y)));
        Rect2[] boxes = taken.Select(r => new Rect2(r.Position - half, r.Size + half * 2)).ToArray();
        while (at.DistanceTo(center) > Nearest && boxes.Any(b => b.HasPoint(at))) at -= toward.Normalized() * Step;
        return at;
    }
}
