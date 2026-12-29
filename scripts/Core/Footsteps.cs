/// <summary>
/// Pasos que se oyen. Quien va despacio no hace ruido; lo decide la velocidad, así que da igual con
/// qué tecla o mando se consiga.
/// </summary>
public static class Footsteps
{
    /// <summary>Velocidad al caminar en silencio, y hasta cuál no se oye nada, como parte de la normal.</summary>
    public const float WalkShare = 0.5f;
    private const float QuietShare = 0.6f;

    public static bool AreQuiet(float speed) => speed < GameSettings.Current.PlayerSpeed * QuietShare;

    /// <summary>
    /// Suma lo recorrido en un tick y dice si toca un paso. Lo andado en silencio no suma, pero tampoco
    /// borra: si no, correr a tirones no se oiría.
    /// </summary>
    public static bool Advance(ref float walked, float speed, float ticksPerSecond)
    {
        if (AreQuiet(speed)) return false;
        walked += speed / ticksPerSecond;
        if (walked < PlayerVisuals.StepLength) return false;
        walked %= PlayerVisuals.StepLength;
        return true;
    }
}
