using System.Linq;

/// <summary>
/// Oleada con tema: no trae reglas, solo decide quién viene. Son solo datos y se anuncia y viaja
/// por la red como un evento más.
/// </summary>
public class WaveTheme : WaveEvent
{
    public override string Id { get; }
    public override string Title { get; }
    public override string Description { get; }
    /// <summary>Cuántos vienen frente a una oleada normal.</summary>
    public float Share { get; }
    /// <summary>Qué tipos, por su posición en EnemyKind.All, y cuántas partes pone cada uno.</summary>
    public (int Kind, int Parts)[] Mix { get; }
    /// <summary>Un tema no estrena a nadie: antes hay que haberlos visto a todos.</summary>
    public override int FromWave => Mix.Max(m => EnemyKind.All[m.Kind].FromWave) + 1;

    private WaveTheme(string id, string title, string description, float share, params (int, int)[] mix) =>
        (Id, Title, Description, Share, Mix) = (id, title, description, share, mix);

    public static readonly WaveTheme[] All =
    {
        new("pack", "Jauría", "Vienen los corredores. Juntaos y cubríos la espalda", 0.7f, (EnemyKind.Runner, 1)),
        new("move", "Mudanza", "Vienen los tanques entre los demás. Disparad todos al mismo", 0.9f, (EnemyKind.Walker, 7), (EnemyKind.Tank, 1)),
        new("fireworks", "Fuegos artificiales", "Los explosivos son vuestras bombas. Disparadles cuando estén rodeados", 1, (EnemyKind.Walker, 3), (EnemyKind.Bomber, 1)),
    };

    public override bool Step() => true;
}
