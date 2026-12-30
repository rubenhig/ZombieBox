using Godot;

/// <summary>
/// Cómo miran unos ojos: nítido delante, cada vez menos a los lados y nada detrás, salvo lo que
/// está pegado. No sabe de paredes, que son cosa de VisibilityMap.
/// </summary>
public static class Gaze
{
    /// <summary>Grados en cada extremo del campo de visión en los que se va perdiendo la vista.</summary>
    public const float SideDegrees = 35;
    /// <summary>Lo muy cercano se nota del todo hasta esta parte de la distancia; luego se pierde.</summary>
    public const float NearShare = 0.6f;

    /// <summary>
    /// El servidor da por visto algo un poco antes de que entre en la mirada: estos grados al
    /// girarse y PeekMargin al acercarse. Si no, aparecería tarde.
    /// </summary>
    public const float TurnMargin = 25;

    /// <summary>Cuando hay un límite de distancia, la vista se pierde a partir de esta parte.</summary>
    public const float RangeShare = 0.7f;

    /// <summary>Si alguien con esa mirada puede ver algo ahí, o está a punto. Es lo que decide el servidor.</summary>
    public static bool Reaches(Vector2 eyes, float facing, Vector2 target, float range = 0)
    {
        Vector2 offset = target - eyes;
        if (range > 0 && offset.Length() > range + VisibilityMap.PeekMargin) return false;
        return offset.Length() <= GameSettings.Current.VisionNear + VisibilityMap.PeekMargin
            || Mathf.Abs(Mathf.AngleDifference(facing, offset.Angle())) <= Mathf.DegToRad(GameSettings.Current.VisionDegrees / 2 + TurnMargin);
    }

    /// <summary>De 0, no se ve, a 1, se ve bien.</summary>
    /// <param name="range">Hasta dónde se ve, o 0 sin límite.</param>
    public static float Clarity(Vector2 eyes, float facing, Vector2 target, float range = 0)
    {
        float degrees = GameSettings.Current.VisionDegrees, near = GameSettings.Current.VisionNear;
        Vector2 offset = target - eyes;
        float reach = range > 0 ? 1 - Mathf.SmoothStep(range * RangeShare, range, offset.Length()) : 1;
        if (degrees >= 360 || offset.IsZeroApprox()) return reach;
        float angle = Mathf.RadToDeg(Mathf.Abs(Mathf.AngleDifference(facing, offset.Angle())));
        float behind = Mathf.SmoothStep(degrees / 2 - SideDegrees, degrees / 2, angle);
        float far = Mathf.SmoothStep(near * NearShare, near, offset.Length());
        return (1 - behind * far) * reach;
    }
}
