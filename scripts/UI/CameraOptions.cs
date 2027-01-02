using Godot;
using System;

/// <summary>Lo que se elige de la cámara, para la pantalla de Ajustes. Vale al momento, también en mitad de una partida.</summary>
public static class CameraOptions
{
    public static void Add(Node parent)
    {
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
