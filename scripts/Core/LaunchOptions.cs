using Godot;
using System;

/// <summary>Argumentos de arranque: todo lo que va detrás de "--".</summary>
public static class LaunchOptions
{
    private static readonly string[] Args = OS.GetCmdlineUserArgs();

    private static System.Collections.Generic.Dictionary<string, string> _overrides = new();
    /// <summary>Valores que mandan sobre los de arranque: los pone la sala que encarga una partida, o la práctica con bots.</summary>
    public static void Override(System.Collections.Generic.Dictionary<string, string> values) => _overrides = values;

    public static bool Server => Has("--server");
    /// <summary>Servidor de partidas para las salas, con este nombre (ver GameHost y tools/host.sh).</summary>
    public static string Host => Value("--host");
    /// <summary>Dónde está el backend, por ejemplo http://127.0.0.1:7350.</summary>
    public static string Backend => Value("--backend");
    /// <summary>La dirección con la que los jugadores llegan a este servidor.</summary>
    public static string PublicAddress => Value("--public-address") ?? "127.0.0.1";
    /// <summary>Dónde está la web, para probar el aviso de versión nueva.</summary>
    public static string Web => Value("--web");
    public static bool SinglePlayer => Has("--single-player");
    /// <summary>Práctica sin conexión: no cuenta para las estadísticas ni los logros.</summary>
    public static bool Practice => Value("--practice") != null;
    /// <summary>Se conecta sin pasar por el menú: --connect 127.0.0.1 (o --client-test).</summary>
    public static string Connect => Value("--connect") ?? (Has("--client-test") ? "127.0.0.1" : null);
    public static int Port => int.TryParse(Value("--port"), out int port) ? port : 7777;
    public static bool Bot => Has("--bot");
    /// <summary>Zombis de mentira al medir la vista 3D (ver Film).</summary>
    public static int Crowd => Whole("--crowd") ?? 0;
    /// <summary>Nubes de humo que se mantienen alrededor de quien mira, para medirlas (ver Film).</summary>
    public static int Clouds => Whole("--clouds") ?? 0;
    /// <summary>Por equipos, cada uno con su color, para comparar (ver TeamLook.Suits).</summary>
    public static bool OwnSuits => Has("--own-suits");
    /// <summary>Dibuja la partida en 3D con la cámara inclinada. Solo cambia lo que se ve (ver View3D).</summary>
    /// <remarks>Es la de siempre (application/config/view3d, en project.godot). Con --view2d, la de antes.</remarks>
    public static bool View3D => Has("--view3d") || !Has("--view2d") && Godot.ProjectSettings.GetSetting("application/config/view3d").AsBool();
    /// <summary>Calidad fija de la vista 3D, de 0, la mejor, a 3 (ver Quality).</summary>
    public static int? Quality => Whole("--quality");
    /// <summary>Prueba "film": vídeo que se graba, y cada cuántos segundos se guarda una imagen (ver Film).</summary>
    public static string Video => Value("--video");
    public static double PictureEvery => Number("--picture-every");
    /// <summary>Con cada imagen en 3D, la misma en 2D.</summary>
    public static bool Pair => Has("--pair");
    /// <summary>Servidor: rellena con bots hasta que haya tantos jugadores.</summary>
    public static int Bots => Math.Min(Whole("--bots") ?? 0, NetworkSystem.MaxPlayers);
    /// <summary>El bot camina siempre contra el jugador más cercano, para medir los choques.</summary>
    public static bool BotPush => Has("--bot-push");
    /// <summary>Arma principal de los bots de este proceso, por el nombre de su recurso: --main rifle. Sin ella, variadas.</summary>
    public static string Main => Value("--main");
    /// <summary>Servidor: usos de cada aparato en cualquier modo, para probarlos.</summary>
    public static int? Gadgets => Whole("--gadgets");
    /// <summary>Cliente tramposo: no dice qué lleva hasta que lo pide la prueba, a ver si así recupera lo gastado.</summary>
    public static bool LateChoices => Has("--late-choices");
    public static bool BotPeaceful => Has("--bot-peaceful");
    /// <summary>Modo del servidor: deathmatch, last-standing o zombies. Sin él, se sortea en cada partida.</summary>
    public static string Mode => Value("--mode");
    /// <summary>Mapa: warehouse, patio o corridors. Sin él, se sortea; con --mode, el almacén.</summary>
    public static string Map => Value("--map");
    /// <summary>Segundos que se ven los resultados antes del siguiente sorteo.</summary>
    public static int ResultsSeconds => Whole("--results-seconds") ?? 15;
    // Para partidas de prueba más cortas.
    public static int? KillLimit => Whole("--kill-limit");
    /// <summary>Último en pie: rondas para ganar y segundos que tarda la caja en cerrarse.</summary>
    public static int? Rounds => Whole("--rounds");
    /// <summary>Carta fija para todas las rondas, para probarla (ver RoundCard).</summary>
    public static string Card => Value("--card");
    /// <summary>Oleada por la que se empieza, para probar las difíciles.</summary>
    public static int Wave => Math.Max(1, Whole("--wave") ?? 1);
    /// <summary>Evento o tema fijo para todas las oleadas, para probarlo (ver WaveEvent y WaveTheme).</summary>
    public static string Event => Value("--event");
    /// <summary>Puntos con los que se empieza en Zombies.</summary>
    public static int Points => Whole("--points") ?? 0;
    public static int? RoundSeconds => Whole("--round-seconds");
    public static int? MatchSeconds => Whole("--match-seconds");
    public static int? MinPlayers => Whole("--min-players");
    public static int? MaxPlayers => Whole("--max-players");
    public static string PlayerName => Value("--name");
    /// <summary>Servidor: permite cambiar valores en directo con el panel (F2).</summary>
    public static bool Tuning => Has("--tuning");
    /// <summary>Carpeta de tuning.json y playtests/. Por defecto, la del proyecto.</summary>
    public static string PlaytestDir => Value("--playtest-dir") ?? Godot.ProjectSettings.GlobalizePath("res://");
    /// <summary>Servidor: escribe un resumen de cada partida en playtests/.</summary>
    public static bool MatchLog => Has("--match-log");
    /// <summary>Partida sin enemigos ni daño, para medir la red.</summary>
    public static bool Sandbox => Has("--sandbox");
    // Mala red simulada: latencia de ida y vuelta, variación (ms) y pérdida (0 a 1).
    public static double SimRttMs { get; } = Number("--sim-rtt");
    public static double SimJitterMs { get; } = Number("--sim-jitter");
    public static double SimLoss { get; } = Number("--sim-loss");
    /// <summary>Límite de rebobinado en ticks, para comparar valores.</summary>
    public static int? MaxRewind => Whole("--max-rewind");
    /// <summary>Servidor, para comparar: rebobina con el retraso que declare cada cliente, sin acotarlo (ver ViewDelay).</summary>
    public static bool TrustDelay => Has("--trust-delay");
    /// <summary>
    /// Cliente tramposo, para probar que mentir con el retraso no sirve: max declara siempre el máximo, random uno
    /// distinto en cada disparo y best, en cada disparo, el que hace que su bala dé (ver NetcodeSystem.Cheat).
    /// Solo se compila para el editor: las versiones que se reparten no lo llevan.
    /// </summary>
#if DEBUG
    public static string CheatDelay => Value("--cheat-delay");
#else
    public static string CheatDelay => null;
#endif
    public static double Seconds => Number("--seconds");
    /// <summary>Prueba de integración que debe ejecutar este proceso (ver tools/integration.sh).</summary>
    public static string Probe => Value("--probe");
    /// <summary>Dibuja sin enseñarlo, para que el monitor apagado no lo frene (ver Offscreen). Las pruebas con ventana, siempre.</summary>
    public static bool Offscreen => Has("--offscreen") || Probe != null;

    /// <summary>Se hace pasar por otra versión, para probar que el servidor la rechaza.</summary>
    public static string FakeVersion => Value("--fake-version");

    private static bool Has(string name) => Array.IndexOf(Args, name) >= 0;

    private static double Number(string name) =>
        double.TryParse(Value(name), System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static int? Whole(string name) => int.TryParse(Value(name), out int v) ? v : null;

    private static string Value(string name)
    {
        if (_overrides.TryGetValue(name, out string set)) return set;
        int i = Array.IndexOf(Args, name);
        return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
    }
}
