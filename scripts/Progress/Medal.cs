using System;

/// <summary>
/// Lo que se sabe de una baja en el momento de hacerla. Solo números: las cuentas están en MedalJudge y
/// las condiciones, en Medal. Los tiempos van en ticks; los que no han pasado valen Never.
/// </summary>
public readonly record struct KillFacts()
{
    public const int Never = int.MaxValue;

    /// <summary>La primera baja de la partida.</summary>
    public bool First { get; init; }
    /// <summary>Bajas sin morir, contando esta, o 0 si quien la hace ya ha caído. Y las que llevaba la víctima.</summary>
    public int Streak { get; init; }
    public int VictimStreak { get; init; }
    /// <summary>Vida de quien la hace.</summary>
    public int Health { get; init; }
    /// <summary>Si ha sido con una bala y viendo a la víctima.</summary>
    public bool InSight { get; init; }
    /// <summary>Si ha sido con una bala a través de un humo suyo que les impedía verse.</summary>
    public bool ThroughOwnSmoke { get; init; }
    public float Distance { get; init; }
    /// <summary>Lo que se ha movido en el último medio segundo, en píxeles.</summary>
    public float Moved { get; init; } = float.MaxValue;
    /// <summary>En el segundo antes del primer impacto, cuánto tiempo lo tuvo a la vista la víctima.</summary>
    public int SeenBefore { get; init; } = Never;
    /// <summary>Hace cuánto mató la víctima a un compañero, y hace cuánto hirió a uno que sigue vivo.</summary>
    public int MateKilledAgo { get; init; } = Never;
    public int MateHurtAgo { get; init; } = Never;
    /// <summary>Vida que le habían quitado los compañeros en los últimos segundos.</summary>
    public int MateDamage { get; init; }
    /// <summary>Cuántos de los que le atacaban a la vez han caído a sus manos, contando a esta víctima si era uno.</summary>
    public int AttackersBeaten { get; init; }
    /// <summary>Guardaba él solo una zona de su equipo y la víctima había entrado.</summary>
    public bool GuardedZone { get; init; }
}

/// <summary>
/// Una medalla: premia una buena jugada en el momento. No es un logro: se puede ganar muchas veces y no
/// desbloquea nada. Regla al añadir una: solo puede decir algo de quien la gana, de quien ya ha caído o de lo
/// que sale en el aviso de bajas, y solo se le enseña a quien la gana.
/// Por la red viaja su posición; si un día se guardan, que sea por Id, que no debe cambiar.
/// </summary>
/// <param name="Won">Con qué baja se gana, o null si no es por una baja (ver MedalJudge.Give).</param>
public record Medal(string Id, string Title, string Description, Func<KillFacts, bool> Won = null)
{
    public const string Flag = "flag", Lookout = "lookout";
    private const int Second = 60;

    /// <summary>Las que más dicen de una jugada, primero: es el orden en que se enseñan.</summary>
    public static readonly Medal[] All =
    {
        new("outnumbered", "Uno contra dos", "Elimina a dos rivales que te atacaban a la vez", k => k.AttackersBeaten >= 2),
        new("surprise", "Por sorpresa", "Elimina a alguien que apenas pudo verte antes de tu primer impacto", k => k.InSight && k.SeenBefore <= Second / 2),
        new("smoke", "Cortina de humo", "Elimina a alguien a través de tu propio humo", k => k.ThroughOwnSmoke),
        new("guard", "Cerrojo", "Elimina a un rival que había entrado en la zona que guardabas tú solo", k => k.GuardedZone),
        new(Flag, "Bandera a salvo", "Recupera la bandera de tu equipo"),
        new(Lookout, "Vigía", "Un compañero elimina a un rival que había descubierto tu cámara"),
        new("saviour", "Salvador", "Elimina a quien estaba hiriendo a un compañero", k => k.MateHurtAgo <= 2 * Second),
        new("revenge", "Venganza", "Elimina a quien acaba de matar a un compañero", k => k.MateKilledAgo <= 5 * Second),
        new("relay", "Relevo", "Remata a un rival al que un compañero había dejado a medias", k => k.MateDamage >= 70),
        new("last_breath", "Último aliento", "Elimina a alguien con menos de 15 de vida", k => k.Health is > 0 and < 15),
        new("steady", "Mano firme", "Elimina a alguien desde lejos y sin moverte", k => k.InSight && k.Distance >= 500 && k.Moved < 8),
        new("spoiler", "Aguafiestas", "Elimina a alguien que llevaba tres bajas o más sin morir", k => k.VictimStreak >= 3),
        new("streak5", "Racha de cinco", "Cinco bajas sin morir", k => k.Streak == 5),
        new("streak3", "Racha de tres", "Tres bajas sin morir", k => k.Streak == 3),
        new("first", "Primera baja", "Consigue la primera baja de la partida", k => k.First),
    };

    public static int IndexOf(string id) => Array.FindIndex(All, m => m.Id == id);
}
