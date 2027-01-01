using Godot;

/// <summary>Las luces y el aire de la vista 3D. Los usan la partida y Preheat, que compila con las mismas.</summary>
public static class Stage3D
{
    private const float GazeReach = 1250;

    /// <summary>La luz que sale de quien mira.</summary>
    public static OmniLight3D Gaze() => new()
    {
        LightColor = new Color("fff6ea"), OmniRange = GazeReach / Space3D.PixelsPerUnit, OmniAttenuation = 0.6f, LightEnergy = 0.36f, ShadowEnabled = true, ShadowOpacity = 0.75f, ShadowBlur = 1.6f, LightSize = 0.3f,
        OmniShadowMode = OmniLight3D.ShadowMode.Cube, ShadowCasterMask = ~Character3D.Crowd,
    };

    /// <summary>La general.</summary>
    public static DirectionalLight3D Key() => new()
    {
        RotationDegrees = new Vector3(-52, -38, 0), LightColor = new Color("ffeeda"), LightEnergy = 0.48f, ShadowEnabled = true, ShadowBlur = 1.2f, ShadowOpacity = 0.8f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 82, DirectionalShadowFadeStart = 1,
    };

    public static Environment Air() => new()
    {
        BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color("020203"),
        AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("8f96b0"), AmbientLightEnergy = 0.62f,
        TonemapMode = Environment.ToneMapper.Linear, TonemapExposure = 1f,
        GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 0.95f, GlowBlendMode = Environment.GlowBlendModeEnum.Additive,
    };
}
