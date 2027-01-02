using Godot;

/// <summary>
/// Mirilla: su abertura es la dispersión real del arma a la distancia del ratón. Así se ve
/// que correr hace fallar y cuánto falta para apuntar bien al pararse. También avisa cuando un
/// disparo propio da a alguien.
/// </summary>
public partial class Crosshair : Control
{
    private float _gap = 10, _hit, _kill;

    public Player Player { get; set; }
    /// <summary>Al grabar a un bot, que no tiene ratón: dónde se dibuja, en píxeles de la pantalla.</summary>
    public static Vector2? Fixed { get; set; }

    public void Hit() => _hit = 1;
    /// <summary>Ese disparo lo ha eliminado: la marca es roja, más grande y dura más.</summary>
    public void Kill() => (_hit, _kill) = (1, 1);

    public override void _Process(double delta)
    {
        _kill = Mathf.MoveToward(_kill, 0, (float)delta * 2);
        _hit = Mathf.Max(_kill, Mathf.MoveToward(_hit, 0, (float)delta * 5));
        if (Player is { } p && IsInstanceValid(p))
        {
            float distance = View3D.Current?.Cursor().DistanceTo(p.Position) * GameSettings.Current.CameraZoom * PlayerCamera.Current?.Zoom ?? p.GetGlobalTransformWithCanvas().Origin.DistanceTo(GetViewport().GetMousePosition());
            _gap = 7 + distance * Mathf.Tan(Mathf.DegToRad(p.Weapons.Spread));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Fixed ?? View3D.Current?.Mouse ?? GetLocalMousePosition();
        foreach (var (color, width, extra) in new[] { (new Color(0, 0, 0, 0.7f), 6f, 1.5f), (Colors.White, 3f, 0f) })
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(i * Mathf.Pi / 2);
                DrawLine(center + d * (_gap - extra), center + d * (_gap + 11 + extra), color, width);
            }
            DrawCircle(center, width / 2 + 0.5f, color);
        }
        if (_hit <= 0) return;
        // Entra algo abierta y se cierra. Con el canto oscuro, para que se lea también sobre el suelo claro.
        float from = (_kill > 0 ? 11 : 8) + 5 * _hit * _hit, far = from + (_kill > 0 ? 17 : 12);
        foreach (var (color, width, extra) in new[] { (Colors.Black, 7f, 1.5f), (_kill > 0 ? Ui.Danger : Colors.White, 3.5f, 0f) })
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(Mathf.Pi / 4 + i * Mathf.Pi / 2);
                DrawLine(center + d * (from - extra), center + d * (far + extra), new Color(color, _hit * (extra > 0 ? 0.6f : 1)), width);
            }
    }
}
