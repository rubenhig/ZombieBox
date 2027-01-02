using Godot;

/// <summary>El impulso en la partida: su tecla y una raya que se llena mientras vuelve. Discreto: solo se enciende al estar listo.</summary>
public partial class DashBar : HBoxContainer
{
    private const float Width = 150;
    private readonly Label _key, _name;
    private readonly ColorRect _fill;
    private bool? _ready;

    public DashBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.End;
        HBoxContainer row = Plates.Plate(this, separation: 12);
        StyleBoxFlat slim = Look.Plate();
        (slim.ContentMarginTop, slim.ContentMarginBottom, slim.ContentMarginLeft, slim.ContentMarginRight) = (6, 6, 8, 14);
        row.GetParent<PanelContainer>().AddThemeStyleboxOverride("panel", slim);
        _key = Plates.KeyTag(row, "", size: 22);
        _name = Ui.Write(row, "Impulso", 24, Tone.Strong);
        // Igual que lo que falta para que vuelva un aparato.
        var track = new ColorRect { Color = new Color(Look.Cream, 0.17f), MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(Width, 7), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(track);
        track.AddChild(_fill = new ColorRect { Color = Look.Phosphor, MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(0, 7) });
    }

    public void Show(Player me, int tick)
    {
        float share = 1 - me.Dash.WaitLeft(tick) / (float)Dash.CooldownTicks;
        _fill.Size = new Vector2(Width * share, 7);
        string key = KeyMap.Label("dash");
        if (_key.Text != key) _key.Text = key;
        bool ready = share >= 1;
        if (_ready == ready) return;
        _ready = ready;
        _name.Modulate = _key.Modulate = new Color(1, 1, 1, ready ? 1 : 0.5f);
        _fill.Color = ready ? Look.Phosphor : Look.Sand;
    }
}
