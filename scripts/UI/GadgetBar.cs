using Godot;

/// <summary>El dibujo de un aparato. Un hueco vacío no dibuja nada.</summary>
public partial class GadgetIcon : Control
{
    private Gadget _gadget;
    public Gadget Gadget { get => _gadget; set { _gadget = value; QueueRedraw(); } }

    public GadgetIcon() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        float s = Size.X / 64;
        if (_gadget == Gadget.Flash) DrawFlash(s);
        if (_gadget != Gadget.Smoke) return;
        void Puff(float x, float y, float radius, Color color) => DrawCircle(new Vector2(x, y) * s, radius * s, color);
        Color dark = new("7d8998"), light = new("d5dbe2");
        foreach (var (x, y, radius) in new[] { (20f, 28f, 13f), (35f, 20f, 15f), (47f, 31f, 12f), (33f, 34f, 14f) }) Puff(x, y + 2, radius, dark);
        foreach (var (x, y, radius) in new[] { (20f, 26f, 11f), (35f, 18f, 13f), (47f, 29f, 10f), (33f, 31f, 12f) }) Puff(x, y, radius, light);
        // El bote, del que sale.
        DrawRect(new Rect2(new Vector2(24, 42) * s, new Vector2(18, 16) * s), new Color("1d242e"));
        DrawRect(new Rect2(new Vector2(26, 44) * s, new Vector2(14, 12) * s), new Color("5d6b7c"));
        DrawRect(new Rect2(new Vector2(26, 48) * s, new Vector2(14, 4) * s), Ui.Accent);
    }

    /// <summary>Un ojo tachado con rayos alrededor.</summary>
    private void DrawFlash(float s)
    {
        Vector2 center = new Vector2(32, 32) * s;
        Color light = new("d5dbe2");
        for (int i = 0; i < 8; i++)
        {
            Vector2 ray = Vector2.FromAngle(i * Mathf.Tau / 8 + Mathf.Pi / 8) * s;
            DrawLine(center + ray * 22, center + ray * 29, Ui.Accent, 4 * s);
        }
        DrawCircle(center, 17 * s, new Color("1d242e"));
        DrawArc(center + new Vector2(0, 9) * s, 17 * s, Mathf.Pi * 1.17f, Mathf.Pi * 1.83f, 16, light, 3 * s);
        DrawArc(center - new Vector2(0, 9) * s, 17 * s, Mathf.Pi * 0.17f, Mathf.Pi * 0.83f, 16, light, 3 * s);
        DrawCircle(center, 5 * s, light);
        DrawLine(center + new Vector2(-12, 12) * s, center + new Vector2(12, -12) * s, Ui.Danger, 4 * s);
    }
}

/// <summary>Los aparatos en la partida: con qué tecla, cuántos usos quedan y, al apuntar, qué hacer. Los huecos vacíos no salen.</summary>
public partial class GadgetBar : VBoxContainer
{
    private const float Side = 72;

    private readonly Label _hint;
    private readonly (Control Box, GadgetIcon Icon, Label Key, Label Uses, StyleBoxFlat Frame)[] _slots = new (Control, GadgetIcon, Label, Label, StyleBoxFlat)[2];

    public GadgetBar()
    {
        AddThemeConstantOverride("separation", 4);
        _hint = Ui.Label(this, "", 20, null, HorizontalAlignment.Right).Outlined();
        HBoxContainer row = Ui.Row(this, 10);
        row.Alignment = BoxContainer.AlignmentMode.End;
        for (int i = 0; i < _slots.Length; i++)
        {
            StyleBoxFlat frame = Ui.Framed(new Color(Ui.Background, 0.75f), Ui.Line, 0, 3);
            var box = new Panel { CustomMinimumSize = new Vector2(Side, Side) };
            box.AddThemeStyleboxOverride("panel", frame);
            row.AddChild(box);
            var icon = new GadgetIcon { Position = new Vector2(8, 10), Size = new Vector2(56, 56) };
            box.AddChild(icon);
            Label key = Corner(box, LayoutPreset.TopLeft), uses = Corner(box, LayoutPreset.BottomRight);
            _slots[i] = (box, icon, key, uses, frame);
        }
    }

    private static Label Corner(Control box, LayoutPreset corner)
    {
        Label label = Ui.Label(box, "", 20).Outlined();
        label.SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, 5);
        (label.GrowHorizontal, label.GrowVertical) = corner == LayoutPreset.TopLeft ? (GrowDirection.End, GrowDirection.End) : (GrowDirection.Begin, GrowDirection.Begin);
        return label;
    }

    public void Show(Player me)
    {
        int holding = me.Input.Holding;
        for (int i = 0; i < _slots.Length; i++)
        {
            var (box, icon, key, uses, frame) = _slots[i];
            int left = me.Gadgets.Left(i + 1);
            box.Visible = me.Gadgets[i + 1] != Gadget.None;
            if (icon.Gadget != me.Gadgets[i + 1]) icon.Gadget = me.Gadgets[i + 1];
            icon.Modulate = left > 0 ? Colors.White : new Color(1, 1, 1, 0.25f);
            key.Text = KeyMap.Label($"gadget_{i + 1}");
            key.Modulate = left > 0 ? Ui.Accent : Ui.Muted;
            uses.Text = left > 1 ? $"×{left}" : "";
            frame.BorderColor = holding == i + 1 ? Ui.Accent : Ui.Line;
        }
        bool spent = me.Gadgets.First != Gadget.None && me.Gadgets.FirstLeft + me.Gadgets.SecondLeft == 0;
        _hint.Text = holding > 0 ? $"Suelta o {KeyMap.ShootClick.ToLower()} para lanzar  ·  {KeyMap.CancelClick.ToLower()} cancela" : spent ? "próxima ronda" : "";
        _hint.Modulate = holding > 0 ? Colors.White : Ui.Muted;
        Visible = _slots[0].Box.Visible || _slots[1].Box.Visible;
    }
}
