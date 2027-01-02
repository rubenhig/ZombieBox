using Godot;
using System;
using System.Collections.Generic;

/// <summary>Una flecha en el borde hacia cada rival que ven mis cámaras y no cabe en la pantalla.</summary>
public partial class CameraAlert : CanvasLayer
{
    private const float Margin = 70;

    public CameraSystem Cameras { get; set; }
    /// <summary>A quién se avisa. Las pruebas lo sustituyen.</summary>
    public Func<IReadOnlyList<CameraSighting>> Sightings { get; set; }
    /// <summary>Lo escrito en pantalla, que no se debe tapar.</summary>
    public Func<IEnumerable<Rect2>> Taken { get; set; } = () => Array.Empty<Rect2>();
    private Control _view;

    public override void _Ready()
    {
        Sightings ??= () => Cameras.Sightings;
        _view = Ui.Full(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _view.Draw += DrawArrows;
    }

    public override void _Process(double delta) => _view.QueueRedraw();

    private void DrawArrows()
    {
        foreach (CameraSighting s in Sightings())
        {
            if (s.OnScreen) continue;
            Vector2 target = Cameras.ToScreen(s.Position), toward = target - _view.Size / 2;
            if (toward.IsZeroApprox()) continue;
            Vector2 at = ScreenEdge.Place(_view.Size, target, Vector2.One * Margin, Taken());
            // Al aparecer late, para que se note.
            float pulse = s.Since < 1.2f ? 1 + 0.35f * Mathf.Abs(Mathf.Sin(s.Since * 8)) : 1;
            ScreenEdge.DrawArrow(_view, at, toward.Angle(), pulse, Ui.Rival);
            // Un objetivo, para distinguirla de otras flechas.
            _view.DrawCircle(new Vector2(-28, 0), 13, Ui.Background);
            _view.DrawCircle(new Vector2(-28, 0), 10, Ui.Mate);
            _view.DrawCircle(new Vector2(-28, 0), 5, Ui.Background);
        }
        _view.DrawSetTransform(Vector2.Zero);
    }
}
