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
    /// <summary>Campo de visión en grados. Con 360 se ve todo alrededor; con menos, se pierde poco a poco por los lados.</summary>
    [Export] public float VisionDegrees { get; set; } = 360;
    /// <summary>Con menos de 360, hasta esta distancia se nota a alguien aunque esté detrás.</summary>
    [Export] public float VisionNear { get; set; } = 170;

    // El impulso (ver Dash). Es una prueba (#194).
    [Export] public float DashDistance { get; set; } = 130;
    [Export] public float DashSeconds { get; set; } = 0.18f;
    /// <summary>Si lo para una esquina que lo pilla por menos de esto, la rodea. El cuerpo mide 20 de radio; 0, nunca.</summary>
    [Export] public float DashCorner { get; set; } = 24;
    /// <summary>De un impulso al siguiente, contando desde que empieza.</summary>
    [Export] public float DashCooldown { get; set; } = 4;
    /// <summary>Al caer se corre a esta parte de la velocidad durante este rato.</summary>
    [Export] public float DashLandingSeconds { get; set; } = 0.3f;
    [Export] public float DashLandingShare { get; set; } = 0.4f;
    /// <summary>Hasta dónde lo oye quien no lo ve. Los pasos llegan a 450.</summary>
    [Export] public float DashNoise { get; set; } = 650;

    // Apuntar (ver Steadiness). Lo de cada arma, cuánto gana y cuánto más lejos enseña, está en su WeaponData.
    /// <summary>Lo que queda de la velocidad.</summary>
    [Export] public float AimSpeedShare { get; set; } = 0.55f;
    /// <summary>Lo que queda de la dispersión, en un arma que gane todo (ver WeaponData.AimGain).</summary>
    [Export] public float AimSpreadShare { get; set; } = 0.5f;
    /// <summary>Lo que tarda en entrar del todo.</summary>
    [Export] public float AimSeconds { get; set; } = 0.15f;
}
