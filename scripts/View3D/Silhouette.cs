using Godot;
using System.Collections.Generic;

/// <summary>
/// El dibujo de alguien de pie en la pantalla. El ratón señala el sitio del mapa que hay debajo a la altura de las
/// armas; pero quien apunta a la cabeza o a los pies de alguien lo señala a él, y ese sitio queda por detrás o por
/// delante. De lado a lado, el tiro pasaría de largo. Sobre la silueta vale el punto en que el rayo del ratón pasa más
/// cerca del eje del cuerpo.
/// No es una ayuda: fuera de la silueta no cambia nada, y el desvío a un lado se queda como está.
/// </summary>
/// <param name="Size">1 es una persona.</param>
/// <param name="Clarity">De 0 a 1, cuánto se distingue.</param>
public readonly record struct Silhouette(Vector2 Place, float Size, float Clarity)
{
    /// <summary>Media anchura, y desde dónde hasta dónde llega contando que el cuerpo tiene fondo. En píxeles.</summary>
    public const float Side = 21, Bottom = -22, Top = 96;
    /// <summary>En los bordes entra poco a poco, hacia dentro, para que cruzarlos no dé un salto.</summary>
    private const float SideEdge = 7, EndEdge = 16;
    /// <summary>A quien se ve a medias, en el humo o desapareciendo, no se le señala: diría dónde está.</summary>
    private const float Clear = 0.8f;

    /// <summary>A dónde se apunta con ese rayo.</summary>
    /// <param name="floor">Donde el rayo toca el suelo.</param>
    /// <param name="gun">Por donde pasa a la altura de las armas: lo que vale si no hay nadie.</param>
    /// <param name="people">De atrás adelante, como se tapan en la pantalla.</param>
    public static Vector2 Aim(Vector2 floor, Vector2 gun, List<Silhouette> people)
    {
        Vector2 slope = (gun - floor) / Space3D.GunHeight, point = gun;
        foreach (Silhouette s in people)
        {
            float height = (s.Place - floor).Dot(slope) / slope.LengthSquared();
            Vector2 near = floor + slope * height;
            float share = s.Share(near.DistanceTo(s.Place), height);
            if (share > 0) point = point.Lerp(near, share);
        }
        return point;
    }

    private float Share(float side, float height)
    {
        if (Clarity <= Clear || side >= Side * Size || height <= Bottom * Size || height >= Top * Size) return 0;
        return (1 - Mathf.SmoothStep(Side - SideEdge, Side, side / Size)) * Mathf.SmoothStep(Bottom, Bottom + EndEdge, height / Size) * (1 - Mathf.SmoothStep(Top - EndEdge, Top, height / Size))
            * Mathf.SmoothStep(Clear, 1, Clarity);
    }
}
