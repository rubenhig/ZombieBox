using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Junta en un solo golpe lo que pasa en la partida: la baja, la racha, los objetivos, la oleada y el final. Solo
/// escucha lo que el servidor ya ha confirmado a este jugador y reparte: el sonido, la cámara, la mirilla y los avisos.
/// No decide nada de la partida y no adelanta ninguna baja.
/// </summary>
public partial class MomentSystem : Node
{
    /// <summary>Segundos entre la última baja y el final para decir que lo ha cerrado ella.</summary>
    private const double Closing = 0.8;
    /// <summary>Lo que se espera al acabar: se ve caer al último, y mientras llegan los puntos de cada uno.</summary>
    private const double Settle = 0.55;

    public SessionSystem Session { get; set; }
    public HUD Hud { get; set; }

    public KillRun Run { get; } = new();
    public Pushes Pushes { get; } = new();
    public MomentQueue Banner { get; } = new();

    /// <summary>Con qué ha caído cada uno, para empujarlo según el arma.</summary>
    private readonly Dictionary<int, (WeaponData Weapon, double When)> _fallen = new();
    private double _now, _mineAt = -99, _overFor, _lightAt = -99, _dryAt = -99;
    private string _mine = "";
    private float _crowd;
    private bool _watching, _ended, _roundOver, _resting, _reloading;
    private int _zones, _tags, _killsBefore, _health, _gun, _ammo;
    private Vector2I _holders, _scores, _returns;

    private GameStateManager State => Session.GameState;
    private bool Playing => State.CurrentState == GameState.Playing;
    private bool Zombies => Session.Mode is ZombiesMode;

    public override void _Ready()
    {
        ProcessPriority = 5; // con el estado de este frame y antes de dibujar
        Session.Projectiles.ImpactShown += (at, way, body, _) => { if (body) Pushes.Hit(at, way, _now); };
        Session.Netcode.ExplosionShown += (at, radius) =>
        {
            Pushes.Blast(at, radius, _now);
            if (Session.LocalPlayer is { } me && me.Position.DistanceTo(at) < radius) Hud.Hurt.From((at - me.Position).Angle());
        };
        Session.Netcode.Wounded += angle => Hud.Hurt.From(angle);
        Session.GetNode("World/Entities/Enemies").ChildExitingTree += node => { if (node is Enemy enemy) EnemyGone(enemy); };
        State.StateChanged += state =>
        {
            Forget();
            if ((GameState)state == GameState.Playing) Run.Restart();
        };
        State.RoundStarted += Forget;
    }

    /// <summary>Otra ronda u otra partida: lo de antes ya no cuenta.</summary>
    private void Forget()
    {
        if (State.CurrentState != GameState.GameOver)
        {
            Run.Died();
            _mineAt = -99;
            _watching = false;
        }
        Banner.Clear();
        _fallen.Clear();
        _ended = false;
        _overFor = 0;
    }

    // --- Bajas ---

    /// <summary>El servidor confirma una baja.</summary>
    public void Killed(string victim, int victimId, string weapon, int killerId)
    {
        _fallen[victimId] = (LoadoutScreen.Catalog.FirstOrDefault(w => w.DisplayName == weapon), _now);
        if (Session.LocalPlayer is not { } me) return;
        if (victimId == me.PeerId) Run.Died();
        Player body = Session.FindPlayer(victimId);
        if (killerId != me.PeerId || victimId == killerId || Zombies || body != null && me.IsMate(body)) return;
        Run.Add(_now);
        (_mine, _mineAt) = (victim, _now);
        Hud.Hits.Finish(Run.Burst);
        Hud.Medals.Kill(victim, Run.Streak, Run.Title);
        Session.Sound.Play("kill");
        Session.Sound.Play("kill_note", Run.Pitch);
        if (body != null) Session.Effects.Jolt((body.Position - me.Position).LimitLength(1) * Mathf.Min(13, 8 + 1.5f * Run.Burst));
        View3D.Current?.Actors.Flourish(me);
    }

    /// <summary>Un zombi menos. Caen a decenas: solo un toque, más bajo cuantos más caigan a la vez.</summary>
    public void KilledEnemy()
    {
        Hud.Hits.Show(HitKind.Kill, 1);
        _crowd = Mathf.Min(_crowd + 1, 6);
        if (_now - _lightAt < 0.09) return;
        _lightAt = _now;
        Session.Sound.Play("kill_light", (float)GD.RandRange(0.95, 1.06), -1.5f * _crowd);
    }

    /// <summary>Hacia dónde sale empujado quien cae ahí, en píxeles.</summary>
    public Vector2 PushOf(Vector2 at, int id = 0) => Pushes.For(at, _now, _fallen.TryGetValue(id, out var f) && _now - f.When < 1 ? f.Weapon : null);

    /// <summary>Uno grande que cae a la vista se nota en el suelo, lo haya eliminado quien lo haya eliminado.</summary>
    private void EnemyGone(Enemy enemy)
    {
        if (!Playing || enemy.Kind.Scale < 1.3f || !enemy.Visible || enemy.Modulate.A < 0.3f || Session.Viewed is not { } me) return;
        Session.Sound.PlayAt("big_fall", enemy.Position);
        float near = Mathf.Clamp(1.3f - me.Position.DistanceTo(enemy.Position) / 700, 0, 1);
        Session.Effects.Jolt(Vector2.Down * 12 * near);
    }

    // --- Cada frame ---

