using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Pone en escena cada momento de la partida (bajas, racha, muerte, bandera, zona, ronda, oleada y final) para verlos
/// y oírlos en vídeo. Juega sin red y con todos quietos. El vídeo lo graba Godot, con su sonido: tools/moments.sh.
/// </summary>
public class MomentFilm
{
    private const int Pistol = Loadout.Pistol;
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private GameStateManager State => Session.GameState;
    private Player Me => Session.LocalPlayer;
    private VisibilityMap Map => Session.Level.Visibility;
    private readonly Dictionary<Player, ControlState> _does = new();
    private Player[] Others => Session.Players.Where(p => p != Me).ToArray();
    private Player[] Rivals => Others.Where(p => !p.IsMate(Me)).ToArray();

    public MomentFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public MomentFilm Film;
        public ControlState Read(Player player) => Film._does.GetValueOrDefault(player);
    }

    public async Task Run()
    {
        await Until("empieza", () => Session?.LocalPlayer != null && State.CurrentState == GameState.Playing);
        foreach (Player p in Session.Players) p.Input.Controls = new Puppet { Film = this };
        PlayerSettings.Shake = true;
        switch (Session.Setup.Mode)
        {
            case GameMode.CaptureFlag: await Flag(); break;
            case GameMode.Domination: await Zone(); break;
            case GameMode.LastStanding: await Rounds(); break;
            case GameMode.Zombies: await Waves(); break;
            default: await Duel(); break;
        }
    }

    // --- Escenas ---

    private Vector2 _home;
    private float _way;

    /// <summary>Un sitio desde el que se ve lejos hacia un lado de la pantalla, sin el borde del mapa cerca.</summary>
    private void Settle()
    {
        Rect2 inside = (Session.Level.Bounds ?? default).Grow(-600);
        (_home, _way) = (
            from x in Enumerable.Range(0, 40)
            from y in Enumerable.Range(0, 40)
            let at = inside.Position + inside.Size * new Vector2(x, y) / 39
            where !Map.IsInsideWall(at, 60)
            from way in new[] { 0f, Mathf.Pi }
            let free = Mathf.Min(620, Enumerable.Range(-3, 7).Min(i => Map.FreeDistance(at, Vector2.FromAngle(way + i * 0.12f) * 620)))
            orderby free descending
            select (at, way)).First();
    }

    private Vector2 Ahead(float far, float turn = 0) => _home + Vector2.FromAngle(_way + turn) * far;

    private void Put(Player p, Vector2 at, float aim, int weapon = Pistol)
    {
        p.Respawn(at, 0);
        p.Weapons.Carried = new Loadout(Pistol, weapon);
        p.Weapons.Select(weapon);
        _does[p] = new ControlState { Aim = Vector2.FromAngle(aim) };
    }

    private void Away(params Player[] others)
    {
        Vector2 corner = Session.Level.PlayerSpawns.MaxBy(s => s.DistanceSquaredTo(_home));
        for (int i = 0; i < others.Length; i++) Put(others[i], corner + Vector2.Right * 62 * i, 0);
    }

    /// <summary>Apunta con la mirilla y dispara hasta que cae.</summary>
    private async Task Kill(Player victim)
    {
        for (int i = 0; i < 400 && victim.IsAlive; i++)
        {
            Aim(Me, victim.Position);
            bool automatic = Me.Weapons.Current.Automatic;
            _does[Me] = _does[Me] with { Fire = automatic || i % 4 < 2 };
            await Frames(1);
        }
        _does[Me] = _does[Me] with { Fire = false };
        Mark($"cae {victim.DisplayName}");
    }

    private void Aim(Player who, Vector2 at)
    {
        _does[who] = new ControlState { Aim = at - who.Position };
        if (who == Me && View3D.Current is { } view) Crosshair.Fixed = view.OnScreen(at, Space3D.GunHeight);
    }

    /// <summary>Que hayan vuelto todos: si no, aparecerían donde les toque a mitad de la escena.</summary>
    private Task Back() => Until("vuelven", () => Session.Players.All(p => p.IsAlive), 8);

    private static int Gun(string id) => Array.FindIndex(LoadoutScreen.Catalog, w => w.Id == id);

    private async Task Duel()
    {
        Settle();
        Player[] r = Rivals;
        Away(Others);
        Put(Me, _home, _way, Gun("machine_gun"));
        Put(r[0], Ahead(330), _way + Mathf.Pi);
        await Seconds(1.5);
        Mark("baja normal");
        await Kill(r[0]);
        await Seconds(1.6);

        await Back();
        Mark("tres seguidas");
        for (int i = 0; i < 3; i++) Put(r[i], Ahead(300 + 40 * i, (i - 1) * 0.3f), _way + Mathf.Pi);
        Me.Weapons.Refill();
        Put(Me, _home, _way, Gun("rifle"));
        await Seconds(0.6);
        for (int i = 0; i < 3; i++) { await Kill(r[i]); await Seconds(0.25); }
        await Seconds(1.8);

        await Back();
        Mark("escopeta de cerca");
        Put(r[0], Ahead(120), _way + Mathf.Pi);
        Put(Me, _home, _way, Gun("shotgun"));
        await Seconds(0.6);
        await Kill(r[0]);
        await Seconds(1.6);

        await Back();
        Mark("con medalla");
        Put(r[0], Ahead(380), _way + Mathf.Pi);
        Put(Me, _home, _way, Gun("rifle"));
        await Seconds(0.6);
        Session.GetNode<HUD>("UI/HUD").Medals.Show(new[] { Medal.IndexOf("surprise") });
        await Kill(r[0]);
        await Seconds(2.4);

        await Back();
        Mark("explosión");
        Put(r[0], Ahead(300), _way + Mathf.Pi);
        Put(r[1], Ahead(330, 0.25f), _way + Mathf.Pi);
        foreach (Player p in new[] { r[0], r[1] }) p.Health = 30;
        await Seconds(0.5);
        Session.Explode(Ahead(290, 0.12f), Me, Blast.Barrel);
        await Seconds(1.8);

        Mark("sin balas y recargar");
        Put(Me, _home, _way, Gun("shotgun"));
        for (int i = 0; i < 900 && Me.Weapons.Ammo > 0; i++) { _does[Me] = _does[Me] with { Fire = i % 4 < 2 }; await Frames(1); }
        _does[Me] = _does[Me] with { Fire = false };
        await Until("recarga", () => !Me.Weapons.Reloading, 6);
        await Seconds(0.8);

        await Back();
        Mark("apunto y lanzo un aparato");
        Put(Me, _home, _way);
        await Seconds(0.3);
        _does[Me] = new ControlState { Aim = Vector2.FromAngle(_way), Holding = 1, Distance = 400 };
        await Seconds(1);
        _does[Me] = _does[Me] with { Throw = true };
        await Seconds(0.2);
        _does[Me] = new ControlState { Aim = Vector2.FromAngle(_way) };
        await Seconds(2.5);

        await Back();
        Mark("me dan y caigo");
        Put(r[0], Ahead(330), _way + Mathf.Pi, Gun("machine_gun"));
        await Seconds(0.4);
        for (int i = 0; i < 400 && Me.IsAlive; i++) { Aim(r[0], Me.Position); _does[r[0]] = _does[r[0]] with { Fire = true }; await Frames(1); }
        _does[r[0]] = default;
        Mark("he caído");
        Session.GetNode<HUD>("UI/HUD").Hits.Show(HitKind.Blind, 2);
        await Until("vuelvo", () => Me.IsAlive, 12);
        Mark("vuelvo");
        await Seconds(1);
        Mark("clasificación");
        Input.ActionPress("scoreboard");
        await Seconds(1.2);
        Input.ActionRelease("scoreboard");
        await Seconds(0.3);

        Mark("la que cierra la partida");
        Away(Others);
        Put(Me, _home, _way, Gun("rifle"));
        Put(r[0], Ahead(340), _way + Mathf.Pi);
        if (Session.Mode.HasTeams) State.TeamScores = Me.Team == 1 ? new Vector2I(Session.Mode.ScoreLimit - 1, 3) : new Vector2I(3, Session.Mode.ScoreLimit - 1);
        else Me.Kills = Session.Mode.ScoreLimit - 1;
        await Seconds(0.8);
        await Kill(r[0]);
        await Until("acaba", () => State.CurrentState == GameState.GameOver, 5);
        await Seconds(5);
    }

    private async Task Flag()
    {
        Settle();
        var mode = (CaptureFlagMode)Session.Mode;
        int team = Me.Team, rival = 3 - team;
        Player thief = Rivals[0];
        foreach (Player p in Others) Put(p, _home, 0);
        await Seconds(1);
        Mark("robo la bandera");
        Put(Me, mode.Spot(rival), 0);
        await Seconds(2.6);
        Mark("la entrego");
        Put(Me, mode.Base(team) + Vector2.Right * 20, 0);
        await Seconds(3);
        Mark("nos la roban");
        Me.Respawn(mode.Base(team) + new Vector2(150, 0), 0);
        Put(thief, mode.Spot(team), 0);
        await Seconds(2.6);
        Mark("nos la ganan");
        Put(thief, mode.Base(rival), 0);
        await Seconds(3);
        Mark("punto que cierra, y perdemos");
        State.TeamScores = team == 1 ? new Vector2I(1, mode.ScoreLimit - 1) : new Vector2I(mode.ScoreLimit - 1, 1);
        Put(thief, mode.Spot(team), 0);
        await Seconds(1.2);
        Put(thief, mode.Base(rival), 0);
        await Until("acaba", () => State.CurrentState == GameState.GameOver, 5);
        await Seconds(5);
    }

    private async Task Zone()
    {
        Settle();
        var mode = (DominationMode)Session.Mode;
        Away(Others);
        Put(Me, mode.Spots[1], 0);
        Mark("tomo la zona");
        await Seconds(6.5);
        Put(Me, mode.Spots[1] + Vector2.Right * 260, 0);
        Mark("nos la quitan");
        Put(Rivals[0], mode.Spots[1], 0);
        Put(Rivals[1], mode.Spots[1] + Vector2.Down * 50, 0);
        await Seconds(7);
    }

    private async Task Rounds()
    {
        Settle();
        Player[] r = Rivals;
        await Until("se puede disparar", () => Session.Mode.CanShoot(Session.Netcode.Tick), 12);
        foreach (Player p in r.Skip(1)) p.Die();
        Put(Me, _home, _way, Gun("rifle"));
        Put(r[0], Ahead(330), _way + Mathf.Pi);
        await Seconds(0.8);
        Mark("gano la ronda");
        await Kill(r[0]);
        await Until("otra ronda", () => !State.RoundOver && Session.Mode.CanShoot(Session.Netcode.Tick), 20);
        Mark("caigo en la ronda");
        foreach (Player p in r.Skip(1)) p.Die();
        Put(Me, _home, _way, Gun("rifle"));
        Put(r[0], Ahead(330), _way + Mathf.Pi, Gun("machine_gun"));
        for (int i = 0; i < 400 && Me.IsAlive; i++) { Aim(r[0], Me.Position); _does[r[0]] = _does[r[0]] with { Fire = true }; await Frames(1); }
        _does[r[0]] = default;
        await Seconds(7);
    }

    private async Task Waves()
    {
        Settle();
        await Until("primera oleada", () => State.Wave > 0, 20);
        Put(Me, _home, _way, Gun("machine_gun"));
        for (int i = 0; i < 14; i++) Session.SpawnEnemy(Ahead(300 + 34 * (i % 5), (i - 7) * 0.07f), i % 4 == 0 ? EnemyKind.Runner : EnemyKind.Walker);
        Mark("muchos zombis");
        for (int i = 0; i < 1200 && Session.Enemies.All.Any(e => e.Health > 0); i++)
        {
            Me.Health = Me.FullHealth;
            if (Session.Enemies.All.Where(e => e.Health > 0 && Map.LineOfSight(Me.Position, e.Position)).MinBy(e => e.Position.DistanceSquaredTo(Me.Position)) is { } near) Aim(Me, near.Position);
            _does[Me] = _does[Me] with { Fire = i % 4 < 2 || Me.Weapons.Current.Automatic };
            if (i == 120) { Mark("el tanque"); Session.SpawnEnemy(Ahead(330), EnemyKind.Tank); }
            await Frames(1);
        }
        _does[Me] = default;
        Mark("lo que quede de la oleada");
        await Until("oleada superada", () => { foreach (Enemy e in Session.Enemies.All.ToList()) e.TakeDamage(new DamageInfo(9999, Me, Me.Position)); return State.Resting; }, 60);
        Mark("oleada superada");
        await Seconds(4);
        Mark("se acaba");
        Me.Die();
        await Until("acaba", () => State.CurrentState == GameState.GameOver, 10);
        await Seconds(5);
    }

    // --- Tiempo ---

    private static void Mark(string what) => GD.Print($"MOMENT {Engine.GetProcessFrames() / 30.0:0.00} s: {what}");

    private async Task Frames(int count) { for (int i = 0; i < count; i++) await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame); }

    /// <summary>En ticks: el vídeo va a su ritmo, no al del reloj.</summary>
    private async Task Seconds(double time)
    {
        int ticks = State.CurrentState == GameState.Playing ? 0 : -1, from = Session.Netcode.Tick;
        ulong frames = Engine.GetProcessFrames() + (ulong)(time * 30);
        while (ticks == 0 ? Session.Netcode.Tick < from + time * 60 && Engine.GetProcessFrames() < frames * 2 : Engine.GetProcessFrames() < frames) await Frames(1);
    }

    private async Task Until(string what, Func<bool> done, double limit = 30)
    {
        for (ulong end = Engine.GetProcessFrames() + (ulong)(limit * 30); !done(); await Frames(1))
            if (Engine.GetProcessFrames() > end) throw new Exception($"no se cumple: {what}");
    }
}
