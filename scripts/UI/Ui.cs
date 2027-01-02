using Godot;
using System;
using System.Linq;

/// <summary>
/// Las piezas con las que se hacen todas las pantallas: textos, teclas, papeles y listas. Cómo son lo dice Look;
/// las que llevan dibujo propio (monitor, sello, casillas) están en Pieces.
/// </summary>
public static class Ui
{
    // Los colores de la partida: lo que se dibuja sobre el mapa. En los menús los pone el tema.
    public static readonly Color Mate = new("7fc4ff"), Rival = new("ff9c8f");
    public static readonly Color Background = Look.Deep, Line = new("8a765a"), Text = new("fff3dc"), Muted = Look.Sand, Accent = Look.Phosphor, Danger = new("ff6b5e"), Good = Look.Green;

    /// <summary>Para títulos y botones.</summary>
    public static Font Heavy => Look.Bold;

    public static T On<T>(this T control, Surface surface) where T : Control
    {
        control.Theme = Look.For(surface);
        return control;
    }

    // --- Pantallas ---

    /// <summary>Raíz a pantalla completa. No captura el ratón: si lo hiciera, no se podría disparar.</summary>
    public static Control Root(Node parent) => Full(parent, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }.On(Surface.Desk));

    public static T Full<T>(Node parent, T control) where T : Control
    {
        parent.AddChild(control);
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return control;
    }

    /// <summary>La mesa, de fondo.</summary>
    public static void Desk(Node parent) => Full(parent, new ColorRect { Material = Paint("desk"), MouseFilter = Control.MouseFilterEnum.Ignore });

    public static ShaderMaterial Paint(string shader) => new() { Shader = GD.Load<Shader>($"res://assets/ui/{shader}.gdshader") };

    /// <summary>Una página de 1920 x 1080 donde cada pieza va en su sitio (ver Put).</summary>
    public static Control Page(Control page)
    {
        page.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        page.On(Surface.Desk);
        page.AddChild(new TabStart { Page = page });
        return page;
    }

    /// <summary>Coloca una pieza en la mesa. Si lo de dentro pide más sitio, crece.</summary>
    public static T Put<T>(Node page, T control, float x, float y, float width, float height) where T : Control
    {
        page.AddChild(control);
        (control.Position, control.Size) = (new Vector2(x, y), new Vector2(width, height));
        control.CustomMinimumSize = new Vector2(width, height);
        return control;
    }

    /// <summary>
    /// Página que se abre encima de otra, con su título y la tecla de volver. Mientras está, lo de debajo no se
    /// dibuja. Devuelve una columna con todo el sitio libre, por si no se coloca cada pieza a mano.
    /// </summary>
    public static VBoxContainer Overlay(Control page, string title, string back, Action close, bool primary = true)
    {
        Page(page);
        page.MouseFilter = Control.MouseFilterEnum.Stop;
        Desk(page);
        var under = new System.Collections.Generic.List<CanvasItem>();
        foreach (Node sibling in page.GetParent().GetChildren())
            if (sibling != page && sibling is CanvasItem { Visible: true } item)
            {
                item.Visible = false;
                under.Add(item);
            }
        page.TreeExiting += () => { foreach (CanvasItem item in under) if (GodotObject.IsInstanceValid(item)) item.Visible = true; };
        Tape(Put(page, new HBoxContainer(), 48, 30, 0, 0), title, Look.Deep, 38);
        Put(page, Button(null, back, close, primary), 1652, 22, 220, 83);
        return Put(page, Column(null, 16), 48, 124, 1824, 920);
    }

    // PROVISIONAL: hasta que pasen todas las pantallas al estilo nuevo.
    public static readonly Color Surface_ = Look.Well, Raised = Look.Table, Lit = new("6b523a");
    public static VBoxContainer Screen(Control page, int separation = 28)
    {
        Page(page);
        return Put(page, Column(null, separation), 72, 52, 1776, 976);
    }
    public static VBoxContainer Card(Node parent, string title, float width = 0)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        if (width == 0) panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(panel);
        VBoxContainer column = Panel(panel, Look.Hollow(), Surface.Desk);
        if (title != "") Write(column, title, 22, Tone.Quiet);
        return column;
    }

    /// <summary>Un papel en medio de la pantalla, sobre la partida o lo que haya. Devuelve la columna donde poner cosas.</summary>
    public static VBoxContainer Dialog(Control root, Color backdrop, float width, Surface surface = Surface.Paper)
    {
        Full(root, new ColorRect { Color = backdrop });
        root.AddChild(new TabStart { Page = root });
        PanelContainer panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) }.On(surface);
        Full(root, new CenterContainer()).AddChild(panel);
        return Column(panel, 16);
    }

    // --- Textos ---

    public static Label Write(Node parent, string text, int size = 24, string tone = Tone.Normal, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore, ThemeTypeVariation = tone };
        label.AddThemeFontSizeOverride("font_size", size);
        parent?.AddChild(label);
        return label;
    }

    /// <summary>Se parte en varias líneas si no cabe.</summary>
    public static Label Wrap(this Label label)
    {
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>Ocupa lo que sobra a lo ancho y, si no cabe, se corta.</summary>
    public static Label Stretch(this Label label)
    {
        (label.SizeFlagsHorizontal, label.ClipText, label.TextOverrunBehavior) = (Control.SizeFlags.ExpandFill, true, TextServer.OverrunBehavior.TrimEllipsis);
        return label;
    }

    /// <summary>Con un color suelto: solo para lo que se escribe sobre la partida.</summary>
    public static Label Label(Node parent, string text, int size = 24, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Label label = Write(parent, text, size, Tone.Normal, align);
        if (color is { } c) label.AddThemeColorOverride("font_color", c);
        return label;
    }

    /// <summary>Como Label, con la letra gruesa.</summary>
    public static Label Title(Node parent, string text, int size = 30, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Label label = Label(parent, text, size, color, align);
        label.ThemeTypeVariation = Tone.Title;
        return label;
    }

    /// <summary>Texto que se lee sobre cualquier fondo del mapa.</summary>
    public static Label Outlined(this Label label)
    {
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        return label;
    }

    /// <summary>Cinta rotulada.</summary>
    public static Label Tape(Node parent, string text, Color color, int size = 26)
    {
        var tape = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }.On(Surface.Desk);
        tape.AddThemeStyleboxOverride("panel", Look.Tape(color));
        parent.AddChild(tape);
        return Write(tape, text, size, Tone.Title);
    }

    // --- Cajas ---

    /// <summary>Hueco que empuja lo demás hacia los lados.</summary>
    public static void Spring(Node parent) =>
        parent.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

    public static VBoxContainer Column(Node parent, int separation = 12)
    {
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", separation);
        parent?.AddChild(column);
        return column;
    }

    /// <summary>Uno al lado del otro.</summary>
    public static HBoxContainer Row(Node parent, int separation = 12)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", separation);
        parent?.AddChild(row);
        return row;
    }

    public static GridContainer Grid(Node parent, int columns, int across = 10, int down = 10)
    {
        var grid = new GridContainer { Columns = columns, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", across);
        grid.AddThemeConstantOverride("v_separation", down);
        parent.AddChild(grid);
        return grid;
    }

    /// <summary>Un panel con esa forma. Devuelve la columna de dentro.</summary>
    public static VBoxContainer Panel(PanelContainer panel, StyleBox shape, Surface surface, int separation = 12)
    {
        panel.On(surface).AddThemeStyleboxOverride("panel", shape);
        return Column(panel, separation);
    }

    /// <summary>Una hoja de papel suelta. Devuelve la columna donde escribir.</summary>
    public static VBoxContainer Paper(Node page, float x, float y, float width, float height, int separation = 12) =>
        Panel(Put(page, new PanelContainer(), x, y, width, height), Look.PaperSheet(), Surface.Paper, separation);

    /// <summary>Una hoja de instrucciones, con su título en una franja de tinta. Devuelve la columna donde escribir.</summary>
    public static VBoxContainer Manual(Control sheet, string title, int separation = 14)
    {
        VBoxContainer all = Panel(sheet as PanelContainer, Look.ManualSheet(), Surface.Manual, 0);
        StyleBoxFlat box = Look.ManualSheet();
        box.SetContentMarginAll(4);
        ((PanelContainer)sheet).AddThemeStyleboxOverride("panel", box);
        var band = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat ink = Look.Flat(Look.Print, 0, 10);
        (ink.ContentMarginLeft, ink.ContentMarginRight) = (22, 22);
        band.AddThemeStyleboxOverride("panel", ink);
        all.AddChild(band);
        Write(band, title, 27, Tone.Title).AddThemeColorOverride("font_color", Look.Sheet);
        var margin = Margin(all, 22);
        margin.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return Column(margin, separation);
    }

    public static MarginContainer Margin(Node parent, int across, int? down = null)
    {
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", across);
        foreach (string side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", down ?? across);
        parent?.AddChild(margin);
        return margin;
    }

    /// <summary>Una carpeta con su pestaña y un papel dentro. Devuelve la columna donde escribir.</summary>
    public static VBoxContainer Folder(Node page, string title, float x, float y, float width, float height, int separation = 12)
    {
        var tab = new PanelContainer();
        tab.AddThemeStyleboxOverride("panel", Look.Folder(tab: true));
        var body = new PanelContainer();
        body.AddThemeStyleboxOverride("panel", Look.Folder(tab: false));
        Put(page, body, x, y + 40, width, height - 40);
        Put(page, tab.On(Surface.Paper), x, y, 0, 46).CustomMinimumSize = new Vector2(200, 46);
        Write(tab, title, 27, Tone.Title);
        var sheet = new PanelContainer();
        body.AddChild(sheet);
        return Panel(sheet, Look.PaperSheet(), Surface.Paper, separation);
    }

    /// <summary>Un tablero con pinza y un papel. Devuelve la columna donde escribir.</summary>
    public static VBoxContainer Clipboard(Node page, float x, float y, float width, float height, int separation = 12)
    {
        var board = new PanelContainer();
        board.AddThemeStyleboxOverride("panel", Look.Clipboard());
        Put(page, board, x, y, width, height);
        var sheet = new PanelContainer();
        board.AddChild(sheet);
        Put(page, new Clip(), x + width / 2 - 90, y - 14, 180, 64);
        return Panel(sheet, Look.PaperSheet(), Surface.Paper, separation);
    }

    /// <summary>Un hueco en la mesa. Devuelve la columna de dentro.</summary>
    public static VBoxContainer Well(Node page, float x, float y, float width, float height, int separation = 10) =>
        Panel(Put(page, new PanelContainer(), x, y, width, height), Look.Hollow(), Surface.Desk, separation);

    /// <summary>Lista que se desplaza si no cabe.</summary>
    public static VBoxContainer Scroll(Node parent, int separation = 8)
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        parent.AddChild(scroll);
        VBoxContainer column = Column(scroll, separation);
        column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return column;
    }

    // --- Lo que se pulsa ---

    /// <summary>Tecla. Solo una por pantalla es la principal: la encendida.</summary>
    public static Button Button(Node parent, string text, Action pressed, bool primary = false) => Key(parent, text, pressed, primary ? Look.MainKey : "Button");

    /// <summary>Tecla pequeña, para dentro de una lista.</summary>
    public static Button Small(Node parent, string text, Action pressed) => Key(parent, text, pressed, Look.SmallKey);

    public static Button Key(Node parent, string text, Action pressed, string kind)
    {
        var button = new Button { Text = text, ThemeTypeVariation = kind == "Button" ? "" : kind, FocusMode = Control.FocusModeEnum.All };
        button.Pressed += pressed;
        // Tras un clic no se queda con el teclado: si no, la barra espaciadora volvería a pulsarla.
        button.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: false }) Callable.From(() => { if (GodotObject.IsInstanceValid(button)) button.ReleaseFocus(); }).CallDeferred();
        };
        parent?.AddChild(button);
        return button;
    }

    /// <summary>Tecla grande con título y una frase. Devuelve la frase, por si cambia.</summary>
    public static (Button Key, Label What) BigKey(Node parent, string title, string what, Action pressed, int size = 32, bool primary = false)
    {
        Button key = Button(parent, "", pressed, primary);
        VBoxContainer text = Column(Full(key, Margin(null, primary ? 26 : 20, 6)), 0);
        text.Alignment = BoxContainer.AlignmentMode.Center;
        text.On(Surface.Paper);
        Label title_ = Write(text, title, size, Tone.Title);
        title_.AddThemeConstantOverride("line_spacing", -6);
        Label said = Write(text, what, primary ? 25 : 21, Tone.Quiet).Wrap();
        if (primary) said.AddThemeColorOverride("font_color", new Color("5a3506"));
        said.Visible = what != "";
        // El hueco de abajo es el canto de la tecla, y al pulsarla lo escrito baja con ella.
        var inside = key.GetChild<MarginContainer>(0);
        inside.AddThemeConstantOverride("margin_bottom", primary ? 14 : 12);
        key.ButtonDown += () => inside.Position = Vector2.Down * 4;
        key.ButtonUp += () => inside.Position = Vector2.Zero;
        return (key, said);
    }

    /// <summary>Algo que se elige entre varios. Lo de dentro no debe capturar el ratón.</summary>
    public static Button Tile(Node parent, Vector2 size, bool chosen, Action pressed)
    {
        Button tile = Key(parent, "", pressed, Look.Choice);
        tile.CustomMinimumSize = size;
        Choose(tile, chosen);
        return tile;
    }

    /// <summary>Marca como elegido, o no, algo que se escoge entre varios. Además del marco lleva un aspa: el color no basta.</summary>
    public static void Choose(Button tile, bool chosen)
    {
        bool line = tile.ThemeTypeVariation.ToString() is Look.Line or Look.LineChosen;
        tile.ThemeTypeVariation = line ? chosen ? Look.LineChosen : Look.Line : chosen ? Look.Chosen : Look.Choice;
        if (line) return;
        if (tile.GetNodeOrNull<Tick>("Tick") is not { } tick) tile.AddChild(tick = new Tick { Name = "Tick" });
        tick.Visible = chosen;
    }

    public static LineEdit Field(Node parent, string label, string value, string hint, int maxLength)
    {
        VBoxContainer column = Column(parent, 4);
        column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Write(column, label, 23, Tone.Quiet);
        var field = new LineEdit { Text = value, PlaceholderText = hint, MaxLength = maxLength, CustomMinimumSize = new Vector2(0, 54) };
        column.AddChild(field);
        return field;
    }

    /// <summary>Un valor que se cambia con dos teclas. Sin change, solo se lee.</summary>
    public static Label Stepper(Node parent, string title, string value, Action<int> change, float width = 112)
    {
        HBoxContainer row = Row(parent, 8);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.CustomMinimumSize = new Vector2(0, 46);
        Label name = Write(row, title, 23, Tone.Quiet).Stretch();
        name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        if (change != null) Small(row, " ‹ ", () => change(-1)).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        Label shown = Write(row, value, 25, Tone.Strong, HorizontalAlignment.Center);
        (shown.CustomMinimumSize, shown.SizeFlagsVertical) = (new Vector2(width, 0), Control.SizeFlags.ShrinkCenter);
        if (change != null) Small(row, " › ", () => change(1)).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return shown;
    }

    public static void VolumeSlider(Node parent)
    {
        HBoxContainer row = Row(parent, 16);
        Write(row, "Volumen", 24, Tone.Quiet);
        var slider = new HSlider
        {
            MaxValue = 1, Step = 0.05, Value = PlayerSettings.Volume,
            CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        slider.ValueChanged += value => SoundSystem.SetVolume(PlayerSettings.Volume = (float)value);
        slider.DragEnded += _ => { PlayerSettings.Save(); slider.ReleaseFocus(); };
        slider.FocusExited += PlayerSettings.Save; // con el teclado no se arrastra
        row.AddChild(slider);
    }

    public static StyleBoxFlat Box(Color color, int radius, int padding) => Look.Flat(color, radius, padding);

    /// <summary>Con un borde alrededor.</summary>
    public static StyleBoxFlat Framed(Color color, Color line, int padding, int width = 2)
    {
        StyleBoxFlat box = Look.Flat(color, 6, padding);
        box.SetBorderWidthAll(width);
        box.BorderColor = line;
        return box;
    }

    /// <summary>Vuelve a hacer lo de dentro. Si el teclado estaba en una tecla, sigue en la que queda en su sitio.</summary>
    public static void Rebuild(Node parent, Action build)
    {
        static Button[] Keys(Node node) => node.FindChildren("*", "Button", true, false).OfType<Button>().ToArray();
        int at = Array.FindIndex(Keys(parent), k => k.HasFocus());
        Clear(parent);
        build();
        if (at >= 0 && at < Keys(parent).Length && Keys(parent)[at] is { Disabled: false } key) key.GrabFocus();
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

/// <summary>Con el ratón nada tiene el teclado: la primera vez que se pulsa Tab, empieza por el principio de la página.</summary>
public partial class TabStart : Node
{
    public Control Page { get; set; }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_focus_next") || !Page.IsVisibleInTree() || GetViewport().GuiGetFocusOwner() != null) return;
        if (Page.FindNextValidFocus() is not { } first || !Page.IsAncestorOf(first)) return;
        first.GrabFocus();
        GetViewport().SetInputAsHandled();
    }
}
