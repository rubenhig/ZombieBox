using Godot;
using System.Linq;

/// <summary>Has caído: quién, con qué y por qué, y cuánto falta para volver. Abajo, para dejar ver el resto de la partida.</summary>
public partial class DeathPanel : VBoxContainer
{
    private readonly Label _said, _who, _gun, _cause, _hint;
    private readonly PanelContainer _card, _name;
    private readonly Control _picture;
    private readonly SegmentBar _wait;
    private double _for;
    /// <summary>Lo que ocupa.</summary>
    public Rect2 Card => _card.GetGlobalRect();
    private string _shown;

    public DeathPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 8);
        Alignment = AlignmentMode.Center;
        HBoxContainer row = Plates.Plate(this, separation: 18);
        _card = row.GetParent<PanelContainer>();
        _card.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        row.AddChild(_picture = new Control { CustomMinimumSize = new Vector2(150, 70), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter });
        VBoxContainer text = Ui.Column(row, 2);
        _said = Ui.Write(text, "", 25, Tone.Quiet);
        _who = Plates.Team(text, "", false, 38);
        _name = _who.GetParent<PanelContainer>();
        _gun = Ui.Write(text, "", 25);
        _cause = Ui.Write(text, "", 25, Tone.Loud);
        _hint = Ui.Write(this, "", 30, Tone.Strong, HorizontalAlignment.Center).Outlined();
        AddChild(_wait = new SegmentBar(12, 12) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(330, 12) });
    }

    /// <param name="killer">Vacío si no ha sido nadie.</param>
    /// <param name="respawn">Segundos hasta volver, o 0 si no se vuelve.</param>
    /// <param name="watching">A quién se sigue ahora, o null.</param>
    public void Show(string killer, string weapon, DeathCause cause, double respawn, string watching, double delta)
    {
        if (!Visible) _for = 0;
        Visible = true;
        _for += delta;
        string now = $"{killer}|{weapon}|{cause}";
        if (now != _shown)
        {
            _shown = now;
            bool someone = !string.IsNullOrEmpty(killer);
            _said.Text = someone ? "Te ha eliminado" : "Has muerto";
            _who.Text = killer ?? "";
            _name.Visible = someone;
            _gun.Text = someone ? weapon : "";
            _gun.Visible = _gun.Text != "";
            _cause.Text = DeathCauseInfo.Text(cause);
            _cause.Visible = _cause.Text != "";
            Ui.Clear(_picture);
            WeaponData gun = someone ? LoadoutScreen.Catalog.FirstOrDefault(w => w.DisplayName == weapon) : null;
            _picture.Visible = gun != null;
            if (gun != null) Ui.Full(_picture, Photos.Gun(gun)).Modulate = WeaponPlate.Bright;
        }
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (0, 0, 0, 0);
        ResetSize();
        _card.PivotOffset = _card.Size / 2;
        _card.Scale = Vector2.One * Popping.Scale(_for, 0.25f);
        // Si se sigue a otro, la tarjeta deja verlo enseguida.
        _card.Modulate = new Color(1, 1, 1, watching != null ? Popping.Fade(2.4 - _for, 0.3f) : 1);
        _hint.Text = watching != null ? $"Sigues a {watching}" : respawn > 0 ? $"Vuelves en {Mathf.CeilToInt(Mathf.Max(0.01f, (float)(respawn - _for)))}" : "";
        _hint.Visible = _hint.Text != "";
        _wait.Visible = watching == null && respawn > 0;
        if (_wait.Visible) _wait.Show(Mathf.Clamp((float)(_for / respawn), 0, 1), Look.Phosphor);
    }
}
