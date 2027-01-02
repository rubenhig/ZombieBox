using Godot;

/// <summary>Una barra a tramos que se estira a lo que haya. Lo que se acaba de perder se queda un momento en claro: se ve cuánto ha sido.</summary>
public partial class SegmentBar : Control
{
    private const float Gap = 5;
    private readonly int _count;
    private float _share = 1, _ghost = 1, _wait;
    private Color _ink = Look.Green;

    public SegmentBar() : this(10, 32) { }
    public SegmentBar(int count, float height)
    {
        _count = count;
        CustomMinimumSize = new Vector2(60, height);
        MouseFilter = MouseFilterEnum.Ignore;
        (SizeFlagsHorizontal, SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ShrinkCenter);
    }

    /// <param name="share">De 0 a 1.</param>
    public void Show(float share, Color ink)
    {
        if (share == _share && ink == _ink) return;
        if (share < _share) (_ghost, _wait) = (Mathf.Max(_ghost, _share), 0.25f);
        else _ghost = share;
        (_share, _ink) = (share, ink);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_ghost <= _share) return;
        _wait -= (float)delta;
        if (_wait > 0) return;
        _ghost = Mathf.MoveToward(_ghost, _share, (float)delta * 1.6f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float wide = (Size.X - Gap * (_count - 1)) / _count;
        void Fill(int i, float from, float to, Color color)
        {
            (from, to) = (Mathf.Clamp(from * _count - i, 0, 1), Mathf.Clamp(to * _count - i, 0, 1));
            if (to > from) DrawRect(new Rect2(i * (wide + Gap) + wide * from, 0, wide * (to - from), Size.Y), color);
        }
        for (int i = 0; i < _count; i++)
        {
            Fill(i, 0, 1, new Color(Look.Cream, 0.17f));
            Fill(i, _share, _ghost, Look.Cream);
            Fill(i, 0, _share, _ink);
        }
    }
}
