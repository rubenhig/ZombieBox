using Godot;
using System.Collections.Generic;

/// <summary>
/// Hacia dónde sale empujado quien cae: lo dicen los impactos y las explosiones que se acaban de ver ahí. Si no se
/// ha visto ninguno, cae en el sitio. No pregunta nada a nadie: con esto no se puede saber de dónde vino un tiro
/// que no se vio. En píxeles y segundos.
/// </summary>
public class Pushes
{
    /// <summary>Lo que tarda en confirmarse una baja propia con mala conexión, y algo más.</summary>
    private const double Memory = 0.6;
    private const float Near = 75, Bullet = 34, Extra = 11, MostExtra = 50, Blown = 135;

    private readonly record struct Blow(Vector2 At, Vector2 Way, float Reach, double When);
    private readonly List<Blow> _blows = new();

    public void Hit(Vector2 at, Vector2 way, double now)
    {
        Forget(now);
        if (way != Vector2.Zero) _blows.Add(new(at, way.Normalized(), 0, now));
    }

    public void Blast(Vector2 at, float radius, double now)
    {
        Forget(now);
        _blows.Add(new(at, default, radius, now));
    }

    private void Forget(double now) => _blows.RemoveAll(b => now - b.When > Memory);
    public void Clear() => _blows.Clear();

    /// <param name="weapon">Con qué lo han eliminado, si se sabe.</param>
    public Vector2 For(Vector2 body, double now, WeaponData weapon = null)
    {
        Forget(now);
        Vector2 way = Vector2.Zero;
        int bullets = 0;
        float blown = 0;
        double last = double.MinValue;
        foreach (Blow b in _blows)
        {
            if (b.Reach > 0)
            {
                float far = b.At.DistanceTo(body);
                if (far > b.Reach) continue;
                // Encima de la explosión no hay hacia dónde: da igual, pero tiene que salir.
                Vector2 away = far < 4 ? Vector2.Down : (body - b.At) / far;
                float strength = Blown * (1 - 0.5f * far / b.Reach);
                if (strength > blown) (blown, way) = (strength, away);
            }
            else if (blown == 0 && b.At.DistanceTo(body) < Near)
            {
                // Solo la última andanada: lo que le dio antes ya no lo empuja.
                if (b.When - last > 0.12) (bullets, way) = (0, Vector2.Zero);
                (bullets, last) = (bullets + 1, b.When);
                way += b.Way;
            }
        }
        if (blown > 0) return way * blown;
        if (bullets == 0 || way.IsZeroApprox()) return Vector2.Zero;
        float heavy = weapon == null ? 1 : weapon.Pellets > 1 ? 1.7f : weapon.Damage >= 70 ? 1.9f : weapon.Damage <= 15 ? 0.85f : 1;
        return way.Normalized() * (Bullet * heavy + Mathf.Min(MostExtra, Extra * (bullets - 1)));
    }
}
