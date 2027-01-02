using Godot;
using System;
using System.Linq;

/// <summary>Un monitor: carcasa, tubo y, debajo, su rótulo. Dentro va lo que está vivo: personajes, jugadores, salas.</summary>
public partial class Crt : PanelContainer
{
    private readonly bool _small;
    private readonly PanelContainer _tube;
    /// <summary>Donde se escribe, con letra de pantalla.</summary>
    public VBoxContainer Glass { get; }
    /// <summary>El pie: a la izquierda su nombre, a la derecha lo que haga falta.</summary>
    public HBoxContainer Foot { get; }
    public Label Caption { get; }

    private bool _mine;
    /// <summary>El de quien juega: lleva un marco encendido.</summary>
    public bool Mine { get => _mine; set { _mine = value; QueueRedraw(); } }

    public Crt() : this("") { }
    public Crt(string caption, bool small = false, int padding = 22)
    {
        _small = small;
        MouseFilter = MouseFilterEnum.Ignore;
        this.On(Surface.Desk).AddThemeStyleboxOverride("panel", Look.Bezel(small));
        VBoxContainer column = Ui.Column(this, small ? 5 : 10);
        column.AddChild(_tube = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        StyleBoxFlat rim = Look.Flat(Look.Glass, small ? 14 : 26, small ? 3 : 5);
        rim.SetBorderWidthAll(small ? 3 : 5);
        rim.BorderColor = Look.Rim;
        _tube.AddThemeStyleboxOverride("panel", rim);
        Glass = Ui.Column(Ui.Margin(_tube, padding, padding * 3 / 4), 4).On(Surface.Screen);
        ShaderMaterial glass = Ui.Paint("glass");
        glass.SetShaderParameter("radius", Corner);
        _tube.AddChild(new ColorRect { Material = glass, MouseFilter = MouseFilterEnum.Ignore });
        Foot = Ui.Row(column, 8).On(Surface.Paper);
        Caption = Ui.Write(Foot, caption, small ? 21 : 23, Tone.Title).Stretch();
        if (!small) Foot.AddChild(new Pilot { Color = Look.Green });
    }

    private float Corner => _small ? 11 : 21;

    /// <summary>Pone una imagen viva detrás de lo escrito.</summary>
    /// <param name="amber">De 0 a 1, cuánto pierde el color.</param>
    /// <param name="dusk">Cuánto se oscurece arriba y abajo, para poder escribir encima.</param>
    public T Show<T>(T picture, float amber = 0.16f, float dusk = 0) where T : TextureRect
    {
        ShaderMaterial tube = Ui.Paint("tube");
        tube.SetShaderParameter("radius", Corner);
        tube.SetShaderParameter("amber", amber);
        tube.SetShaderParameter("dusk", dusk);
        (picture.Material, picture.MouseFilter, picture.ExpandMode, picture.StretchMode) = (tube, MouseFilterEnum.Ignore, TextureRect.ExpandModeEnum.IgnoreSize, TextureRect.StretchModeEnum.Scale);
        _tube.AddChild(picture);
        _tube.MoveChild(picture, 0);
        return picture;
    }

    /// <summary>Pone una foto de Photos, entera y con una luz detrás.</summary>
    /// <param name="light">Cuánto brilla.</param>
    public void Show(TextureRect photo, bool color, float light = 1.12f)
    {
        Show(photo, color ? 0.16f : 1);
        var tube = (ShaderMaterial)photo.Material;
        tube.SetShaderParameter("whole", true);
        tube.SetShaderParameter("gain", light);
    }

    /// <summary>Un rótulo que se lee encima de la imagen.</summary>
    public Label Tag(string text, int size = 30)
    {
        Label tag = Ui.Write(Glass, text, size);
        StyleBoxFlat dark = Look.Flat(new Color(Look.Glass, 0.82f), 0, 0);
        (dark.ContentMarginLeft, dark.ContentMarginRight) = (8, 8);
        tag.AddThemeStyleboxOverride("normal", dark);
        tag.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        return tag;
    }

    public override void _Draw()
    {
        if (!Mine) return;
        StyleBoxFlat frame = Look.Flat(Colors.Transparent, 18, 0);
        frame.SetBorderWidthAll(5);
        frame.BorderColor = Look.Phosphor;
        DrawStyleBox(frame, new Rect2(Vector2.Zero, Size).Grow(5));
    }
}

/// <summary>Una luz piloto. Siempre acompaña a una palabra que dice lo mismo.</summary>
public partial class Pilot : Control
{
    private Color _color = Look.CaseEdge;
    public Color Color { get => _color; set { _color = value; QueueRedraw(); } }

