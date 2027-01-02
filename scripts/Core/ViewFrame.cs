using Godot;

/// <summary>La parte del mapa que entra en la pantalla. Igual para todos, tenga la forma que tenga la suya.</summary>
public static class ViewFrame
{
    public static readonly Vector2 Size = new(1920, 1080);

    /// <summary>El centro de la vista de quien está ahí, sin enseñar más allá del mapa. Si cabe entero, su centro.</summary>
    public static Vector2 Within(Vector2 at, Rect2 bounds, Vector2 view)
    {
        Vector2 room = (bounds.Size - view).Max(Vector2.Zero) / 2;
        return at.Clamp(bounds.GetCenter() - room, bounds.GetCenter() + room);
    }
}
