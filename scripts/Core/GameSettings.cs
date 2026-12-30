using Godot;

/// <summary>Valores generales que se ajustan jugando. Los de cada arma están en su WeaponData.</summary>
[GlobalClass]
public partial class GameSettings : Resource
{
    public static GameSettings Current { get; } = GD.Load<GameSettings>("res://resources/game_settings.tres");

    [Export] public float PlayerSpeed { get; set; } = 240;
    [Export] public float RespawnSeconds { get; set; } = 3;
    /// <summary>Más alto, más cerca. Solo afecta a lo que ve cada jugador.</summary>
    [Export] public float CameraZoom { get; set; } = 1;
    /// <summary>Campo de visión en grados, contando los lados donde se va perdiendo. Con 360 se ve también detrás.</summary>
    [Export] public float VisionDegrees { get; set; } = 210;
    /// <summary>Hasta esta distancia se nota a alguien aunque esté detrás.</summary>
    [Export] public float VisionNear { get; set; } = 170;
}
