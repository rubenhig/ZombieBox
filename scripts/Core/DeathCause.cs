/// <summary>Por qué ha muerto alguien, para que entienda lo que no vio. Dice la causa, nunca el sitio. Por la red viaja su número.</summary>
public enum DeathCause { None, Smoke, Box, Flash, Camera }

public static class DeathCauseInfo
{
    public static string Text(DeathCause cause) => cause switch
    {
        DeathCause.Smoke => "A través del humo", DeathCause.Box => "Fuera de la caja", DeathCause.Flash => "Estabas cegado",
        DeathCause.Camera => "Te vio su cámara", _ => "",
    };
}
