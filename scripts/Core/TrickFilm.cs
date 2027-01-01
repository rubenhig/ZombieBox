using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes de la cegadora y de la cámara en 3D, lanzándolas de verdad contra el servidor. Cegado, comprueba en
/// cada frame que no se dibuja a nadie ni ninguna luz de más allá de lo cercano. Lo usa tools/gadgets3d.sh con PROBE=tricks3d.
/// </summary>
public class TrickFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private FlashSystem Flashes => Session.Gadgets.Flashes;
    private CameraSystem Cameras => Session.Cameras;
    private float Tick => Session.Netcode.Tick;

    private ControlState _state;
    private Func<Player, ControlState> _does;
    private Player _dressed;
    private int _blindFrames;
    private bool _wasBlind;
    private readonly List<string> _seenBlind = new();

    public TrickFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public TrickFilm Film;
        public ControlState Read(Player player)
        {
            if (Film._does != null) return Film._does(player);
            ControlState now = Film._state;
            Film._state.Throw = false; // una sola vez
            return now;
        }
    }

    public async Task Run()
    {
        PlayerSettings.Gadgets = GadgetSlots.Full(Gadget.Flash, Gadget.Camera);
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frames(1);
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Crosshair.Fixed = new Vector2(-100, -100);
        if (Session.Mode is CaptureFlagMode) { await Teams(); return; }
        await Until("llevo los dos", () => Me?.Gadgets[1] == Gadget.Flash && Me.Gadgets[2] == Gadget.Camera, 30);
        var legs = new BotControls(peaceful: true);
        Vector2 middle = Session.Level.Bounds?.GetCenter() ?? Vector2.Zero;
        float way = 0;

        // A un sitio abierto.
        _does = me => new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
        await Until("sitio abierto", () => Open(400) != null, 15, must: false);
        way = Open(400) ?? (middle - Me.Position).Angle();
        _does = null;
        _state = new ControlState { Aim = Vector2.FromAngle(way) };
        await Seconds(1.5); // que llegue la vista

        _state = new ControlState { Aim = Vector2.FromAngle(way), Holding = 1, Distance = 280 };
        await Seconds(0.5);
        await Shot("cegadora-1-apuntar");
        _state.Holding = 2;
        await Seconds(0.4);
        await Shot("camara-1-apuntar");

        // De espaldas: se ve entera y no ciega.
        await Throw(1, () => Flashes.All.Any(f => f.IsMine));
        Flash mine = Flashes.All.Last(f => f.IsMine);
        _state.Aim = -Vector2.FromAngle(way);
        await Until("va por el aire", () => Tick >= mine.LandTick - 14);
        await Shot("cegadora-2-vuelo");
        await Until("cae", () => Tick >= mine.LandTick + 10);
        await Shot("cegadora-3-suelo");
        await Until("estalla", () => Tick >= mine.PopTick + 3);
        await Shot("cegadora-4-estallido");

        // De frente.
        await Seconds(2);
        _state.Aim = Vector2.FromAngle(way);
        await Seconds(0.3);
        await Throw(1, () => Flashes.All.Any(f => f.IsMine && f.PopTick > Tick));
        await Until("me ciega", () => Flashes.Blindness.Strength > 0.3f, 4);
        await Shot("cegadora-5-oscureciendo");
        await Until("del todo", () => Flashes.Blindness.Strength == 1, 2);
        await Shot("cegadora-6-cegado");
        await Until("se aclara", () => Flashes.Blindness.Strength < 0.6f, 4, must: false);
        await Shot("cegadora-7-recuperandose");
        await Until("vuelvo a ver", () => Flashes.Blindness.Strength == 0, 10);

        // La cámara.
        await Until("nadie me ciega", () => Flashes.Blindness.Strength == 0 && !Flashes.Flights.Any(), 8);
        _state.Distance = 300;
        await Throw(2, () => Cameras.Views.Any(c => c.Mine));
        await Until("vuela", () => Cameras.Views.Any(c => c.Mine && c.Flight is > 0.35f and < 0.8f), 2, must: false);
        await Shot("camara-2-vuelo");
        await Until("está puesta", () => Cameras.Views.Any(c => c.Mine && c.On), 4);
        await Seconds(1);
        await Shot("camara-3-puesta");
        // Otra junto a un rival, y me alejo mirando a otro lado: lo enseña ella.
        int next = 0;
        Vector2 set = new(float.MaxValue, 0);
        float away = 620;
        _does = me =>
        {
            Player rival = Session.Players.Where(p => p != me && p.Visible && p.IsAlive).MinBy(p => Mathf.Abs(p.Position.DistanceTo(me.Position) - 350));
            bool thrown = Cameras.Views.Any(c => c.Mine && c.To.DistanceTo(set) < 60);
            Vector2 to = rival != null ? rival.Position - me.Position : Vector2.Down;
            bool ready = !thrown && Tick >= next && to.Length() is > 220 and < 450;
            if (ready) (next, set) = ((int)Tick + 100, rival.Position);
            if (thrown) to = me.Position - set;
            return new ControlState { Move = !thrown || me.Position.DistanceTo(set) < away ? legs.Read(me).Move : Vector2.Zero, Aim = to, Holding = ready ? 2 : 0, Distance = to.Length(), Throw = ready };
        };
        await Until("enseña a alguien", () => Cameras.Sightings.Any(s => s.OnScreen && s.Rival.Position.DistanceTo(Me.Position) > 300 && Gaze.Clarity(Me.Position, Me.Rotation, s.Position, Session.Mode.SightOf(Me)) == 0), 50, must: false);
        await Shot("camara-4-ve-a-alguien");
        away = 1100;
        await Until("avisa de alguien de fuera", () => Cameras.Sightings.Any(s => !s.OnScreen && s.Since > 0.4f), 50, must: false);
        await Shot("camara-5-aviso-al-borde");

        // Apagada por una cegadora, y rota. El servidor aquí no manda: se cuenta lo mismo que contaría él.
        SpyCamera own = Cameras.Field.All.FirstOrDefault(c => c.Owner == Me.PeerId && !c.IsOver(Session.Netcode.ViewTick));
        _does = null;
        _state = new ControlState { Aim = Vector2.Down };
        Vector2 by = Open(200) is { } turn ? Me.Position + Vector2.FromAngle(turn) * 150 : Me.Position + Vector2.Down * 60;
        Cameras.Tell(Fake(7001, by), new CameraNews(Me.PeerId, own?.EndTick ?? int.MaxValue, 0, false));
        Cameras.Tell(Fake(7002, by.Lerp(Me.Position, 2)), new CameraNews(0, int.MaxValue, 0, false));
        await Seconds(0.6);
        await Shot("camara-6-mia-y-rival");
        int now = (int)Session.Netcode.ViewTick;
        Cameras.Tell(Fake(7001, by), new CameraNews(Me.PeerId, now + 900, now + 600, false));
        Cameras.Tell(Fake(7002, by.Lerp(Me.Position, 2)), new CameraNews(0, int.MaxValue, now + 600, false));
        await Seconds(0.5);
        await Shot("camara-7-apagadas");
        now = (int)Session.Netcode.ViewTick;
        Cameras.Tell(Fake(7001, by), new CameraNews(Me.PeerId, now, 0, true));
        Cameras.Tell(Fake(7002, by.Lerp(Me.Position, 2)), new CameraNews(0, now, 0, true));
        await Seconds(0.12);
        await Shot("camara-8-rompiendose");
        await Seconds(0.8);
        await Shot("camara-9-rotas");

        // Un rival cegado, y cegarse con gente cerca.
        int throws = 0;
        next = 0;
        var fights = new BotControls(peaceful: false);
        _does = me =>
        {
            Player rival = Session.Players.Where(p => p != me && p.Visible && p.IsAlive && !me.IsMate(p)).MinBy(p => p.Position.DistanceTo(me.Position));
            if (rival == null || rival.Position.DistanceTo(me.Position) > 420) return new ControlState { Move = fights.Read(me).Move, Aim = Vector2.Down };
            Vector2 to = rival.Position - me.Position;
            bool ready = Tick >= next && to.Length() < 400;
            if (ready) next = (int)Tick + 150;
            return new ControlState { Aim = ready ? to : -to, Holding = ready ? 1 : 0, Distance = ready && throws++ % 2 == 0 ? to.Length() / 2 : to.Length() + 120, Throw = ready };
        };
        await Until("se ve a otro cegado", () => Flashes.Blindness.Strength == 0 && Flashes.BlindedPlayers.Any(), 40, must: false);
        await Shot("cegadora-8-otro-cegado");

        // Cegado en medio de la pelea, varias veces: aquí es donde se comprueba que no se dibuja a nadie.
        next = 0;
        _does = me =>
        {
            Player rival = Session.Players.Where(p => p != me && p.Visible && p.IsAlive).MinBy(p => p.Position.DistanceTo(me.Position));
            bool ready = Tick >= next && rival != null && rival.Position.DistanceTo(me.Position) < 330;
            if (ready) next = (int)Tick + 110;
            Vector2 to = rival != null ? rival.Position - me.Position : Vector2.Down;
            return new ControlState { Move = rival == null || rival.Position.DistanceTo(me.Position) > 330 ? fights.Read(me).Move : Vector2.Zero, Aim = to, Holding = ready ? 1 : 0, Distance = 120, Throw = ready };
        };
        int before = _blindFrames;
        await Until("cegado con gente cerca", () => Flashes.Blindness.Strength == 1 && _blindFrames > before + 5, 30, must: false);
        await Shot("cegadora-9-cegado-en-pelea");
        await Until("cegado un buen rato", () => _blindFrames > 250, 60, must: false);
        await Finish();
    }

    private async Task Finish()
    {
        Offscreen.Idle = false;
        GD.Print($"TRICKS cegado {_blindFrames} frames; dibujado de más: {(_seenBlind.Count == 0 ? "nada" : string.Join(", ", _seenBlind.Take(6)))}; fugas {Session.Netcode.Stats.Leaks}");
        await Task.WhenAll(_saving);
        if (_seenBlind.Count > 0 || Session.Netcode.Stats.Leaks > 0) throw new Exception("cegado se ve algo de más");
        if (_blindFrames < 30) throw new Exception("casi no he estado cegado");
    }

    /// <summary>Por equipos (MODE=capture-flag): lo de un compañero no ciega y se distingue, y por dónde anda la bandera robada.</summary>
    private async Task Teams()
    {
        await Until("tengo compañeros", () => Me != null && Session.Players.Any(p => p != Me && p.IsMate(Me)), 20);
        await Seconds(1.5);
        Player mate = Session.Players.First(p => p != Me && p.IsMate(Me)), rival = Session.Players.First(p => !p.IsMate(Me));
        _state = new ControlState { Aim = Vector2.FromAngle(Open(300) ?? 0) };
        await Seconds(0.5);
        Vector2 ahead = Me.Position + _state.Aim * 260, side = Me.Position + new[] { 0.9f, -0.9f }.Select(turn => _state.Aim.Rotated(turn) * 220).MinBy(way => (Me.Position + way).DistanceTo(Session.Level.Bounds?.GetCenter() ?? Vector2.Zero));
        Cameras.Tell(Fake(7003, side), new CameraNews(mate.PeerId, (int)Session.Netcode.ViewTick + 1200, 0, false));
        int tick = (int)Tick;
        Flashes.Add(new Flash { Owner = mate.PeerId, Team = Me.Team, IsMates = true, From = mate.Position, StartTick = tick, Position = ahead, PopTick = tick + Flash.TotalTicks }, tick);
        await Until("cae la del compañero", () => Tick >= tick + GadgetRules.FlightTicks + 12);
        await Shot("equipo-1-cegadora-y-camara-de-companero");
        Vector2I holders = Session.GameState.FlagHolders;
        holders[Me.Team - 1] = rival.PeerId;
        Session.GameState.FlagHolders = holders;
        Vector2 cell = CaptureFlagMode.CellOf(Me.Position + _state.Aim.Rotated(-0.5f) * 420);
        Session.GameState.FlagsSeen = new Vector4(cell.X, cell.Y, cell.X, cell.Y);
        await Seconds(0.3);
        await Shot("equipo-2-por-donde-anda-la-bandera");
        // Con la mía a los pies. Dónde está cada compañero sí lo sabe este ordenador: es aquí donde se podría escapar.
        for (int n = 0; n < 3; n++)
        {
            _state.Distance = 120;
            int before = _blindFrames;
            await Until("no queda ninguna", () => Flashes.Blindness.Strength == 0 && !Flashes.Flights.Any(), 10);
            await Throw(1, () => Flashes.All.Any(f => f.IsMine && f.PopTick > Tick));
            await Until("me ciega", () => Flashes.Blindness.Strength == 1 && _blindFrames > before + 5, 5, must: false);
            if (n == 0) await Shot("equipo-3-cegado");
        }
        await Until("se pasa", () => Flashes.Blindness.Strength == 0, 5);
        await Finish();
    }

    private static SpyCamera Fake(int id, Vector2 at) => new() { Id = id, Position = at, From = at };

    /// <summary>Con el PC cargado, el servidor puede descartar el comando por llegar tarde: se repite.</summary>
    private async Task Throw(int slot, Func<bool> done)
    {
        ulong asked = 0;
        await Until("la lanza", () =>
        {
            if (done()) return true;
            if (Time.GetTicksMsec() - asked > 1500) (_state.Holding, _state.Throw, asked) = (slot, true, Time.GetTicksMsec());
            return false;
        }, 15);
        _state.Holding = 0;
    }

    private float? Open(float least)
    {
        for (int i = 0; i < 48; i++)
            if (i * 17 % 48 * Mathf.Tau / 48 is var angle && Session.Level.Visibility.FreeDistance(Me.Position, Vector2.FromAngle(angle) * 1000) > least
                && (Session.Level.Bounds?.Grow(-60).HasPoint(Me.Position + Vector2.FromAngle(angle) * least) ?? true)) return angle;
        return null;
    }

    /// <summary>Cegado del todo, ni cuerpos ni luces de más allá de lo cercano, aunque los tape lo oscuro.</summary>
    private void WatchBlind()
    {
        bool blind = Session?.Viewed is { IsAlive: true } me && Session.Netcode.Sight.Blind.IsBlind(me.PeerId, Session.Netcode.ViewTick), was = _wasBlind;
        _wasBlind = blind;
        if (!blind || !was || View3D.Current is not { } view) return; // lo que hay dibujado es del frame anterior
        _blindFrames++;
        Vector2 eyes = Session.Fog.Eyes;
        bool Far(Node3D thing) => Space3D.Flat(thing.GlobalPosition).DistanceTo(eyes) > BlindField.Near + 30; // 30, por la altura y el retroceso de las luces
        foreach (Node3D body in view.Actors.GetChildren().OfType<Character3D>()) if (body.IsVisibleInTree() && Far(body)) _seenBlind.Add($"cuerpo a {Space3D.Flat(body.GlobalPosition).DistanceTo(eyes):0} px");
        foreach (OmniLight3D light in view.Effects.GetChildren().OfType<OmniLight3D>()) if (light.IsVisibleInTree() && Far(light)) _seenBlind.Add($"luz a {Space3D.Flat(light.GlobalPosition).DistanceTo(eyes):0} px");
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
            if (Session?.LocalPlayer is { } me && me != _dressed && _state.Aim != default | _does != null) (_dressed = me).Input.Controls = new Puppet { Film = this };
            WatchBlind();
        }
    }

    private async Task Seconds(double time)
    {
        for (double end = Time.GetTicksMsec() / 1000.0 + time; Time.GetTicksMsec() / 1000.0 < end;) await Frames(1);
    }

    private async Task Until(string what, Func<bool> done, double limit = 10, bool must = true)
    {
        double end = Time.GetTicksMsec() / 1000.0 + limit;
        while (!done())
        {
            if (Time.GetTicksMsec() / 1000.0 > end)
            {
                GD.Print($"TRICKS no ha pasado: {what}");
                if (must) throw new Exception($"no se cumple: {what}");
                return;
            }
            await Frames(1);
        }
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
