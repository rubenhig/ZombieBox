using Godot;
using System.Collections.Generic;

/// <summary>Un trozo de suelo al que llega algo, cortado por las paredes.</summary>
/// <param name="Waves">Ondas: lo que ve una cámara.</param>
/// <param name="Rays">Rayos: lo que alcanza una cegadora.</param>
public readonly record struct Reach(Vector2 At, float Radius, Color Color, float Fill = 0.12f, float Edge = 3, bool Waves = false, bool Rays = false);

/// <summary>Dibuja en el suelo hasta dónde llegan una cámara o una cegadora. Se piden en cada frame, como las marcas de Marks3D.</summary>
public partial class Reaches3D : Node3D
{
    private const float Height = 1.25f;
    // Guardados: con el texto suelto se crea uno nuevo en cada uso (ver «Rendimiento» en la guía visual).
    private static readonly StringName CenterKey = "center", RadiusKey = "radius", TintKey = "tint", FillKey = "fill", EdgeKey = "edge", WavesKey = "waves", RaysKey = "rays", ClockKey = "clock";

    private class Piece
    {
        public MeshInstance3D Shown;
        public ArrayMesh Mesh = new();
        public ShaderMaterial Paint;
        public Vector2 At = Vector2.Inf;
        public VisibilityMap Walls;
    }

    public View3D View { get; set; }
    private readonly List<Piece> _pieces = new();
    private readonly List<Vector2> _edge = new();
    private readonly Godot.Collections.Array _arrays = new();
    private Vector3[] _points = System.Array.Empty<Vector3>();
    private int _used;
    private float _clock;

    public override void _Ready() => _arrays.Resize((int)Mesh.ArrayType.Max);

    public void Begin(float delta)
    {
        _used = 0;
        _clock += delta;
    }

    public void End()
    {
        for (int i = _used; i < _pieces.Count; i++) _pieces[i].Shown.Visible = false;
    }

    public void Show(in Reach reach, VisibilityMap walls)
    {
        if (_used == _pieces.Count) _pieces.Add(Make());
        Piece piece = _pieces[_used++];
        // Quieta, no hay que volver a mirar las paredes.
        if (piece.At != reach.At || piece.Walls != walls) Cut(piece, reach.At, walls);
        ShaderMaterial paint = piece.Paint;
        paint.SetShaderParameter(CenterKey, reach.At);
        paint.SetShaderParameter(RadiusKey, reach.Radius);
        paint.SetShaderParameter(TintKey, reach.Color);
        paint.SetShaderParameter(FillKey, reach.Fill);
        paint.SetShaderParameter(EdgeKey, reach.Edge);
        paint.SetShaderParameter(WavesKey, reach.Waves ? 1f : 0);
        paint.SetShaderParameter(RaysKey, reach.Rays ? 1f : 0);
        paint.SetShaderParameter(ClockKey, _clock);
        piece.Shown.Visible = true;
    }

    private void Cut(Piece piece, Vector2 at, VisibilityMap walls)
    {
        (piece.At, piece.Walls) = (at, walls);
        List<Vector2> edge = walls.Polygon(at, _edge);
        if (_points.Length != edge.Count * 3) _points = new Vector3[edge.Count * 3];
        for (int i = 0; i < edge.Count; i++)
            (_points[i * 3], _points[i * 3 + 1], _points[i * 3 + 2]) = (Space3D.At(at, Height), Space3D.At(edge[i], Height), Space3D.At(edge[(i + 1) % edge.Count], Height));
        piece.Mesh.ClearSurfaces();
        if (_points.Length == 0) return;
        _arrays[(int)Mesh.ArrayType.Vertex] = _points;
        piece.Mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _arrays);
    }

    private Piece Make()
    {
        var piece = new Piece { Paint = View.Material("reach") };
        piece.Paint.RenderPriority = 2; // debajo de las marcas
        AddChild(piece.Shown = new MeshInstance3D { Mesh = piece.Mesh, MaterialOverride = piece.Paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return piece;
    }
}
