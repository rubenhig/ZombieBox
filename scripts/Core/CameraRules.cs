using Godot;
using System;

/// <summary>Qué hace la cámara de quien juega.</summary>
public enum CameraMode { Fixed, Follow, Manual }

/// <summary>Cuánto se puede acercar y mover la cámara. Cuentas sin pantalla, para probarlas.</summary>
public static class CameraRules
{
    /// <summary>La vista normal es la más lejana. Con esto entran 1200 píxeles del mapa a lo ancho: más cerca no se ve venir a nadie.</summary>
    public const float MaxZoom = 1.6f;
    /// <summary>Lo que acerca un paso de rueda entero.</summary>
    private const float ZoomStep = 1.15f;
    private const float ZoomSeconds = 0.07f;

    /// <param name="turn">Cuánto ha girado la rueda. En un Mac, un aviso puede traer de golpe muchos pasos.</param>
    public static float Zoomed(float zoom, float turn) => Mathf.Clamp(zoom * Mathf.Pow(ZoomStep, Mathf.Clamp(turn, -1, 1)), 1, MaxZoom);

    /// <summary>Se acerca poco a poco al zoom pedido, igual a cualquier ritmo de imágenes.</summary>
    public static float Ease(float from, float to, float delta) =>
        Mathf.Abs(from / to - 1) < 0.0005f ? to : from * Mathf.Pow(to / from, 1 - Mathf.Exp(-delta / ZoomSeconds));

    // --- Adelantarse ---

    /// <summary>
    /// Lo más que se adelanta la cámara, en partes de media pantalla: 432 píxeles del mapa a los lados y 243 arriba y
    /// abajo. Es el mismo para todas las formas de moverla, así que ninguna enseña más que otra. Con más, el personaje
    /// quedaría bajo lo escrito en pantalla (ver View3D.StepAside).
    /// </summary>
    public const float Reach = 0.45f;
    public static Vector2 MaxLead(float zoom) => ViewFrame.Size / 2 * Reach / zoom;
    public static Vector2 Limit(Vector2 lead, float zoom) => lead.Clamp(-MaxLead(zoom), MaxLead(zoom));

    /// <summary>Con el cursor a menos de esto del personaje, en píxeles de la pantalla, la cámara no se mueve: es pelear de cerca.</summary>
    public const float Calm = 200;
    /// <summary>Más de 1: cerca de la zona en calma se mueve poco, y lo demás al acercarse al borde.</summary>
    private const float Curve = 1.5f;

    /// <summary>
    /// Cuánto se adelanta hacia el cursor. Sale de su sitio en la pantalla y no en el mapa, así que mover la cámara no
    /// cambia la cuenta y no se persigue a sí misma. Va en la dirección en que se apunta: en el borde, del todo.
    /// </summary>
    /// <param name="home">Dónde queda el personaje en la pantalla sin adelantarse: la cámara inclinada lo deja algo arriba.</param>
    public static Vector2 Follow(Vector2 mouse, Vector2 home, float zoom)
    {
        Vector2 cursor = mouse - home, most = MaxLead(zoom);
        float length = cursor.Length();
        if (length <= Calm) return Vector2.Zero;
        Vector2 way = cursor / length;
        // Lo que hay hasta el borde de la pantalla en esa dirección. Pegado a él, no de golpe.
        float border = Mathf.Min(Until(way.X, home.X, ViewFrame.Size.X), Until(way.Y, home.Y, ViewFrame.Size.Y));
        float share = Mathf.Clamp((length - Calm) / Mathf.Max(border - Calm, Calm), 0, 1);
        return way * Mathf.Min(most.X / Mathf.Abs(way.X), most.Y / Mathf.Abs(way.Y)) * Mathf.Pow(share, Curve);
    }
    private static float Until(float way, float from, float size) => way == 0 ? float.MaxValue : (way > 0 ? size - from : from) / Mathf.Abs(way);

