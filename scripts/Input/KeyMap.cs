using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una acción del juego que se hace con una tecla. Son teclas físicas, con los nombres del teclado americano.</summary>
/// <param name="Title">Qué hace, para la lista de Ajustes.</param>
/// <param name="Short">Lo mismo en una palabra, para escribirlo en la tecla.</param>
/// <param name="Mirrored">La de zurdos, si no es la misma.</param>
/// <param name="Near">Solo para las de la orilla: las que la sustituyen con la mano en la mitad derecha, la primera que esté libre.</param>
public record GameKey(string Action, string Title, string Short, Key Default, Key Mirrored = Key.None, params Key[] Near)
{
    /// <summary>Se desplaza con las demás: todas las de las filas de números y letras.</summary>
    public bool InBlock => Keyboard.Find(Default) != null;
}

/// <summary>
/// Qué tecla hace cada cosa. No cambia: moverlo o cambiar una tecla da otro. Así las reglas se prueban
/// sin pantalla y Ajustes puede enseñar cómo quedaría mientras se arrastra.
/// </summary>
public class KeyMap
{
    /// <summary>Todas las teclas del juego. Para añadir una basta con ponerla aquí. Esc y las F no se cambian y no están.</summary>
    public static readonly GameKey[] All =
    {
        new("move_up", "Arriba", "", Key.W, Key.I),
        new("move_left", "Izquierda", "", Key.A, Key.J),
        new("move_down", "Abajo", "", Key.S, Key.K),
        new("move_right", "Derecha", "", Key.D, Key.L),
        // A la derecha no vale Shift: mantener ocho segundos el derecho abre un aviso de Windows.
        new("aim", "Apuntar", "Apuntar", Key.Shift, Near: new[] { Key.Semicolon, Key.Apostrophe, Key.Slash }),
        // La misma para zurdos y con el bloque movido: cualquiera de los dos pulgares cae en ella.
        new("dash", "Impulso", "Impulso", Key.Space),
        new("reload", "Recargar", "Recargar", Key.R, Key.Y),
        new("interact", "Usar o reanimar", "Usar", Key.E, Key.U),
        new("gadget_1", "Primer aparato", "Aparato 1", Key.Q, Key.O),
        new("gadget_2", "Segundo aparato", "Aparato 2", Key.F, Key.H),
        // Está en el centro del espejo: para zurdos es la misma.
        new("mark", "Marcar para tu equipo", "Marcar", Key.T, Key.T),
        new(Center, "Centrar la cámara", "Centrar", Key.C, Key.M),
        new("weapon_1", "Primera arma", "Arma 1", Key.Key1, Key.Key9),
        new("weapon_2", "Segunda arma", "Arma 2", Key.Key2, Key.Key8),
        new("scoreboard", "Marcador", "Marcador", Key.Tab, Near: Key.Backspace),
    };

    /// <summary>Con la tecla de bajar en esta columna o más allá, la mano está en la mitad derecha.</summary>
    private const int RightHalf = 5;

    public static readonly KeyMap Default = Preset(false);
    /// <summary>Para la mano derecha: como en un espejo, para que al meñique le toque lo mismo que al de la izquierda.</summary>
    public static readonly KeyMap LeftHanded = Preset(true);

    private readonly Dictionary<string, Key> _keys;
    public bool IsMirrored { get; }
    /// <summary>Cuántas columnas a la derecha de su sitio está el bloque.</summary>
    public int Offset { get; }

    private KeyMap(Dictionary<string, Key> keys, bool mirrored, int offset) => (_keys, IsMirrored, Offset) = (keys, mirrored, offset);

    private static KeyMap Preset(bool mirrored)
    {
        var keys = All.ToDictionary(k => k.Action, k => mirrored && k.Mirrored != Key.None ? k.Mirrored : k.Default);
        PlaceEdges(keys, All.Where(k => k.Near.Length > 0).ToList());
        return new KeyMap(keys, mirrored, 0);
    }

    public Key this[string action] => _keys[action];
    public GameKey ActionOf(Key key) => All.FirstOrDefault(k => _keys[k.Action] == key);

    // --- Mover el bloque ---

