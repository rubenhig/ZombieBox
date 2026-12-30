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

    /// <summary>De 0, no se ve, a 1, se ve bien.</summary>
    public static float Clarity(Vector2 eyes, float facing, Vector2 target)
    {
        float degrees = GameSettings.Current.VisionDegrees, near = GameSettings.Current.VisionNear;
        Vector2 offset = target - eyes;
        if (degrees >= 360 || offset.IsZeroApprox()) return 1;
        float angle = Mathf.RadToDeg(Mathf.Abs(Mathf.AngleDifference(facing, offset.Angle())));
        float behind = Mathf.SmoothStep(degrees / 2 - SideDegrees, degrees / 2, angle);
        float far = Mathf.SmoothStep(near * NearShare, near, offset.Length());
        return 1 - behind * far;
    }
}
