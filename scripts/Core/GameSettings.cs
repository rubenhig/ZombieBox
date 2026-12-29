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
}