    public override void _Process(double delta)
    {
        _now += delta;
        _crowd = Mathf.MoveToward(_crowd, 0, (float)delta * 4);
        if (Banner.Step(delta) is { } next) Tell(next);
        if (Session.Mode == null || Session.LocalPlayer is not { } me) return;
        if (State.CurrentState == GameState.GameOver && !_ended)
        {
            if (_overFor == 0 && WonByMe(me)) Close(me);
            _overFor += delta;
            if (_overFor >= Settle) Finish(me);
        }
        if (!Playing)
        {
            if (State.CurrentState != GameState.GameOver) _watching = false;
            return;
        }
        if (_watching)
        {
            Watch(me);
            WatchGun(me);
            if (me.Health < _health) Hud.Hurt.Show((_health - me.Health) / (float)me.FullHealth);
        }
        Remember(me);
    }

    private void Say(Moment what)
    {
        if (Banner.Add(what)) Tell(what);
    }

    private void Tell(Moment what)
    {
        Hud.Banner.Show(what);
        if (what.Sound != "") Session.Sound.Play(what.Sound);
    }

    private void Watch(Player me)
    {
        foreach (Moment m in Flags(me)) Say(m);
        if (Session.Mode is DominationMode zones)
            foreach (Moment m in Moments.Zones(me.Team, _zones, State.ZoneOwners, z => me.IsAlive && me.Position.DistanceTo(zones.Spots[z]) < DominationMode.Radius + 20, DominationMode.Names)) Say(m);
        if (Session.Mode is KillConfirmedMode && me.Wins > _tags) Say(new(Moment.Small, "Baja confirmada", "", Sign.Tag, Side.Ours, "tag", 1.1));
        if (Zombies && State.Resting && !_resting && State.Wave > 0) Say(Moments.Wave(State.Wave, me.Kills - _killsBefore));
        if (State.RoundOver && !_roundOver) RoundDone(me);
    }

    private IEnumerable<Moment> Flags(Player me) => Session.Mode is not CaptureFlagMode ? Enumerable.Empty<Moment>()
        : Moments.Flags(me.PeerId, me.Team, (_holders, State.FlagHolders), (_scores, State.TeamScores), (_returns, State.FlagReturns), id => Session.FindPlayer(id)?.DisplayName ?? "Alguien");

    private bool ClosedByMe => _now - _mineAt < Closing + Settle;

    /// <summary>Si la partida la ha ganado esa baja: no si ha acabado por tiempo, ni donde lo que puntúa es otra cosa.</summary>
    private bool WonByMe(Player me) => ClosedByMe && Session.Mode is not ObjectiveMode && State.SecondsLeft != 0 && MatchEnd.Of(Session.Mode, Session.Ranking.ToList(), me).Side == Side.Ours;

    private void RoundDone(Player me)
    {
        bool won = State.RoundWinner == me.DisplayName;
        if (won && ClosedByMe) Close(me);
        Say(won ? new(Moment.Great, "¡Ronda tuya!", ClosedByMe ? $"El último, {_mine}" : "Eres quien queda en pie", Sign.Crown, Side.Ours, "round_won", 2.6)
            : State.RoundWinner == "" ? new(Moment.Great, "Ronda sin ganador", "Nadie puntúa", Sign.Crown, Side.Nobody, "round_lost", 2.2)
            : new(Moment.Great, $"Ronda para {State.RoundWinner}", "", Sign.Crown, Side.Theirs, "round_lost", 2.2));
    }

    /// <summary>La baja que cierra la ronda o la partida pesa más.</summary>
    private void Close(Player me)
    {
        Session.Sound.Play("kill_close");
        Hud.Hits.Finish(5);
    }

    private void Finish(Player me)
    {
        _ended = true;
        List<Player> ranking = Session.Ranking.ToList();
        MatchEnd end = MatchEnd.Of(Session.Mode, ranking, me);
        string closing = Flags(me).FirstOrDefault(m => m.Weight == Moment.Great).Detail?.Split(". ")[0] is { } flag ? me.PeerId == _holders[2 - me.Team] ? "Con tu bandera" : flag
            : WonByMe(me) ? $"Con tu baja a {_mine}" : "";
        string detail = Zombies ? $"{me.Kills} bajas tuyas" : closing != "" ? closing : end.Winner;
        Hud.Finale.Play(Zombies ? $"Oleada {State.Wave}" : end.Word, detail, Zombies ? Side.Nobody : end.Side);
        Session.Sound.Play(Zombies || end.Side == Side.Nobody ? "match_end" : end.Side == Side.Ours ? "win" : "lose");
        _watching = false;
    }

    /// <summary>Quedarse sin balas y acabar de recargar: se oyen sin mirar el número.</summary>
    private void WatchGun(Player me)
    {
        WeaponHolder guns = me.Weapons;
        if (!me.Standing || guns.Index != _gun) return;
        if (_reloading && !guns.Reloading && guns.Ammo == guns.Current.MagazineSize) Session.Sound.Play("reload_done");
        // El último disparo deja el cerrojo atrás; apretar sin balas, también se oye.
        bool empty = guns.Ammo == 0 && (_ammo > 0 || me.Input.Firing && !_firing);
        if (empty && _now - _dryAt > 0.25)
        {
            _dryAt = _now;
            Session.Sound.Play("dry");
        }
    }
    private bool _firing;

    private void Remember(Player me)
    {
        _watching = true;
        if (Zombies && State.Resting != _resting && !State.Resting) _killsBefore = me.Kills;
        (_holders, _scores, _returns, _zones, _tags) = (State.FlagHolders, State.TeamScores, State.FlagReturns, State.ZoneOwners, me.Wins);
        (_roundOver, _resting, _health) = (State.RoundOver, State.Resting, me.Health);
        (_gun, _ammo, _reloading, _firing) = (me.Weapons.Index, me.Weapons.Ammo, me.Weapons.Reloading, me.Input.Firing);
    }
}
