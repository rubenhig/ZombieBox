using Godot;

/// <summary>Dibuja el evento de la oleada por encima de la niebla: hay que saber dónde está.</summary>
public partial class EventView : Node2D
{
    public ZombiesMode Mode { get; set; }

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta) { if (View3D.Current == null) QueueRedraw(); } // en 3D no se ve
    public override void _Draw() => Mode.Event?.Draw(this);
}
