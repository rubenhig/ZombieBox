using Godot;
using System;

/// <summary>Estilo y piezas comunes de todas las pantallas, para que se cambien en un solo sitio.</summary>
public static class Ui
{
    public static readonly Color Mate = new("7fc4ff"), Rival = new("ff9c8f");
    public static readonly Color Background = new("0a0d12"), Surface = new("10161eea"), Raised = new("1b2430"), Lit = new("29364a"),
        Line = new("2c3949"), Text = new("eef2f6"), Muted = new("93a1b1"), Accent = new("ffc857"), Danger = new("ff6b5e"), Good = new("7bd88f");

    private static Theme _theme;
    public static Theme Theme => _theme ??= BuildTheme();

    private static Font _heavy;
    /// <summary>Para títulos y botones: la misma letra, más gruesa y separada.</summary>
    public static Font Heavy => _heavy ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.85f, SpacingGlyph = 1 };

    private static Theme BuildTheme()
    {
        var theme = new Theme { DefaultFontSize = 24 };
        theme.SetColor("font_color", "Label", Text);
        theme.SetStylebox("panel", "PanelContainer", Panel());
        foreach (string type in new[] { "Button", "LineEdit" }) theme.SetColor("font_color", type, Text);
        theme.SetColor("font_disabled_color", "Button", new Color(Muted, 0.6f));
        theme.SetFont("font", "Button", Heavy);
        SetButton((state, box) => theme.SetStylebox(state, "Button", box), Raised, Lit, 14);
        theme.SetStylebox("focus", "Button", Framed(Colors.Transparent, Accent, 14));
        theme.SetStylebox("normal", "LineEdit", Framed(new Color("070a0e"), Line, 12));
        theme.SetStylebox("focus", "LineEdit", Framed(Colors.Transparent, Accent, 12));
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(Muted, 0.6f));
        theme.SetStylebox("background", "ProgressBar", Box(new Color("070a0ecc"), 3, 0));
        theme.SetStylebox("fill", "ProgressBar", Box(Good, 3, 0));
        theme.SetStylebox("slider", "HSlider", Box(new Color("070a0e"), 3, 4));
        theme.SetStylebox("grabber_area", "HSlider", Box(Accent, 3, 4));
        theme.SetStylebox("grabber_area_highlight", "HSlider", Box(Accent.Lightened(0.2f), 3, 4));
        theme.SetStylebox("panel", "TooltipPanel", Framed(Background, Line, 10));
        foreach (string part in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) theme.SetStylebox(part, "VScrollBar", Box(Line, 3, 3));
        theme.SetStylebox("scroll", "VScrollBar", Box(Colors.Transparent, 3, 3));
        return theme;
    }

    public static StyleBoxFlat Box(Color color, int radius, int padding)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(padding);
        return box;
    }

    /// <summary>Con un borde alrededor.</summary>
    public static StyleBoxFlat Framed(Color color, Color line, int padding, int width = 2)
    {
        StyleBoxFlat box = Box(color, 4, padding);
        box.DrawCenter = color.A > 0;
        box.SetBorderWidthAll(width);
        box.BorderColor = line;
        return box;
    }

    /// <summary>El fondo de todos los paneles: oscuro, con una línea ámbar arriba.</summary>
    private static StyleBoxFlat Panel()
    {
        StyleBoxFlat box = Box(Surface, 4, 24);
        box.BorderWidthTop = 3;
        box.BorderColor = new Color(Accent, 0.85f);
        return box;
    }

    private static void SetButton(Action<string, StyleBox> set, Color normal, Color hover, int padding)
    {
        StyleBoxFlat Edge(Color color, Color edge)
        {
            StyleBoxFlat box = Box(color, 4, padding);
            box.BorderWidthLeft = 4;
            box.ContentMarginLeft = box.ContentMarginRight = padding + 10;
            box.BorderColor = edge;
            return box;
        }
        set("normal", Edge(normal, normal.Lightened(0.12f)));
        set("hover", Edge(hover, Accent));
        set("pressed", Edge(normal.Darkened(0.25f), Accent));
        set("hover_pressed", Edge(normal.Darkened(0.25f), Accent));
        set("disabled", Edge(new Color(normal, 0.45f), new Color(normal, 0.45f)));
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

    /// <summary>En mayúsculas y con la letra gruesa.</summary>
    public static Label Title(Node parent, string text, int size = 30, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Label label = Label(parent, text, size, color, align);
        label.Uppercase = true;
        label.AddThemeFontOverride("font", Heavy);
        return label;
    }

    /// <summary>Hueco que empuja lo demás hacia los lados.</summary>
    public static void Spring(Node parent) =>
        parent.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

    /// <summary>Pantalla completa con márgenes. Devuelve la columna donde poner cosas.</summary>
    public static VBoxContainer Screen(Control page, int separation = 28)
    {
        page.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        page.Theme = Theme;
        var margin = Full(page, new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 72);
        foreach (string side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 52);
        return Column(margin, separation);
    }

    /// <summary>Pantalla que se abre encima de otra, con su título y el botón de volver.</summary>
    public static VBoxContainer Overlay(Control page, string title, string back, Action close)
    {
        Full(page, new ColorRect { Color = new Color(Background, 0.96f) });
        VBoxContainer column = Screen(page);
        HBoxContainer top = Row(column, 24);
        Title(top, title, 46, Accent).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Button(top, back, close, primary: true).CustomMinimumSize = new Vector2(220, 58);
        return column;
    }

    public static VBoxContainer Column(Node parent, int separation = 12)
    {
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", separation);
        parent.AddChild(column);
        return column;
    }

    /// <summary>Botón vacío para meterle dentro lo que haga falta. Lo de dentro no debe capturar el ratón.</summary>
    public static Button Tile(Node parent, Vector2 size, bool chosen, Action pressed)
    {
        Button tile = Button(parent, "", pressed);
        tile.CustomMinimumSize = size;
        Choose(tile, chosen);
        return tile;
    }

    /// <summary>Marca como elegido, o no, algo que se escoge entre varios.</summary>
    public static void Choose(Button tile, bool chosen)
    {
        tile.AddThemeStyleboxOverride("normal", Framed(chosen ? new Color("3a3320") : Raised, chosen ? Accent : Line, 12, chosen ? 3 : 2));
        tile.AddThemeStyleboxOverride("hover", Framed(chosen ? new Color("463d26") : Lit, Accent, 12, chosen ? 3 : 2));
        tile.AddThemeStyleboxOverride("pressed", Framed(Raised.Darkened(0.2f), Accent, 12, 3));
        tile.AddThemeStyleboxOverride("disabled", Framed(new Color(chosen ? new Color("3a3320") : Raised, chosen ? 1 : 0.5f), chosen ? Accent : new Color(Line, 0.5f), 12, chosen ? 3 : 2));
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
            SetButton((state, box) => button.AddThemeStyleboxOverride(state, box), Accent, Accent.Lightened(0.3f), 14);
            button.AddThemeStyleboxOverride("disabled", Box(Raised, 4, 14));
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
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), MouseFilter = Control.MouseFilterEnum.Stop, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        if (width == 0) panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);
        if (title != "") Title(column, title, 20, Muted);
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
        SetButton((state, box) => button.AddThemeStyleboxOverride(state, box), Raised, Lit, 8);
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
