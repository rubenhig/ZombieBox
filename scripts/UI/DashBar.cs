using Godot;

/// <summary>El impulso en la partida: su tecla y una línea que se llena mientras vuelve. Discreto: solo llama la atención al estar listo.</summary>
public partial class DashBar : HBoxContainer
{
    private const float Width = 92;
    private readonly Label _key;
    private readonly ColorRect _fill;

    public DashBar()
    {
        Alignment = AlignmentMode.End;
        AddThemeConstantOverride("separation", 10);
        _key = Ui.Label(this, "", 18, null, HorizontalAlignment.Right).Outlined();
        var line = new ColorRect { Color = new Color(Ui.Background, 0.75f), CustomMinimumSize = new Vector2(Width, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        AddChild(line);
        line.AddChild(_fill = new ColorRect { Position = Vector2.One * 2, Size = new Vector2(0, 4) });
    }

    public void Show(Player me, int tick)
    {
        float ready = 1 - me.Dash.WaitLeft(tick) / (float)Dash.CooldownTicks;
        _key.Text = $"{KeyMap.Hint("dash")} Impulso";
        _key.Modulate = ready >= 1 ? Ui.Accent : Ui.Muted;
        _fill.Size = new Vector2((Width - 4) * ready, 4);
        _fill.Color = ready >= 1 ? Ui.Accent : Ui.Muted;
    }
}
