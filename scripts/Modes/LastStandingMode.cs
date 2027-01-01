using Godot;
using System.Linq;

/// <summary>
/// Rondas a una vida: gana la ronda quien queda vivo y la partida quien llega antes al límite.
/// La caja se cierra y fuera de ella se pierde vida, para que nadie pueda esconderse siempre.
/// Del servidor solo llegan el tick en que empezó la ronda y hacia dónde se cierra: el resto
/// se calcula igual en todas partes.
/// </summary>
public class LastStandingMode : GameMode
{
    private const int TicksPerSecond = 60, RoundOverTicks = 4 * TicksPerSecond;
    private const int BoxDamageInterval = 30, BoxDamage = 8;
    private const int WarningSeconds = 15;
    /// <summary>Lo que dura la preparación. Siempre lo mismo, sea cual sea la carta.</summary>
    private const int PrepTicks = 5 * TicksPerSecond;
    /// <summary>Parte de la ronda (100 s) que pasa antes de que la caja empiece a cerrarse.</summary>
    private const float WaitShare = 0.4f;

    private int _nextRoundAt, _round;
    private readonly System.Random _random = new();

    private GameStateManager State => Session.GameState;
    private int RoundTicks => State.RoundSeconds * TicksPerSecond;
    /// <summary>Ticks desde que se puede disparar. Negativo durante la preparación.</summary>
    private int FightTick(int tick) => tick - State.RoundStart - PrepTicks;

    public override string Summary => $"Una vida, la caja se encoge: gana quien quede en pie en {Session.ScoreLimit} rondas";
    public override bool CanHit(int shooter, Player victim) => true;
    public override bool CanShoot(int tick) => FightTick(tick) >= 0;
    public override bool AllowsDamage => !State.RoundOver && CanShoot(Session.Netcode.Tick);
    public override RoundCard Card => RoundCard.All[Mathf.Clamp(State.Card, 0, RoundCard.All.Length - 1)];
    public override Gadget[] Gadgets { get; } = { Gadget.Smoke, Gadget.Camera };
    /// <summary>En la preparación solo se puede poner la cámara.</summary>
    public override bool CanUse(Gadget gadget, int tick) => gadget == Gadget.Camera ? !State.RoundOver : CanShoot(tick);
    /// <summary>La cámara se apaga al caer su dueño y al acabar la ronda.</summary>
    public override bool KeepsCamera(Player owner) => owner.IsAlive && !State.RoundOver;
    public override int GadgetUses => Card.GadgetUses;
    public override Loadout? FixedLoadout => Card.Loadout;
    public override bool JoinsAlive => false;
    public override bool OneLife => true;

    public override int ScoreLimit { get; } = LaunchOptions.Rounds ?? 5;
    public override string ScoreName => "rondas";
    public override int Score(Player player) => player.Wins;
    public override ScoreColumn[] Columns { get; } = { new("Rondas", p => p.Wins), new("Bajas", p => p.Kills) };

    public override bool IsOver => Session.Players.Count() < 2 || Session.Players.Any(p => p.Wins >= ScoreLimit);

    public override int SecondsLeft
    {
        get
        {
            int fight = FightTick(Session.Netcode.Tick);
            return Mathf.CeilToInt(Mathf.Max(0, fight < 0 ? -fight : RoundTicks - fight) / (float)TicksPerSecond);
        }
    }

    /// <summary>De 0 (sin empezar a cerrarse) a 1 (cerrada del todo).</summary>
    private float Closed(int tick)
    {
        float wait = RoundTicks * WaitShare;
        return Mathf.Clamp((FightTick(tick) - wait) / (RoundTicks - wait), 0, 1);
    }

    public override Rect2? SafeArea(int tick)
    {
        if (Session.Level?.Bounds is not { } full || State.RoundSeconds == 0) return null;
        float closed = Closed(tick);
        Vector2 from = full.Position.Lerp(State.BoxCenter, closed), to = full.End.Lerp(State.BoxCenter, closed);
        return new Rect2(from, to - from);
    }

