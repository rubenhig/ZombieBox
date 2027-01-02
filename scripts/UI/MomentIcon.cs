using Godot;

/// <summary>El dibujo de un aviso de la partida: cada cosa, su forma, para reconocerla sin el color.</summary>
public partial class MomentIcon : Control
{
    private Sign _sign;
    private Color _color = Look.Paper;

    public Sign Sign { get => _sign; set { _sign = value; QueueRedraw(); } }
    public Color Color { get => _color; set { _color = value; QueueRedraw(); } }

    public MomentIcon() : this(Sign.Cross) { }
    public MomentIcon(Sign sign, float side = 66)
    {
        _sign = sign;
        CustomMinimumSize = new Vector2(side, side);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        // Todo está dibujado en un cuadro de 64.
        float s = Mathf.Min(Size.X, Size.Y) / 64;
        Vector2 At(float x, float y) => (Size - Vector2.One * 64 * s) / 2 + new Vector2(x, y) * s;
        void Line(float ax, float ay, float bx, float by, float width) => DrawLine(At(ax, ay), At(bx, by), _color, width * s, true);
        void Shape(params Vector2[] points)
        {
            for (int i = 0; i < points.Length; i++) points[i] = At(points[i].X, points[i].Y);
            DrawColoredPolygon(points, _color);
        }
        switch (_sign)
        {
            case Sign.Cross:
                Line(13, 13, 51, 51, 11);
                Line(51, 13, 13, 51, 11);
                break;
            case Sign.Flag:
                Line(16, 6, 16, 60, 6);
                Shape(new(19, 8), new(56, 14), new(44, 24), new(56, 36), new(19, 40));
                break;
            case Sign.Zone:
                DrawArc(At(32, 32), 25 * s, 0, Mathf.Tau, 48, _color, 6 * s, true);
                DrawCircle(At(32, 32), 12 * s, _color, antialiased: true);
                break;
            case Sign.Tag:
                DrawArc(At(32, 14), 9 * s, 0, Mathf.Tau, 24, _color, 4 * s, true);
                Shape(new(18, 26), new(23, 21), new(41, 21), new(46, 26), new(46, 52), new(41, 58), new(23, 58), new(18, 52));
                break;
            case Sign.Crown:
                Shape(new(8, 50), new(6, 18), new(20, 31), new(32, 10), new(44, 31), new(58, 18), new(56, 50));
                Line(8, 57, 56, 57, 5);
                break;
            case Sign.Wave:
                // Tres zarpazos.
                for (int i = 0; i < 3; i++) Shape(new(12 + i * 17, 8 + i * 2), new(20 + i * 16, 30 + i), new(14 + i * 13, 58), new(12 + i * 15, 30 + i));
                break;
            case Sign.Star:
                var star = new Vector2[10];
                for (int i = 0; i < 10; i++) star[i] = new Vector2(32, 34) + Vector2.FromAngle(i * Mathf.Pi / 5 - Mathf.Pi / 2) * (i % 2 == 0 ? 29 : 12.5f);
                Shape(star);
                break;
        }
    }
}
