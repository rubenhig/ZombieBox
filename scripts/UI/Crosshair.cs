using Godot;

/// <summary>
/// Mirilla: su abertura es la dispersión real del arma a la distancia del ratón. Así se ve
/// que correr hace fallar y cuánto falta para apuntar bien al pararse. Que se ha dado a alguien lo dice HitMarks.
/// </summary>
public partial class Crosshair : Control
{
    private float _gap = 10;

    public Player Player { get; set; }
    /// <summary>Al grabar a un bot, que no tiene ratón: dónde se dibuja, en píxeles de la pantalla.</summary>
    public static Vector2? Fixed { get; set; }

    /// <summary>Dónde está, en las coordenadas de ese control.</summary>
    public static Vector2 Center(Control of) => Fixed ?? View3D.Current?.Mouse ?? of.GetLocalMousePosition();

    public override void _Process(double delta)
    {
        if (Player is { } p && IsInstanceValid(p))
        {
            float distance = View3D.Current?.Cursor().DistanceTo(p.Position) * GameSettings.Current.CameraZoom * PlayerCamera.Current?.Zoom ?? p.GetGlobalTransformWithCanvas().Origin.DistanceTo(GetViewport().GetMousePosition());
            _gap = 7 + distance * Mathf.Tan(Mathf.DegToRad(p.Weapons.Spread));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Center(this);
        foreach (var (color, width, extra) in new[] { (new Color(0, 0, 0, 0.7f), 6f, 1.5f), (Colors.White, 3f, 0f) })
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(i * Mathf.Pi / 2);
                DrawLine(center + d * (_gap - extra), center + d * (_gap + 11 + extra), color, width);
            }
            DrawCircle(center, width / 2 + 0.5f, color);
        }
    }
}
