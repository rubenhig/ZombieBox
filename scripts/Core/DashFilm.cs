using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes del impulso en 3D, el de uno y el de un rival a la vista, fotograma a fotograma. De paso cuenta
/// los de otros que se ven en un minuto.
/// Uso: tools/gadgets3d.sh con PROBE=dash3d, o --single-player --mode deathmatch --probe dash3d --view3d.
/// </summary>
public class DashFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private readonly BotControls _legs = new(peaceful: true);
    private ControlState? _state;

    public DashFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public DashFilm Film;
        public ControlState Read(Player player) => Film._state ?? Film._legs.Read(player);
    }

    public async Task Run()
    {
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frame();
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Offscreen.Idle = false;
        int seen = 0;
        Player rival = null;
        Session.Dashes.Started += p =>
        {
            if (p == Me) return;
            seen++;
            if (p.Visuals.Clarity > 0.9f && p.Position.DistanceTo(Me.Position) < 450) rival = p;
        };
        for (int i = 0; i < 60; i++) await Frame();

        // El de uno, hacia donde quepa entero y mirando a otro lado, para ver cómo se inclina.
        while (!Me.Standing || !Me.Dash.IsReady(Session.Netcode.Tick) || Way() == null) await Frame();
        Vector2 way = Way().Value, from = Me.Position;
        _state = new ControlState { Move = way, Aim = way.Rotated(0.9f), Dash = true };
        while (!Me.Dash.IsActive(Session.Netcode.Tick)) await Frame();
        await Burst("propio", Me);
        GD.Print($"GADGETS impulso propio: {from.DistanceTo(Me.Position):0} px con el frenazo");
        _state = null;

        // El de un rival, en cuanto se vea uno.
        (seen, rival) = (0, null);
        double end = Time.GetTicksMsec() + 60000;
        while (rival == null && Time.GetTicksMsec() < end) await Frame();
        if (rival != null) await Burst("rival", rival);
        while (Time.GetTicksMsec() < end) await Frame();
        GD.Print($"GADGETS impulsos de otros vistos en un minuto: {seen}");
    }

    /// <summary>Hacia dónde cabe un impulso entero y algo más, de las ocho direcciones, o null.</summary>
    private Vector2? Way() => Enumerable.Range(0, 8).Select(i => (Vector2?)Vector2.FromAngle(i * Mathf.Pi / 4))
        .FirstOrDefault(w => Session.Level.Visibility.FreeDistance(Me.Position, w.Value * 400) > 220);

    /// <summary>Un recorte alrededor de quien salta, fotograma a fotograma, y uno entero.</summary>
    private async Task Burst(string name, Player who)
    {
        const int count = 16;
        var images = new List<Image>();
        Vector2I middle = Vector2I.Zero;
        for (int i = 0; i < count; i++)
        {
            await Frame();
            Image image = _host.GetViewport().GetTexture().GetImage();
            if (i == 7) image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, $"{name}-entera.png"));
            if (GodotObject.IsInstanceValid(who)) middle = (Vector2I)View3D.Current.Ground(View3D.Current.Actors.PlaceOf(who));
            var size = new Vector2I(600, 400);
            images.Add(image.GetRegion(new Rect2I((middle - size / 2).Clamp(Vector2I.Zero, image.GetSize() - size), size)));
        }
        for (int i = 0; i < count; i++) images[i].SavePng(Path.Combine(LaunchOptions.PlaytestDir, $"{name}-{i:00}.png"));
    }

    private async Task Frame()
    {
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Session?.LocalPlayer is { } me && me.Input.Controls is not Puppet) me.Input.Controls = new Puppet { Film = this };
    }
}
