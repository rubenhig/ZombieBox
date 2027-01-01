using Godot;

/// <summary>Dibuja la caja que se cierra: lo de fuera en rojo, el borde y hacia dónde va.</summary>
public partial class BoxOverlay : Node2D
{
    private static readonly Color Outside = new(0.75f, 0.1f, 0.08f, 0.32f);

    public SessionSystem Session { get; set; }

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta) { if (View3D.Current == null) QueueRedraw(); } // en 3D no se ve

    public override void _Draw()
    {
        if (Session.GameState.CurrentState != GameState.Playing || Session.Level?.Bounds is not { } full) return;
        int tick = Session.Netcode.Tick;
        if (Session.Mode?.SafeArea(tick) is not { } now) return;

        DrawArc(Session.GameState.BoxCenter, 46, 0, Mathf.Tau, 40, new Color(Ui.Accent, 0.55f), 3);
        if (now == full) return;

        // Entre dos ticks, para que el borde avance suave.
        Rect2 before = Session.Mode.SafeArea(tick - 1) ?? now;
        float t = (float)Engine.GetPhysicsInterpolationFraction();
        Vector2 a = before.Position.Lerp(now.Position, t), b = before.End.Lerp(now.End, t);
        DrawRect(new Rect2(full.Position, full.Size.X, a.Y - full.Position.Y), Outside);
        DrawRect(new Rect2(full.Position.X, b.Y, full.Size.X, full.End.Y - b.Y), Outside);
        DrawRect(new Rect2(full.Position.X, a.Y, a.X - full.Position.X, b.Y - a.Y), Outside);
        DrawRect(new Rect2(b.X, a.Y, full.End.X - b.X, b.Y - a.Y), Outside);
        DrawRect(new Rect2(a, b - a), Ui.Danger, false, 6);
    }
}
