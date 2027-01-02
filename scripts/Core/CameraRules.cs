using Godot;


/// <summary>Cuánto se puede acercar y mover la cámara. Cuentas sin pantalla, para probarlas.</summary>
public static class CameraRules
{
    /// <summary>La vista normal es la más lejana. Con esto entran 1200 píxeles del mapa a lo ancho: más cerca no se ve venir a nadie.</summary>
    public const float MaxZoom = 1.6f;
    /// <summary>Lo que acerca un paso de rueda entero.</summary>
    private const float ZoomStep = 1.15f;
    private const float ZoomSeconds = 0.07f;

    /// <param name="turn">Cuánto ha girado la rueda. En un Mac, un aviso puede traer de golpe muchos pasos.</param>
    public static float Zoomed(float zoom, float turn) => Mathf.Clamp(zoom * Mathf.Pow(ZoomStep, Mathf.Clamp(turn, -1, 1)), 1, MaxZoom);

    /// <summary>Se acerca poco a poco al zoom pedido, igual a cualquier ritmo de imágenes.</summary>
    public static float Ease(float from, float to, float delta) =>
        Mathf.Abs(from / to - 1) < 0.0005f ? to : from * Mathf.Pow(to / from, 1 - Mathf.Exp(-delta / ZoomSeconds));
}