    /// <summary>
    /// Mueve las teclas esas columnas, cada una en su fila, o las que quepan. Van todas las que estén en
    /// las filas de letras, también las cambiadas: así no se pisan nunca y se conserva la forma.
    /// La de marcar y la de centrar no ponen límite: llegaron después, y quien tenía el bloque en el extremo no debe notarlo.
    /// </summary>
    public KeyMap Moved(int columns)
    {
        // Las de la orilla se buscan sitio después, salvo que el jugador les haya puesto otra.
        List<GameKey> edges = All.Where(k => k.Near.Length > 0 && (_keys[k.Action] == k.Default || k.Near.Contains(_keys[k.Action]))).ToList();
        List<string> loose = edges.Select(k => k.Action).Append(Mark).Append(Center).ToList();
        var block = _keys.Where(k => !loose.Contains(k.Key) && Keyboard.Find(k.Value) != null).Select(k => (Action: k.Key, At: Keyboard.Find(k.Value).Value)).ToList();
        if (block.Count == 0) return this;
        columns = Math.Clamp(columns, -block.Min(k => k.At.Column), block.Min(k => Keyboard.Rows[k.At.Row].Length - 1 - k.At.Column));

        var keys = new Dictionary<string, Key>(_keys);
        foreach (var (action, at) in block) keys[action] = Keyboard.Rows[at.Row][at.Column + columns];
        keys[Mark] = MarkMoved(keys.Where(k => !loose.Contains(k.Key)).Select(k => k.Value).ToList(), columns);
        // La de centrar, la última: con las demás ya en su sitio.
        bool inRows = Keyboard.Find(this[Center]) != null;
        if (inRows) keys.Remove(Center);
        PlaceEdges(keys, edges);
        if (inRows) keys[Center] = CenterMoved(keys.Values, columns);
        return new KeyMap(keys, IsMirrored, Offset + columns);
    }

    private const string Mark = "mark";
    /// <summary>Devuelve la cámara manual al personaje.</summary>
    public const string Center = "center_camera";

    /// <summary>La de centrar, igual: con las demás o, si su tecla no existe o la ocupa otra, a la libre más cercana de su fila.</summary>
    private Key CenterMoved(ICollection<Key> others, int columns)
    {
        GameKey center = All.First(k => k.Action == Center);
        (int row, int column) = Keyboard.Find(IsMirrored ? center.Mirrored : center.Default).Value;
        static Key Nearest(int row, int column, ICollection<Key> taken) => Keyboard.Rows[row].Where(k => !taken.Contains(k)).MinBy(k => Math.Abs(Array.IndexOf(Keyboard.Rows[row], k) - column));
        // Si está donde le toca con este bloque, aunque sea apartada, vuelve a salir de su sitio; si la ha cambiado el jugador, de la suya.
        if (this[Center] == Nearest(row, column + Offset, _keys.Where(k => k.Key != Center).Select(k => k.Value).ToList())) return Nearest(row, column + Offset + columns, others);
        (row, column) = Keyboard.Find(this[Center]).Value;
        return Nearest(row, column + columns, others);
    }

    /// <summary>La de marcar va con las demás y, si se sale del teclado, a la libre de su fila más cercana a ese borde.</summary>
    /// <param name="others">Dónde quedan las demás.</param>
    private Key MarkMoved(List<Key> others, int columns)
    {
        if (Keyboard.Find(this[Mark]) is not { } at) return this[Mark];
        static Key Nearest(int row, int column, Func<Key, bool> free) => Keyboard.Rows[row].Where(free).MinBy(k => Math.Abs(Array.IndexOf(Keyboard.Rows[row], k) - column));
        // Si estaba apartada por falta de sitio, vuelve al suyo cuando lo hay.
        GameKey mark = All.First(k => k.Action == Mark);
        (int row, int column) = Keyboard.Find(IsMirrored ? mark.Mirrored : mark.Default).Value;
        if (at.Row == row && (column + Offset < 0 || column + Offset >= Keyboard.Rows[row].Length)) at = (row, column + Offset);
        return Nearest(at.Row, at.Column + columns, k => !others.Contains(k));
    }

    /// <summary>Pone las de la orilla en la primera tecla libre del lado en que está la mano.</summary>
    private static void PlaceEdges(Dictionary<string, Key> keys, List<GameKey> edges)
    {
        bool right = Keyboard.Find(keys["move_down"]) is { Column: >= RightHalf };
        foreach (GameKey k in edges) keys.Remove(k.Action);
        foreach (GameKey k in edges)
            keys[k.Action] = (right ? k.Near.Append(k.Default) : k.Near.Prepend(k.Default)).Concat(Keyboard.Rows.SelectMany(r => r)).First(key => !keys.ContainsValue(key));
    }

    // --- Cambiar una ---

