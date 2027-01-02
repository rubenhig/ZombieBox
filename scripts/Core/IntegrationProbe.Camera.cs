using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

/// <summary>La rueda, el zoom y la cámara con ratón y teclado simulados. Lo usa tools/camera.sh.</summary>
public partial class IntegrationProbe
{
    private static readonly Vector2 Middle = new(960, 540);
    private PlayerCamera Cam => Session.PlayerCamera;

    private async Task CameraModes()
    {
        (PlayerSettings.Keys, PlayerSettings.SwapMouse, PlayerSettings.Zoom) = (KeyMap.Default, false, 1); // puede quedar lo de otra vez
        PlayerSettings.Keys.Apply();
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Me.IsAlive, 60);
        Point(Middle + new Vector2(200, 0));
        await Seconds(0.5);
        await Options();
        await Wheel();
        await Zoom();
        await FollowMode();
        await ManualMode();
        await Aiming();
        await FlatModes();
        await Films();
        (PlayerSettings.CameraMode, PlayerSettings.Zoom) = (CameraMode.Fixed, 1);
    }

    /// <summary>La cámara se elige en Ajustes, con el ratón, y cabe todo.</summary>
    private async Task Options()
    {
        PlayerSettings.CameraMode = CameraMode.Fixed;
        var screen = new SettingsScreen();
        var layer = new CanvasLayer { Layer = 50 };
        layer.AddChild(screen);
        AddChild(layer);
        await Seconds(0.3);
        foreach (CameraMode mode in new[] { CameraMode.Follow, CameraMode.Manual, CameraMode.Fixed })
        {
            Button button = screen.FindChildren("*", "Button", true, false).Cast<Button>().Single(b => b.Text.StartsWith("Cámara:"));
            Point(button.GetGlobalRect().GetCenter());
            await Seconds(0.1);
            await Hold(MouseButton.Left);
            await Seconds(0.2);
            Check($"AJUSTES: {button.Text}", PlayerSettings.CameraMode == mode);
            Check("AJUSTES: cabe en la pantalla", screen.FindChildren("*", "HSlider", true, false).Cast<Control>().All(c => !c.IsVisibleInTree() || GetViewport().GetVisibleRect().Grow(-20).Encloses(c.GetGlobalRect())));
            await ShotIfVisible($"camara-ajustes-{mode}");
        }
        layer.QueueFree();
        Point(Middle + new Vector2(200, 0));
        await Seconds(0.3);
    }

    /// <summary>Dónde se dibuja mi personaje.</summary>
    private Vector2 MeOnScreen => View3D.Current.OnScreen(Session.Fog.Eyes, Space3D.GunHeight);
    /// <summary>Lo que la cámara se ha movido de verdad: junto al borde del mapa es menos de lo que se pide.</summary>
    private Vector2 Moved => View3D.Current.CenterOf(Session.Fog.Eyes + Cam.Lead) - View3D.Current.CenterOf(Session.Fog.Eyes);

    /// <summary>Va andando al sitio abierto más cercano al centro del mapa, para que los bordes no cuenten.</summary>
    private async Task GoToTheMiddle()
    {
        Rect2 map = Session.Level.Bounds.Value;
        bool Free(Vector2 at) => !Session.Level.Visibility.Walls.Concat(Session.Level.Visibility.Low).Any(w => w.Grow(85).HasPoint(at));
        Vector2 goal = Enumerable.Range(0, 400).Select(i => map.GetCenter() + Vector2.FromAngle(i * 2.4f) * Mathf.Sqrt(i) * 20).First(Free);
        var path = new FlowField(Session.Level.Visibility, map);
        path.Update(new[] { goal });
        int ticks = 0, free = 0;
        Vector2 last = Me.Position, astray = default;
        for (double end = Time.GetTicksMsec() + 25000; Time.GetTicksMsec() < end && Me.Position.DistanceTo(goal) > 20;)
        {
            Vector2 way = Me.Position.DistanceTo(goal) < 90 ? goal - Me.Position : path.Direction(Me.Position);
            // Enganchado en una esquina: un paso a cualquier lado.
            if (++ticks % 60 == 0) { if (Me.Position.DistanceTo(last) < 20) { astray = Vector2.FromAngle(ticks) * 10; free = ticks + 20; } last = Me.Position; }
            if (ticks < free) way = astray;
            Press(Key.D, way.X > 4 || way.X > 0.3f && way.Length() < 2);
            Press(Key.A, way.X < -4 || way.X < -0.3f && way.Length() < 2);
            Press(Key.S, way.Y > 4 || way.Y > 0.3f && way.Length() < 2);
            Press(Key.W, way.Y < -4 || way.Y < -0.3f && way.Length() < 2);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        foreach (Key key in new[] { Key.W, Key.A, Key.S, Key.D }) Press(key, false);
        await Seconds(0.2);
        Check($"estoy en medio del mapa, en {Me.Position.Round()}", Me.Position.DistanceTo(goal) < 60);
    }

    private async Task Run(double seconds, params Key[] keys)
    {
        foreach (Key key in keys) Press(key, true);
        await Seconds(seconds);
        foreach (Key key in keys) Press(key, false);
    }

    /// <summary>Corre con el ratón quieto y mide si la cámara tiembla respecto al personaje.</summary>
    private async Task CheckSteady(string when)
    {
        var leads = new List<Vector2>();
        var spots = new List<Vector2>();
        int frames = 0;
        void Note()
        {
            // Lejos de los bordes del mapa: junto a ellos el personaje se aparta del centro, y eso sí cuenta.
            Vector2 eyes = Session.Fog.Eyes;
            frames++;
            if (View3D.Current.CenterOf(eyes) != eyes) return;
            leads.Add(Cam.Lead);
            if (View3D.Current.CenterOf(eyes + Cam.Lead) == eyes + Cam.Lead) spots.Add(MeOnScreen);
        }
        GetTree().ProcessFrame += Note;
        for (int lap = 0; lap < 5 && leads.Count < 60; lap++) // con el ordenador ocupado salen pocas imágenes por vuelta
            foreach (Key key in new[] { Key.D, Key.W, Key.A, Key.S, Key.A, Key.D }) await Run(0.3, key);
        GetTree().ProcessFrame -= Note;
        float Spread(List<Vector2> all) => all.Count == 0 ? 0 : all.Max(a => a.DistanceTo(all[0]));
        Check($"{when}, corriendo con el ratón quieto no se mueve sola ({Spread(leads):0.00} px del mapa; mi personaje, {Spread(spots):0.0} px de pantalla en {spots.Count} de {frames} frames)", leads.Count > 20 && Spread(leads) < 1 && Spread(spots) < 2.5f);
    }

    private void CheckInSight(string when)
    {
        Vector2 me = MeOnScreen;
        Check($"{when}, mi personaje se ve con margen ({me.Round()})", me.X > 151 && me.X < 1589 && me.Y > 161 && me.Y < 819);
    }

    private async Task FollowMode()
    {
        PlayerSettings.CameraMode = CameraMode.Follow;
        await GoToTheMiddle();
        Point(View3D.Current.Home + new Vector2(120, 90));
        await Seconds(0.8);
        Check("SIGUE: de cerca no se mueve", Cam.Lead == Vector2.Zero);
        await CheckSteady("SIGUE: en calma");
        foreach (var (name, at) in new[] { ("derecha", new Vector2(1915, 540)), ("arriba", new Vector2(960, 3)), ("esquina", new Vector2(5, 1075)), ("media", new Vector2(1500, 400)) })
        {
            Point(at);
            await Seconds(1);
            GD.Print($"PROBE {LaunchOptions.Probe}: {name}: adelanta {Cam.Lead.Round()}, se mueve {Moved.Round()}");
            CheckInSight($"SIGUE: {name}");
            CheckExact($"SIGUE: {name}");
            await ShotIfVisible($"camara-sigue-{name}");
        }
        await GoToTheMiddle();
        await Seconds(1.6);
        await CheckSteady("SIGUE: adelantada");
        Point(new Vector2(960, 3));
        for (int i = 0; i < 8; i++) Turn(1, ctrl: true);
        await Seconds(1);
        CheckInSight("SIGUE: con zoom");
        CheckExact("SIGUE: con zoom");
        PlayerSettings.Zoom = 1;
        // En la pausa el ratón va a otra cosa.
        await Seconds(1);
        Vector2 before = Cam.Lead;
        await Tap(Key.Escape);
        Point(new Vector2(960, 900));
        await Seconds(0.5);
        Check("SIGUE: en la pausa se queda quieta", Cam.Lead.DistanceTo(before) < 1);
        await Tap(Key.Escape);
    }

    private async Task ManualMode()
    {
        PlayerSettings.CameraMode = CameraMode.Manual;
        Point(Middle);
        await Until("MANUAL: empieza centrada y el ratón no sale de la ventana", () => Cam.Lead == Vector2.Zero && Cam.Holds, 3);
        Vector2 most = CameraRules.MaxLead(1);
        foreach (var (name, at, way) in new[] { ("derecha", new Vector2(1919, 540), Vector2.Right), ("arriba", new Vector2(960, 0), Vector2.Up), ("esquina", new Vector2(0, 1079), new Vector2(-1, 1)) })
        {
            await Tap(PlayerSettings.Keys[KeyMap.Center]);
            await Until("MANUAL: la tecla la centra", () => Cam.Lead == Vector2.Zero, 2);
            Point(at);
            await Seconds(0.25);
            Vector2 early = Cam.Lead;
            await Seconds(1.6);
            GD.Print($"PROBE {LaunchOptions.Probe}: {name}: a los 0,25 s {early.Round()}, al final {Cam.Lead.Round()}, se mueve {Moved.Round()}");
            Check($"MANUAL: hacia {name}", Cam.Lead.Dot(way) > 50 && Mathf.Abs(Cam.Lead.X) <= most.X && Mathf.Abs(Cam.Lead.Y) <= most.Y);
            Vector2 left = Cam.Lead;
            Point(Middle + new Vector2(200, -100));
            await Seconds(0.5);
            Check("MANUAL: se queda donde la dejo", Cam.Lead.DistanceTo(left) < 25);
            CheckInSight($"MANUAL: {name}");
            CheckExact($"MANUAL: {name}");
            await ShotIfVisible($"camara-manual-{name}");
        }
        await GoToTheMiddle();
        await CheckSteady("MANUAL: apartada");
        await Tap(PlayerSettings.Keys[KeyMap.Center]);
        await Seconds(0.8);
        await Tap(Key.Escape);
        Point(new Vector2(1919, 540));
        Vector2 paused = Cam.Lead;
        await Seconds(0.5);
        Check("MANUAL: en la pausa no se mueve y suelta el ratón", Cam.Lead.DistanceTo(paused) < 1 && !Cam.Holds);
        await Tap(Key.Escape);
        await Until("MANUAL: al volver, otra vez", () => Cam.Holds && Cam.Lead.X > paused.X + 50, 2);
        Point(Middle);
        await Seconds(0.3);
        // Aquí nadie hace daño: caer y reaparecer, de mentira y solo en esta pantalla.
        Me.Health = 0;
        await Seconds(0.3);
        Check("MANUAL: caído, se queda donde estaba", Cam.Lead.Length() > 50);
        Me.Health = Player.MaxHealth;
        await Until("MANUAL: al reaparecer vuelve sola", () => Me.IsAlive && Cam.Lead == Vector2.Zero, 3);
    }

    /// <summary>Apuntar con el rifle desde cada cámara: cuánto se adelanta, si tuerce el tiro al moverse y si vuelve.</summary>
    private async Task Aiming()
    {
        PlayerSettings.AimToggles = false;
        await Tap(PlayerSettings.Keys["weapon_1"]);
        await Seconds(0.6);
        float reach = Me.Weapons.Current.AimReach = 320; // el del rifle: es solo vista, y el servidor no lo mira
        Vector2 most = CameraRules.Most(reach, 1);
        foreach (CameraMode mode in Enum.GetValues<CameraMode>())
        {
            PlayerSettings.CameraMode = mode;
            await GoToTheMiddle();
            foreach (var (name, at) in new[] { ("arriba a la derecha", new Vector2(1500, 200)), ("abajo", new Vector2(900, 900)), ("media distancia", new Vector2(1400, 500)) })
            {
                if (mode == CameraMode.Manual) { Point(new Vector2(1919, 540)); await Seconds(0.3); }
                Point(at);
                await Seconds(1);
                Vector2 before = Cam.Lead;
                float Aim() => (View3D.Current.Under(at, Space3D.GunHeight) - Session.Fog.Eyes).Angle();
                float way = Aim(), bent = 0;
                void Note() => bent = Mathf.Max(bent, Mathf.Abs(Mathf.AngleDifference(way, Aim())));
                Button(MouseButton.Right, true);
                GetTree().ProcessFrame += Note;
                await Seconds(1);
                GetTree().ProcessFrame -= Note;
                string when = $"APUNTAR con {mode}, {name}";
                GD.Print($"PROBE {LaunchOptions.Probe}: {when}: de {before.Round()} a {Cam.Lead.Round()}, el tiro se tuerce {Mathf.RadToDeg(bent):0.00} grados; el ratón se va {(Cam.Lead - before).Length():0} px más allá de donde estaba");
                // La manual puede estar ya más allá, o en su tope: entonces no hay nada que añadir.
                Vector2 cursor = View3D.Current.FromHome;
                Check($"{when}: llega a lo que da el arma y no pasa del tope", Me.Input.Aiming && (Cam.Lead.Dot(cursor.Normalized()) > Mathf.Min(1, cursor.Length() / 540) * reach - 3 || Mathf.Abs(Cam.Lead.X) > most.X - 1 || Mathf.Abs(Cam.Lead.Y) > most.Y - 1) && Mathf.Abs(Cam.Lead.X) <= most.X + 0.1f && Mathf.Abs(Cam.Lead.Y) <= most.Y + 0.1f);
                // El borde del mapa para la cámara en un eje y no en el otro: ahí sí se tuerce algo.
                bool edge = View3D.Current.CenterOf(Session.Fog.Eyes + Cam.Lead) != Session.Fog.Eyes + Cam.Lead;
                Check($"{when}: {(edge ? "toca el borde del mapa" : "no tuerce el tiro")}", edge || bent < 0.01f);
                CheckInSight(when);
                CheckExact(when);
                await ShotIfVisible($"camara-apuntar-{mode}-{name.Split(' ')[0]}");
                Button(MouseButton.Right, false);
                await Seconds(1);
                Check($"{when}: al soltar vuelve a donde estaba", Cam.Lead.DistanceTo(before) < 1);
            }
        }
    }

    /// <summary>Lo mismo en el panorama 2D de F3. Allí el juego lee el cursor de verdad, así que la cámara se aparta antes, en 3D.</summary>
    private async Task FlatModes()
    {
        foreach (CameraMode mode in new[] { CameraMode.Follow, CameraMode.Manual })
        {
            PlayerSettings.CameraMode = mode;
            Point(new Vector2(1919, 540));
            await Seconds(1.5);
            View3D view = View3D.Current;
            view.ShowFlat(true);
            await Seconds(mode == CameraMode.Manual ? 0.2 : 1.5);
            Transform2D canvas = GetViewport().CanvasTransform;
            Vector2 drawn = canvas * Session.Fog.Eyes, moved = canvas.AffineInverse() * (GetViewport().GetVisibleRect().Size / 2) - Session.Fog.Eyes;
            Vector2 aimed = canvas.AffineInverse() * GetViewport().GetMousePosition();
            Check($"2D, {mode}: adelanta {Cam.Lead.Round()}, se mueve {moved.Round()}, mi personaje está en {drawn.Round()} y el cursor apunta bien",
                (mode != CameraMode.Manual || moved.X > 100) && GetViewport().GetVisibleRect().Grow(-45).HasPoint(drawn)
                && Mathf.Abs((aimed - Me.GlobalPosition).AngleTo(Vector2.FromAngle(Me.Rotation))) < 0.04f);
            await ShotIfVisible($"camara-2d-{mode}");
            view.ShowFlat(false);
        }
    }

    // --- Vídeo ---

    /// <summary>Doce segundos de cada cámara haciendo lo mismo: pelear de cerca, mirar lejos, correr y volver.</summary>
    private async Task Films()
    {
        if (DisplayServer.GetName() == "headless") return;
        foreach (CameraMode mode in new[] { CameraMode.Fixed, CameraMode.Follow, CameraMode.Manual })
        {
            PlayerSettings.CameraMode = mode;
            Point(Middle);
            await Seconds(0.6);
            await Film(mode.ToString().ToLower(), mode == CameraMode.Manual);
        }
    }

    private async Task Film(string name, bool manual)
    {
        const int rate = 30;
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardInput = true, UseShellExecute = false };
        foreach (string a in $"-y -loglevel error -f rawvideo -pix_fmt rgba -s 1280x720 -r {rate} -i - -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p -movflags +faststart".Split(' ')) info.ArgumentList.Add(a);
        info.ArgumentList.Add(System.IO.Path.Combine(LaunchOptions.PlaytestDir, $"camara-{name}.mp4"));
        using Process encoder = Process.Start(info);
        // A dónde va el ratón, con el tiempo en segundos. La manual necesita tocar el borde y volver.
        (double At, Vector2 To)[] path = manual
            ? new[] { (0.0, Middle + new Vector2(120, 40)), (1.5, Middle + new Vector2(-130, 60)), (2.5, new Vector2(1919, 300)), (3.2, new Vector2(1500, 300)), (7, new Vector2(1000, 0)), (7.5, new Vector2(1000, 250)), (10, Middle + new Vector2(-150, 0)) }
            : new[] { (0.0, Middle + new Vector2(120, 40)), (1.5, Middle + new Vector2(-130, 60)), (2.5, new Vector2(1700, 300)), (7, new Vector2(1000, 60)), (10, Middle + new Vector2(-150, 0)) };
        (double From, double To, Key Key)[] runs = { (0.3, 1.3, Key.S), (1.3, 2.3, Key.W), (3.6, 4.8, Key.D), (4.8, 6, Key.A), (6, 6.8, Key.W), (8, 9, Key.S), (9, 10, Key.D), (10.5, 11.5, Key.A) };
        bool centered = false;
        double start = Time.GetTicksMsec() / 1000.0, now = 0;
        Vector2 mouse = Middle;
        float fastest = 0;
        Vector2 lead = Cam.Lead;
        double last = 0;
        for (int written = 0; now < 12;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            now = Time.GetTicksMsec() / 1000.0 - start;
            float delta = (float)(now - last);
            last = now;
            if (delta > 0.001f)
            {
                Vector2 newSpeed = (Cam.Lead - lead) / delta;
                fastest = Mathf.Max(fastest, newSpeed.Length());
                lead = Cam.Lead;
            }
            mouse = mouse.Lerp(path.Last(p => p.At <= now).To, 1 - Mathf.Exp(-delta * 18)); // como una mano: rápido al principio
            if (mouse.DistanceTo(path.Last(p => p.At <= now).To) < 1) mouse = path.Last(p => p.At <= now).To;
            Point(mouse);
            foreach (Key key in new[] { Key.W, Key.A, Key.S, Key.D })
                if (runs.Any(r => r.Key == key && now >= r.From && now < r.To) is var down && Input.IsPhysicalKeyPressed(key) != down) Press(key, down);
            if (manual && now > 9.5 && !centered) { centered = true; _ = Tap(PlayerSettings.Keys[KeyMap.Center]); }
            if (now * rate < written) continue;
            using Image image = GetViewport().GetTexture().GetImage();
            if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
            image.Resize(1280, 720, Image.Interpolation.Bilinear);
            byte[] data = image.GetData();
            for (; written <= now * rate; written++) encoder.StandardInput.BaseStream.Write(data);
        }
        foreach (Key key in new[] { Key.W, Key.A, Key.S, Key.D }) Press(key, false);
        encoder.StandardInput.Close();
        encoder.WaitForExit();
        GD.Print($"PROBE {LaunchOptions.Probe}: vídeo {name}: la cámara llega a {fastest:0} px/s respecto al personaje");
    }

    /// <summary>Un aviso de la rueda como los de un Mac: pulsado y soltado, con una fracción.</summary>
    private void Turn(float amount, bool ctrl = false, bool cmd = false)
    {
        foreach (bool pressed in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton
            {
                ButtonIndex = amount > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Factor = Mathf.Abs(amount), Pressed = pressed,
                CtrlPressed = ctrl, MetaPressed = cmd, Position = _pointer, GlobalPosition = _pointer,
            });
    }

    /// <summary>Un gesto de Mac con su inercia, aviso a aviso, al ritmo de la pantalla.</summary>
    private async Task Glide(float way, bool finger, bool ctrl = false, Action<int> each = null)
    {
        int sent = 0;
        for (float speed = 20; speed > 0.5f; speed *= 0.93f, sent++)
        {
            float points = Mathf.Max(1, speed);
            if (finger) Input.ParseInputEvent(new InputEventPanGesture { Delta = new Vector2(0, -way * points * 0.03f), CtrlPressed = ctrl, Position = _pointer });
            else Turn(way * points * 0.03f * 0.3f, ctrl);
            each?.Invoke(sent);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"PROBE {LaunchOptions.Probe}: gesto de {sent} avisos");
    }

    private async Task Wheel()
    {
        int switches = 0, had = Me.Weapons.Index;
        void Count()
        {
            if (Me == null || Me.Weapons.Index == had) return;
            (switches, had) = (switches + 1, Me.Weapons.Index);
        }
        GetTree().PhysicsFrame += Count;
        async Task Expect(string what, int times)
        {
            await Seconds(0.35);
            int got = switches;
            switches = 0;
            Check($"{what}: {got} cambios de arma", got == times);
        }
        foreach (bool finger in new[] { false, true })
        {
            string by = finger ? "con los dedos" : "con la rueda";
            await Glide(1, finger);
            await Expect($"un gesto de Mac {by}", 1);
            await Glide(-1, finger);
            await Expect($"y otro al revés", 1);
            await Glide(1, finger);
            await Glide(-1, finger);
            await Expect($"darle la vuelta sin parar {by}", 2);
        }
        Turn(1);
        await Seconds(0.05);
        await Expect("un paso de rueda", 1);
        for (int i = 0; i < 2; i++) { Turn(-1); await Seconds(0.3); }
        await Expect("dos pasos separados", 2);
        for (int i = 0; i < 4; i++) { Turn(1); await Seconds(0.05); }
        await Expect("cuatro de un tirón", 1);
        await Glide(1, false, ctrl: true);
        await Expect("con Ctrl", 0);
        for (int i = 0; i < 10; i++) Turn(-1, cmd: true);
        await Expect("con Cmd", 0);
        GetTree().PhysicsFrame -= Count;
        Check("y el zoom vuelve a donde estaba", PlayerSettings.Zoom == 1);
    }

    private async Task Zoom()
    {
        CheckExact("sin zoom");
        Rect2 frame = View3D.Current.Frame;
        await ShotIfVisible("camara-zoom-1");
        for (int i = 0; i < 8; i++) { Turn(1, ctrl: true); await Seconds(0.05); }
        await Until("Ctrl y la rueda acercan hasta el tope", () => Cam.Zoom == CameraRules.MaxZoom);
        Check("se dibuja a los mismos", View3D.Current.Frame.Size == frame.Size);
        CheckExact("de cerca");
        await ShotIfVisible("camara-zoom-tope");
        Press(PlayerSettings.Keys["gadget_1"], true);
        Point(Middle + new Vector2(150, -120));
        await Seconds(0.3);
        CheckThrow();
        await ShotIfVisible("camara-zoom-lanzar");
        await Hold(KeyMap.CancelButton);
        Press(PlayerSettings.Keys["gadget_1"], false);
        Input.ParseInputEvent(new InputEventMagnifyGesture { Factor = 0.8f, Position = _pointer });
        await Until("el pellizco aleja", () => Mathf.IsEqualApprox(Cam.Zoom, CameraRules.MaxZoom * 0.8f, 0.001f));
        await Seconds(0.8);
        float chosen = PlayerSettings.Zoom;
        PlayerSettings.Zoom = 1;
        PlayerSettings.Load();
        Check("queda guardado", Mathf.IsEqualApprox(PlayerSettings.Zoom, chosen, 0.001f));
        PlayerSettings.Zoom = 1;
        await Until("vuelve a la vista normal", () => Cam.Zoom == 1);
    }

    /// <summary>Lo que señala el ratón cae bajo el ratón, y quien se ve, donde se dibuja su nombre y su marca.</summary>
    private void CheckExact(string when)
    {
        View3D view = View3D.Current;
        float worst = 0;
        foreach (Vector2 at in new[] { Middle, new Vector2(40, 40), new Vector2(1880, 60), new Vector2(60, 1040), new Vector2(1850, 1030), view.Mouse })
            foreach (float height in new[] { 0, Space3D.GunHeight }) worst = Mathf.Max(worst, view.OnScreen(view.Under(at, height), height).DistanceTo(at));
        Check($"{when}, la mirilla y el mapa coinciden ({worst:0.00} px)", worst < 0.5f);
        Vector2 aim = (view.Cursor() - Me.Position).Normalized();
        Check($"{when}, se apunta al cursor", Mathf.Abs(aim.AngleTo(Vector2.FromAngle(Me.Rotation))) < 0.03f);
    }

    /// <summary>La guía de lanzar cae justo bajo el ratón.</summary>
    private void CheckThrow()
    {
        Vector2 wanted = Me.Position + KeyboardMouseControls.ToCursor(Me, true);
        float off = View3D.Current.OnScreen(wanted, 0).DistanceTo(View3D.Current.Mouse);
        Check($"la guía de lanzar cae bajo el ratón ({off:0.0} px)", Me.Input.Holding == 1 && off < 2);
    }
}
