using Godot;

/// <summary>
/// Cuánto se esmera la vista 3D. El 3D se dibuja como mucho a 1080 líneas, también en pantallas con
/// muchas más: el texto va aparte y sale nítido. Si los frames llegan tarde por culpa de la tarjeta gráfica,
/// baja un punto. No vuelve a subir hasta otra partida, para no estar cambiando. Si el retraso es del
/// procesador no toca nada: se perdería imagen sin ganar fluidez.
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
    private const float Heavy = 13; // milisegundos de gráfica: con más, no llega a los 60 fps con holgura

    public View3D View { get; set; }
    public Level Current => All[_level];
    /// <summary>De 0 a 1, qué parte de los últimos frames ha llegado tarde.</summary>
    public float Late { get; private set; }

    private static int _level; // dura lo que el juego abierto
    private static int _best; // por encima de aquí ya se ha probado a volver y no llega
    private double _last, _since, _wait = Settle;
    private int _frames, _late, _heavy, _measured, _from;
    private float _before = -1;
    private static bool _everLate; // en esta partida, o en la última si no ha empezado otra
    private bool _useless, _rose;

    public static bool Automatic => PlayerSettings.Quality < 0 && LaunchOptions.Quality == null;

    public override void _Ready()
    {
        GetTree().Root.SizeChanged += Apply;
        View.Session.GameState.StateChanged += state => { if ((GameState)state == GameState.Playing) Restart(); };
        Choose();
    }

    /// <summary>La que diga el jugador. Si es automática, sigue donde estaba.</summary>
    public void Choose()
    {
        if (!Automatic) _level = Mathf.Clamp(LaunchOptions.Quality ?? PlayerSettings.Quality, 0, All.Length - 1);
        (_useless, _before, _wait, _rose) = (false, -1, Settle, false);
        View.MeasureAgain();
        Apply();
    }

    public override void _ExitTree() => GetTree().Root.SizeChanged -= Apply;

    /// <summary>Hay mapa nuevo: los primeros segundos no cuentan.</summary>
    public void Rest() => _wait = Settle;

    /// <summary>Empieza otra partida: si la anterior fue bien, prueba un punto más.</summary>
    private void Restart()
    {
        _rose = Automatic && !_everLate && _level > _best;
        if (_rose) _level--;
        if (_rose) GD.Print($"Quality: la partida anterior fue bien, sube a {Current.Name}");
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
        if ((_wait -= took) > 0) { Clear(); return; }
        _frames++;
        float gpu = View.GpuMilliseconds;
        if (gpu > 0) _measured++;
        if (gpu > Heavy) _heavy++;
        if (took > LateSeconds) _late++;
        if ((_since += took) < Watch) return;
        Late = (float)_late / _frames;
        // Hay controladores que no dicen lo que tarda la gráfica: entonces solo queda probar.
        bool known = _measured > _frames / 2, heavy = _heavy > _frames * TooMany;
        Clear();
        if (Automatic && LaunchOptions.Probe == null) Decide(known, heavy);
    }

    private void Clear() => (_since, _frames, _late, _heavy, _measured) = (0, 0, 0, 0, 0);

    /// <summary>
    /// Baja de uno en uno mientras lleguen tarde: la gráfica puede no notar nada hasta el último. Si no se sabe
    /// lo que tarda la gráfica y ni el más bajo lo mejora, no era cosa del dibujo: se devuelve lo quitado y no
    /// se toca más en esta partida.
    /// </summary>
    private void Decide(bool known, bool heavy)
    {
        if (Late <= TooMany || known && !heavy) { _before = -1; return; }
        _everLate = true;
        if (_useless) return;
        if (_level < All.Length - 1)
        {
            if (_before < 0) (_before, _from) = (Late, _level);
            _level++;
            if (_rose) _best = _level; // se ha vuelto a probar y no llega: no se insiste
            _rose = false;
            GD.Print($"Quality: {Late:P0} de frames tarde, baja a {Current.Name}");
        }
        else if (!known && _before >= 0 && Late > _before * Helped)
        {
            (_level, _useless, _before) = (_from, true, -1);
            GD.Print($"Quality: bajar no ayuda, vuelve a {Current.Name}");
        }
        else return;
        _wait = Settle;
        Apply();
    }
}
