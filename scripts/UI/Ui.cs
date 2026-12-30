using Godot;
using System;

/// <summary>Estilo y piezas comunes de todas las pantallas, para que se cambien en un solo sitio.</summary>
public static class Ui
{
    public static readonly Color Mate = new("7fc4ff"), Rival = new("ff9c8f");
    public static readonly Color Background = new("14181f"), Surface = new("1e2530f0"), Text = new("eef2f6"),
        Muted = new("9aa7b5"), Accent = new("ffc857"), Danger = new("ff6b5e"), Good = new("7bd88f");

    private static Theme _theme;
    public static Theme Theme => _theme ??= BuildTheme();

    private static Theme BuildTheme()
    {
        var theme = new Theme { DefaultFontSize = 24 };
        theme.SetColor("font_color", "Label", Text);
        theme.SetStylebox("panel", "PanelContainer", Box(Surface, 12, 28));
        foreach (string type in new[] { "Button", "LineEdit" }) theme.SetColor("font_color", type, Text);
        theme.SetStylebox("normal", "Button", Box(new Color("2e3846"), 8, 14));
        theme.SetStylebox("hover", "Button", Box(new Color("3d4a5c"), 8, 14));
        theme.SetStylebox("pressed", "Button", Box(new Color("232b36"), 8, 14));
        theme.SetStylebox("focus", "Button", Outline());
        theme.SetStylebox("normal", "LineEdit", Box(new Color("10141a"), 8, 12));
        theme.SetStylebox("focus", "LineEdit", Outline());
        theme.SetStylebox("background", "ProgressBar", Box(new Color("10141acc"), 6, 0));
        theme.SetStylebox("fill", "ProgressBar", Box(Good, 6, 0));
        return theme;
    }

    public static StyleBoxFlat Box(Color color, int radius, int padding)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(padding);
        return box;
    }

    private static StyleBoxFlat Outline()
    {
        StyleBoxFlat box = Box(Colors.Transparent, 8, 12);
        box.DrawCenter = false;
        box.SetBorderWidthAll(2);
        box.BorderColor = Accent;
        return box;
    }

    /// <summary>Raíz a pantalla completa. No captura el ratón: si lo hiciera, no se podría disparar.</summary>
    public static Control Root(Node parent) => Full(parent, new Control { Theme = Theme, MouseFilter = Control.MouseFilterEnum.Ignore });

    public static T Full<T>(Node parent, T control) where T : Control
    {
        parent.AddChild(control);
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return control;
    }

    /// <summary>Fondo a pantalla completa con un panel centrado. Devuelve la columna donde poner cosas.</summary>
    public static VBoxContainer Dialog(Control root, Color backdrop, float width)
    {
        Full(root, new ColorRect { Color = backdrop });
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        Full(root, new CenterContainer()).AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 16);
        panel.AddChild(column);
        return column;
    }

    public static Label Label(Node parent, string text, int size = 24, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) label.AddThemeColorOverride("font_color", c);
        parent.AddChild(label);
        return label;
    }

    /// <summary>Texto que se lee sobre cualquier fondo del mapa.</summary>
    public static Label Outlined(this Label label)
    {
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        return label;
    }

    public static Button Button(Node parent, string text, Action pressed, bool primary = false)
    {
        // Sin foco de teclado: con él, el espacio de disparar pulsaría el botón.
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 58), FocusMode = Control.FocusModeEnum.None };
        if (primary)
        {
            button.AddThemeStyleboxOverride("normal", Box(Accent, 8, 14));
            button.AddThemeStyleboxOverride("hover", Box(Accent.Lightened(0.25f), 8, 14));
            button.AddThemeStyleboxOverride("pressed", Box(Accent.Darkened(0.2f), 8, 14));
            foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color" }) button.AddThemeColorOverride(state, Background);
        }
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>Uno al lado del otro.</summary>
    public static HBoxContainer Row(Node parent, int separation = 12)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", separation);
        parent.AddChild(row);
        return row;
    }

    /// <summary>Panel con título. Devuelve la columna donde poner cosas.</summary>
    public static VBoxContainer Card(Node parent, string title, float width = 0)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        if (width == 0) panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);
        if (title != "") Label(column, title, 26, Accent);
        return column;
    }

    /// <summary>Lista que se desplaza si no cabe.</summary>
    public static VBoxContainer Scroll(Node parent)
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        parent.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(column);
        return column;
    }

    /// <summary>Botón pequeño, para dentro de una lista.</summary>
    public static Button Small(Node parent, string text, Action pressed)
    {
        Button button = Button(parent, text, pressed);
        button.CustomMinimumSize = Vector2.Zero;
        button.AddThemeFontSizeOverride("font_size", 18);
        foreach (var (state, color) in new[] { ("normal", "2e3846"), ("hover", "3d4a5c"), ("pressed", "232b36") }) button.AddThemeStyleboxOverride(state, Box(new Color(color), 6, 8));
        return button;
    }

    public static LineEdit Field(Node parent, string label, string value, string hint, int maxLength)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        parent.AddChild(column);
        Label(column, label, 20, Muted);
        var field = new LineEdit { Text = value, PlaceholderText = hint, MaxLength = maxLength, CustomMinimumSize = new Vector2(0, 54) };
        column.AddChild(field);
        return field;
    }

    public static void VolumeSlider(Node parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        parent.AddChild(row);
        Label(row, "Volumen", 20, Muted);
        var slider = new HSlider
        {
            MaxValue = 1, Step = 0.05, Value = PlayerSettings.Volume, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        slider.ValueChanged += value => SoundSystem.SetVolume(PlayerSettings.Volume = (float)value);
        slider.DragEnded += _ => PlayerSettings.Save();
        row.AddChild(slider);
    }

    public static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
