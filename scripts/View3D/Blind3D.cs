using Godot;

/// <summary>La pantalla de un cegado. Va encima del 3D y debajo de los nombres, que ya solo salen de cerca.</summary>
public partial class Blind3D : ColorRect
{
    private static readonly StringName Strength = "strength", Near = "near", EyesAt = "eyes", From = "camera", Facing = "facing", Open = "open";

    public View3D View { get; set; }
    private ShaderMaterial _dark;
    private int _warming = 3; // se dibuja transparente al empezar: así la primera cegadora no da un tirón

    public override void _Ready()
    {
        ProcessPriority = 13; // con la cámara ya en su sitio
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Material = _dark = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/view3d/blind.gdshader") };
    }

    public override void _Process(double delta)
    {
        BlindView blind = View.Replay.On ? default : View.Session.Gadgets.Flashes.Blindness;
        Visible = blind.Strength > 0 || _warming > 0;
        if (!Visible) return;
        if (_warming > 0) _warming--;
        Camera3D camera = View.Camera;
        float half = Mathf.Tan(Mathf.DegToRad(camera.Fov / 2));
        _dark.SetShaderParameter(Strength, blind.Strength);
        _dark.SetShaderParameter(Near, blind.Radius);
        _dark.SetShaderParameter(EyesAt, View.Session.Fog.Eyes);
        _dark.SetShaderParameter(From, camera.Position * Space3D.PixelsPerUnit);
        _dark.SetShaderParameter(Facing, camera.Basis);
        _dark.SetShaderParameter(Open, new Vector2(half * GetViewportRect().Size.Aspect(), half));
    }
}
