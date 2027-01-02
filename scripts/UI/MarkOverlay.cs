using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Lo que se escribe sobre la pantalla de las marcas que da MarkSystem: qué dice cada una y de quién es, una flecha
/// en el borde si no cabe, y la rueda. En 2D dibuja también el aro; en 3D lo pone Gadgets3D en el suelo.
/// </summary>
public partial class MarkOverlay : CanvasLayer
{
    private const float WheelRadius = 120;

    public MarkSystem Marks { get; set; }
    /// <summary>Dónde cae en la pantalla un sitio del mapa.</summary>
    public Func<Vector2, Vector2> ToScreen { get; set; } = at => at;
    /// <summary>Lo escrito en pantalla, que las flechas no deben tapar.</summary>
    public Func<IEnumerable<Rect2>> Taken { get; set; } = () => Array.Empty<Rect2>();
    private Control _view;

    public override void _Ready()
    {
        _view = Ui.Full(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _view.Draw += Draw;
    }

    public override void _Process(double delta) => _view.QueueRedraw();

    public static Color ColorOf(MarkKind kind) => kind switch
    {
        MarkKind.Enemy or MarkKind.Danger => Ui.Danger,
        MarkKind.Fallen or MarkKind.Help => Ui.Accent,
        MarkKind.Attack => Ui.Rival,
        MarkKind.Coming => Ui.Good,
        _ => Ui.Mate,
    };

    private void Draw()
    {
        foreach (MarkView m in Marks.All)
        {
            Color color = new(ColorOf(m.Kind), Mathf.Min(1, m.Life * 5)); // se va al final
            float scale = Labels3D.Growth;
            Vector2 at = View3D.Current?.Ground(m.Position) ?? ToScreen(m.Position);
            if (!new Rect2(Vector2.Zero, _view.Size).Grow(-20).HasPoint(at))
            {
                float wide = ThemeDB.FallbackFont.GetStringSize(m.Text, HorizontalAlignment.Left, -1, Mathf.RoundToInt(20 * scale)).X;
                float angle = (at - _view.Size / 2).Angle();
                at = ScreenEdge.Place(_view.Size, at, new Vector2(Mathf.Max(wide / 2, 34) + 10, 62 * scale), Taken());
                ScreenEdge.DrawArrow(_view, at, angle, scale, color);
                _view.DrawSetTransform(Vector2.Zero);
            }
            else if (View3D.Current is { } view)
            {
                // Debajo del aro: encima están el personaje y su nombre.
                at = view.OnScreen(m.Position + Vector2.Down * Gadgets3D.PingRadius, 0);
                Text(at + new Vector2(0, 20 * scale), m.Text, 22 * scale, color);
                Text(at + new Vector2(0, 42 * scale), m.Author, 16 * scale, new Color(Colors.White, color.A));
                continue;
            }
            else
            {
                // Un aro que se cierra al aparecer, para que se vea llegar.
                _view.DrawArc(at, Mathf.Lerp(70, 24, Arrived(m)), 0, Mathf.Tau, 40, color, 4);
                _view.DrawCircle(at, 6, color);
            }
            Text(at + new Vector2(0, -42 * scale), m.Text, 20 * scale, color);
            Text(at + new Vector2(0, 44 * scale), m.Author, 15 * scale, new Color(Colors.White, color.A));
        }
        DrawWheel();
    }

    /// <summary>De 0, recién puesta, a 1, en su sitio.</summary>
    public static float Arrived(MarkView m) => Mathf.Min(1, (1 - m.Life) * 12);

    private void DrawWheel()
    {
        if (Marks.Wheel is not { } wheel) return;
        _view.DrawCircle(wheel.Center, WheelRadius, new Color(Ui.Background, 0.75f));
        _view.DrawArc(wheel.Center, MarkGesture.DeadZone, 0, Mathf.Tau, 32, new Color(Colors.White, 0.5f), 2);
        for (int i = 0; i < MarkGesture.Messages.Length; i++)
        {
            MarkKind kind = MarkGesture.Messages[i];
            bool chosen = wheel.Chosen == kind;
            float angle = (i - 1) * Mathf.Pi / 2;
            if (chosen) _view.DrawArc(wheel.Center, WheelRadius - 5, angle - Mathf.Pi / 4, angle + Mathf.Pi / 4, 24, ColorOf(kind), 10);
            Text(wheel.Center + Vector2.FromAngle(angle) * 74, new TeamMark(0, kind, default, 0).Text, chosen ? 24 : 19, chosen ? ColorOf(kind) : Colors.White);
        }
    }

    private void Text(Vector2 center, string text, float height, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        int size = Mathf.RoundToInt(height);
        Vector2 at = center + new Vector2(-font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2, size / 3f);
        _view.DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 7, new Color(0, 0, 0, color.A * 0.85f));
        _view.DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
