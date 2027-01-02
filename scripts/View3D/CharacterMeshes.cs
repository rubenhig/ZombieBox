using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Junta brazos, piernas, cabeza y cuerpo en una malla. Los modelos traen nueve piezas, y cada una se
/// dibuja dos veces, contando su sombra: con cuarenta zombis se nota mucho.
/// </summary>
public static class CharacterMeshes
{
    private static readonly Dictionary<(CharacterModel, bool), Mesh> Joined = new();

    /// <summary>Cambia las piezas que se doblan con el esqueleto por una sola, y los ojos que brillan por otra.</summary>
    public static void Join(CharacterModel model, Node3D body)
    {
        var parts = body.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Where(m => m.Skin != null && m.Mesh.GetSurfaceCount() == 1 && !IsMark(m)).ToList();
        foreach (var group in parts.Where(m => m.Visible).GroupBy(Glows))
        {
            List<MeshInstance3D> pieces = group.ToList();
            if (!Joined.TryGetValue((model, group.Key), out Mesh mesh)) Joined[(model, group.Key)] = mesh = Build(pieces);
            pieces[0].Mesh = mesh;
            foreach (MeshInstance3D extra in pieces.Skip(1)) extra.Free();
        }
        foreach (MeshInstance3D hidden in parts.Where(m => GodotObject.IsInstanceValid(m) && !m.Visible)) hidden.Free();
    }

    /// <summary>La de su equipo: va aparte, porque depende de quién mire.</summary>
    public static bool IsMark(Node part) => part.Name.ToString().StartsWith("Equipo_");
    public static bool Glows(MeshInstance3D part) => part.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D { EmissionEnabled: true };

    private static Mesh Build(List<MeshInstance3D> pieces)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var spots = new List<Vector2>();
        var bones = new List<int>();
        var weights = new List<float>();
        var indices = new List<int>();
        foreach (MeshInstance3D piece in pieces)
        {
            Godot.Collections.Array from = piece.Mesh.SurfaceGetArrays(0);
            int start = points.Count;
            points.AddRange((Vector3[])from[(int)Mesh.ArrayType.Vertex]);
            normals.AddRange((Vector3[])from[(int)Mesh.ArrayType.Normal]);
            spots.AddRange((Vector2[])from[(int)Mesh.ArrayType.TexUV]);
            bones.AddRange((int[])from[(int)Mesh.ArrayType.Bones]);
            weights.AddRange((float[])from[(int)Mesh.ArrayType.Weights]);
            indices.AddRange(((int[])from[(int)Mesh.ArrayType.Index]).Select(i => i + start));
        }
        var all = new Godot.Collections.Array();
        all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        all[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        all[(int)Mesh.ArrayType.TexUV] = spots.ToArray();
        all[(int)Mesh.ArrayType.Bones] = bones.ToArray();
        all[(int)Mesh.ArrayType.Weights] = weights.ToArray();
        all[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ImporterMesh();
        mesh.AddSurface(Mesh.PrimitiveType.Triangles, all, material: pieces[0].Mesh.SurfaceGetMaterial(0));
        mesh.GenerateLods(60, 25, new Godot.Collections.Array());
        return mesh.GetMesh();
    }
}
