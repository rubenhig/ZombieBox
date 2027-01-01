using Godot;

/// <summary>La caja que se cierra: un muro de luz en el borde, lo de fuera rayado en el suelo y, a trazos, dónde estará el borde.</summary>
public partial class ClosingBox3D : Node3D
{
    private const float WallHeight = 78;
    private const int AheadTicks = 10 * 60;
    private static readonly StringName Now = "now", Later = "later", Target = "target", Closing = "closing";

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;
    private readonly MeshInstance3D[] _sides = new MeshInstance3D[4];
    private MeshInstance3D _floor;
    private ShaderMaterial _paint;

    public override void _Ready() => ProcessPriority = 12;

    private void Build()
    {
        _paint = View.Material("outside");
        _paint.SetShaderParameter("danger", Ui.Danger);
        _paint.SetShaderParameter("warn", Ui.Accent);
        AddChild(_floor = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = _paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        ShaderMaterial light = View.Material("curtain");
        light.SetShaderParameter("tone", new Color(Ui.Danger.Lerp(new Color("ff5a20"), 0.5f), 0.8f));
        light.SetShaderParameter("scan", 1);
        light.SetShaderParameter("core", 1);
        var mesh = new QuadMesh { Size = Vector2.One };
        for (int i = 0; i < 4; i++)
            AddChild(_sides[i] = new MeshInstance3D { Mesh = mesh, MaterialOverride = light, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public override void _Process(double delta)
    {
        int tick = Session.Netcode.Tick;
        Visible = !View.Replay.On && Session.GameState.CurrentState == GameState.Playing && Session.Level?.Bounds != null && Session.Mode?.SafeArea(tick) != null;
        if (!Visible) return;
        if (_floor == null) Build();
        Rect2 full = Session.Level.Bounds.Value, now = Session.Mode.SafeArea(tick).Value, before = Session.Mode.SafeArea(tick - 1) ?? now;
        // Entre dos ticks, para que el borde avance suave.
        float t = (float)Engine.GetPhysicsInterpolationFraction();
        Vector2 a = before.Position.Lerp(now.Position, t), b = before.End.Lerp(now.End, t);
        Rect2 later = Session.Mode.SafeArea(tick + AheadTicks) ?? now;
        bool closing = now != full;

        _floor.Position = Space3D.At(full.GetCenter(), 1.1f);
        _floor.Scale = new Vector3(full.Size.X, Space3D.PixelsPerUnit, full.Size.Y) / Space3D.PixelsPerUnit;
        _paint.SetShaderParameter(Now, new Vector4(a.X, a.Y, b.X, b.Y));
        _paint.SetShaderParameter(Later, new Vector4(later.Position.X, later.Position.Y, later.End.X, later.End.Y));
        _paint.SetShaderParameter(Target, Session.GameState.BoxCenter);
        _paint.SetShaderParameter(Closing, closing ? 1 : 0);

        Vector2 middle = (a + b) / 2, size = b - a;
        Side(0, new Vector2(middle.X, a.Y), size.X, 0, closing);
        Side(1, new Vector2(middle.X, b.Y), size.X, 0, closing);
        Side(2, new Vector2(a.X, middle.Y), size.Y, Mathf.Pi / 2, closing);
        Side(3, new Vector2(b.X, middle.Y), size.Y, Mathf.Pi / 2, closing);
    }

    private void Side(int i, Vector2 at, float length, float turn, bool shown)
    {
        _sides[i].Visible = shown && length > 1;
        _sides[i].Position = Space3D.At(at, WallHeight / 2);
        _sides[i].Basis = new Basis(Vector3.Up, turn) * Basis.FromScale(new Vector3(length, WallHeight, Space3D.PixelsPerUnit) / Space3D.PixelsPerUnit);
    }
}