    public Pilot()
    {
        CustomMinimumSize = new Vector2(16, 16);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        DrawCircle(Size / 2, 11, new Color(Color, 0.22f));
        DrawCircle(Size / 2, 7, Color);
        DrawCircle(Size / 2 - Vector2.One * 2, 2, new Color(Colors.White, 0.5f));
    }
}

/// <summary>La pinza de un tablero.</summary>
public partial class Clip : Control
{
    private static readonly Relief Metal = new() { Top = new("c9ccd0"), Low = new("82868c"), Side = new("5d6167"), Depth = 3, Radius = 8, Shine = new(1, 1, 1, 0.5f), Shade = new(0, 0, 0, 0.35f), ShadeSize = 5, ShadeDrop = 4 };
    public Clip() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Draw() => DrawStyleBox(Metal, new Rect2(Vector2.Zero, Size));
}

/// <summary>El aspa en la esquina de lo elegido.</summary>
public partial class Tick : Control
{
    public Tick()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
    }

    public override void _Draw()
    {
        float half = GetParent<Control>().Size.X < 80 ? 9 : 15;
        var at = new Vector2(-half, half);
        DrawRect(new Rect2(at - Vector2.One * half, Vector2.One * half * 2), Look.Seal);
        foreach (int side in new[] { -1, 1 }) DrawLine(at + new Vector2(-side, -1) * half * 0.47f, at + new Vector2(side, 1) * half * 0.47f, Look.Paper, half * 0.27f, true);
    }
}

/// <summary>Una casilla para marcar, con su texto al lado.</summary>
public partial class Checkbox : Button
{
    private bool _on;

    public Checkbox() { }
    public Checkbox(string text, bool on, Action pressed)
    {
        _on = on;
        (Text, Alignment, ThemeTypeVariation, FocusMode) = (text, HorizontalAlignment.Left, Look.Line, FocusModeEnum.All);
        AddThemeFontOverride("font", GD.Load<Font>($"res://assets/fonts/B612Mono-{(on ? "Bold" : "Regular")}.ttf"));
        AddThemeFontSizeOverride("font_size", 20);
        StyleBoxFlat rest = Look.Flat(Colors.Transparent, 3, 6), over = Look.Flat(new Color(Look.Ink, 0.1f), 3, 6);
        rest.ContentMarginLeft = over.ContentMarginLeft = 38;
        rest.ContentMarginRight = over.ContentMarginRight = 2;
        foreach (string state in new[] { "normal", "disabled" }) AddThemeStyleboxOverride(state, rest);
        foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) AddThemeStyleboxOverride(state, over);
        AddThemeColorOverride("font_disabled_color", on ? Look.Ink : Look.InkQuiet);
        Pressed += pressed;
        GuiInput += e => { if (e is InputEventMouseButton { Pressed: false }) CallDeferred(Control.MethodName.ReleaseFocus); };
    }

    public override void _Draw()
    {
        var box = new Rect2(6, Size.Y / 2 - 12, 24, 24);
        DrawRect(box, Look.Ink, false, 2.5f);
        if (!_on) return;
        foreach (int side in new[] { -1, 1 }) DrawLine(box.GetCenter() + new Vector2(-16 * side, -16), box.GetCenter() + new Vector2(16 * side, 16), Look.Seal, 6, true);
    }
}

/// <summary>Un sello torcido. Una broma por pantalla: no se pulsa ni dice nada que haga falta saber.</summary>
public partial class Stamp : Control
{
    private readonly string _text;
    private readonly int _size;
    private readonly float _turn;

    public Stamp() : this("") { }
    public Stamp(string text, int size = 34, float turn = -5)
    {
        (_text, _size, _turn) = (text.ToUpper(), size, Mathf.DegToRad(turn));
        MouseFilter = MouseFilterEnum.Ignore;
        Material = Ui.Paint("worn");
        CustomMinimumSize = Box + new Vector2(0, 14);
    }

