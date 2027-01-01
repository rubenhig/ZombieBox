using Godot;

/// <summary>
/// Cuánto se esmera la vista 3D. El 3D se dibuja como mucho a 1080 líneas, también en pantallas con
/// muchas más: el texto va aparte y sale nítido. Si los frames llegan tarde, baja un punto. No vuelve
/// a subir hasta otra partida, para no estar cambiando; y si bajar del todo no arregla nada, lo deja como estaba.
/// </summary>
public partial class Quality : Node
{
    /// <param name="Lines">Alto al que se dibuja el 3D, en píxeles.</param>
    /// <param name="Sheets">Tamaño de las láminas con la niebla y lo pintado en el suelo.</param>
    public record Level(string Name, int Lines, Viewport.Msaa Smooth, int Shadow, bool GazeShadow, bool Glow, float Sheets);
    public static readonly Level[] All =
    {
        new("alta", 1080, Viewport.Msaa.Msaa4X, 4096, true, true, 1),
        new("media", 1080, Viewport.Msaa.Msaa2X, 2048, true, true, 0.8f),
        new("baja", 900, Viewport.Msaa.Msaa2X, 2048, false, true, 0.7f),
        new("mínima", 720, Viewport.Msaa.Disabled, 1024, false, false, 0.6f),
    };

    // Se mira cada dos segundos y medio. Un tirón suelto no cuenta: tienen que ser muchos.
    private const double Watch = 2.5, Settle = 3, LateSeconds = 1.45 / 60;
    private const float TooMany = 0.08f, Helped = 0.7f;

    public View3D View { get; set; }
    public Level Current => All[_level];
    /// <summary>De 0 a 1, qué parte de los últimos frames ha llegado tarde.</summary>
    public float Late { get; private set; }

    private static int _level; // dura lo que el juego abierto
    private static int _best; // por encima de aquí ya se ha visto que no llega
    private double _last, _since, _wait = Settle;
    private int _frames, _late, _from;
    private float _before = -1;
    private bool _useless, _everLate;

    private static bool Automatic => PlayerSettings.Quality < 0 && LaunchOptions.Quality == null;

    public override void _Ready()
    {
        GetTree().Root.SizeChanged += Apply;
        Choose();
    }

    /// <summary>La que diga el jugador. Si es automática, sigue donde estaba.</summary>
    public void Choose()
    {
        if (!Automatic) _level = Mathf.Clamp(LaunchOptions.Quality ?? PlayerSettings.Quality, 0, All.Length - 1);
        (_useless, _before, _wait) = (false, -1, Settle);
        Apply();
    }

    public override void _ExitTree() => GetTree().Root.SizeChanged -= Apply;

    /// <summary>Empieza otra partida: si la anterior fue bien, prueba un punto más.</summary>
    public void Restart()
    {
        if (Automatic && !_everLate && _level > _best) _level--;
        (_everLate, _useless, _before, _wait) = (false, false, -1, Settle);
        Apply();
    }

    private void Apply()
    {
        Vector2I window = GetTree().Root.Size;
        float lines = Mathf.Min(window.Y, window.X * 9 / 16f);
        GetViewport().Scaling3DScale = Mathf.Clamp(Current.Lines / Mathf.Max(lines, 1), 0.25f, 1);
        View.Apply(Current);
    }

    public override void _Process(double delta)
    {
        double now = Time.GetTicksUsec() / 1e6, took = now - _last;
        _last = now;
        // Ni los parones (una carga, la ventana tapada) ni los primeros segundos dicen nada.
        if (took > 0.5 || !LaunchOptions.Offscreen && !GetWindow().HasFocus() || View3D.Current != View) { _wait = Settle; return; }
        if ((_wait -= took) > 0) { (_since, _frames, _late) = (0, 0, 0); return; }
        _frames++;
        if (took > LateSeconds) _late++;
        if ((_since += took) < Watch) return;
        Late = (float)_late / _frames;
        (_since, _frames, _late) = (0, 0, 0);
        if (Automatic && LaunchOptions.Probe == null) Decide();
    }

    /// <summary>
    /// Baja de uno en uno mientras lleguen tarde: la gráfica puede no notar nada hasta el último. Si ni el
    /// más bajo lo mejora, no era cosa del dibujo: se devuelve lo quitado y no se toca más en esta partida.
    /// </summary>
    private void Decide()
    {
        if (Late <= TooMany) { _before = -1; return; }
        _everLate = true;
        if (_useless) return;
        if (_level < All.Length - 1)
        {
            if (_before < 0) (_before, _from) = (Late, _level);
            _level++;
            GD.Print($"Quality: {Late:P0} de frames tarde, baja a {Current.Name}");
        }
        else if (_before >= 0 && Late > _before * Helped)
        {
            (_level, _useless, _before) = (_from, true, -1);
            GD.Print($"Quality: bajar no ayuda, vuelve a {Current.Name}");
        }
        else return;
        _best = _level;
        _wait = Settle;
        Apply();
    }
}
