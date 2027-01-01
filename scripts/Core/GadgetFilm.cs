using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes de los aparatos en 3D: apuntar, contra una pared, sin estar listo, el vuelo y el humo por fuera, por
/// dentro y al deshacerse. Las nubes las pone esta pantalla, para elegir el momento. Lo usa tools/gadgets3d.sh.
/// </summary>
public class GadgetFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private ControlState _state;
    private int _nextId = 9000;

    public GadgetFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public Func<Player, ControlState> Does;
        public ControlState Read(Player player) => Does(player);
    }

    public async Task Run()
    {
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frames(1);
        await Seconds(2);
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Crosshair.Fixed = new Vector2(-100, -100);
        var puppet = new Puppet { Does = _ => _state };
        Me.Input.Controls = puppet;

        // A un sitio con gente a la vista, para ver que no se pintan encima de nadie.
        var legs = new BotControls(peaceful: true);
        puppet.Does = me => new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
        await Until(() => Open(330, 9999) != null && Open(120, 230) != null && Rivals(420).Any(), 12);

        puppet.Does = _ => _state;
        Player seen = Rivals(420).FirstOrDefault();
        float way = seen != null ? (seen.Position - Me.Position).Angle() : Open(330, 9999) ?? 0;
        _state = new ControlState { Aim = Vector2.FromAngle(way), Holding = 1, Distance = seen != null ? Me.Position.DistanceTo(seen.Position) + 30 : 320 };
        await Seconds(0.4);
        await Shot("1-apuntar");
        way = Open(120, 230) ?? 0;
        (_state.Aim, _state.Distance) = (Vector2.FromAngle(way), 400);
        await Seconds(0.3);
        await Shot("2-pared");

        way = Open(330, 9999) ?? 0;
        (_state.Aim, _state.Distance) = (Vector2.FromAngle(way), 330);
        await Seconds(0.3);
        _state.Throw = true;
        await Frames(3);
        (_state.Throw, _state.Holding) = (false, 0);
        await Until(() => Session.Gadgets.Flights.Any(f => f.Progress > 0.42f), 2);
        await Shot("3-vuelo");
        await Until(() => Session.Gadgets.Flights.Any(f => f.Progress > 0.8f), 2);
        await Shot("3-vuelo-final");
        (_state.Holding, _state.Distance) = (1, 250);
        await Seconds(0.15);
        await Shot("2-no-listo");
        _state.Holding = 0;
        await Seconds(1.2);
        await Shot("4-fuera");

        // Las demás las pone esta pantalla, en el instante que interesa.
        Session.Gadgets.Clear();
        Vector2 at = Me.Position + Vector2.FromAngle(way) * 250;
        Cloud(at, 9);
        await Shot("4-creciendo");
        Session.Gadgets.Clear();
        Cloud(at, Smoke.GrowTicks + Smoke.FullTicks + 20);
        await Shot("6-deshaciendose");
        Session.Gadgets.Clear();

        // Dentro, con alguien pegado.
        puppet.Does = me => Rivals(700).FirstOrDefault() is { } rival
            ? new ControlState { Move = me.Position.DistanceTo(rival.Position) > 62 ? (rival.Position - me.Position).Normalized() : Vector2.Zero, Aim = rival.Position - me.Position }
            : new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
        await Until(() => Rivals(68).Any(), 20);
        if (Rivals(75).FirstOrDefault() is { } close) Cloud(Me.Position.Lerp(close.Position, 0.5f) + new Vector2(18, -12), 200);
        else GD.Print("GADGETS nadie cerca");
        await Shot("5-dentro");
        Session.Gadgets.Clear();

        // Seis a la vez, para ver lo que cuestan.
        puppet.Does = _ => default;
        Engine.MaxFps = 0;
        double without = await Cost();
        for (int i = 0; i < 6; i++) Cloud(Me.Position + Vector2.FromAngle(i * Mathf.Tau / 6 + 0.3f) * 300, 60);
        double with = await Cost();
        await Shot("7-seis");
        GD.Print($"GADGETS gráfica: {without:0.00} ms sin humo, {with:0.00} ms con seis nubes");
        await Task.WhenAll(_saving);
    }

    private async Task<double> Cost()
    {
        View3D.Current.Measure(true);
        await Frames(20);
        double sum = 0;
        for (int i = 0; i < 90; i++)
        {
            await Frames(1);
            sum += View3D.Current.GpuMilliseconds;
        }
        return sum / 90;
    }

    private void Cloud(Vector2 at, int age)
    {
        int pop = (int)Session.Netcode.ViewTick - age;
        Session.Gadgets.Add(new Smoke { Id = ++_nextId, Owner = -1, From = at, StartTick = pop - GadgetRules.FlightTicks, Position = at, PopTick = pop });
    }

    private IEnumerable<Player> Rivals(float reach) => Session.Players.Where(p => p != Me && p.Visible && p.IsAlive && p.Visuals.Clarity > 0.9f && p.Position.DistanceTo(Me.Position) < reach).OrderBy(p => p.Position.DistanceTo(Me.Position));

    /// <summary>Una dirección en la que la primera pared queda entre esas distancias, o null.</summary>
    private float? Open(float least, float most)
    {
        for (int i = 0; i < 48; i++)
        {
            float angle = i * 17 % 48 * Mathf.Tau / 48, free = Session.Level.Visibility.FreeDistance(Me.Position, Vector2.FromAngle(angle) * 1000);
            if (free > least && free < most) return angle;
        }
        return null;
    }

    private async Task Frames(int count) { for (int i = 0; i < count; i++) await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Seconds(double time) => await _host.ToSignal(_host.GetTree().CreateTimer(time), SceneTreeTimer.SignalName.Timeout);
    private async Task Until(Func<bool> done, double limit)
    {
        double end = Time.GetTicksMsec() / 1000.0 + limit;
        while (!done() && Time.GetTicksMsec() / 1000.0 < end) await Frames(1);
    }

    private readonly List<Task> _saving = new();
    private async Task Shot(string name)
    {
        await Frames(2);
        Image image = _host.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        _saving.Add(Task.Run(() => image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"))));
    }
}