    private static Font Letters => _letters ??= new FontVariation { BaseFont = Look.Bold, SpacingGlyph = 2 };
    private static Font _letters;
    private Vector2 Box => Letters.GetStringSize(_text, HorizontalAlignment.Left, -1, _size) + new Vector2(30, 8);

    public override void _Draw()
    {
        Vector2 box = Box;
        DrawSetTransform(Size / 2, _turn);
        StyleBoxFlat frame = Look.Flat(Colors.Transparent, 7, 0);
        frame.SetBorderWidthAll(5);
        frame.BorderColor = Look.Seal;
        DrawStyleBox(frame, new Rect2(-box / 2, box));
        DrawString(Letters, new Vector2(-box.X / 2, (Letters.GetAscent(_size) - Letters.GetDescent(_size)) / 2), _text, HorizontalAlignment.Center, box.X, _size, Look.Seal);
    }
}

/// <summary>Una foto pegada, con su marco blanco y algo torcida. Dentro va lo que se le ponga.</summary>
public partial class Polaroid : Control
{
    private readonly Control _frame;
    public Control Inside { get; }

    public Polaroid() : this(Vector2.One * 100) { }
    public Polaroid(Vector2 size, float turn = -1.5f, float foot = 8)
    {
        CustomMinimumSize = size;
        MouseFilter = MouseFilterEnum.Ignore;
        StyleBoxFlat white = Look.PaperSheet();
        white.BgColor = new Color("fbf8ef");
        var panel = new Panel { MouseFilter = MouseFilterEnum.Ignore, PivotOffset = size / 2, RotationDegrees = turn, Size = size };
        panel.AddThemeStyleboxOverride("panel", white);
        AddChild(_frame = panel);
        panel.AddChild(new ColorRect { Color = Look.Photo, Position = Vector2.One * 8, Size = size - new Vector2(16, 8 + foot), MouseFilter = MouseFilterEnum.Ignore });
        Inside = panel.GetChild<ColorRect>(0);
        Inside.ClipContents = false;
    }
}

/// <summary>El código de una sala, en fichas que pasan. Solo se lee.</summary>
public partial class CodeCards : Control
{
    private static readonly Vector2 Card = new(62, 88);
    private string _text = "";
    public string Text { get => _text; set { _text = value; QueueRedraw(); } }

    public CodeCards()
    {
        CustomMinimumSize = new Vector2(Card.X * 5 + 8 * 4, Card.Y);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        for (int i = 0; i < 5; i++)
        {
            var at = new Rect2(new Vector2(i * (Card.X + 8), 0), Card);
            DrawStyleBox(new Relief { Top = new("f6ecd6"), Low = new("e4d5b4"), Side = Look.CaseEdge, Depth = 3, Radius = 7, Shade = new(0, 0, 0, 0.5f), ShadeSize = 5, ShadeDrop = 3 }, at);
            if (i < _text.Length) Wheels.Letter(this, at, _text[i].ToString(), 72, Look.Ink);
            DrawRect(new Rect2(at.Position.X, at.GetCenter().Y - 1, at.Size.X, 2), new Color(Look.Deep, 0.55f));
        }
    }
}

/// <summary>Donde se escribe el código: cinco ruedas. Por dentro es una casilla de texto normal, así que también se puede pegar.</summary>
public partial class Wheels : LineEdit
{
    private const int Count = 5;
    private const float Gap = 7;

    public Wheels()
    {
        (MaxLength, CaretBlink, ContextMenuEnabled, TooltipText) = (Count, false, true, "Escribe o pega el código");
        foreach (string box in new[] { "normal", "focus", "read_only" }) AddThemeStyleboxOverride(box, new StyleBoxEmpty());
        foreach (string color in new[] { "font_color", "caret_color", "selection_color", "font_selected_color" }) AddThemeColorOverride(color, Colors.Transparent);
        TextChanged += _ => QueueRedraw();
    }

