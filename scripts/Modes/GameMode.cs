using Godot;
using System;
using System.Linq;

/// <summary>Columna del marcador.</summary>
public record ScoreColumn(string Title, Func<Player, int> Value);

/// <summary>Aviso en lo alto de la pantalla. Vacío si no hay nada que decir.</summary>
public readonly record struct Notice(string Text, bool Urgent);

/// <summary>
/// Reglas de un modo. SessionSystem gestiona la conexión y el ciclo; aquí se decide cómo
/// se empieza, quién puede dañar a quién, qué pasa al morir y cuándo termina.
/// Lo que se puede hacer, la puntuación y los avisos se consultan también en los clientes; el
/// resto solo se ejecuta en el servidor.
/// </summary>
public abstract class GameMode
{
    public const string Deathmatch = "deathmatch", LastStanding = "last-standing", Zombies = "zombies";

    protected SessionSystem Session { get; private set; }

    public abstract string Title { get; }
    public abstract string LevelPath { get; }
    public abstract bool CanHit(int shooter, Player victim);
    public abstract void Begin();
    public abstract bool IsOver { get; }

    public virtual void Tick() { }
    public virtual void End() { }
    public virtual void PlayerDied(Player victim, DamageInfo damage) { }
    public virtual void EnemyKilled(Player attacker) { }
    /// <summary>Puntos para ganar, o 0 si no se gana así.</summary>
    public virtual int ScoreLimit => 0;
    public virtual string ScoreName => "bajas";
    public virtual int Score(Player player) => player.Kills;
    public virtual ScoreColumn[] Columns { get; } = { new("Bajas", p => p.Kills), new("Muertes", p => p.Deaths) };

    public virtual bool CanShoot(int tick) => true;
    public virtual bool AllowsDamage => true;
    /// <summary>Si quien entra con la partida empezada juega ya o espera.</summary>
    public virtual bool JoinsAlive => true;
    /// <summary>Con los ojos de quién mira un muerto. Por defecto, sigue donde cayó.</summary>
    public virtual Player Spectated(Player dead) => dead;
    /// <summary>Zona en la que no se pierde vida, o null si es todo el mapa.</summary>
    public virtual Rect2? SafeArea(int tick) => null;
    /// <summary>Objetos de cada uno al empezar la ronda. 0 si el modo no los usa.</summary>
    public virtual int Barricades => 0;
    public virtual int Decoys => 0;
    public virtual Notice Notice(int tick, Player me) => default;

    /// <summary>Segundos que quedan, o -1 si el modo no tiene límite.</summary>
    public virtual int SecondsLeft => -1;

    public virtual Vector2 SpawnPosition(Player player) => Session.Level.PlayerSpawns[0];

    /// <summary>El punto cuyo rival más cercano está más lejos.</summary>
    protected Vector2 FarthestSpawn(Player player)
    {
        var rivals = Session.Players.Where(p => p != player && p.IsAlive).Select(p => p.Position).ToList();
        return Session.Level.PlayerSpawns
            .OrderByDescending(s => rivals.Count == 0 ? 0 : rivals.Min(r => r.DistanceSquaredTo(s)))
            .ThenBy(_ => GD.Randi()).First();
    }

    public static GameMode Create(string id, SessionSystem session)
    {
        GameMode mode = id switch
        {
            Zombies => new ZombiesMode(),
            LastStanding => new LastStandingMode(),
            _ => new DeathmatchMode(),
        };
        mode.Session = session;
        return mode;
    }
}
