using Godot;

/// <summary>Dibuja en 2D lo que da MarkSystem: cada marca en su sitio o, si no cabe en la pantalla, una flecha en el borde, y la rueda.</summary>
public partial class MarkOverlay : Node2D
{
    private const float EdgeMargin = 90, WheelRadius = 120;

    public MarkSystem Marks { get; set; }
    private Node2D _wheel;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 3;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        // La rueda va sobre la pantalla y no sobre el mapa.
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        layer.AddChild(_wheel = new Node2D());
        _wheel.Draw += DrawWheel;
    }

    public override void _Process(double delta)
    {
        QueueRedraw();
        _wheel.QueueRedraw();
    }

    public static Color ColorOf(MarkKind kind) => kind switch
    {
        MarkKind.Enemy or MarkKind.Danger => Ui.Danger,
        MarkKind.Fallen or MarkKind.Help => Ui.Accent,
        MarkKind.Attack => Ui.Rival,
        MarkKind.Coming => Ui.Good,
        _ => Ui.Mate,
    };

    public override void _Draw()
    {
        Rect2 screen = GetViewport().GetCanvasTransform().AffineInverse() * GetViewport().GetVisibleRect();
        foreach (MarkView m in Marks.All)
        {
            Color color = new(ColorOf(m.Kind), Mathf.Min(1, m.Life * 5)); // se va al final
            Vector2 at = m.Position;
            if (!screen.Grow(-20).HasPoint(at))
            {
                at = at.Clamp(screen.Position + Vector2.One * EdgeMargin, screen.End - Vector2.One * EdgeMargin);
                Vector2 way = (m.Position - at).Normalized(), side = way.Orthogonal();
                DrawColoredPolygon(new[] { at + way * 34, at + side * 18 + way * 8, at - side * 18 + way * 8 }, color);
            }
            else
            {
                // Un aro que se cierra al aparecer, para que se vea llegar.
                float born = Mathf.Min(1, (1 - m.Life) * 12);
                DrawArc(at, Mathf.Lerp(70, 24, born), 0, Mathf.Tau, 40, color, 4);
                DrawCircle(at, 6, color);
            }
            Text(this, at + new Vector2(0, -42), m.Text, 20, color);
            Text(this, at + new Vector2(0, 44), m.Author, 15, new Color(Colors.White, color.A));
        }
    }

    private void DrawWheel()
    {
        if (Marks.Wheel is not { } wheel) return;
        _wheel.DrawCircle(wheel.Center, WheelRadius, new Color(Ui.Background, 0.75f));
        _wheel.DrawArc(wheel.Center, MarkGesture.DeadZone, 0, Mathf.Tau, 32, new Color(Colors.White, 0.5f), 2);
        for (int i = 0; i < MarkGesture.Messages.Length; i++)
        {
            MarkKind kind = MarkGesture.Messages[i];
            bool chosen = wheel.Chosen == kind;
            float angle = (i - 1) * Mathf.Pi / 2;
            if (chosen) _wheel.DrawArc(wheel.Center, WheelRadius - 5, angle - Mathf.Pi / 4, angle + Mathf.Pi / 4, 24, ColorOf(kind), 10);
            Text(_wheel, wheel.Center + Vector2.FromAngle(angle) * 74, new TeamMark(0, kind, default, 0).Text, chosen ? 24 : 19, chosen ? ColorOf(kind) : Colors.White);
        }
    }

    private static void Text(CanvasItem on, Vector2 center, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 at = center + new Vector2(-font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2, size / 3f);
        on.DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 7, new Color(0, 0, 0, color.A * 0.85f));
        on.DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