    public override void _Draw()
    {
        float wide = (Size.X - Gap * (Count - 1)) / Count;
        for (int i = 0; i < Count; i++)
        {
            var at = new Rect2(i * (wide + Gap), 0, wide, Size.Y);
            DrawStyleBox(new Relief { Top = new("3a2c1f"), Low = new("150e09"), Side = Look.Deep, Depth = 0, Radius = 6 }, at);
            bool next = HasFocus() && i == Mathf.Min(Text.Length, Count - 1);
            StyleBoxFlat frame = Look.Flat(Colors.Transparent, 6, 0);
            frame.SetBorderWidthAll(next ? 4 : 1);
            frame.BorderColor = next ? Look.Phosphor : new Color(Look.Sand, 0.4f);
            DrawStyleBox(frame, at);
            if (i < Text.Length) Letter(this, at, Text[i].ToString().ToUpper(), (int)(at.Size.Y * 0.56f), Look.Cream);
            else if (next) DrawRect(new Rect2(at.Position.X + wide * 0.25f, at.End.Y - 20, wide * 0.5f, 4), Look.Phosphor);
        }
    }

    public static void Letter(CanvasItem on, Rect2 at, string letter, int size, Color color)
    {
        float baseline = at.GetCenter().Y + (Look.Bold.GetAscent(size) - Look.Bold.GetDescent(size)) / 2;
        on.DrawString(Look.Bold, new Vector2(at.Position.X, baseline), letter, HorizontalAlignment.Center, at.Size.X, size, color);
    }
}

/// <summary>Barra de cuadros: en una ficha, de tinta; en partida, del color que se le diga.</summary>
public partial class Blocks : Control
{
    private const float Step = 15, Wide = 11;
    private float _share;
    private Color _ink = Look.Print;
    public Color Ink { get => _ink; set { _ink = value; QueueRedraw(); } }
    /// <summary>De 0 a 1.</summary>
    public float Share { get => _share; set { _share = Mathf.Clamp(value, 0, 1); QueueRedraw(); } }

    public Blocks()
    {
        CustomMinimumSize = new Vector2(150, 15);
        MouseFilter = MouseFilterEnum.Ignore;
        (SizeFlagsHorizontal, SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ShrinkCenter);
    }

    public override void _Draw()
    {
        int count = (int)((Size.X + Step - Wide) / Step);
        float full = _share * count;
        for (int i = 0; i < count; i++)
        {
            DrawRect(new Rect2(i * Step, 0, Wide, Size.Y), new Color(Ink, 0.16f));
            if (full > i) DrawRect(new Rect2(i * Step, 0, Wide * Mathf.Min(1, full - i), Size.Y), Ink);
        }
    }
}

/// <summary>Un número dentro de un círculo: en el manual, el orden en que se hacen las cosas.</summary>
public partial class StepNumber : Control
{
    private readonly string _number;

    public StepNumber() : this(1) { }
    public StepNumber(int number)
    {
        _number = number.ToString();
        CustomMinimumSize = new Vector2(44, 44);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        DrawCircle(Size / 2, 21, Look.Print, true, -1, true);
        Font font = Look.Manual(900);
        DrawString(font, new Vector2(0, Size.Y / 2 + 9), _number, HorizontalAlignment.Center, Size.X, 26, Look.Sheet);
    }
}

/// <summary>Una tecla dibujada, para decir cuál hay que pulsar.</summary>
public partial class KeyPicture : Control
{
    private readonly string _label;
    private readonly int _size;

    public KeyPicture() : this("") { }
    public KeyPicture(string label, int size = 24)
    {
        (_label, _size) = (label, size);
        CustomMinimumSize = new Vector2(Mathf.Max(size * 1.9f, Look.Manual(900).GetStringSize(label, HorizontalAlignment.Left, -1, size).X + size), size * 1.9f);
        MouseFilter = MouseFilterEnum.Ignore;
        (SizeFlagsHorizontal, SizeFlagsVertical) = (SizeFlags.ShrinkBegin, SizeFlags.ShrinkCenter);
    }

    public override void _Draw()
    {
        StyleBoxFlat box = Look.Flat(Colors.White, 7, 0);
        box.SetBorderWidthAll(3);
        box.BorderWidthBottom = 7;
        box.BorderColor = Look.Print;
        DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        DrawString(Look.Manual(900), new Vector2(0, (Size.Y - 4) / 2 + _size * 0.36f), _label, HorizontalAlignment.Center, Size.X, _size, Look.Print);
    }
}
