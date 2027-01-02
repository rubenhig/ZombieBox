using Godot;

/// <summary>De los píxeles del juego, que sigue siendo plano, a las tres dimensiones del dibujo.</summary>
public static class Space3D
{
    public const float PixelsPerUnit = 32;
    /// <summary>
    /// Altura de las armas, en píxeles. Las balas vuelan aquí y aquí se busca el punto al que
    /// señala el ratón, así que la bala pasa exactamente por la mirilla.
    /// </summary>
    public const float GunHeight = 39;
    /// <summary>Más bajas que una persona: quien esté detrás asoma siempre.</summary>
    public const float WallHeight = 42;

    public static Vector3 At(Vector2 place, float height = 0) => new Vector3(place.X, height, place.Y) / PixelsPerUnit;
    public static Vector2 Flat(Vector3 place) => new Vector2(place.X, place.Z) * PixelsPerUnit;
    /// <summary>Giro de un modelo que mira hacia +Z para que apunte en ese ángulo del juego.</summary>
    public static float Yaw(float angle) => Mathf.Pi / 2 - angle;
    public static Vector3 Direction(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
    /// <summary>Base con ese giro y tamaño, en píxeles. X va hacia donde apunta el ángulo.</summary>
    public static Basis Flat(float angle, Vector3 size) => new(
        Direction(angle) * size.X / PixelsPerUnit, Vector3.Up * size.Y / PixelsPerUnit, Direction(angle + Mathf.Pi / 2) * size.Z / PixelsPerUnit);

    public static ShaderMaterial Material(string shader) => new() { Shader = GD.Load<Shader>($"res://assets/view3d/{shader}.gdshader") };
}