    /// <summary>Esc y las teclas F son siempre para lo mismo, y la de Windows es del sistema.</summary>
    public static bool CanUse(Key key) => key is not (Key.None or Key.Unknown or Key.Escape or Key.Meta or Key.Print) && key is not (>= Key.F1 and <= Key.F35);

    /// <summary>Pone esa tecla a una acción. Si era de otra, se las cambian: nunca hay dos en la misma.</summary>
    /// <param name="other">Con quién se ha cambiado, o null.</param>
    public KeyMap With(string action, Key key, out GameKey other)
    {
        other = ActionOf(key);
        if (!CanUse(key) || other?.Action == action) { other = null; return this; }
        var keys = new Dictionary<string, Key>(_keys);
        if (other != null) keys[other.Action] = keys[action];
        keys[action] = key;
        return new KeyMap(keys, IsMirrored, Offset);
    }

    // --- Guardar ---

    private const string Section = "keys";

    /// <summary>Solo lo que se ha cambiado: si en otra versión cambian las teclas normales, a los demás les llegan.</summary>
    public void Save(ConfigFile file)
    {
        file.SetValue(Section, "mirrored", IsMirrored);
        file.SetValue(Section, "offset", Offset);
        KeyMap plain = (IsMirrored ? LeftHanded : Default).Moved(Offset);
        foreach (GameKey k in All) if (this[k.Action] != plain[k.Action]) file.SetValue(Section, k.Action, (long)this[k.Action]);
    }

    public static KeyMap Load(ConfigFile file)
    {
        bool mirrored = file.GetValue(Section, "mirrored", false).AsBool();
        int offset = file.GetValue(Section, "offset", 0).AsInt32();
        var map = new KeyMap((mirrored ? LeftHanded : Default).Moved(offset)._keys, mirrored, offset);
        foreach (GameKey k in All)
        {
            // Hasta la 0.5 esa tecla era la de caminar: quien la cambió conserva la suya.
            string saved = k.Action == "aim" && !file.HasSectionKey(Section, k.Action) ? "walk" : k.Action;
            if (file.HasSectionKey(Section, saved)) map = map.With(k.Action, (Key)file.GetValue(Section, saved).AsInt64(), out _);
        }
        return map;
    }

    // --- En el juego ---

    /// <summary>Deja en Godot estas teclas y los botones del ratón elegidos.</summary>
    public void Apply()
    {
        foreach (GameKey k in All)
        {
            if (!InputMap.HasAction(k.Action)) InputMap.AddAction(k.Action);
            Input.ActionRelease(k.Action); // si se estaba pulsando la antigua, se quedaría pulsada
            InputMap.ActionEraseEvents(k.Action);
            InputMap.ActionAddEvent(k.Action, new InputEventKey { PhysicalKeycode = this[k.Action] });
        }
        // La rueda no está aquí: un gesto suyo son muchos avisos (ver WheelGesture).
        if (!InputMap.HasAction(Shoot)) InputMap.AddAction(Shoot);
        InputMap.ActionEraseEvents(Shoot);
        InputMap.ActionAddEvent(Shoot, new InputEventMouseButton { ButtonIndex = ShootButton });
    }

    /// <summary>Acción del ratón, que no se cambia de sitio.</summary>
    public const string Shoot = "shoot";

    public static MouseButton ShootButton => PlayerSettings.SwapMouse ? MouseButton.Right : MouseButton.Left;
    public static MouseButton CancelButton => PlayerSettings.SwapMouse ? MouseButton.Left : MouseButton.Right;
    /// <summary>Cómo se llama en los textos el clic de disparar.</summary>
    public static string ShootClick => PlayerSettings.SwapMouse ? "Clic derecho" : "Clic";
    public static string CancelClick => PlayerSettings.SwapMouse ? "Clic izquierdo" : "Clic derecho";

    /// <summary>Lo que pone en la tecla de esa acción, para los textos.</summary>
    public static string Label(string action) => Keyboard.Label(PlayerSettings.Keys[action]);
    /// <summary>Igual, entre corchetes.</summary>
    public static string Hint(string action) => $"[{Label(action)}]";

    /// <summary>Las cuatro de moverse: "WASD".</summary>
    public static string MoveLabel
    {
        get
        {
            string[] labels = new[] { "move_up", "move_left", "move_down", "move_right" }.Select(Label).ToArray();
            return string.Join(labels.All(l => l.Length == 1) ? "" : " ", labels);
        }
    }
}
