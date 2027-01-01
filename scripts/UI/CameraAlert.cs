using Godot;

/// <summary>Una flecha en el borde hacia cada rival que ven mis cámaras y no cabe en la pantalla.</summary>
public partial class CameraAlert : CanvasLayer
{
    private const float Margin = 70;

    public CameraSystem Cameras { get; set; }
    private Control _view;

    public override void _Ready()
    {
        _view = Ui.Full(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _view.Draw += DrawArrows;
    }

    public override void _Process(double delta) => _view.QueueRedraw();

    private void DrawArrows()
    {
        foreach (CameraSighting s in Cameras.Sightings)
        {
            if (s.OnScreen) continue;
            Vector2 center = _view.Size / 2, toward = Cameras.ToScreen(s.Position) - center;
            if (toward.IsZeroApprox()) continue;
            // Hasta el borde en esa dirección.
            Vector2 half = center - Vector2.One * Margin;
            Vector2 at = center + toward * Mathf.Min(half.X / Mathf.Max(1, Mathf.Abs(toward.X)), half.Y / Mathf.Max(1, Mathf.Abs(toward.Y)));
            // Al aparecer late, para que se note.
            float pulse = s.Since < 1.2f ? 1 + 0.35f * Mathf.Abs(Mathf.Sin(s.Since * 8)) : 1;
            _view.DrawSetTransform(at, toward.Angle(), Vector2.One * pulse);
            _view.DrawColoredPolygon(new Vector2[] { new(34, 0), new(-10, -24), new(0, 0), new(-10, 24) }, Ui.Background);
            _view.DrawColoredPolygon(new Vector2[] { new(28, 0), new(-5, -18), new(3, 0), new(-5, 18) }, Ui.Rival);
            // Un objetivo, para distinguirla de otras flechas.
            _view.DrawCircle(new Vector2(-28, 0), 13, Ui.Background);
            _view.DrawCircle(new Vector2(-28, 0), 10, Ui.Mate);
            _view.DrawCircle(new Vector2(-28, 0), 5, Ui.Background);
        }
        _view.DrawSetTransform(Vector2.Zero);
    }
}
