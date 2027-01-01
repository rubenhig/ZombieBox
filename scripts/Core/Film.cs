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
/// (--picture-every). Con --pair guarda también la misma imagen en 2D. La usa tools/view3d.sh.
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
        // Sin imágenes ni vídeo se mide el rendimiento, sin límite de fps.
        bool measuring = LaunchOptions.Video == null && LaunchOptions.PictureEvery <= 0;
        var meter = new FrameMeter();
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Counted(meter);
        for (double end = Now() + 1.5; Now() < end;) await Counted(meter);
        if (measuring) meter.PrintEntry(View3D.Current?.LoadSeconds ?? 0);
        if (View3D.Current is { } shown) CheckAim(shown);
        // El escritorio encoge la ventana si no cabe en el monitor; lo que se dibuja, no.
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), Size.X, Size.Y);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        await Frame();
        using Process encoder = LaunchOptions.Video == null ? null : StartEncoder();
        using var queue = new BlockingCollection<byte[]>(90);
        Task writer = Task.Run(() => { foreach (byte[] data in queue.GetConsumingEnumerable()) encoder.StandardInput.BaseStream.Write(data); });
        double start = Now(), nextPicture = LaunchOptions.PictureEvery > 0 ? 0 : double.MaxValue;
        int pictures = 0, written = 0;
        if (measuring) Engine.MaxFps = 0; // aquí, porque Offscreen pone el suyo al empezar
        if (measuring) View3D.Current?.Measure(true);
        for (int i = 0; measuring && i < 10; i++) await Frame(); // lo que tarda la gráfica llega unos frames después
        meter = new FrameMeter();
        int enemies = 0, seen = 0;
        double last = start;
        while (Now() - start < LaunchOptions.Seconds)
        {
            Offscreen.Idle = encoder == null && !measuring;
            PointAhead();
            MoveCrowd((float)(Now() - last));
            // Con el ratón fuera, el juego se lo pregunta al sistema en cada frame y espera. Quien juega lo tiene dentro.
            Input.ParseInputEvent(new InputEventMouseMotion { Position = Crosshair.Fixed ?? default, GlobalPosition = Crosshair.Fixed ?? default });
            if (LaunchOptions.Clouds > 0) KeepClouds();
            last = Now();
            await Counted(meter);
            double at = Now() - start;
            enemies = Math.Max(enemies, Session.Enemies.All.Count());
            seen = Math.Max(seen, Session.Enemies.All.Count(e => e.Visible) + Session.Players.Count(p => p.Visible && p.IsAlive));
            if (encoder != null && at * VideoRate >= written)
            {
                if (writer.IsFaulted) throw writer.Exception;
                Image image = _host.GetViewport().GetTexture().GetImage();
                if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
                byte[] data = image.GetData();
                // Si un frame ha tardado, se repite: el vídeo dura lo que ha durado la partida.
                for (; written <= at * VideoRate; written++) queue.TryAdd(data, 1000);
            }
            // Se espera un poco a que haya gente a la vista.
            if (at < nextPicture || pictures > 0 && !Busy() && at < nextPicture + LaunchOptions.PictureEvery) continue;
            Offscreen.Idle = false;
            await Frame(); // uno solo: si dibujarlo tarda un segundo, en el siguiente ya faltan datos de la red y los demás no están
            nextPicture = Now() - start + LaunchOptions.PictureEvery;
            pictures++;
            Save(Shot(), $"{pictures:00}");
            if (Session.Viewed is { } eye) GD.Print($"FILM {pictures:00}: en {eye.Position.Round()}, a {Mathf.RadToDeg(eye.Rotation):0} grados");
            if (!LaunchOptions.Pair || View3D.Current is not { } view) continue;
            view.ShowFlat(true);
            for (int i = 0; i < 3; i++) await Frame();
            Save(Shot(), $"{pictures:00}-2d");
            view.ShowFlat(false);
        }
        Offscreen.Idle = false;
        queue.CompleteAdding();
        await writer;
        await Task.WhenAll(_saving);
        encoder?.StandardInput.Close();
        encoder?.WaitForExit();
        if (measuring) meter.Print();
        GD.Print($"FILM {meter.Frames / LaunchOptions.Seconds:0} fps, hasta {enemies} enemigos y {seen} personajes a la vista, " +
            $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} dibujos, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} triángulos");
    }

    private async Task Counted(FrameMeter meter)
    {
        await Frame();
        meter.Count();
    }

    private bool Busy() => Session.Players.Count(p => p != Session.Viewed && p.Visible && p.IsAlive && View3D.Current?.Frame.Grow(-100).HasPoint(p.Position) != false)
        + Session.Enemies.All.Count(e => e.Visible) / 3 >= 2;

    /// <summary>Con --crowd 40, zombis de mentira alrededor de quien mira hasta que se vean 40, para medir lo que cuestan.</summary>
    private void MoveCrowd(float delta)
    {
        if (LaunchOptions.Crowd == 0 || View3D.Current is not { } view) return;
        while (_crowd.Count < LaunchOptions.Crowd) _crowd.Add(view.Actors.Make(CharacterModels.Monsters[_crowd.Count % CharacterModels.Monsters.Count], true));
        int real = Session.Enemies.All.Count(e => e.Visible);
        for (int i = 0; i < _crowd.Count; i++)
        {
            // Entre los de verdad y estos, tantos como se ha pedido.
            if (i < real)
            {
                _crowd[i].Shade(0, true, delta);
                continue;
            }
            float turn = i * 2.4f + (float)Now() * 0.3f;
            Vector2 way = Vector2.FromAngle(turn);
            Vector2 at = view.Frame.GetCenter() + way * (120 + i * 9);
            // Como los de verdad, nunca dentro de una pared: el que no cabe espera fuera de la imagen.
            if (Session.Level.Visibility.Walls.Any(w => w.Grow(24).HasPoint(at))) at = new Vector2(-2000, -2000);
            _crowd[i].Pose(at, turn + Mathf.Pi / 2, way.Orthogonal() * (i % 3 * 80), false, delta);
            _crowd[i].Shade(1, true, delta);
        }
    }
    private readonly List<Character3D> _crowd = new();

    /// <summary>Con --clouds 6, tantas nubes a la vez alrededor de quien mira, solo en esta pantalla.</summary>
    private void KeepClouds()
    {
        if (Session.Viewed is not { } me) return;
        _clouds.RemoveAll(c => !Session.Gadgets.Smokes.Contains(c));
        while (_clouds.Count < LaunchOptions.Clouds)
        {
            Vector2 at = me.Position + Vector2.FromAngle(++_thrown * 2.4f) * 260;
            int pop = (int)Session.Netcode.ViewTick - Smoke.GrowTicks;
            var smoke = new Smoke { Id = 9000 + _thrown, Owner = -1, From = me.Position, StartTick = pop - GadgetRules.FlightTicks, Position = at, PopTick = pop };
            _clouds.Add(smoke);
            Session.Gadgets.Add(smoke);
        }
    }
    private readonly List<Smoke> _clouds = new();
    private int _thrown;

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
