using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes de las armas en 3D: todas en fila, para ver si se distinguen desde arriba, y la de --main disparando.
/// Lo usa tools/gadgets3d.sh con PROBE=guns3d MAIN=silenced.
/// </summary>
public class GunFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private ControlState _state = new() { Aim = Vector2.Right };

    public GunFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public GunFilm Film;
        public ControlState Read(Player player) => Film._state;
    }

    public async Task Run()
    {
        WeaponData[] all = LoadoutScreen.Catalog;
        int main = System.Array.FindIndex(all, w => w.Id == LaunchOptions.Main);
        if (main < 0) throw new System.Exception("di qué arma con --main");
        PlayerSettings.Loadout = Loadout.WithPistol(main);
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing) await Frame();
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Crosshair.Fixed = new Vector2(-100, -100);
        for (int i = 0; i < 600 && Me?.Weapons.Current.Id != LaunchOptions.Main; i++) await Frame();
        if (Me?.Weapons.Current.Id != LaunchOptions.Main) throw new System.Exception($"llevo {Me?.Weapons.Current.Id}");

        for (int i = 0; i < 90; i++) await Frame();

        await CheckAim(all);

        // Cada una en dos direcciones, a los lados de quien juega.
        Actors3D actors = View3D.Current.Actors;
        var row = new[] { 0f, Mathf.Pi / 2 }.SelectMany((facing, line) => all.Select((gun, i) => (Body: actors.Make(CharacterModels.Skin(i % 8), false), Gun: gun, At: View3D.Current.Frame.GetCenter() + new Vector2((i - (all.Length - 1) / 2f) * 130, (line * 2 - 1) * 110), Facing: facing))).ToList();
        for (int i = 0; i < 40; i++)
        {
            await Frame();
            foreach (var (body, gun, at, facing) in row)
            {
                body.Hold(gun);
                body.Pose(at, facing, Vector2.Zero, false, 1 / 60f);
                body.Shade(1, false, 1 / 60f);
            }
        }
        GD.Print($"GUNS {string.Join(", ", all.Select(w => w.Id))}");
        await Shot("armas-en-fila");
        foreach (var (body, _, _, _) in row) body.QueueFree();
        row.Clear();

        // Mirando a donde haya más sitio.
        float way = Enumerable.Range(0, 24).Select(i => i * Mathf.Tau / 24).MaxBy(a => Room(Me.Position, Vector2.FromAngle(a) * 700));
        _state.Aim = Vector2.FromAngle(way);
        for (int i = 0; i < 40; i++) await Frame();
        _state.Fire = true;
        int shown = 0;
        Session.Projectiles.ShotShown += (id, _, _, _) => shown += id == Me?.PeerId ? 1 : 0;
        for (int n = 1; n <= 2; n++)
        {
            int before = shown;
            while (shown < before + 4) await Frame(); // justo después de un disparo
            await Shot($"{LaunchOptions.Main}-disparando-{n}");
        }
        Offscreen.Idle = false;
    }

    /// <summary>El cañón apunta a donde van las balas, parado, andando hacia cualquier lado y disparando.</summary>
    private async Task CheckAim(WeaponData[] all)
    {
        Character3D body = View3D.Current.Actors.Make(CharacterModels.Skin(0), false);
        float worst = 0;
        foreach (WeaponData gun in all.Where(w => w.Id is "pistol" or "rifle" or "heavy"))
            foreach (var (way, aims) in new[] { Vector2.Zero, Vector2.Right, Vector2.Left, Vector2.Up, Vector2.Down }.SelectMany(w => new[] { (w, false), (w, true) }))
            {
                float least = float.MaxValue, most = float.MinValue;
                body.Hold(gun);
                body.Aims = aims;
                for (int i = 0; i < 70; i++)
                {
                    await Frame();
                    body.Pose(Me.Position, 0, way * 320 * (aims ? GameSettings.Current.AimSpeedShare : 1), false, (float)_host.GetProcessDeltaTime());
                    body.Shade(1, false, 1 / 60f);
                    if (i > 40 && i % 8 == 0) body.Shoot();
                    if (i < 25) continue;
                    float off = Mathf.RadToDeg(body.Aim);
                    (least, most) = (Mathf.Min(least, off), Mathf.Max(most, off));
                }
                GD.Print($"GUNS {gun.Id} andando hacia {way}{(aims ? ", apuntando" : "")}: el cañón se desvía de {least:0} a {most:0} grados");
                worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(least), Mathf.Abs(most)));
            }
        body.QueueFree();
        if (worst > 10) throw new System.Exception($"el cañón se desvía {worst:0} grados de donde van las balas");
    }

    private float Room(Vector2 from, Vector2 way)
    {
        float free = Session.Level.Visibility.FreeDistance(from, way);
        while (free > 0 && Session.Level.Bounds?.HasPoint(from + way.Normalized() * free) == false) free -= 40;
        return free;
    }

    private async Task Frame()
    {
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Session?.LocalPlayer is { } me && me.Input.Controls is not Puppet) me.Input.Controls = new Puppet { Film = this };
    }

    private async Task Shot(string name)
    {
        await Frame();
        using Image image = _host.GetViewport().GetTexture().GetImage();
        image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
    }
}
