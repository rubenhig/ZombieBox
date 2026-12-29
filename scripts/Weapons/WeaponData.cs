using Godot;

/// <summary>Valores de un arma. Añadir un arma normal es crear un .tres y ponerlo en player.tscn.</summary>
[GlobalClass]
public partial class WeaponData : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public int Damage { get; set; } = 10;
    [Export] public float ShotsPerSecond { get; set; } = 4;
    [Export] public float BulletSpeed { get; set; } = 900;
    /// <summary>Desvío máximo a cada lado, en grados.</summary>
    [Export] public float SpreadDegrees { get; set; } = 0;
    /// <summary>Lo que se añade al ir a toda velocidad.</summary>
    [Export] public float MovingSpreadDegrees { get; set; } = 0;
    [Export] public int MagazineSize { get; set; } = 10;
    [Export] public float ReloadSeconds { get; set; } = 1.5f;
    /// <summary>True: dispara mientras se mantiene pulsado. False: una vez por pulsación.</summary>
    [Export] public bool Automatic { get; set; } = false;
    [Export] public float RangeSeconds { get; set; } = 1.5f;
    [Export] public string Sound { get; set; } = "pistol";
    [Export] public string Pose { get; set; } = "gun";

    public int CooldownTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond / ShotsPerSecond);
    public int ReloadTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond * ReloadSeconds);
    public int LifetimeTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond * RangeSeconds);
}
