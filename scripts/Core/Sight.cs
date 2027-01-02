using Godot;

/// <summary>Unos ojos: dónde están, hacia dónde miran y hasta dónde ven, o 0 sin límite.</summary>
/// <param name="Ahead">Lo que su dueño lleva ya andado en su pantalla. Solo para los propios: a los demás los ve todos en el mismo tick.</param>
/// <param name="Blind">Cegados: solo ven lo que tienen al lado (ver BlindField).</param>
public readonly record struct Eyes(Vector2 Position, float Facing, float Range = 0, Vector2 Ahead = default, bool Blind = false)
{
    /// <summary>Los de una cámara: ven en redondo y no se mueven, así que tampoco se asoman.</summary>
    public bool IsCamera { get; init; }
    /// <summary>En pleno impulso: Ahead ya no es una suposición, sino donde va a estar, y cuenta también para las paredes.</summary>
    public bool Dashes { get; init; }

    /// <summary>Si lo tiene en la mitad hacia la que mira, se vea o no.</summary>
    public bool IsInFront(Vector2 target) => (target - Position).Dot(Vector2.FromAngle(Facing)) > 0;
}

/// <summary>
/// Qué puede saber alguien de lo que hay en un sitio, contando paredes, mirada, alcance y humo. Es la única
/// cuenta: la usan el servidor para decidir qué envía, los bots para ver y el cliente para dibujar y para
/// comprobar que no recibe de más. Lo que se añada a la vista se añade aquí.
/// </summary>
public class Sight
{
    public VisibilityMap Walls { get; set; } = new(System.Array.Empty<Rect2>());
    public SmokeField Smokes { get; } = new();
    public BlindField Blind { get; } = new();

    /// <summary>
    /// Lo que decide el servidor: si unos ojos ven algo ahí o están a punto. Con las paredes y la mirada se
    /// adelanta unos 150 ms en cualquier dirección. Con el humo no: quien está dentro asomaría siempre. Solo
    /// cuenta dónde estará el que mira cuando le llegue, que es lo que él ya ve en su pantalla.
    /// </summary>
    /// <param name="body">Lo que sobresale lo que hay en ese punto.</param>
    /// <param name="margin">Lo que puede moverse de lado quien mira.</param>
    public bool Knows(int tick, in Eyes eyes, Vector2 target, float body, float margin = VisibilityMap.PeekMargin) =>
        // En un mapa sin paredes no hay niebla. Las paredes, al final: son lo que más cuesta.
        // Cegado no se adelanta nada, ni lo que ya lleva andado: cuenta dónde está para el servidor.
        (!eyes.Blind || BlindField.Reaches(eyes.Position, target))
        && (eyes.IsCamera ? eyes.Position.DistanceTo(target) <= eyes.Range + VisibilityMap.PeekMargin : !Walls.HasWalls || Gaze.Reaches(eyes.Position, eyes.Facing, target, eyes.Range))
        && ((Smokes.IsClear(tick, eyes.Position, target) || eyes.Ahead != Vector2.Zero && Smokes.IsClear(tick, eyes.Position + eyes.Ahead, target))
            && Walls.CanSee(eyes.Position, target, eyes.IsCamera ? 0 : margin, body)
            || eyes.Dashes && IsOpen(tick, eyes.Position + eyes.Ahead, target, body));

    /// <summary>Con qué claridad se ve de verdad, de 0 a 1, sin adelantarse a nada. Para dibujar y para los bots.</summary>
    /// <param name="body">Lo que sobresale lo que hay en ese punto, o null para no contar las paredes.</param>
    public float Clarity(float tick, in Eyes eyes, Vector2 target, float? body)
    {
        float reach = eyes.IsCamera ? eyes.Position.DistanceTo(target) <= eyes.Range ? 1 : 0 : Walls.HasWalls ? Gaze.Clarity(eyes.Position, eyes.Facing, target, eyes.Range) : 1;
        float clarity = reach * Smokes.Clarity(tick, eyes.Position, target) * (eyes.Blind ? BlindField.Clarity(eyes.Position, target) : 1);
        return clarity > 0 && (body is not { } b || Walls.CanSee(eyes.Position, target, 0, b)) ? clarity : 0;
    }

    /// <summary>Si nada tapa ese sitio, se mire hacia donde se mire.</summary>
    public bool IsOpen(float tick, Vector2 from, Vector2 target, float body) => Walls.CanSee(from, target, 0, body) && Smokes.IsClear(tick, from, target);
    /// <summary>Lo mismo para unos ojos, que pueden estar cegados.</summary>
    public bool IsOpen(float tick, in Eyes eyes, Vector2 target, float body) => (!eyes.Blind || BlindField.Reaches(eyes.Position, target)) && IsOpen(tick, eyes.Position, target, body);
}
