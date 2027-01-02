/// <summary>Pasos que se oyen: todos los que se dan, también apuntando. Solo estar quieto es silencioso.</summary>
public static class Footsteps
{
    /// <summary>Por debajo de esto, en píxeles por segundo, no se anda.</summary>
    private const float Still = 5;

    /// <summary>Suma lo recorrido en un tick y dice si toca un paso. Pararse no borra lo andado: si no, correr a tirones no se oiría.</summary>
    public static bool Advance(ref float walked, float speed, float ticksPerSecond)
    {
        if (speed < Still) return false;
        walked += speed / ticksPerSecond;
        if (walked < PlayerVisuals.StepLength) return false;
        walked %= PlayerVisuals.StepLength;
        return true;
    }
}
