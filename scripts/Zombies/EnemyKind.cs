using Godot;

public enum EnemyBehaviour
{
    /// <summary>Va a por el jugador más cercano y muerde.</summary>
    Chaser,
    /// <summary>Mantiene la distancia y dispara.</summary>
    Shooter,
    /// <summary>Va a por el más cercano y explota al llegar o al morir.</summary>
    Bomber,
}

/// <summary>
/// Un tipo de enemigo. Son solo datos: para añadir uno basta con ponerlo en All, siempre al final,
/// porque por la red viaja su posición.
/// </summary>
/// <param name="Damage">De cada mordisco. Un corazón son 34.</param>
/// <param name="FromWave">Oleada en la que aparece por primera vez.</param>
/// <param name="Weight">Cuánto abunda frente a los demás.</param>
public record EnemyKind(string Title, int Health, float Speed, int Damage, int Points, int FromWave, int Weight)
{
    public const float BaseRadius = 20;

    public EnemyBehaviour Behaviour { get; init; }
    public float Scale { get; init; } = 1;
    public Color Tint { get; init; } = Colors.White;
    public float Radius => BaseRadius * Scale;

    // Posiciones en All.
    public const int Walker = 0, Runner = 1, Tank = 2, Demon = 3, Bomber = 4;

    public static readonly EnemyKind[] All =
    {
        new("Zombi", 26, 115, 34, 60, 1, 10),
        new("Corredor", 26, 225, 34, 80, 2, 5) { Scale = 0.9f, Tint = new Color(1f, 0.85f, 0.45f) },
        // No pasa de 28 de radio: tiene que caber por un hueco de una casilla.
        new("Tanque", 340, 80, 67, 250, 4, 2) { Scale = 1.4f, Tint = new Color(0.65f, 0.75f, 1f) },
        new("Demonio", 68, 130, 34, 130, 5, 3) { Behaviour = EnemyBehaviour.Shooter, Tint = new Color(1f, 0.45f, 0.45f) },
        new("Explosivo", 26, 170, 0, 100, 7, 3) { Behaviour = EnemyBehaviour.Bomber, Tint = new Color(0.55f, 1f, 0.5f) },
    };
}
