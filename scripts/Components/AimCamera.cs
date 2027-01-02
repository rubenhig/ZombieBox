using Godot;

/// <summary>
/// Al apuntar, la cámara se adelanta hacia el cursor; al dejarlo, vuelve. Solo mueve el dibujo. Sale de dónde está
/// el cursor en la pantalla y no en el mapa: así no se persigue a sí misma, y como se mueve en la misma dirección
/// en que se apunta, no desvía el tiro.
/// </summary>
public partial class AimCamera : Node
{
    /// <summary>Lo que tarda, más o menos, en recorrer dos tercios: arranca y frena sin tirones.</summary>
    private const float SmoothSeconds = 0.12f;

    public SessionSystem Session { get; set; }
    /// <summary>Cuánto se adelanta ahora, en píxeles del mapa, sin contar los bordes.</summary>
    public Vector2 Lead { get; private set; }
    private Vector2 _wanted, _speed;

    public override void _Ready() => ProcessPriority = 1; // después de las sacudidas de EffectsSystem y antes de View3D

    /// <summary>A dónde debe ir. Con el cursor al lado del personaje, a ningún sitio; a media pantalla de alto, del todo.</summary>
    /// <param name="cursor">Respecto al centro de la pantalla.</param>
    /// <param name="reach">Cuánto, como mucho: depende del arma.</param>
    /// <param name="player">Dónde queda el personaje respecto al centro cuando no se apunta: junto al borde del mapa no es cero.</param>
    public static Vector2 Wanted(Vector2 cursor, Vector2 player, float halfHeight, float reach) => ((cursor - player) / halfHeight).LimitLength(1) * reach;

    public override void _Process(double delta)
    {
        if (Session.Viewed is not { } me || Session.Level == null || me != Session.LocalPlayer) { (Lead, _wanted, _speed) = (default, default, default); return; }
        float zoom = GameSettings.Current.CameraZoom;
        Vector2 eyes = Session.Fog.Eyes, screen = GetViewport().GetVisibleRect().Size, size = screen / zoom;
        Vector2 Within(Vector2 at) => Session.Level.Bounds is { } bounds ? ViewFrame.Within(at, bounds, size) : size / 2;
        Vector2 center = Within(eyes);
        float reach = me.Weapons.Current.AimReach;
        // Lo que se adelante también sin apuntar se decide aquí; lo demás vale igual.
        if (!me.Input.Aiming) _wanted = default;
        else if (me.Input.Controls is not KeyboardMouseControls keyboard) _wanted = Vector2.FromAngle(me.Rotation) * reach; // un bot no tiene ratón
        else if (keyboard.Marks.Wheel == null) _wanted = Wanted(((View3D.Current?.Mouse ?? GetViewport().GetMousePosition()) - screen / 2) / zoom, eyes - center, size.Y / 2, reach);
        Lead = Approach(Lead, _wanted, ref _speed, (float)delta);
        if (View3D.Current == null && me.GetNodeOrNull<Camera2D>("Camera") is { } camera) camera.Offset += Within(eyes + Lead) - center;
    }

    /// <summary>Un muelle que no rebota, igual a cualquier ritmo de imágenes.</summary>
    public static Vector2 Approach(Vector2 from, Vector2 to, ref Vector2 speed, float delta)
    {
        float omega = 2 / SmoothSeconds, left = Mathf.Exp(-omega * delta);
        Vector2 gap = from - to, push = (speed + omega * gap) * delta;
        speed = (speed - omega * push) * left;
        return to + (gap + push) * left;
    }
}
