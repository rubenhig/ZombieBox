using Godot;
using System;

/// <summary>Lo que se elige de la cámara, para la pantalla de Ajustes. Vale al momento, también en mitad de una partida.</summary>
public static class CameraOptions
{
    public static void Add(Node parent)
    {
        Button mode = Ui.Button(parent, "", () => { });
        HBoxContainer speed = Slider(parent, "Velocidad", PlayerSettings.SlowestCamera, PlayerSettings.FastestCamera, 100, PlayerSettings.CameraSpeed, value => PlayerSettings.CameraSpeed = value);
        Label help = Ui.Label(parent, "", 18, Ui.Muted);
        help.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        void Tell()
        {
            mode.Text = "Cámara: " + PlayerSettings.CameraMode switch { CameraMode.Follow => "sigue al ratón", CameraMode.Manual => "manual", _ => "fija" };
            speed.Visible = PlayerSettings.CameraMode == CameraMode.Manual;
            help.Text = PlayerSettings.CameraMode switch
            {
                CameraMode.Follow => "Se adelanta hacia donde apuntas lejos",
                CameraMode.Manual => $"Lleva el ratón al borde para moverla. {KeyMap.Hint(KeyMap.Center)} la centra",
                _ => "Siempre encima de tu personaje",
            };
        }
        mode.Pressed += () =>
        {
            PlayerSettings.CameraMode = PlayerSettings.CameraMode switch { CameraMode.Follow => CameraMode.Manual, CameraMode.Manual => CameraMode.Fixed, _ => CameraMode.Follow };
            PlayerSettings.Save();
            if (PlayerSettings.Fullscreen) PlayerSettings.ApplyWindow();
            Tell();
        };
        Tell();
        Slider(parent, "Zoom", 1, CameraRules.MaxZoom, 0.05f, PlayerSettings.Zoom, value => PlayerSettings.Zoom = value);
    }

    private static HBoxContainer Slider(Node parent, string title, float from, float to, float step, float value, Action<float> set)
    {
        HBoxContainer row = Ui.Row(parent, 16);
        Ui.Label(row, title, 20, Ui.Muted);
        var slider = new HSlider
        {
            MinValue = from, MaxValue = to, Step = step, Value = value, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        slider.ValueChanged += v => set((float)v);
        slider.DragEnded += _ => PlayerSettings.Save();
        row.AddChild(slider);
        return row;
    }
}
