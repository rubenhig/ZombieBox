using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes de lanzar por encima de una pared (la guía, el vuelo y lo que ve un rival) y, en una partida de verdad,
/// de los avisos de haber dado. Lo usa tools/gadgets3d.sh con PROBE=throws3d, o con PROBE=hits3d y FIGHT=1.
/// </summary>
public class ThrowFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private VisibilityMap Map => Session.Level.Visibility;
    private Func<Player, ControlState> _does = _ => default;

    public ThrowFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public ThrowFilm Film;
        public ControlState Read(Player player) => Film._does(player);
    }

    private async Task Start()
    {
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frames(1);
        await Seconds(2);
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Crosshair.Fixed = new Vector2(-100, -100);
        Me.Input.Controls = new Puppet { Film = this };
    }

    public async Task Throws()
    {
        await Start();
        // A un sitio con una pared cerca y suelo detrás, hacia arriba y hacia abajo de la pantalla.
        foreach (var (name, side) in new[] { ("norte", -1), ("sur", 1) })
        {
            float? way = null;
            var legs = new BotControls(peaceful: true);
            _does = me => new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
            await Until(() => (way = Over(side)) != null, 60);
            if (way is not { } aim) { GD.Print($"THROWS sin sitio hacia el {name}"); continue; }
            _does = _ => default;
            await Seconds(0.3);
            float far = new[] { 330f, 300, 360, 270 }.FirstOrDefault(d => Hidden(aim, d), 330);
            Vector2 to = GadgetRules.Landing(Map, Me.Position, aim, far);
            await Aim($"{name}-1-guia", aim, far);
            // Señalando a la propia pared: cae al lado.
            (float first, float last) = Map.WallsBetween(Me.Position, to) is { } walls ? walls : (0.4f, 0.5f);
            await Aim($"{name}-2-guia-sobre-la-pared", aim, Me.Position.DistanceTo(to) * (first + last) / 2);
            _does = _ => new ControlState { Aim = Vector2.FromAngle(aim) };
            foreach (int ticks in new[] { 6, 15, 25 }) await Flight($"{name}-3-vuelo-{ticks:00}", Me.Position.Round(), to, GadgetRules.FlightTicks, ticks, mine: true);
            // Lo que ve quien no sabe de dónde sale: viene de detrás de la pared y cae a mi lado.
            Vector2 from = GadgetRules.Falling(to, Me.Position + Vector2.FromAngle(aim) * 20, GadgetRules.FallTicks);
            await Flight($"{name}-4-caida-ajena", from, (Me.Position + Vector2.FromAngle(aim) * 20).Round(), GadgetRules.FallTicks, 5, mine: false);
            // Y lo que lanza un rival a la vista hacia donde yo no veo.
            await Flight($"{name}-5-rival-hacia-detras", Me.Position.Round(), to, GadgetRules.FlightTicks, 25, mine: false);
        }
        await Task.WhenAll(_saving);
    }

    private async Task Aim(string name, float way, float distance)
    {
        _does = _ => new ControlState { Aim = Vector2.FromAngle(way), Holding = 1, Distance = distance };
        await Seconds(0.4);
        await Shot(name);
    }

    /// <summary>Un humo parado en ese tick de su vuelo, solo en esta pantalla.</summary>
    private async Task Flight(string name, Vector2 from, Vector2 to, int length, int ticks, bool mine)
    {
        Session.Gadgets.Clear();
        float now = Session.Netcode.ViewTick;
        Session.Gadgets.ViewTick = () => now;
        int start = (int)now - ticks;
        Session.Gadgets.Add(_held = new Smoke { Id = 7, Owner = mine ? Me.PeerId : 0, From = from, StartTick = start, Position = to, PopTick = start + length });
        await Shot(name);
        _held = null;
        Session.Gadgets.ViewTick = () => Session.Netcode.ViewTick;
        Session.Gadgets.Clear();
    }
    private Smoke _held;

    private bool Hidden(float way, float distance)
    {
        Vector2 wanted = Me.Position + Vector2.FromAngle(way) * distance, to = GadgetRules.Landing(Map, Me.Position, way, distance);
        return to.DistanceTo(wanted) < 2 && !Map.LineOfSight(Me.Position, to);
    }

    /// <summary>Una dirección hacia ese lado, con una pared que no ocupe más de la mitad del lanzamiento, o null.</summary>
    private float? Over(int side)
    {
        for (int i = -3; i <= 3; i++)
        {
            float way = side * Mathf.Pi / 2 + i * 0.12f;
            if (Hidden(way, 330) && Map.WallsBetween(Me.Position, Me.Position + Vector2.FromAngle(way) * 330) is { } walls && walls.First > 0.15f && walls.Last < 0.9f && walls.Last - walls.First < 0.5f) return way;
        }
        return null;
    }

    /// <summary>Juega como un bot y guarda cada aviso la primera vez que sale, y cuántas veces ha sonado.</summary>
    public async Task Hits()
    {
        PlayerSettings.Gadgets = GadgetSlots.Full(Gadget.Flash, Gadget.Smoke);
        await Start();
        var bot = new BotControls(peaceful: false, plansGadgets: true);
        _does = me =>
        {
            ControlState state = bot.Read(me);
            float far = Mathf.Min(300, Map.FreeDistance(me.Position, Vector2.FromAngle(me.Rotation) * 300));
            if (View3D.Current is { } view) Crosshair.Fixed = view.OnScreen(view.Actors.PlaceOf(me) + Vector2.FromAngle(me.Rotation) * far, Space3D.GunHeight);
            return state;
        };
        HitMarks marks = Session.GetNode("UI").FindChildren("*", "", true, false).OfType<HitMarks>().First();
        var missing = Enum.GetValues<HitKind>().ToList();
        double end = Time.GetTicksMsec() / 1000.0 + 150;
        while (missing.Count > 0 && Time.GetTicksMsec() / 1000.0 < end && Session.GameState.CurrentState == GameState.Playing)
        {
            await Frames(1);
            foreach (HitKind kind in missing.Where(marks.IsShowing).ToList())
            {
                missing.Remove(kind);
                await Shot($"aviso-{kind}", 2);
            }
        }
        foreach (HitKind kind in Enum.GetValues<HitKind>()) GD.Print($"THROWS {kind}: ha sonado {Session.Sound.Played.GetValueOrDefault(HitKindInfo.Sound(kind))} veces");
        if (missing.Count > 0) GD.Print($"THROWS no ha salido: {string.Join(", ", missing)}");
        await Task.WhenAll(_saving);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            // Con el tiempo parado en la imagen, la partida sigue y lo daría por acabado.
            if (_held != null && !Session.Gadgets.Smokes.Contains(_held)) Session.Gadgets.Add(_held);
            await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
    private async Task Seconds(double time) => await _host.ToSignal(_host.GetTree().CreateTimer(time), SceneTreeTimer.SignalName.Timeout);
    private async Task Until(Func<bool> done, double limit)
    {
        double end = Time.GetTicksMsec() / 1000.0 + limit;
        while (!done() && Time.GetTicksMsec() / 1000.0 < end) await Frames(1);
    }

    private readonly List<Task> _saving = new();
    private async Task Shot(string name, int frames = 3)
    {
        Offscreen.Idle = false;
        await Frames(frames);
        Image image = _host.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        Offscreen.Idle = true;
        _saving.Add(Task.Run(() => image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"))));
    }
}
