using Godot;

/// <summary>Valores de un arma. Añadir un arma normal es crear un .tres y ponerlo en player.tscn.</summary>
[GlobalClass]
public partial class WeaponData : Resource
{
    /// <summary>El nombre de su recurso: "rifle".</summary>
    public string Id => ResourcePath.GetFile().GetBaseName();

    /// <summary>
    /// Todas, guardadas mientras el juego esté abierto. Si no, al acabar una partida las libera el recolector
    /// de C#, en otro hilo, justo cuando la siguiente puede estar cargándolas: el juego se cerraba de golpe (#108).
    /// </summary>
    private static WeaponData[] _all;
    public static void KeepAll() => _all ??= System.Array.ConvertAll(ResourceLoader.ListDirectory(Folder), file => GD.Load<WeaponData>(Folder + file));
    private const string Folder = "res://resources/weapons/";

    [Export] public string DisplayName { get; set; } = "";
    /// <summary>Para qué es buena y cuál es su punto débil, tal como se lee en «Personalizar».</summary>
    [Export] public string Description { get; set; } = "";
    [Export] public string Weakness { get; set; } = "";
    /// <summary>Si se puede elegir como principal. La pistola va siempre; las demás solo se consiguen en la partida.</summary>
    [Export] public bool Selectable { get; set; } = true;
    /// <summary>El daño de cada proyectil.</summary>
    [Export] public int Damage { get; set; } = 10;
    /// <summary>Proyectiles por disparo, repartidos por el ángulo de dispersión.</summary>
    [Export] public int Pellets { get; set; } = 1;
    [Export] public float ShotsPerSecond { get; set; } = 4;
    [Export] public float BulletSpeed { get; set; } = 900;
    /// <summary>Desvío máximo a cada lado, en grados.</summary>
    [Export] public float SpreadDegrees { get; set; } = 0;
    /// <summary>Lo que se añade al ir a toda velocidad.</summary>
    [Export] public float MovingSpreadDegrees { get; set; } = 0;
    /// <summary>
    /// De 0 a 1, cuánto le cierra la dispersión apuntar. La escopeta, nada: no debe llegar más lejos. La pesada, la mitad:
    /// al disparar ya va frenada, así que apuntar le cuesta menos que a las demás.
    /// </summary>
    [Export] public float AimGain { get; set; } = 1;
    /// <summary>Píxeles que se adelanta la vista hacia el cursor al apuntar.</summary>
    [Export] public float AimReach { get; set; } = 220;
    [Export] public int MagazineSize { get; set; } = 10;
    [Export] public float ReloadSeconds { get; set; } = 1.5f;
    /// <summary>True: dispara mientras se mantiene pulsado. False: una vez por pulsación.</summary>
    [Export] public bool Automatic { get; set; } = false;
    [Export] public float RangeSeconds { get; set; } = 1.5f;
    /// <summary>A cuántos píxeles de un rival rinde más. Es la distancia que buscan los bots.</summary>
    [Export] public float BestDistance { get; set; } = 370;
    /// <summary>Quien no ve a quien dispara no recibe ningún aviso (ver D2).</summary>
    [Export] public bool Silent { get; set; }
    /// <summary>Lo que queda de la velocidad al disparar y durante SlowSeconds después.</summary>
    [Export] public float FiringSpeedShare { get; set; } = 1;
    [Export] public float SlowSeconds { get; set; }
    [Export] public string Sound { get; set; } = "pistol";
    [Export] public string Pose { get; set; } = "gun";

    // Cañón añadido al dibujo, para distinguir de lejos qué arma lleva cada uno.
    [Export] public float BarrelLength { get; set; }
    [Export] public float BarrelWidth { get; set; }
    [Export] public Color BarrelColor { get; set; } = Colors.Black;

    /// <summary>Hasta dónde llega, en píxeles.</summary>
    public float Range => BulletSpeed * RangeSeconds * (1 - Slowdown / 2);
    /// <summary>Si explota, hasta dónde alcanza.</summary>
    [Export] public float BlastRadius { get; set; }
    /// <summary>Si su explosión alcanza también a los compañeros, aunque el modo no permita dañarlos.</summary>
    [Export] public bool HurtsMates { get; set; }
    /// <summary>Lo máximo que quita su explosión a un jugador.</summary>
    [Export] public int MaxPlayerDamage { get; set; } = int.MaxValue;
    /// <summary>Si rebota en las paredes. Revienta al dar a alguien o al acabar RangeSeconds.</summary>
    [Export] public bool Bounces { get; set; }
    /// <summary>Qué parte de la velocidad ha perdido al final de RangeSeconds. Depende solo del tiempo: así quien la descubre a medio camino la mueve igual.</summary>
    [Export] public float Slowdown { get; set; }
    /// <summary>Píxeles por tick a esa edad.</summary>
    public float StepAt(int age) => BulletSpeed * (1 - Slowdown * Mathf.Min(1, age / (float)LifetimeTicks)) / Engine.PhysicsTicksPerSecond;
    [Export] public Color BulletColor { get; set; } = new(1f, 0.9f, 0.35f);
    public int CooldownTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond / ShotsPerSecond);
    public int ReloadTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond * ReloadSeconds);
    public int SlowTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond * SlowSeconds);
    public int LifetimeTicks => Mathf.RoundToInt(Engine.PhysicsTicksPerSecond * RangeSeconds);
}
