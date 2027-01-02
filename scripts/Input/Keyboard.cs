using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>El teclado físico: qué teclas hay en cada fila y qué pone en ellas. No sabe nada del juego.</summary>
public static class Keyboard
{
    private static readonly Key[] Numbers = { Key.Quoteleft, Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0, Key.Minus, Key.Equal };
    private static readonly Key[] Top = { Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P, Key.Bracketleft, Key.Bracketright };
    private static readonly Key[] Home = { Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L, Key.Semicolon, Key.Apostrophe };
    private static readonly Key[] Bottom = { Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M, Key.Comma, Key.Period, Key.Slash };

    // Las dos formas que hay: la europea tiene una tecla más junto a la Z, y otra en distinta fila.
    private static readonly Key[][] European = { Numbers, Top, Home.Append(Key.Backslash).ToArray(), Bottom.Prepend(Key.Section).ToArray() };
    private static readonly Key[][] American = { Numbers, Top.Append(Key.Backslash).ToArray(), Home, Bottom };

    /// <summary>El sistema no dice la forma, pero solo el teclado americano tiene una \ en esa tecla.</summary>
    public static bool IsEuropean { get; set; } = LabelKey(Key.Backslash) != Key.Backslash;

    /// <summary>Las filas de números y letras, de arriba abajo, con los signos de los extremos.</summary>
    public static Key[][] Rows => IsEuropean ? European : American;

    /// <summary>Fila y columna de una tecla, o null si no es de esas filas.</summary>
    public static (int Row, int Column)? Find(Key key)
    {
        for (int row = 0; row < Rows.Length; row++)
            if (Array.IndexOf(Rows[row], key) is >= 0 and var column) return (row, column);
        return null;
    }

    private static readonly Dictionary<Key, string> Names = new()
    {
        [Key.Space] = "Espacio", [Key.Enter] = "Intro", [Key.Backspace] = "Borrar", [Key.Capslock] = "Bloq Mayús", [Key.Delete] = "Supr", [Key.Insert] = "Insert",
        [Key.Home] = "Inicio", [Key.End] = "Fin", [Key.Pageup] = "Re Pág", [Key.Pagedown] = "Av Pág", [Key.Menu] = "Menú", [Key.Meta] = "Windows",
        [Key.Up] = "↑", [Key.Down] = "↓", [Key.Left] = "←", [Key.Right] = "→",
    };
    /// <summary>En un teclado español Godot no sabe decir las de las tildes y confunde la del ¡.</summary>
    private static readonly Dictionary<Key, string> Spanish = new() { [Key.Bracketleft] = "`", [Key.Apostrophe] = "´", [Key.Equal] = "¡" };

    /// <summary>Lo que escribe esa tecla con la distribución del jugador, o ella misma si no se sabe.</summary>
    private static Key LabelKey(Key physical)
    {
        if (HasNoScreen) return physical;
        Key label = DisplayServer.KeyboardGetLabelFromPhysical(physical);
        // En Linux, Godot da para la coma lo que pone en la del teclado numérico.
        return label is Key.None or Unwritable || physical == Key.Comma && label == Key.Period ? physical : label;
    }
    private const Key Unwritable = (Key)0xFFFD;
    private static bool HasNoScreen => DisplayServer.GetName() == "headless";

    private static readonly Dictionary<Key, string> Known = new();
    /// <summary>Por si ha cambiado de teclado. Al entrar en una partida y en los ajustes.</summary>
    public static void Forget() => Known.Clear();

    /// <summary>Lo que pone en esa tecla en el teclado de quien juega: en uno español, la de la derecha de la L es la Ñ.</summary>
    /// <remarks>Se guarda: preguntárselo al sistema tarda, y el HUD lo enseña en cada frame.</remarks>
    public static string Label(Key physical) => Known.TryGetValue(physical, out string label) ? label : Known[physical] = Ask(physical);

    private static string Ask(Key physical)
    {
        if (Names.TryGetValue(physical, out string name)) return name;
        if (physical >= Key.Special) return OS.GetKeycodeString(physical);
        bool isSpanish = LabelKey(Key.Semicolon) == (Key)'Ñ' && LabelKey(Key.Backslash) == (Key)'Ç';
        if (isSpanish && Spanish.TryGetValue(physical, out string sign)) return sign;
        return char.ConvertFromUtf32((int)LabelKey(physical)).ToUpperInvariant();
    }
}