    /// <summary>
    /// Lo que apuntar con el arma añade a lo que ya se adelantaba la cámara. Con el cursor al lado del personaje, nada;
    /// a media pantalla de alto, lo que falte hasta el alcance del arma: con cualquier cámara se ve igual de lejos, y la
    /// que ya iba adelantada se mueve menos al empezar. Va en la dirección del tiro, así que no lo desvía.
    /// </summary>
    /// <param name="cursor">Del personaje al cursor, en el mapa y sin contar lo adelantado: no se persigue a sí misma.</param>
    /// <param name="lead">Lo que ya se adelanta.</param>
    /// <param name="reach">Cuánto, como mucho: depende del arma (WeaponData.AimReach).</param>
    public static Vector2 Aimed(Vector2 cursor, Vector2 lead, float reach, float zoom)
    {
        Vector2 way = cursor.Normalized(), most = Most(reach, zoom);
        float full = Mathf.Min(1, cursor.Length() * zoom / (ViewFrame.Size.Y / 2)) * reach / zoom, add = Mathf.Clamp(full - lead.Dot(way), 0, full);
        for (int axis = 0; axis < 2; axis++) // al llegar al tope se acorta, sin torcerse
            if (way[axis] != 0) add = Mathf.Min(add, Mathf.Max(0, (most[axis] * Mathf.Sign(way[axis]) - lead[axis]) / way[axis]));
        return way * add;
    }

    /// <summary>El tope apuntando: el de siempre o, si es mayor, el alcance del arma.</summary>
    public static Vector2 Most(float reach, float zoom) => MaxLead(zoom).Max(Vector2.One * reach / zoom);

    /// <summary>A esta distancia del borde de la pantalla, el ratón empuja la cámara.</summary>
    public const float EdgeSize = 6;

    /// <summary>Hacia dónde empuja el ratón, o cero. En una esquina, hacia los dos lados.</summary>
    public static Vector2 Edge(Vector2 mouse, Vector2 screen) => new(Side(mouse.X, screen.X), Side(mouse.Y, screen.Y));
    private static float Side(float at, float size) => at <= EdgeSize ? -1 : at >= size - EdgeSize ? 1 : 0;

    /// <summary>
    /// Empuja la cámara manual. Contra el borde del mapa no acumula: al separarse de él no aparece desplazada. Y si el
    /// borde ya la tenía apartada del personaje, sigue desde donde está y no desde donde estaría.
    /// </summary>
    /// <param name="step">Cuánto, en píxeles del mapa.</param>
    /// <param name="shift">Lo que se aparta de verdad la vista del personaje al pedirle ese adelanto.</param>
    public static Vector2 Push(Vector2 lead, Vector2 step, float zoom, Func<Vector2, Vector2> shift)
    {
        lead = Limit(lead, zoom);
        Vector2 now = shift(lead), most = MaxLead(zoom);
        for (int axis = 0; axis < 2; axis++)
        {
            if (step[axis] == 0) continue;
            float from = step[axis] > 0 ? Mathf.Max(lead[axis], now[axis]) : Mathf.Min(lead[axis], now[axis]);
            Vector2 next = lead;
            next[axis] = Mathf.Clamp(from + step[axis], -most[axis], most[axis]);
            if ((shift(next)[axis] - now[axis]) * step[axis] > 0) lead = next;
        }
        return lead;
    }

    /// <summary>Un muelle que no rebota, igual a cualquier ritmo de imágenes.</summary>
    /// <param name="seconds">Lo que tarda, más o menos, en recorrer dos tercios.</param>
    public static Vector2 Approach(Vector2 from, Vector2 to, ref Vector2 speed, float seconds, float delta)
    {
        if (from.DistanceTo(to) < 0.05f && speed.Length() < 1) { speed = Vector2.Zero; return to; }
        float omega = 2 / seconds, left = Mathf.Exp(-omega * delta);
        Vector2 gap = from - to, push = (speed + omega * gap) * delta;
        speed = (speed - omega * push) * left;
        return to + (gap + push) * left;
    }
}
