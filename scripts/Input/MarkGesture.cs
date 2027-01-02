using Godot;

/// <summary>La rueda abierta: dónde, en la pantalla, y qué mensaje está elegido.</summary>
public readonly record struct WheelView(Vector2 Center, MarkKind? Chosen);

/// <summary>Un toque señala lo que hay bajo el cursor. Mantener abre la rueda: se elige moviendo el ratón y se suelta.</summary>
public class MarkGesture
{
    /// <summary>0,2 s.</summary>
    public const int HoldTicks = 12;
    /// <summary>Más cerca que esto del centro no se elige nada.</summary>
    public const float DeadZone = 36;
    /// <summary>Desde arriba y en el sentido del reloj.</summary>
    public static readonly MarkKind[] Messages = { MarkKind.Danger, MarkKind.Coming, MarkKind.Help, MarkKind.Attack };

    private bool _held, _cancelled;
    private int _ticks, _seen;
    private ulong _lastFrame;
    private Vector2 _center, _place;

    /// <summary>Su tecla está pulsada, con la rueda abierta o todavía no.</summary>
    public bool IsHeld => _held;
    public WheelView? Wheel { get; private set; }

    /// <param name="frame">Si no se lee durante un rato, porque ha muerto, lo que hubiera a medias se olvida.</param>
    /// <param name="cursor">En la pantalla.</param>
    /// <param name="place">Lo mismo, en el mapa.</param>
    /// <param name="seenTick">En qué tick ve ahora a los demás.</param>
    /// <returns>Lo que se pide al soltar, y dónde estaba el cursor y qué tick se veía al pulsar. Un toque es Here.</returns>
    public (MarkKind Kind, Vector2 Place, int SeenTick)? Read(ulong frame, bool pressed, bool cancel, Vector2 cursor, Vector2 place, int seenTick)
    {
        if (frame - _lastFrame > 10) (_held, Wheel) = (false, null);
        _lastFrame = frame;
        if (pressed && !_held) (_held, _cancelled, _ticks, _center, _place, _seen) = (true, false, 0, cursor, place, seenTick);
        if (!_held) return null;
        _cancelled |= cancel;
        MarkKind? chosen = ChosenAt(cursor - _center);
        if (pressed)
        {
            _ticks++;
            Wheel = _cancelled || _ticks < HoldTicks ? null : new WheelView(_center, chosen);
            return null;
        }
        bool tap = _ticks < HoldTicks;
        (_held, Wheel) = (false, null);
        if (_cancelled) return null;
        return tap ? (MarkKind.Here, _place, _seen) : chosen is { } message ? (message, _place, _seen) : null;
    }

    public static MarkKind? ChosenAt(Vector2 offset) => offset.Length() < DeadZone ? null
        : Messages[Mathf.PosMod(Mathf.RoundToInt((offset.Angle() + Mathf.Pi / 2) / (Mathf.Pi / 2)), 4)];
}
