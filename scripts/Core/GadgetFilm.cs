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
        await Until(() => Session.Gadgets.Flights.Any(), 3);
        _state.Throw = false;
        await Seconds(0.1);
        await Shot("2-no-listo");
        _state.Holding = 0;
        await Seconds(0.3);

        // Las demás las pone esta pantalla, con el tiempo parado en el instante que interesa.
        if (Session.Level.Bounds is { } map) way = (map.GetCenter() - Me.Position).Angle();
        Vector2 at = GadgetRules.Landing(Session.Level.Visibility, Me.Position, way, 280);
        await Frozen("3-vuelo", at, -17);
        await Frozen("3-vuelo-final", at, -6);
        await Frozen("4-creciendo", at, 9);
        await Frozen("4-fuera", at, 200);
        await Frozen("6-deshaciendose", at, Smoke.GrowTicks + Smoke.FullTicks + 24);

        // Dentro, con alguien pegado.
        puppet.Does = me => Rivals(700).FirstOrDefault() is { } rival
            ? new ControlState { Move = me.Position.DistanceTo(rival.Position) > 62 ? (rival.Position - me.Position).Normalized() : Vector2.Zero, Aim = rival.Position - me.Position }
            : new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
        await Until(() => Rivals(68).Any(), 20);
        Player close = Rivals(75).FirstOrDefault();
        if (close == null) GD.Print("GADGETS nadie cerca");
        await Frozen("5-dentro", Me.Position.Lerp(close?.Position ?? Me.Position, 0.5f) + new Vector2(18, -12), 200);

        // Seis a la vez, para ver lo que cuestan.
        puppet.Does = _ => default;
        Engine.MaxFps = 0;
        double without = await Cost();
        // Con el tiempo parado: dibujar con el procesador puede tardar más de lo que dura una.
        float still = Session.Netcode.ViewTick;
        Session.Gadgets.ViewTick = () => still;
        for (int i = 0; i < 6; i++) Cloud(Me.Position + Vector2.FromAngle(i * Mathf.Tau / 6 + 0.3f) * 300, 60);
        double with = await Cost();
        await Shot("7-seis");
        GD.Print($"GADGETS gráfica: {without:0.00} ms sin humo, {with:0.00} ms con seis nubes");
        await Task.WhenAll(_saving);
    }

    /// <summary>Una nube con esa edad, en ticks desde que se abre: negativa, aún en el aire.</summary>
    private async Task Frozen(string name, Vector2 at, int age)
    {
        Session.Gadgets.Clear();
        float now = Session.Netcode.ViewTick;
        Session.Gadgets.ViewTick = () => now;
        Cloud(at, age);
        await Shot(name);
        Session.Gadgets.ViewTick = () => Session.Netcode.ViewTick;
        _held.Clear();
        Session.Gadgets.Clear();
    }

    private async Task<double> Cost()
    {
        Offscreen.Idle = false;
        View3D.Current.Measure(true);
        await Frames(5);
        double sum = 0;
        for (int i = 0; i < 10; i++)
        {
            await Frames(1);
            sum += View3D.Current.GpuMilliseconds;
        }
        return sum / 10;
    }

    private void Cloud(Vector2 at, int age)
    {
        int pop = (int)Session.Netcode.ViewTick - age;
        var smoke = new Smoke { Id = ++_nextId, Owner = -1, From = Me.Position, StartTick = pop - GadgetRules.FlightTicks, Position = at, PopTick = pop };
        _held.Add(smoke);
        Session.Gadgets.Add(smoke);
    }

    /// <summary>Con el tiempo parado en la imagen, la partida sigue y las daría por acabadas.</summary>
    private void Keep() { foreach (Smoke s in _held) if (!Session.Gadgets.Smokes.Contains(s)) Session.Gadgets.Add(s); }
    private readonly List<Smoke> _held = new();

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

    private async Task Frames(int count) { for (int i = 0; i < count; i++, Keep()) await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Seconds(double time) => await _host.ToSignal(_host.GetTree().CreateTimer(time), SceneTreeTimer.SignalName.Timeout);
    private async Task Until(Func<bool> done, double limit)
    {
        double end = Time.GetTicksMsec() / 1000.0 + limit;
        while (!done() && Time.GetTicksMsec() / 1000.0 < end) await Frames(1);
    }

    private readonly List<Task> _saving = new();
    private async Task Shot(string name)
    {
        Offscreen.Idle = false;
        await Frames(3);
        Image image = _host.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        Offscreen.Idle = true;
        _saving.Add(Task.Run(() => image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"))));
    }
}
