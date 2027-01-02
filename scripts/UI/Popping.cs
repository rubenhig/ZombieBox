using Godot;
using System.Collections.Generic;

/// <summary>Cómo entran y se apartan los avisos de la partida.</summary>
public static class Popping
{
    /// <summary>Entra grande y se asienta enseguida, como un sello.</summary>
    public static float Scale(double age, float extra = 0.35f) => 1 + extra * Mathf.Pow(1 - Mathf.Clamp((float)age / 0.13f, 0, 1), 3);

    /// <summary>Entero desde el primer frame, y se apaga al final.</summary>
    public static float Fade(double left, float seconds = 0.2f) => Mathf.Clamp((float)left / seconds, 0, 1);

    /// <summary>Cuánto se debe ver lo que ocupa ese sitio: con un rival o la mirilla debajo, casi nada.</summary>
    /// <param name="least">Lo que se sigue viendo entonces.</param>
    public static float Clear(Rect2 place, IEnumerable<Vector2> busy, float now, double delta, float least = 0.22f)
    {
        bool covers = false;
        foreach (Vector2 at in busy) covers |= place.HasPoint(at);
        return Mathf.MoveToward(now, covers ? least : 1, (float)delta * 9);
    }
}
