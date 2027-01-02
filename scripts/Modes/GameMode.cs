using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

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
    public const string Deathmatch = "deathmatch", LastStanding = "last-standing", Teams = "teams", Zombies = "zombies",
        CaptureFlag = "capture-flag", Domination = "domination", KillConfirmed = "kill-confirmed";

    /// <summary>Si ese modo se juega por equipos.</summary>
    public static bool IsTeam(string id) => id is Teams or CaptureFlag or Domination or KillConfirmed;

    protected SessionSystem Session { get; private set; }

    /// <summary>Las reglas en una frase.</summary>
    public abstract string Summary { get; }
    public virtual string DefaultMap => MapInfo.Warehouse;
    public abstract bool CanHit(int shooter, Player victim);
    /// <summary>Justo antes de colocar a los jugadores al empezar una partida.</summary>
    public virtual void Prepare() { }
    public abstract void Begin();
    public abstract bool IsOver { get; }

    public virtual void Tick() { }
    public virtual void End() { }
    /// <summary>Alguien tiene pulsado el botón de usar. Se llama en cada tick.</summary>
    public virtual void Interact(Player player) { }
    /// <summary>Añade al mapa lo que sea propio del modo. También en los clientes.</summary>
    public virtual void Dress(Level level) { }
    /// <summary>Lo que se puede hacer donde está, o vacío.</summary>
    public virtual string Prompt(Player me) => "";
    public virtual int DamageOf(WeaponData weapon, Player attacker, Node2D target) => weapon.Damage;
    /// <summary>Un jugador recién creado, en esta partida.</summary>
    public virtual void Joined(Player player) { }
    /// <summary>Alguien ha caído, pero lo pueden reanimar.</summary>
    public virtual void PlayerFell(Player player) { }
    /// <summary>Un enemigo ha mordido a alguien.</summary>
    public virtual void Bitten(Player victim) { }
    /// <summary>A quién pueden perseguir los enemigos.</summary>
    public virtual System.Collections.Generic.IEnumerable<Player> Targets => Session.Players.Where(p => p.Standing);
    public virtual void PlayerDied(Player victim, DamageInfo damage) { }
    public virtual void EnemyKilled(Player attacker, Enemy enemy) { }
    /// <summary>Puntos para ganar, o 0 si no se gana así.</summary>
    public virtual int ScoreLimit => 0;
    public virtual string ScoreName => "bajas";
    public virtual int Score(Player player) => player.Kills;
    /// <summary>Si se juega en dos equipos (ver Player.Team).</summary>
    public virtual bool HasTeams => false;
    /// <summary>El bando de alguien si el modo lo fija. Con HasTeams se reparten solos.</summary>
    public virtual int TeamOf(Player player) => 0;
    /// <summary>Si los compañeros se estorban el paso.</summary>
    public virtual bool MatesBlock => false;
    /// <summary>Puntos de un equipo, 1 o 2.</summary>
    public virtual int TeamScore(int team) => 0;
    public virtual ScoreColumn[] Columns { get; } = { new("Bajas", p => p.Kills), new("Muertes", p => p.Deaths) };

    public virtual bool CanShoot(int tick) => true;
    /// <summary>Si alguien en concreto puede disparar.</summary>
    public virtual bool CanFire(Player player, int tick) => CanShoot(tick);
    /// <summary>Hasta dónde ve alguien, o 0 sin límite. Lo usa el servidor para decidir qué le envía.</summary>
    public virtual float SightOf(Player player) => Card.SightRange;
    /// <summary>Lo especial que está pasando: nombre, una línea y si va en grande.</summary>
    public virtual (string Title, string Rule, bool Big) Banner(int tick, Player me) => (Card.Title, CanShoot(tick) ? "" : Card.Description, !CanShoot(tick));
    public virtual bool AllowsDamage => true;
    /// <summary>Si las explosiones se encadenan (ver ChainReactions) y alcanzan a los compañeros.</summary>
    public virtual bool ChainsBlasts => false;
    /// <summary>Si quien entra con la partida empezada juega ya o espera.</summary>
    public virtual bool JoinsAlive => true;
    /// <summary>Con los ojos de quién mira un muerto. Por defecto, sigue donde cayó.</summary>
    public virtual Player Spectated(Player dead) => dead;
    /// <summary>Zona en la que no se pierde vida, o null si es todo el mapa.</summary>
    public virtual Rect2? SafeArea(int tick) => null;
    /// <summary>La regla especial de esta ronda, en los modos que las tienen.</summary>
    public virtual RoundCard Card => RoundCard.None;
    /// <summary>Los aparatos que hay en este modo. Cada uno tiene los suyos, o ninguno.</summary>
    public virtual Gadget[] Gadgets { get; } = System.Array.Empty<Gadget>();
    /// <summary>Usos de cada aparato cada vez que vuelve.</summary>
    public virtual int GadgetUses => 1;
    /// <summary>Con qué aparatos se empieza aquí, según lo que haya elegido cada uno.</summary>
    public GadgetSlots Equip(GadgetSlots chosen) => chosen.Fit(LaunchOptions.Gadgets == null ? Gadgets : GadgetInfo.All, FullUses);
    public int FullUses => LaunchOptions.Gadgets ?? GadgetUses;
    /// <summary>Segundos que tarda en volver un aparato desde que acaba su efecto, o null si vuelve con la siguiente ronda u oleada.</summary>
    public virtual int? RechargeSeconds(Gadget gadget) => null;
    /// <summary>Cuándo vuelven los que no vuelven con el tiempo, para decirlo en pantalla.</summary>
    public virtual string NextTurn => "próxima ronda";
    /// <summary>Tick en que vuelve un aparato si se usa en este.</summary>
    public int BackAt(Gadget gadget, int tick) => RechargeSeconds(gadget) is { } seconds ? tick + GadgetTiming.Of(gadget).EffectTicks + seconds * 60 : GadgetSlots.NextTurn;
    /// <summary>Tick en que vuelve si su efecto acaba en este, antes de tiempo.</summary>
    public int BackIfEnds(Gadget gadget, int tick) => RechargeSeconds(gadget) is { } seconds ? tick + seconds * 60 : GadgetSlots.NextTurn;
    /// <summary>Para los bots: un sitio que ahora conviene tapar con humo, o null.</summary>
    public virtual Vector2? CoverFor(Player bot) => null;
    /// <summary>La zona que hay que tomar que taparía un humo ahí, o null.</summary>
    public virtual (Vector2 Center, float Radius)? ZoneAt(Vector2 at) => null;
    /// <summary>Si ya se puede usar un aparato. También en la preparación, los que sirvan para prepararse.</summary>
    public virtual bool CanUse(Gadget gadget, int tick) => CanShoot(tick);
    /// <summary>Servidor: si la cámara de alguien sigue encendida. Por defecto, también mientras espera a volver.</summary>
    public virtual bool KeepsCamera(Player owner) => true;
    /// <summary>Con qué se empieza si aquí no vale lo que cada uno haya elegido.</summary>
    public virtual Loadout? FixedLoadout => null;
    /// <summary>Si quien cae espera a la siguiente ronda. Entonces se le enseña cómo ha sido.</summary>
    public virtual bool OneLife => false;
    /// <summary>A dónde tendría que ir un bot, o null si le da igual.</summary>
    public virtual EventGoal? GoalFor(Player bot) => null;
    /// <summary>Lo que alguien puede señalar a los suyos. Solo lo que todos ellos ya saben que está ahí.</summary>
    public virtual System.Collections.Generic.IEnumerable<MarkSpot> MarkSpots(Player by) =>
        Session.Players.Where(p => p.Downed && p.IsMate(by)).Select(p => new MarkSpot(p.Position, 50, MarkKind.Fallen, p.DisplayName));
    /// <summary>Si alguien guardaba él solo una zona de su equipo en la que estaba un rival (ver Medal).</summary>
    public virtual bool GuardsAlone(Player guard, Player rival) => false;
    public virtual Notice Notice(int tick, Player me) => default;

    /// <summary>Segundos que quedan, o -1 si el modo no tiene límite.</summary>
    public virtual int SecondsLeft => -1;

    public virtual Vector2 SpawnPosition(Player player) => Session.Level.PlayerSpawns[0];

    /// <summary>El punto cuyo rival más cercano está más lejos.</summary>
    /// <param name="allowed">Si se da, solo entre los que la cumplan.</param>
    protected Vector2 FarthestSpawn(Player player, Func<Vector2, bool> allowed = null)
    {
        var others = Session.Players.Where(p => p != player && p.IsAlive).ToList();
        var rivals = others.Where(p => !p.IsMate(player)).Select(p => p.Position).ToList();
        var taken = others.Select(p => p.Position).ToList();
        return Session.Level.PlayerSpawns.Where(s => allowed == null || allowed(s))
            // Nadie aparece a ciegas dentro de un humo, si hay otro sitio.
            .OrderBy(s => Session.Gadgets.Smokes.Any(c => c.Position.DistanceTo(s) < Smoke.Radius))
            .ThenByDescending(s => rivals.Count == 0 ? 0 : rivals.Min(r => r.DistanceSquaredTo(s)))
            .ThenBy(_ => GD.Randi()).Select(s => Beside(s, taken, Session.Level.Visibility)).First();
    }

    /// <summary>Si ya hay alguien en ese punto, al lado: ni encima de él, ni dentro de una pared, ni al otro lado de ella.</summary>
    public static Vector2 Beside(Vector2 spawn, IReadOnlyCollection<Vector2> taken, VisibilityMap map) => (
        from ring in Enumerable.Range(0, 4)
        from i in Enumerable.Range(0, ring == 0 ? 1 : 8)
        select spawn + Vector2.FromAngle(i * Mathf.Tau / 8) * 64 * ring)
            .Where(s => taken.All(t => t.DistanceTo(s) > 60) && !map.IsInsideWall(s, ProjectileSystem.PlayerRadius) && map.LineOfSight(spawn, s))
            .DefaultIfEmpty(spawn).First();

    public static string TitleOf(string id) => id switch { Zombies => "Zombies", LastStanding => "Último en pie", Teams => "Duelo por equipos", CaptureFlag => "Capturar la bandera", Domination => "Dominio", KillConfirmed => "Baja confirmada", _ => "Deathmatch" };

    public static GameMode Create(string id, SessionSystem session)
    {
        GameMode mode = id switch
        {
            Zombies => new ZombiesMode(),
            LastStanding => new LastStandingMode(),
            Teams => new TeamDeathmatchMode(),
            CaptureFlag => new CaptureFlagMode(),
            Domination => new DominationMode(),
            KillConfirmed => new KillConfirmedMode(),
            _ => new DeathmatchMode(),
        };
        mode.Session = session;
        return mode;
    }
}