    public override Notice Notice(int tick, Player me)
    {
        if (State.RoundOver) return new(State.RoundWinner == "" ? "Empate: nadie puntúa" : $"Ronda para {State.RoundWinner}", false);
        int fight = FightTick(tick);
        if (fight < 0) return new("Prepárate: aún no se puede disparar", false);
        if (me.IsAlive && SafeArea(tick) is { } area && !area.HasPoint(me.Position)) return new("¡Estás fuera de la caja!", true);
        float wait = (RoundTicks * WaitShare - fight) / TicksPerSecond;
        return wait <= 0 ? new("La caja se cierra", true) : wait <= WarningSeconds ? new($"La caja se cierra en {Mathf.CeilToInt(wait)}", false) : default;
    }

    // --- Servidor ---

    public override void Begin()
    {
        StartRound();
    }

    /// <summary>Antes de repartir a la gente: la carta decide qué llevan.</summary>
    public override void Prepare()
    {
        _round = 0;
        DrawCard();
    }

    private void DrawCard()
    {
        State.Card = RoundCard.Pick(_round, State.Card, _random);
        State.RoundSeconds = Mathf.RoundToInt((LaunchOptions.RoundSeconds ?? 100) * Card.Length);
        if (State.Card != 0) GD.Print($"LastStandingMode: Card {Card.Id}");
    }

    private void StartRound()
    {
        State.BoxCenter = PickCenter();
        State.RoundWinner = "";
        State.RoundOver = false;
        State.RoundStart = Session.Netcode.Tick;
        Session.Feats.RoundStarted();
    }

    public override void Tick()
    {
        int tick = Session.Netcode.Tick;
        if (State.RoundOver)
        {
            if (tick < _nextRoundAt) return;
            _round++;
            DrawCard();
            Session.RespawnAll();
            StartRound();
            return;
        }
        if (!CanShoot(tick)) return;

        if (tick % BoxDamageInterval == 0 && SafeArea(tick) is { } area)
            foreach (Player player in Session.Players.Where(p => p.IsAlive && !area.HasPoint(p.Position)).ToList())
                player.TakeDamage(new DamageInfo(BoxDamage, null, player.Position, Cause: DeathCause.Box));

        if (Session.AlivePlayers > 1) return;
        Player winner = Session.Players.FirstOrDefault(p => p.IsAlive);
        if (winner != null)
        {
            winner.Wins++;
            Session.Feats.RoundWon(winner, Card.Health);
        }
        State.RoundWinner = winner?.DisplayName ?? "";
        State.RoundOver = true;
        _nextRoundAt = tick + RoundOverTicks;
        GD.Print($"LastStandingMode: Round for {winner?.Name ?? "nobody"}");
    }

    public override void PlayerDied(Player victim, DamageInfo damage)
    {
        victim.Deaths++;
        if (damage.Attacker != null && damage.Attacker != victim) damage.Attacker.Kills++;
        _watching[victim] = damage.Attacker;
    }

    private readonly System.Collections.Generic.Dictionary<Player, Player> _watching = new();

    /// <summary>Al caer se sigue a quien te mató y, si también cae, a otro que quede vivo.</summary>
    public override Player Spectated(Player dead)
    {
        if (_watching.TryGetValue(dead, out Player watched) && GodotObject.IsInstanceValid(watched) && watched.IsAlive && !watched.IsQueuedForDeletion()) return watched;
        return _watching[dead] = Session.Players.FirstOrDefault(p => p.IsAlive) ?? dead;
    }

    public override Vector2 SpawnPosition(Player player) => FarthestSpawn(player);

    /// <summary>Un sitio con suelo, no muy cerca del borde.</summary>
    private Vector2 PickCenter()
    {
        if (Session.Level.Bounds is not { } full) return Vector2.Zero;
        Vector2 center = full.GetCenter();
        for (int i = 0; i < 50; i++)
        {
            Vector2 at = full.Position + full.Size * new Vector2((float)GD.RandRange(0.25, 0.75), (float)GD.RandRange(0.25, 0.75));
            center = ((at / TextLevel.Cell).Floor() + Vector2.One / 2) * TextLevel.Cell;
            if (!Session.Level.Visibility.IsInsideWall(center)) break;
        }
        return center;
    }
}
