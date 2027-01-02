using Godot;
using System.Linq;

/// <summary>Dibuja a los caídos: cuánto les queda, cuánto falta para levantarlos y, si están lejos, hacia dónde.</summary>
public partial class RescueView : Node2D
{
    private const float Radius = 38, EdgeMargin = 70;

    public SessionSystem Session { get; set; }

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (Session.GameState.CurrentState != GameState.Playing) return;
        Rect2 screen = View3D.Current?.Shown ?? GetViewport().GetCanvasTransform().AffineInverse() * GetViewport().GetVisibleRect();
        foreach (Player p in Session.Players.Where(p => p.Downed))
        {
            Vector2 at = p.GlobalPosition;
            float left = p.BleedSeconds / (float)Rescue.BleedSeconds;
            Color color = Ui.Danger.Lerp(Ui.Accent, left);
            if (p != Session.LocalPlayer && !screen.HasPoint(at))
            {
                // Fuera de la pantalla: una flecha en el borde.
                Vector2 edge = at.Clamp(screen.Position + Vector2.One * EdgeMargin, screen.End - Vector2.One * EdgeMargin), way = (at - edge).Normalized();
                DrawColoredPolygon(new[] { edge + way * 26, edge + way.Orthogonal() * 16 - way * 8, edge - way.Orthogonal() * 16 - way * 8 }, color);
                continue;
            }
            DrawArc(at, Radius, 0, Mathf.Tau, 48, new Color(0, 0, 0, 0.5f), 8);
            DrawArc(at, Radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * left, 48, color, 6);
            if (p.ReviveShare > 0) DrawArc(at, Radius + 9, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * p.ReviveShare / 100f, 48, Ui.Good, 7);
        }
    }
}
