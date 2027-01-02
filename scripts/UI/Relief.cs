using Godot;
using System.Collections.Generic;

/// <summary>Una pieza con volumen: degradado de arriba abajo, canto, brillo en el borde y sombra. Se dibuja, así que es nítida a cualquier tamaño.</summary>
public partial class Relief : StyleBox
{
    public Color Top { get; set; } = Colors.White;
    public Color Low { get; set; } = Colors.Gray;
    /// <summary>El canto de abajo, y cuánto sobresale.</summary>
    public Color Side { get; set; } = Colors.Black;
    public float Depth { get; set; }
    /// <summary>Cuánto está hundida.</summary>
    public float Sunk { get; set; }
    public float Radius { get; set; } = 10;
    public Color Shine { get; set; } = Colors.Transparent;
    public Color Shade { get; set; } = Colors.Transparent;
    public float ShadeSize { get; set; }
    public float ShadeDrop { get; set; }

    private StyleBoxFlat _side, _face, _shine;

    public void Pad(float left, float top, float right, float bottom) => (ContentMarginLeft, ContentMarginTop, ContentMarginRight, ContentMarginBottom) = (left, top, right, bottom);

    private StyleBoxFlat Flat(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color, CornerDetail = 8 };
        box.SetCornerRadiusAll((int)Radius);
        return box;
    }

    public override void _Draw(Rid canvas, Rect2 rect)
    {
        if (_side == null)
        {
            _side = Flat(Side);
            (_side.ShadowColor, _side.ShadowSize, _side.ShadowOffset) = (Shade, (int)ShadeSize, new Vector2(0, ShadeDrop));
            _face = Flat(Top.Lerp(Low, 0.5f));
            _shine = Flat(Colors.Transparent);
            (_shine.DrawCenter, _shine.BorderWidthTop, _shine.BorderColor) = (false, 2, Shine);
        }
        rect = new Rect2(rect.Position + new Vector2(0, Sunk), rect.Size - new Vector2(0, Sunk));
        _side.Draw(canvas, rect);
        var face = new Rect2(rect.Position, rect.Size - new Vector2(0, Depth - Sunk));
        _face.Draw(canvas, face);
        Gradient(canvas, face.Grow(-1));
        if (Shine.A > 0) _shine.Draw(canvas, face);
    }

    /// <summary>El degradado, un píxel por dentro del borde suavizado.</summary>
    private void Gradient(Rid canvas, Rect2 r)
    {
        float radius = Mathf.Min(Radius, Mathf.Min(r.Size.X, r.Size.Y) / 2);
        if (r.Size.X <= 2 || r.Size.Y <= 2) return;
        var points = new List<Vector2>();
        var corners = new[] { (new Vector2(r.End.X - radius, r.Position.Y + radius), -0.25f), (r.End - Vector2.One * radius, 0f), (new Vector2(r.Position.X + radius, r.End.Y - radius), 0.25f), (r.Position + Vector2.One * radius, 0.5f) };
        foreach (var (center, turn) in corners)
            for (int i = 0; i <= 6; i++) points.Add(center + Vector2.FromAngle((turn + i / 24f) * Mathf.Tau) * radius);
        var colors = new Color[points.Count];
        for (int i = 0; i < colors.Length; i++) colors[i] = Top.Lerp(Low, (points[i].Y - r.Position.Y) / r.Size.Y);
        RenderingServer.CanvasItemAddPolygon(canvas, points.ToArray(), colors);
    }
}

/// <summary>Dónde está el teclado: dos aros, uno claro y otro oscuro, para que se vea sobre cualquier fondo. Con el ratón no sale.</summary>
public partial class Ring : StyleBox
{
    private static StyleBoxFlat _light, _dark;

    private static StyleBoxFlat Outline(Color color, int width, int radius)
    {
        var box = new StyleBoxFlat { DrawCenter = false, BorderColor = color };
        box.SetBorderWidthAll(width);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    public override void _Draw(Rid canvas, Rect2 rect)
    {
        if (Input.IsMouseButtonPressed(MouseButton.Left)) return;
        (_dark ??= Outline(new Color("1a110b"), 9, 14)).Draw(canvas, rect.Grow(7));
        (_light ??= Outline(new Color("fff6dc"), 4, 12)).Draw(canvas, rect.Grow(5));
    }
}
