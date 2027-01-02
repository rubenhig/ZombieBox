using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ZombieBox.Netcode;

/// <summary>
/// Apuntar en 3D con ratón y teclado simulados, yo solo contra bots que no se mueven: lo que se desvía la guía del
/// cursor mientras la cámara se adelanta, cuántos disparos de rifle aciertan con el ratón en la cabeza, el pecho o
/// los pies, e imágenes. Lo usa tools/aim3d.sh.
/// </summary>
public class AimFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private static View3D View => View3D.Current;
    private readonly KeyboardMouseControls _keyboard = new();
    private Player[] _others;
    private Vector2 _pointer;

    public AimFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public System.Func<Player, ControlState> Does = _ => new ControlState();
        public ControlState Read(Player player) => Does(player);
    }

    public async Task Run()
    {
        while (Session?.LocalPlayer == null || Session.GameState.CurrentState != GameState.Playing || View == null) await Frame();
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Offscreen.Idle = true;
        GameSettings.Current.RespawnSeconds = 100000; // que nadie vuelva por su cuenta a mitad de una medida
        Engine.MaxFps = 1000; // con --fixed-fps, lo más deprisa que se pueda
        (PlayerSettings.Keys, PlayerSettings.SwapMouse, PlayerSettings.AimToggles) = (KeyMap.Default, false, false);
        PlayerSettings.Keys.Apply();
        _others = Session.Players.Where(p => p != Me).ToArray();
        Me.Input.Controls = _keyboard;
        foreach (Player p in _others) p.Input.Controls = new Puppet();

        await Pictures();
        if (LaunchOptions.Rounds == 0) return; // solo las imágenes
        await MeasureGuide();
        await MeasureHits();
        Offscreen.Idle = false;
    }

    private void Equip(string gun) => Me.NextLoadout = Loadout.WithPistol(System.Array.FindIndex(LoadoutScreen.Catalog, w => w.Id == gun));

    private void Park()
    {
        for (int i = 0; i < _others.Length; i++) _others[i].Respawn(new Vector2(-5000, -5000 - i * 100), 0);
    }

    private bool Free(Vector2 at) => Session.Level.Bounds?.Grow(-40).HasPoint(at) == true && !Session.Level.Visibility.IsInsideWall(at, 24);

    /// <summary>Un sitio con alguien a la vista en esa dirección y a esa distancia, lo más en medio posible.</summary>
    private Vector2? Spot(Vector2 offset)
    {
        Rect2 map = Session.Level.Bounds.Value;
        return Enumerable.Range(0, 900).Select(i => map.Position + map.Size * new Vector2((i % 30 + 0.5f) / 30, (i / 30 + 0.5f) / 30))
            .Where(at => Free(at) && Free(at + offset) && Session.Level.Visibility.LineOfSight(at, at + offset) && Session.Level.Visibility.LineOfSight(at + offset.Orthogonal().Normalized() * 20, at + offset + offset.Orthogonal().Normalized() * 20) && Session.Level.Visibility.LineOfSight(at - offset.Orthogonal().Normalized() * 20, at + offset - offset.Orthogonal().Normalized() * 20))
            .Select(at => (Vector2?)at).MinBy(at => at.Value.DistanceTo(map.GetCenter()));
    }

    private static Vector2 OnScreen(Vector2 place, float height) => View.Camera.UnprojectPosition(Space3D.At(place, height));

    // --- Cuánto se desvía la guía ---

    private async Task MeasureGuide()
    {
        Equip("rifle");
        Park();
        Me.Respawn(Spot(Vector2.Zero).Value, 0);
        float worst = 0, still = 0;
        foreach (Vector2 cursor in new[] { new Vector2(700, 0), new Vector2(-500, -350), new Vector2(0, 450), new Vector2(120, -60), new Vector2(0, -500) })
            foreach (bool walking in new[] { false, true })
            {
                Me.Respawn(Spot(Vector2.Zero).Value, 0);
                Point(new Vector2(960, 540) + cursor);
                if (walking) Press(Key.D, true);
                await Seconds(0.5);
                still = Mathf.Max(still, Off());
                float most = 0, turned = Me.Rotation;
                Vector2 before = View.Frame.Position - Session.Fog.Eyes;
                foreach (bool aiming in new[] { true, false })
                {
                    Button(MouseButton.Right, aiming);
                    for (int i = 0; i < 45; i++) { await Frame(); most = Mathf.Max(most, Off()); }
                    turned = Mathf.Abs(Mathf.RadToDeg(Mathf.AngleDifference(turned, Me.Rotation)));
                    if (aiming) GD.Print($"AIM cursor en {cursor}{(walking ? ", andando" : "")}: la cámara se adelanta {View.Frame.Position - Session.Fog.Eyes - before}, la guía se separa {most:0.0} px como mucho y el tiro se desvía {turned:0.0} grados; velocidad {Me.Velocity.Length():0}, dispersión {Me.Weapons.Spread:0.0}");
                }
                if (walking) Press(Key.D, false);
                worst = Mathf.Max(worst, most);
            }
        GD.Print($"AIM la guía se separa del cursor {worst:0.0} px como mucho mientras la cámara se mueve; sin apuntar, {still:0.0}");
    }

    /// <summary>Cuántos píxeles de la pantalla hay del cursor a la línea por la que saldría ahora la bala.</summary>
    private float Off()
    {
        Vector2 muzzle = OnScreen(Me.Position, Space3D.GunHeight), ahead = OnScreen(Me.Position + Vector2.FromAngle(Me.Rotation) * 200, Space3D.GunHeight);
        return Mathf.Abs((View.Mouse - muzzle).Cross((ahead - muzzle).Normalized()));
    }

    // --- Aciertos sobre la silueta ---

    private async Task MeasureHits()
    {
        Equip("rifle");
        var blind = new Puppet();
        int notPlaced = 0;
        foreach (float distance in new[] { 150f, 300f, 450f })
            foreach (var (name, height) in new[] { ("cabeza", 82f), ("pecho", 50f), ("pies", 4f) })
            {
                int[] hits = new int[2];
                int shots = 0;
                for (int way = 0; way < 16; way++)
                {
                    Vector2 offset = Vector2.FromAngle(way * Mathf.Tau / 16) * distance;
                    if (Spot(offset) is not { } at) { notPlaced++; continue; }
                    shots++;
                    for (int now = 0; now < 2; now++)
                    {
                        Park();
                        Me.Respawn(at, 0);
                        Player rival = _others[0];
                        rival.Respawn(at + offset, 0);
                        bool fire = false;
                        // Como era antes: por donde pasa el rayo a la altura de las armas, haya quien haya.
                        blind.Does = me => new ControlState { Aim = View.Under(View.Mouse, Space3D.GunHeight) - me.Position, Fire = fire };
                        Me.Input.Controls = now == 1 ? _keyboard : blind;
                        for (int i = 0; i < 40; i++) { Point(OnScreen(rival.Position, height)); await Frame(); }
                        float had = rival.Health;
                        fire = true;
                        if (now == 1) Button(MouseButton.Left, true);
                        for (int i = 0; i < 30; i++) await Frame();
                        Button(MouseButton.Left, false);
                        if (Me.Weapons.Ammo == Me.Weapons.Current.MagazineSize) GD.Print($"AIM no ha disparado hacia {way}");
                        if (rival.Health < had) hits[now]++;
                        else if (now == 1) GD.Print($"AIM FALLA con el ratón en {name}, a {distance}, dirección {way}: la bala pasa a {Mathf.Abs((rival.Position - Me.Position).Cross(Vector2.FromAngle(Me.Rotation))):0.0} px de él, desde {Me.Position}");
                    }
                }
                GD.Print($"AIM rifle a {distance}, ratón en {name}: aciertan {hits[0]} de {shots} antes y {hits[1]} de {shots} ahora");
            }
        if (notPlaced > 0) GD.Print($"AIM sin sitio para {notPlaced}");
        Me.Input.Controls = _keyboard;
    }

    // --- Imágenes ---

    private async Task Pictures()
    {
        Equip("rifle");
        Park();
        Vector2 offset = new(430, -120), at = Spot(offset).Value;
        Me.Respawn(at, 0);
        _others[0].Respawn(at + offset, 0);
        await Seconds(0.3); // que llegue la vista
        Point(OnScreen(at + offset, 82));
        await Seconds(0.8);
        await Shot("apuntar-1-sin-apuntar");
        Button(MouseButton.Right, true);
        await Seconds(0.1);
        await Shot("apuntar-2-entrando");
        await Seconds(0.6);
        await Shot("apuntar-3-apuntando");
        Button(MouseButton.Right, false);

        // La mirilla, andando.
        Equip("machine_gun");
        Me.Respawn(at, 0);
        await Seconds(0.3); // que llegue la vista
        Point(OnScreen(at + offset, 50));
        await Seconds(0.6);
        foreach (bool aiming in new[] { false, true })
        {
            Button(MouseButton.Right, aiming);
            Press(Key.A, true);
            await Seconds(0.4);
            await Shot(aiming ? "mirilla-2-andando-apuntando" : "mirilla-1-andando", new Rect2I((Vector2I)View.Mouse - new Vector2I(240, 135), new Vector2I(480, 270)));
            Press(Key.A, false);
            await Seconds(0.3);
        }
        Button(MouseButton.Right, false);

        // Junto a una esquina del mapa, hacia fuera y hacia dentro.
        Equip("rifle");
        Rect2 map = Session.Level.Bounds.Value;
        Vector2 corner = Enumerable.Range(0, 2500).Select(i => map.Position + new Vector2(i % 50, i / 50) * 20).Where(Free).MinBy(p => p.DistanceTo(map.Position));
        Me.Respawn(corner, 0);
        foreach (var (name, way) in new[] { ("fuera", new Vector2(-250, -200)), ("dentro", new Vector2(500, 350)) })
        {
            await Seconds(0.4);
            Point((OnScreen(corner, 0) + way).Clamp(new Vector2(20, 20), new Vector2(1900, 1060)));
            await Seconds(0.3);
            Rect2 before = View.Frame;
            Button(MouseButton.Right, true);
            await Seconds(0.7);
            GD.Print($"AIM en la esquina, hacia {name}: la vista pasa de {before.Position} a {View.Frame.Position}; el mapa, {map}");
            if (!map.Grow(1).Encloses(View.Frame)) throw new System.Exception("la cámara se sale del mapa");
            await Shot($"borde-{name}");
            Button(MouseButton.Right, false);
        }

        // Desde fuera: por parejas, el de la izquierda no apunta y el de la derecha sí, cada una hacia un lado.
        Vector2 middle = Spot(new Vector2(0, 450)) ?? at;
        Me.Respawn(middle + Vector2.Down * 250, 0);
        await Seconds(0.3); // que llegue la vista
        Point(OnScreen(middle, 0));
        await Seconds(0.6);
        var bodies = new List<(Character3D Body, Vector2 At, float Facing, WeaponData Gun)>();
        WeaponData[] guns = new[] { "rifle", "machine_gun", "pistol", "shotgun", "rifle", "heavy" }.Select(id => LoadoutScreen.Catalog.First(w => w.Id == id)).ToArray();
        for (int line = 0; line < 2; line++)
            for (int i = 0; i < guns.Length; i++)
            {
                Character3D body = View.Actors.Make(CharacterModels.Skin(1), false);
                bodies.Add((body, View.Frame.GetCenter() + new Vector2((i % 3 - 1) * 260 + line * 100 - 50, i / 3 * 190 - 90), (i + 0.5f) * Mathf.Tau / guns.Length, guns[i]));
            }
        foreach (bool walking in new[] { false, true })
        {
            for (int i = 0; i < 50; i++)
            {
                await Frame();
                for (int b = 0; b < bodies.Count; b++)
                {
                    var (body, place, facing, gun) = bodies[b];
                    body.Aims = b >= guns.Length;
                    body.Hold(gun);
                    body.Pose(place, facing, walking ? Vector2.Right * 320 * (body.Aims ? GameSettings.Current.AimSpeedShare : 1) : Vector2.Zero, false, 1 / 60f);
                    body.Shade(1, false, 1 / 60f);
                }
            }
            var center = (Vector2I)OnScreen(View.Frame.GetCenter(), 0);
            await Shot(walking ? "postura-2-andando" : "postura-1-quietos", new Rect2I(center - new Vector2I(400, 230), new Vector2I(800, 450)));
        }
        foreach (var (body, _, _, _) in bodies) body.QueueFree();

        // La silueta que cuenta, dibujada encima de alguien que mira a cuatro lados.
        Park();
        Vector2 spot = Spot(new Vector2(260, 0)).Value;
        Me.Respawn(spot, 0);
        var layer = new CanvasLayer { Layer = 100 };
        _host.AddChild(layer);
        for (int i = 0; i < 4; i++)
        {
            Vector2 place = spot + new Vector2(260, 0);
            _others[0].Respawn(place, 0);
            float facing = i * Mathf.Pi / 2;
            _others[0].Input.Controls = new Puppet { Does = _ => new ControlState { Aim = Vector2.FromAngle(facing) } };
            Point(OnScreen(place, 50));
            await Seconds(0.7);
            foreach (Node old in layer.GetChildren()) old.QueueFree();
            Vector2 across = (OnScreen(place + Vector2.Right * Silhouette.Side, 0) - OnScreen(place, 0)).Abs() * Vector2.Right;
            Vector2 low = OnScreen(place, Silhouette.Bottom), high = OnScreen(place, Silhouette.Top);
            layer.AddChild(new Line2D { Points = new[] { low - across, low + across, high + across, high - across, low - across }, Width = 1, DefaultColor = Colors.Red });
            await Shot($"silueta-{i}", new Rect2I((Vector2I)OnScreen(place, 40) - new Vector2I(120, 90), new Vector2I(240, 180)));
        }
        layer.QueueFree();
        _others[0].Input.Controls = new Puppet();
    }

    private async Task Shot(string name, Rect2I? part = null)
    {
        // Lo dibujado va unos frames por detrás de lo calculado.
        Offscreen.Idle = false;
        for (int i = 0; i < 4; i++) await Frame();
        Offscreen.Idle = true;
        using Image image = _host.GetViewport().GetTexture().GetImage();
        if (part is { } p)
        {
            using Image cut = image.GetRegion(p.Intersection(new Rect2I(Vector2I.Zero, image.GetSize())));
            cut.Resize(cut.GetWidth() * 2, cut.GetHeight() * 2, Image.Interpolation.Lanczos);
            cut.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
        }
        else image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
        await Frame();
    }

    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Seconds(double seconds)
    {
        for (int i = 0; i < seconds * 60; i++) await Frame();
    }

    private void Point(Vector2 at)
    {
        _pointer = _host.GetViewport().GetFinalTransform() * at;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = _pointer, GlobalPosition = _pointer });
    }

    private void Button(MouseButton button, bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = _pointer, GlobalPosition = _pointer });

    private static void Press(Key key, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed });
}
