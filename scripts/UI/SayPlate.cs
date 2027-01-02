using Godot;

/// <summary>Una frase en una placa: qué tecla pulsar, qué hacer, qué carta toca. Vacía, no se ve. Si es urgente, sobre rojo y con una señal.</summary>
public partial class SayPlate : PanelContainer
{
    private readonly Label _title, _rule;
    private readonly Control _sign;
    private readonly int _letters;
    private readonly bool _always;
    private string _said;

    public SayPlate() : this(28) { }
    /// <param name="sign">El dibujo que lleva siempre. Sin él, solo sale una señal si es urgente.</param>
    public SayPlate(int letters, Sign? sign = null)
    {
        _letters = letters;
        (MouseFilter, SizeFlagsHorizontal, Visible) = (MouseFilterEnum.Ignore, SizeFlags.ShrinkCenter, false);
        HBoxContainer row = Ui.Row(this, 12);
        if (sign is { } picture) row.AddChild(_sign = new MomentIcon(picture, 34));
        else _sign = Ui.Write(row, "!", letters + 6, Tone.Loud);
        _sign.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        VBoxContainer text = Ui.Column(row, -2);
        _title = Ui.Write(text, "", letters, Tone.Strong, HorizontalAlignment.Center);
        _rule = Ui.Write(text, "", 24, Tone.Normal, HorizontalAlignment.Center);
        _always = sign != null;
    }

    /// <param name="size">El de la letra, si no es el suyo.</param>
    public void Show(string title, string rule = "", int size = 0, bool urgent = false)
    {
        Visible = title != "";
        string said = $"{title}|{rule}|{size}|{urgent}";
        if (!Visible || said == _said) return;
        _said = said;
        (_title.Text, _rule.Text, _rule.Visible, _sign.Visible) = (title, rule, rule != "", urgent || _always);
        _title.AddThemeFontSizeOverride("font_size", size == 0 ? _letters : size);
        StyleBoxFlat box = Look.Flat(new Color(urgent ? Look.Red : Look.Deep, 0.94f), 3, 4);
        (box.ContentMarginLeft, box.ContentMarginRight) = (16, 16);
        AddThemeStyleboxOverride("panel", box);
    }
}
