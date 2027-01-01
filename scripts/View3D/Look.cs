using Godot;

/// <summary>Cuánto se mezcla la visión con la luz en la vista 3D.</summary>
/// <param name="Shaders">Carpeta de sus materiales; los que no estén son los de la primera vista.</param>
/// <param name="Fill">Luz pareja de lo que se ve.</param>
/// <param name="Gaze">Luz que sale de quien mira: da relieve y sombras.</param>
/// <param name="Dim">Cuánta luz queda en lo que no se ve, y cuánto color pierde (Cold; en negativo, lo gana).</param>
/// <param name="Key">La luz general y su sombra.</param>
public record Look(string Name, string Shaders, float Fill, float Gaze, float Dim, float Cold, float Key, float Ambient)
{
    public static readonly Look[] All =
    {
        new("Demo", "", 0, 0, 1, 0, 0.6f, 0.4f),
        new("Mezcla suave", "mix/", 0.18f, 0.26f, 0.8f, -0.05f, 0.56f, 0.66f),
        new("Mezcla marcada", "mix/", 0.27f, 0.36f, 0.58f, -0.1f, 0.48f, 0.62f),
    };

    /// <summary>La que se ve. F3 las recorre (ver View3D).</summary>
    public static Look Current { get; set; } = All[Mathf.Clamp(LaunchOptions.Look, 0, All.Length - 1)];
    public bool Mixed => Shaders != "";

    /// <summary>Pone al material los sombreadores y los valores de este aspecto.</summary>
    public void Dress(ShaderMaterial material)
    {
        string file = material.Shader.ResourcePath.GetFile(), own = $"res://assets/view3d/{Shaders}{file}";
        material.Shader = GD.Load<Shader>(ResourceLoader.Exists(own) ? own : $"res://assets/view3d/{file}");
        if (!Mixed) return;
        material.SetShaderParameter("fill", Fill);
        material.SetShaderParameter("dim", Dim);
        material.SetShaderParameter("cold", Cold);
    }
}
