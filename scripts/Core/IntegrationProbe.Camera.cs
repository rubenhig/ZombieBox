using Godot;
using System;
using System.Threading.Tasks;

/// <summary>La rueda y el zoom con ratón y teclado simulados. Lo usa tools/camera.sh.</summary>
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
        await Wheel();
        await Zoom();
        PlayerSettings.Zoom = 1;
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
