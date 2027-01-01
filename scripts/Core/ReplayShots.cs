using Godot;
using System.Linq;
using ZombieBox.Netcode;
using System.IO;
using System.Threading.Tasks;

/// <summary>Guarda imágenes de la repetición, desde que empieza hasta que acaba, y dice cuánto cuesta. La usa tools/replay.sh.</summary>
public class ReplayShots
{
    private static readonly Vector2I Size = new(1920, 1080);
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");

    public ReplayShots(Node host) => _host = host;

    public async Task Run()
    {
        double end = Time.GetTicksMsec() / 1000.0 + LaunchOptions.Seconds;
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), Size.X, Size.Y);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        int taken = 0;
        string before = "";
        while (Time.GetTicksMsec() / 1000.0 < end && taken < 4)
        {
            Offscreen.Idle = true;
            await Frame();
            // Fuera de las partidas por rondas no llega ninguna: se monta una inventada, sin esperar a caer.
            if (Session is { Level: not null, LocalPlayer: { } me } && Session.GameState.CurrentState == GameState.Playing && Session.Mode is not LastStandingMode && !Session.Replay.Playing)
            {
                if (taken == 0) await Seconds(1.5);
                before = Cost();
                Session.Replay.Play(Staged(me, taken), Session.Level, Session.Players.FirstOrDefault(p => p != me) ?? me, me);
            }
            if (Session?.Replay is not { Playing: true } replay) { if (Session?.Viewed != null) before = Cost(); continue; }
            taken++;
            GD.Print($"REPLAY {taken} antes: {before}");
            foreach (float at in new[] { 0.35f, 0.7f, 0.9f, 0.97f, 1f })
            {
                while (replay.Playing && replay.Progress < at) await Frame();
                if (!replay.Playing) break;
                if (at == 1) await Seconds(0.9);
                await Shot($"repeticion-{taken}-{at * 100:000}");
                if (at == 0.7f) GD.Print($"REPLAY {taken} durante: {Cost()}");
            }
            while (replay.Playing) await Frame();
            await Seconds(0.3);
            await Shot($"repeticion-{taken}-despues");
            GD.Print($"REPLAY {taken} cerrada: {Cost()}");
        }
        GD.Print($"REPLAY {taken} repeticiones");
        if (taken == 0) throw new System.Exception("no ha salido ninguna repetición");
    }

    /// <summary>Uno cruza por delante de otro, que lo tumba al tercer tiro. Cada vez, en otro sitio del mapa.</summary>
    private Replay Staged(Player me, int which)
    {
        VisibilityMap map = Session.Level.Visibility;
        var random = new System.Random(11 + which);
        Vector2 size = Session.Level.Bounds?.Size ?? new Vector2(1920, 1080);
        bool Free(Vector2 p) => !map.IsInsideWall(p, 30);
        Vector2 from, to, run;
        do
        {
            from = new Vector2(random.Next(200, (int)size.X - 200), random.Next(200, (int)size.Y - 200));
            to = from + Vector2.FromAngle((float)random.NextDouble() * Mathf.Tau) * random.Next(230, 430);
            run = Vector2.FromAngle((to - from).Angle() + Mathf.Pi / 2) * 260;
        }
        while (!Free(from) || !Free(to) || !map.LineOfSight(from, to) || !Free(to - run) || map.LineOfSight(from, to - run));
        var replay = new Replay { KillerId = 2, VictimId = me.PeerId };
        for (int i = 0; i < Replay.Samples; i++)
        {
            Vector2 victim = to - run * (1 - i / (Replay.Samples - 1f));
            replay.Killer[i] = (from, Mathf.LerpAngle((to - run - from).Angle(), (to - from).Angle(), i / (Replay.Samples - 1f)));
            replay.Victim[i] = (victim, run.Angle());
        }
        foreach (int tick in new[] { 118, 130, 142 }) replay.Shots.Add(new ReplayShot(tick, true, from, (Replay.At(replay.Victim, tick + 8).Value.Position - from).Angle(), 0));
        replay.Barrels.Add(new ReplayBarrel(from + (to - from).Orthogonal().Normalized() * 90, 255));
        // En la segunda, disparó a través del humo; en la tercera lo tumbó una explosión.
        if (which == 1) replay.Smokes.Add(new ReplaySmoke((from + to) / 2, 40));
        if (which == 2) (replay.BlastAt, replay.BlastRadius) = (to + new Vector2(50, 20), 170);
        return replay;
    }

    private static string Cost() => $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} dibujos, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} triángulos";

    private async Task Shot(string name)
    {
        // Dibujar puede tardar segundos: mientras, la repetición se para.
        Session.Replay.SetProcess(false);
        Offscreen.Idle = false;
        for (int i = 0; i < 2; i++) await Frame();
        Save(name);
        Offscreen.Idle = true;
        for (int i = 0; i < 2; i++) await Frame();
        Session.Replay.SetProcess(true);
    }
    private void Save(string name) => _host.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
    private async Task Seconds(double time) => await _host.ToSignal(_host.GetTree().CreateTimer(time), SceneTreeTimer.SignalName.Timeout);
    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
}
