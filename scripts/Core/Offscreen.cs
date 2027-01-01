using Godot;

/// <summary>
/// Dibuja cada frame sin enseñarlo en la ventana. Con el monitor apagado, la tarjeta gráfica deja
/// enseñar una imagen por segundo y el juego entero va a ese ritmo: las capturas salían mal.
/// Lo usan las pruebas con ventana, y --offscreen.
/// </summary>
public partial class Offscreen : Node
{
    private const double ReportSeconds = 5;
    /// <summary>
    /// Sin dibujar hasta la próxima imagen. Cuando dibuja el procesador, a un frame por segundo, la partida
    /// iría a cámara lenta: así corre a su ritmo y solo se dibuja lo que se guarda.
    /// </summary>
    public static bool Idle { get; set; }
    private double _elapsed, _gpu;
    private int _frames;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = int.MinValue; // lo primero: el frame anterior ya está entero. Al final faltarían las posiciones, que Godot reparte después
        RenderingServer.RenderLoopEnabled = false;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        if (Engine.MaxFps == 0) Engine.MaxFps = 60; // nada más lo frena
    }

    public override void _Process(double delta)
    {
        if (Idle) return;
        RenderingServer.ForceDraw(false, delta);
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid());
        _frames++;
        _elapsed += delta;
        if (_elapsed < ReportSeconds) return;
        GD.Print($"OFFSCREEN {_frames / _elapsed:0} fps, {_gpu / _frames:0.0} ms de gráfica");
        _elapsed = _gpu = _frames = 0;
    }
}
