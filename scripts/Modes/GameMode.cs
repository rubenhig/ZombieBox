using Godot;
using System.Linq;

/// <summary>
/// Reglas de un modo. SessionSystem gestiona la conexión y el ciclo; aquí se decide cómo
/// se empieza, quién puede dañar a quién, qué pasa al morir y cuándo termina.
/// CanHit se consulta también en los clientes; el resto solo se ejecuta en el servidor.
/// </summary>
public abstract class GameMode
{
    public const string Deathmatch = "deathmatch", Zombies = "zombies";

    protected SessionSystem Session { get; private set; }

    public abstract string LevelPath { get; }
    public abstract bool CanHit(int shooter, Player victim);
    public abstract void Begin();
    public abstract bool IsOver { get; }

    public virtual void Tick() { }
    public virtual void End() { }
    public virtual void PlayerDied(Player victim, DamageInfo damage) { }
    public virtual void EnemyKilled(Player attacker) { }
    /// <summary>Bajas para ganar, o 0 si no se gana así.</summary>
    public virtual int KillLimit => 0;
    /// <summary>Segundos que quedan, o -1 si el modo no tiene límite.</summary>
    public virtual int SecondsLeft => -1;

    public virtual Vector2 SpawnPosition(Player player) => Session.Level.PlayerSpawns[0];

    public static GameMode Create(string id, SessionSystem session)
    {
        GameMode mode = id == Zombies ? new ZombiesMode() : new DeathmatchMode();
        mode.Session = session;
        return mode;
    }
}
