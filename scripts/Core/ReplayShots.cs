using Godot;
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
        while (Time.GetTicksMsec() / 1000.0 < end && taken < 4)
        {
            await Frame();
            if (Session?.Replay is not { Playing: true } replay) continue;
            taken++;
            foreach (float at in new[] { 0.35f, 0.7f, 0.9f, 0.97f, 1f })
            {
                while (replay.Playing && replay.Progress < at) await Frame();
                if (!replay.Playing) break;
                if (at == 1) await Seconds(0.9);
                Save($"repeticion-{taken}-{at * 100:000}");
            }
            while (replay.Playing) await Frame();
            await Seconds(0.3);
            Save($"repeticion-{taken}-despues");
        }
        GD.Print($"REPLAY {taken} repeticiones");
        if (taken == 0) throw new System.Exception("no ha salido ninguna repetición");
    }

    private void Save(string name) => _host.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
    private async Task Seconds(double time) => await _host.ToSignal(_host.GetTree().CreateTimer(time), SceneTreeTimer.SignalName.Timeout);
    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
}
