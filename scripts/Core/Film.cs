using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Graba la partida mientras juega el bot: un vídeo (--video) y una imagen cada cierto tiempo
/// (--picture-every). Con --view3d guarda también la misma imagen en 2D. La usa tools/view3d.sh.
/// </summary>
public class Film
{
    private const int VideoRate = 30;
    private static readonly Vector2I Size = new(1920, 1080);
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");

    public Film(Node host) => _host = host;

    public async Task Run()
    {
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frame();
        await _host.ToSignal(_host.GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        if (View3D.Current is { } shown) CheckAim(shown);
        // El escritorio encoge la ventana si no cabe en el monitor; lo que se dibuja, no.
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), Size.X, Size.Y);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        await Frame();
        using Process encoder = LaunchOptions.Video == null ? null : StartEncoder();
        using var queue = new BlockingCollection<byte[]>(90);
        Task writer = Task.Run(() => { foreach (byte[] data in queue.GetConsumingEnumerable()) encoder.StandardInput.BaseStream.Write(data); });
        double start = Now(), nextPicture = LaunchOptions.PictureEvery > 0 ? 0 : double.MaxValue;
        int pictures = 0, written = 0, frames = 0;
        // Sin imágenes ni vídeo se mide el rendimiento, sin límite de fps.
        bool measuring = encoder == null && LaunchOptions.PictureEvery <= 0;
        if (measuring) Engine.MaxFps = 0;
        var took = new List<double>();
        int enemies = 0, seen = 0;
        double last = start;
        while (Now() - start < LaunchOptions.Seconds)
        {
            PointAhead();
            await Frame();
            double at = Now() - start;
            took.Add(Now() - last);
            last = Now();
            enemies = Math.Max(enemies, Session.Enemies.All.Count());
            seen = Math.Max(seen, Session.Enemies.All.Count(e => e.Visible) + Session.Players.Count(p => p.Visible && p.IsAlive));
            frames++;
            if (encoder != null && at * VideoRate >= written)
            {
                if (writer.IsFaulted) throw writer.Exception;
                Image image = _host.GetViewport().GetTexture().GetImage();
                if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
                byte[] data = image.GetData();
                // Si un frame ha tardado, se repite: el vídeo dura lo que ha durado la partida.
                for (; written <= at * VideoRate; written++) queue.TryAdd(data, 1000);
            }
            if (at < nextPicture) continue;
            nextPicture = at + LaunchOptions.PictureEvery;
            pictures++;
            Save(Shot(), $"{pictures:00}");
            if (Session.Viewed is { } eye) GD.Print($"FILM {pictures:00}: en {eye.Position.Round()}, a {Mathf.RadToDeg(eye.Rotation):0} grados");
            if (View3D.Current is not { } view) continue;
            if (LaunchOptions.Compare) { await Compare(view, $"{pictures:00}"); continue; }
            view.ShowFlat(true);
            for (int i = 0; i < 3; i++) await Frame();
            Save(Shot(), $"{pictures:00}-2d");
            view.ShowFlat(false);
        }
        queue.CompleteAdding();
        await writer;
        await Task.WhenAll(_saving);
        encoder?.StandardInput.Close();
        encoder?.WaitForExit();
        took.Sort();
        GD.Print($"FILM {frames / LaunchOptions.Seconds:0} fps{(measuring ? " sin límite" : "")}, el 1 % peor a {1 / took[(int)(took.Count * 0.99)]:0}, hasta {enemies} enemigos y {seen} personajes a la vista, " +
            $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} dibujos, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} triángulos");
    }

    /// <summary>El mismo instante con cada aspecto: el juego no avanza mientras tanto.</summary>
    private async Task Compare(View3D view, string name)
    {
        // Parado del todo: ni ticks, ni efectos que se apagan. La vista sigue dibujando.
        (Engine.TimeScale, _host.GetTree().Paused) = (0, true);
        view.ProcessMode = Session.Fog.ProcessMode = _host.ProcessMode = Node.ProcessModeEnum.Always;
        for (int i = 0; i < 4; i++) await Frame();
        Look before = Look.Current;
        for (int i = 0; i < Look.All.Length; i++)
        {
            view.Use(Look.All[i]);
            for (int wait = 0; wait < 4; wait++) await Frame();
            Save(Shot(), $"{name}-aspecto{i}");
        }
        view.Use(before);
        view.ProcessMode = Session.Fog.ProcessMode = Node.ProcessModeEnum.Inherit;
        (Engine.TimeScale, _host.GetTree().Paused) = (1, false);
    }

    /// <summary>La mirilla, donde apunta el bot.</summary>
    private void PointAhead()
    {
        if (View3D.Current is not { } view || Session?.LocalPlayer is not { IsAlive: true } me) { Crosshair.Fixed = new Vector2(-100, -100); return; }
        float far = Session.Level.Visibility.FreeDistance(me.Position, Vector2.FromAngle(me.Rotation) * 330);
        Crosshair.Fixed = view.OnScreen(view.Actors.PlaceOf(me) + Vector2.FromAngle(me.Rotation) * far, Space3D.GunHeight);
    }

    /// <summary>En 3D, el punto del juego que se saca de la pantalla tiene que dibujarse justo bajo la mirilla.</summary>
    private static void CheckAim(View3D view)
    {
        float worst = 0;
        for (int i = 0; i < 24; i++)
        {
            var screen = new Vector2(100 + i % 6 * 344, 90 + i / 6 * 300);
            worst = Mathf.Max(worst, view.OnScreen(view.Under(screen, Space3D.GunHeight), Space3D.GunHeight).DistanceTo(screen));
        }
        GD.Print($"FILM puntería: como mucho {worst:0.000} px entre la mirilla y el punto al que se dispara");
        if (worst > 0.5f) throw new Exception("la mirilla no está donde se dispara");
    }

    private static double Now() => Time.GetTicksUsec() / 1e6;
    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);

    private Image Shot()
    {
        Image image = _host.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        return image;
    }

    /// <summary>Comprimir la imagen tarda: se hace aparte para no dar un tirón a la partida.</summary>
    private void Save(Image image, string name) => _saving.Add(Task.Run(() => image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"))));
    private readonly List<Task> _saving = new();

    private Process StartEncoder()
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardInput = true, UseShellExecute = false };
        foreach (string a in $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Size.X}x{Size.Y} -r {VideoRate} -i - -c:v libx264 -preset ultrafast -crf 14 -pix_fmt yuv420p -movflags +faststart".Split(' ')) info.ArgumentList.Add(a);
        info.ArgumentList.Add(LaunchOptions.Video);
        return Process.Start(info);
    }
}
