using Godot;
using System.Linq;

/// <summary>La vida: el número, quién eres y la barra. Encima, las ventajas de Zombies y si acabas de aparecer.</summary>
public partial class HealthPlate : VBoxContainer
{
    private readonly Label _number, _name, _extra;
    private readonly PanelContainer _plate, _extras;
    private readonly SegmentBar _bar;
    private float _shown = 1, _beat;
    private bool _hurt;

    public HealthPlate()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 8);
        _extra = Ui.Write(Plates.Plate(this), "", 24, Tone.Strong);
        _extras = _extra.GetParent().GetParent<PanelContainer>();
        StyleBoxFlat slim = Look.Plate();
        slim.ContentMarginTop = slim.ContentMarginBottom = 4;
        _extras.AddThemeStyleboxOverride("panel", slim);

        HBoxContainer row = Plates.Plate(this, separation: 20);
        _plate = row.GetParent<PanelContainer>();
        _plate.CustomMinimumSize = new Vector2(400, 108);
        _number = Plates.Number(row, "100", 76);
        _number.CustomMinimumSize = new Vector2(106, 0);
        VBoxContainer side = Ui.Column(row, 6);
        side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        side.Alignment = AlignmentMode.Center;
        _name = Ui.Write(side, "", 25, Tone.Quiet).Stretch();
        side.AddChild(_bar = new SegmentBar(10, 30));
    }

    public void Show(Player me, double delta)
    {
        float share = me.Health / (float)Mathf.Max(1, me.FullHealth);
        // Al aparecer se llena de un tirón, en vez de saltar.
        _shown = share > _shown ? Mathf.MoveToward(_shown, share, (float)delta * 3.2f) : share;
        Color ink = me.Health > 60 ? Look.Green : me.Health > 34 ? Look.Phosphor : Ui.Danger;
        _bar.Show(_shown, ink);
        _number.Text = Mathf.RoundToInt(_shown * me.FullHealth).ToString();
        _name.Text = me.DisplayName;
        // Con poca vida, el número late.
        bool low = me.IsAlive && me.Health <= 34;
        _beat = low ? _beat + (float)delta : 0;
        _number.Modulate = low ? Ui.Danger.Lerp(Colors.White, 0.5f + 0.5f * Mathf.Cos(_beat * 7)) : Colors.White;
        if (low != _hurt) _plate.AddThemeStyleboxOverride("panel", Framed(low));
        _hurt = low;
        string extra = me.IsAlive && me.Invulnerable ? "Protegido" : me.Perks == 0 ? "" : string.Join("  ·  ", PerkInfo.All.Where(p => me.Has(p.Perk)).Select(p => p.Title));
        if (_extra.Text != extra) _extra.Text = extra;
        _extras.Visible = extra != "";
    }

    private static StyleBoxFlat Framed(bool low)
    {
        StyleBoxFlat box = Look.Plate();
        if (low) box.BorderColor = Ui.Danger;
        return box;
    }
}
