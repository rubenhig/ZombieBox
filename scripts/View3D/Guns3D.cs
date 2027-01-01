using Godot;
using System.Collections.Generic;

/// <summary>Armas hechas de cajas, con el cañón hacia +Z y la empuñadura en el origen. Cada una se reconoce por su silueta.</summary>
public static class Guns3D
{
    private static readonly Color Steel = new("66707d"), Dark = new("454c56"), Wood = new("8a5530"), Light = new("b4bec9"), Olive = new("7f9457"), Warn = new("e08a2e");

    /// <param name="Muzzle">Dónde está la boca, en unidades.</param>
    public record Gun(Mesh Mesh, float Muzzle, bool TwoHands);

    private static readonly Dictionary<string, Gun> Built = new();

    public static Gun For(WeaponData weapon)
    {
        string key = weapon.ResourcePath.GetFile().GetBaseName();
        if (!Built.TryGetValue(key, out Gun gun)) Built[key] = gun = Build(key);
        return gun;
    }

    private static Gun Build(string key)
    {
        var b = new BoxBuilder();
        void Box(float x, float y, float z, float w, float h, float l, Color color) => b.Add(new Vector3(x, y, z), new Vector3(w, h, l), color);
        float muzzle;
        bool two = true;
        switch (key)
        {
            case "machine_gun":
                Box(0, 0.08f, 0.18f, 0.15f, 0.2f, 0.62f, Steel);
                Box(0, 0.1f, 0.62f, 0.08f, 0.08f, 0.34f, Dark);
                Box(0, -0.16f, 0.28f, 0.1f, 0.34f, 0.15f, Warn);
                Box(0, -0.08f, 0, 0.1f, 0.24f, 0.12f, Dark);
                Box(0, 0.05f, -0.24f, 0.09f, 0.16f, 0.26f, Dark);
                Box(0, 0.21f, 0.14f, 0.05f, 0.06f, 0.2f, Light);
                muzzle = 0.8f;
                break;
            case "shotgun":
                Box(0, 0.1f, 0.52f, 0.1f, 0.1f, 0.86f, Steel);
                Box(0, 0.0f, 0.5f, 0.12f, 0.1f, 0.42f, Wood);
                Box(0, 0.06f, 0.05f, 0.13f, 0.19f, 0.34f, Dark);
                Box(0, -0.03f, -0.26f, 0.11f, 0.2f, 0.36f, Wood);
                muzzle = 0.96f;
                break;
            case "rifle":
                Box(0, 0.07f, 0.16f, 0.12f, 0.16f, 0.66f, Olive);
                Box(0, 0.09f, 0.86f, 0.06f, 0.06f, 0.86f, Steel);
                Box(0, 0.09f, 1.28f, 0.1f, 0.1f, 0.12f, Dark);
                Box(0, 0.25f, 0.14f, 0.1f, 0.1f, 0.36f, Dark);
                Box(0, 0.25f, 0.33f, 0.11f, 0.11f, 0.03f, new Color("7fd4ff"));
                Box(0, 0, -0.3f, 0.1f, 0.2f, 0.34f, Olive);
                muzzle = 1.34f;
                break;
            case "rocket_launcher":
                Box(0, 0.16f, 0.2f, 0.26f, 0.26f, 1.3f, Olive);
                Box(0, 0.16f, 0.86f, 0.32f, 0.32f, 0.14f, Dark);
                Box(0, 0.16f, -0.46f, 0.32f, 0.32f, 0.14f, Dark);
                Box(0, 0.16f, 0.96f, 0.16f, 0.16f, 0.14f, Warn);
                Box(0, -0.06f, 0.05f, 0.09f, 0.22f, 0.12f, Dark);
                muzzle = 1.02f;
                break;
            default: // pistola y lo que no se conozca
                Box(0, 0.1f, 0.16f, 0.13f, 0.15f, 0.5f, Light);
                Box(0, 0.04f, 0.14f, 0.11f, 0.06f, 0.42f, Dark);
                Box(0, -0.07f, 0, 0.11f, 0.24f, 0.14f, Dark);
                muzzle = 0.42f;
                two = false;
                break;
        }
        return new Gun(b.Commit(), muzzle, two);
    }
}

/// <summary>Junta cajas de colores en una sola malla, para dibujarlas de una vez.</summary>
public class BoxBuilder
{
    private readonly SurfaceTool _tool = new();
    private static readonly Vector3[] Normals = { Vector3.Up, Vector3.Down, Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward };

    public BoxBuilder() => _tool.Begin(Mesh.PrimitiveType.Triangles);

    public BoxBuilder Add(Vector3 center, Vector3 size, Color color, Basis? turn = null)
    {
        Basis basis = turn ?? Basis.Identity;
        foreach (Vector3 n in Normals)
        {
            Vector3 u = n.Y != 0 ? Vector3.Right : Vector3.Up, v = n.Cross(u);
            Vector3 Corner(float a, float b) => center + basis * ((n + u * a + v * b) * size / 2);
            Vector3 p0 = Corner(-1, -1), p1 = Corner(-1, 1), p2 = Corner(1, 1), p3 = Corner(1, -1);
            foreach (Vector3 p in new[] { p0, p1, p2, p0, p2, p3 })
            {
                _tool.SetColor(color);
                _tool.SetNormal((basis * n).Normalized());
                _tool.AddVertex(p);
            }
        }
        return this;
    }

    public ArrayMesh Commit() => _tool.Commit();
}
