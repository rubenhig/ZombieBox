using Godot;

/// <summary>Un círculo marcado en el suelo, con su cortina de luz baja si la lleva. Para bases, zonas y lo que se carga.</summary>
public partial class Mark3D : Node3D
{
    private const float Margin = 16;
    private static readonly StringName Tone = "tone", Gain = "gain", Share = "share", Kind = "kind", Bars = "bars";

    private readonly ShaderMaterial _floor, _light;
    private (int, Color, Color, float) _shown = (-1, default, default, -1);

    public Mark3D() { }
    /// <param name="radius">En píxeles del juego.</param>
    /// <param name="track">Ancho del carril por el que avanza, o 0.</param>
    /// <param name="curtain">Alto de la cortina, o 0.</param>
    public Mark3D(View3D view, float radius, float track, float curtain, float inside = 0.1f)
    {
        _floor = view.Material("marker");
        _floor.SetShaderParameter("radius", radius);
        _floor.SetShaderParameter("extent", radius + Margin);
        _floor.SetShaderParameter("track", track);
        _floor.SetShaderParameter("inside", inside);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = Vector2.One * (radius + Margin) * 2 / Space3D.PixelsPerUnit }, MaterialOverride = _floor,
            Position = Vector3.Up * 1.2f / Space3D.PixelsPerUnit, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        if (curtain <= 0) return;
        _light = view.Material("curtain");
        float around = radius / Space3D.PixelsPerUnit, height = curtain / Space3D.PixelsPerUnit;
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = around, BottomRadius = around, Height = 1, RadialSegments = 48, Rings = 0, CapTop = false, CapBottom = false },
            MaterialOverride = _light, Scale = new Vector3(1, height, 1), Position = Vector3.Up * height / 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>De quién es y cuánto ha avanzado, de 0 a 1, quien lo está tomando.</summary>
    public void Show(Vector2 at, int kind, Color tone, float share = 0, Color? gain = null)
    {
        Visible = true;
        Position = Space3D.At(at);
        var now = (kind, tone, gain ?? tone, share);
        if (now == _shown) return;
        _shown = now;
        _floor.SetShaderParameter(Kind, kind);
        _floor.SetShaderParameter(Tone, tone);
        _floor.SetShaderParameter(Gain, gain ?? tone);
        _floor.SetShaderParameter(Share, share);
        _light?.SetShaderParameter(Tone, new Color(tone, kind == TeamLook.Nobody ? 0.25f : 0.6f));
        _light?.SetShaderParameter(Bars, kind == TeamLook.Rival ? 1 : 0);
    }
}
