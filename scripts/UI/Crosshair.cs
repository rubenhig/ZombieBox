using Godot;

/// <summary>
/// Mirilla: su abertura es la dispersión real del arma a la distancia del ratón. Así se ve
/// que correr hace fallar. También avisa cuando un disparo propio da a alguien.
/// </summary>
public partial class Crosshair : Control
{
    private float _gap = 10, _hit;

    public Player Player { get; set; }
    /// <summary>Al grabar a un bot, que no tiene ratón: dónde se dibuja, en píxeles de la pantalla.</summary>
    public static Vector2? Fixed { get; set; }

    public void Hit() => _hit = 1;

    public override void _Process(double delta)
    {
        _hit = Mathf.MoveToward(_hit, 0, (float)delta * 5);
        if (Player is { } p && IsInstanceValid(p))
        {
            WeaponData weapon = p.Weapons.Current;
            float moving = Mathf.Min(1, p.Velocity.Length() / GameSettings.Current.PlayerSpeed);
            float degrees = weapon.SpreadDegrees + weapon.MovingSpreadDegrees * moving;
            float distance = View3D.Current?.Cursor().DistanceTo(p.Position) ?? p.GetGlobalTransformWithCanvas().Origin.DistanceTo(GetViewport().GetMousePosition());
            _gap = Mathf.Lerp(_gap, 7 + distance * Mathf.Tan(Mathf.DegToRad(degrees)), 1 - Mathf.Exp(-18 * (float)delta));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Fixed ?? GetLocalMousePosition();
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
        for (int i = 0; i < 4; i++)
        {
            Vector2 d = Vector2.FromAngle(Mathf.Pi / 4 + i * Mathf.Pi / 2);
            DrawLine(center + d * 9, center + d * 21, new Color(Ui.Danger, _hit), 4);
        }
    }
}
