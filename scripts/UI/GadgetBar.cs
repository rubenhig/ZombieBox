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
public partial class GadgetBar : HBoxContainer
{
    private const float Side = 108;

    private sealed class Slot
    {
        public Control Box, Picture;
        public PanelContainer Plate, Tag;
        public Label Key, Uses, Wait, Turn;
        public ColorRect Track, Bar;
        public Gadget Gadget;
        public int Left;
        public bool? Lit;
        public float Pop;
    }
    private readonly Slot[] _slots = { new(), new() };

    /// <summary>Qué hacer mientras se apunta. Lo enseña el HUD abajo en el centro, donde no tapa a nadie.</summary>
    public string Help { get; private set; } = "";

    public GadgetBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkEnd;
        AddThemeConstantOverride("separation", 8);
        foreach (Slot s in _slots)
        {
            s.Box = new Control { CustomMinimumSize = new Vector2(Side, Side), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(s.Box);
            s.Plate = Ui.Full(s.Box, new PanelContainer { MouseFilter = MouseFilterEnum.Ignore });
            s.Picture = Ui.Full(s.Box, new Control { MouseFilter = MouseFilterEnum.Ignore });
            (s.Picture.OffsetLeft, s.Picture.OffsetTop, s.Picture.OffsetRight, s.Picture.OffsetBottom) = (10, 10, -10, -10);
            s.Wait = Plates.Number(s.Box, "", 50);
            s.Wait.HorizontalAlignment = HorizontalAlignment.Center;
            s.Wait.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            s.Wait.VerticalAlignment = VerticalAlignment.Center;
            s.Turn = Ui.Write(s.Box, "", 22, Tone.Strong, HorizontalAlignment.Center).Wrap();
            s.Turn.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 8);
            s.Turn.VerticalAlignment = VerticalAlignment.Center;
            // Cuánto falta, en una raya.
            s.Box.AddChild(s.Track = new ColorRect { Color = new Color(Look.Cream, 0.17f), MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(12, Side - 17), Size = new Vector2(Side - 24, 7) });
            s.Box.AddChild(s.Bar = new ColorRect { Color = Look.Phosphor, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(12, Side - 17), Size = new Vector2(0, 7) });
            s.Key = Plates.KeyTag(s.Box, "");
            s.Tag = s.Key.GetParent<PanelContainer>();
            s.Tag.Position = new Vector2(-5, -12);
            s.Uses = Ui.Title(s.Box, "", 28, Colors.White, HorizontalAlignment.Right).Outlined();
            s.Uses.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 8);
            (s.Uses.GrowHorizontal, s.Uses.GrowVertical) = (GrowDirection.Begin, GrowDirection.Begin);
        }
    }

    /// <param name="nextTurn">Cuándo vuelven los que no vuelven con el tiempo.</param>
    public void Show(Player me, int tick, string nextTurn)
    {
        int holding = me.Input.Holding;
        for (int i = 0; i < _slots.Length; i++)
        {
            Slot s = _slots[i];
            Gadget gadget = me.Gadgets[i + 1];
            s.Box.Visible = gadget != Gadget.None;
            if (!s.Box.Visible) continue;
            int left = me.Gadgets.Left(i + 1);
            if (s.Gadget != gadget)
            {
                (s.Gadget, s.Left) = (gadget, left);
                Ui.Clear(s.Picture);
                Ui.Full(s.Picture, Photos.Gadget(gadget));
            }
            if (left > s.Left) s.Pop = 1; // ha vuelto
            s.Left = left;
            s.Pop = Mathf.MoveToward(s.Pop, 0, (float)GetProcessDeltaTime() * 3.5f);
            s.Box.PivotOffset = s.Box.Size / 2;
            s.Box.Scale = Vector2.One * (1 + 0.18f * s.Pop * s.Pop);
            s.Picture.Modulate = left > 0 ? Colors.White : new Color(1, 1, 1, 0.16f);
            s.Key.Text = KeyMap.Label($"gadget_{i + 1}");
            s.Uses.Text = left > 1 ? $"×{left}" : "";

            string wait = me.Gadgets.WaitText(i + 1, tick, nextTurn);
            bool counts = wait.EndsWith(" s");
            s.Wait.Text = counts ? wait[..^2] : "";
            s.Turn.Text = counts ? "" : wait;
            s.Track.Visible = s.Bar.Visible = counts;
            if (counts && GadgetTiming.Of(gadget) is var timing)
                s.Bar.Size = new Vector2((Side - 24) * Mathf.Clamp(1 - (me.Gadgets.Back(i + 1) - tick) / (float)(timing.EffectTicks + timing.Seconds * 60), 0, 1), 7);

            bool lit = holding == i + 1;
            if (s.Lit == lit) continue;
            s.Lit = lit;
            s.Plate.AddThemeStyleboxOverride("panel", Look.Plate(lit));
            StyleBoxFlat tag = Look.Flat(lit ? Look.Phosphor : Look.Deep, 2, 3);
            (tag.ContentMarginLeft, tag.ContentMarginRight) = (10, 10);
            s.Tag.AddThemeStyleboxOverride("panel", tag);
            s.Key.AddThemeColorOverride("font_color", lit ? Look.Ink : Look.Cream);
        }
        Help = holding > 0 ? $"Suelta o {KeyMap.ShootClick.ToLower()} para lanzar  ·  {KeyMap.CancelClick.ToLower()} cancela" : "";
        Visible = _slots[0].Box.Visible || _slots[1].Box.Visible;
    }
}
