using Godot;
using System;

/// <summary>Muchas copias de una malla en un solo dibujo. Se rehace entera en cada frame: Begin, Add y End.</summary>
public partial class Batch3D : MultiMeshInstance3D
{
    private const int Stride = 12 + 4 + 4;
    private readonly int _capacity;
    private readonly float[] _data;
    private int _count;

    public Batch3D() { }
    public Batch3D(Mesh mesh, Material material, int capacity)
    {
        _capacity = capacity;
        _data = new float[capacity * Stride];
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = capacity, VisibleInstanceCount = 0 };
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(Vector3.One * -500, Vector3.One * 1000); // siempre a la vista: la cámara ya elige
    }

    public void Begin() => _count = 0;

    public void Add(Basis basis, Vector3 at, Color color, float seed = 0, float extra = 0)
    {
        if (_count == _capacity) return;
        Color c = color;
        ReadOnlySpan<float> row = stackalloc float[Stride]
        {
            basis.X.X, basis.Y.X, basis.Z.X, at.X, basis.X.Y, basis.Y.Y, basis.Z.Y, at.Y, basis.X.Z, basis.Y.Z, basis.Z.Z, at.Z,
            c.R, c.G, c.B, color.A, seed, extra, 0, 0,
        };
        row.CopyTo(_data.AsSpan(_count++ * Stride));
    }

    public void End()
    {
        if (_count > 0) Multimesh.Buffer = _data;
        Multimesh.VisibleInstanceCount = _count;
    }
}
