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
        if (_gadget == Gadget.Camera) DrawCamera(s);
        if (_gadget == Gadget.Doll) DrawDoll(s);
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

    /// <summary>Un trípode con su objetivo.</summary>
    private void DrawCamera(float s)
    {
        Color dark = new("1d242e");
        foreach (float x in new[] { 16f, 32f, 48f }) DrawLine(new Vector2(32, 38) * s, new Vector2(x, 60) * s, new Color("7d8998"), 4 * s);
        DrawCircle(new Vector2(32, 26) * s, 20 * s, new Color("5d6b7c"));
        DrawCircle(new Vector2(32, 26) * s, 14 * s, dark);
        DrawCircle(new Vector2(32, 26) * s, 8 * s, Ui.Accent);
        DrawCircle(new Vector2(28, 22) * s, 3 * s, Colors.White);
    }

    /// <summary>Una cabeza con sonrisa sobre su caja de música.</summary>
    private void DrawDoll(float s)
    {
        DrawRect(new Rect2(new Vector2(20, 32) * s, new Vector2(24, 26) * s), new Color("b8862f"));
        DrawCircle(new Vector2(32, 21) * s, 15 * s, new Color("f0c27a"));
        foreach (float x in new[] { 26f, 38f }) DrawCircle(new Vector2(x, 19) * s, 3 * s, Colors.Black);
        DrawArc(new Vector2(32, 23) * s, 7 * s, 0.3f, Mathf.Pi - 0.3f, 12, Colors.Black, 2 * s);
    }
}

/// <summary>Los aparatos en la partida: con qué tecla, cuántos usos quedan, cuándo vuelven y, al apuntar, qué hacer. Los huecos vacíos no salen.</summary>
public partial class GadgetBar : VBoxContainer
{
    private const float Side = 72;

    private readonly (Control Box, GadgetIcon Icon, Label Key, Label Uses, Label Wait, StyleBoxFlat Frame)[] _slots = new (Control, GadgetIcon, Label, Label, Label, StyleBoxFlat)[2];

    /// <summary>Qué hacer mientras se apunta. Lo enseña el HUD abajo en el centro, donde no tapa a nadie.</summary>
    public string Help { get; private set; } = "";

    public GadgetBar()
    {
        AddThemeConstantOverride("separation", 4);
        HBoxContainer row = Ui.Row(this, 10);
        row.Alignment = BoxContainer.AlignmentMode.End;
        for (int i = 0; i < _slots.Length; i++)
        {
            StyleBoxFlat frame = Ui.Framed(new Color(Ui.Background, 0.75f), Ui.Line, 0, 3);
            var column = new VBoxContainer();
            row.AddChild(column);
            var box = new Panel { CustomMinimumSize = new Vector2(Side, Side), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            box.AddThemeStyleboxOverride("panel", frame);
            column.AddChild(box);
            // Siempre ocupa su sitio, para que el icono no salte.
            Label wait = Ui.Label(column, " ", 20, null, HorizontalAlignment.Center).Outlined();
            var icon = new GadgetIcon { Position = new Vector2(8, 10), Size = new Vector2(56, 56) };
            box.AddChild(icon);
            Label key = Corner(box, LayoutPreset.TopLeft), uses = Corner(box, LayoutPreset.BottomRight);
            _slots[i] = (column, icon, key, uses, wait, frame);
        }
    }

    private static Label Corner(Control box, LayoutPreset corner)
    {
        Label label = Ui.Label(box, "", 20).Outlined();
        label.SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, 5);
        (label.GrowHorizontal, label.GrowVertical) = corner == LayoutPreset.TopLeft ? (GrowDirection.End, GrowDirection.End) : (GrowDirection.Begin, GrowDirection.Begin);
        return label;
    }

    /// <param name="nextTurn">Cuándo vuelven los que no vuelven con el tiempo.</param>
    public void Show(Player me, int tick, string nextTurn)
    {
        int holding = me.Input.Holding;
        for (int i = 0; i < _slots.Length; i++)
        {
            var (box, icon, key, uses, wait, frame) = _slots[i];
            int left = me.Gadgets.Left(i + 1);
            box.Visible = me.Gadgets[i + 1] != Gadget.None;
            if (icon.Gadget != me.Gadgets[i + 1]) icon.Gadget = me.Gadgets[i + 1];
            icon.Modulate = left > 0 ? Colors.White : new Color(1, 1, 1, 0.25f);
            key.Text = KeyMap.Label($"gadget_{i + 1}");
            key.Modulate = left > 0 ? Ui.Accent : Ui.Muted;
            wait.Text = me.Gadgets.WaitText(i + 1, tick, nextTurn) is { Length: > 0 } text ? text : " ";
            uses.Text = left > 1 ? $"×{left}" : "";
            Color border = holding == i + 1 ? Ui.Accent : Ui.Line;
            if (frame.BorderColor != border) frame.BorderColor = border; // ponerlo, aunque sea igual, vuelve a dibujar el hueco
        }
        Help = holding > 0 ? $"Suelta o {KeyMap.ShootClick.ToLower()} para lanzar  ·  {KeyMap.CancelClick.ToLower()} cancela" : "";
        Visible = _slots[0].Box.Visible || _slots[1].Box.Visible;
    }
}
