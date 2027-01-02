using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Lo que ha cambiado en la partida (una bandera, una zona, una oleada, una ronda), bajo el marcador. Uno cada vez:
/// en qué orden lo decide MomentQueue.
/// </summary>
public partial class MomentBanner : Control
{
    private PanelContainer _card;
    private double _age, _left;
    private float _clear = 1;
    private bool _great;

    /// <summary>Hasta dónde llega el marcador, y lo que no se puede tapar.</summary>
    public Func<float> Top { get; set; } = () => 0;
    public Func<IEnumerable<Vector2>> Busy { get; set; } = Array.Empty<Vector2>;
    public bool Showing => _left > 0;
    /// <summary>Lo que dice ahora, para las pruebas.</summary>
    public string Title { get; private set; } = "";

    public void Show(Moment what)
    {
        Ui.Clear(this);
        var icon = new MomentIcon(what.Sign);
        Plates.Notice(this, icon, what.Title, what.Detail).What.Visible = what.Detail != "";
        _card = GetChild<PanelContainer>(-1);
        var square = icon.GetParent<PanelContainer>();
        square.SizeFlagsVertical = SizeFlags.Fill;
        square.AddThemeStyleboxOverride("panel", Look.Flat(what.Side switch { Side.Ours => Look.Blue, Side.Theirs => Look.Red, _ => Look.Ink }, 2, 10));
        _card.SetAnchorsPreset(LayoutPreset.CenterTop);
        _card.GrowHorizontal = GrowDirection.Both;
        (_age, _left, _great, Title) = (0, what.Seconds, what.Weight >= Moment.Great, what.Title);
        Place();
    }

    public void Clear()
    {
        _left = 0;
        if (_card != null) _card.Visible = false;
    }

    private void Place()
    {
        (_card.OffsetTop, _card.OffsetBottom, _card.OffsetLeft, _card.OffsetRight) = (Top() + 14, Top() + 14, 0, 0);
        _card.ResetSize();
    }

    public override void _Process(double delta)
    {
        if (_card == null || !_card.Visible) return;
        _age += delta;
        _left -= delta;
        _card.Visible = _left > 0;
        _card.PivotOffset = new Vector2(_card.Size.X / 2, 0);
        _card.Scale = Vector2.One * Popping.Scale(_age, _great ? 0.45f : 0.2f) * (_great ? 1.12f : 1);
        _clear = Popping.Clear(_card.GetGlobalRect().Grow(12), Busy(), _clear, delta);
        _card.Modulate = new Color(1, 1, 1, Popping.Fade(_left, 0.25f) * _clear);
    }
}
