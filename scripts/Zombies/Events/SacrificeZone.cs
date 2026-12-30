using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un círculo que se carga con alguien dentro y al llenarse limpia la oleada. Mientras, todos van a por quien está dentro.</summary>
public class SacrificeZone : WaveEvent
{
    public const float Radius = 120;
    public const int FillSeconds = 15;
    private static readonly Color Tint = new("e0a53a");

    public override string Id => "zone";
    public override string Title => "Zona de sacrificio";
    public override string Description => "Aguantad dentro del círculo para acabar con la oleada. Todos irán a por quien esté dentro";

    private int _charge;

    private IEnumerable<Player> Inside => Standing.Where(p => p.Position.DistanceTo(State.EventSpot) < Radius);

    public override void Start()
    {
        _charge = 0;
        State.EventSpot = Stage.FreeSpot();
    }

    public override bool Step()
    {
        const int full = FillSeconds * Second * 2;
        // Vacío se descarga a la mitad de velocidad: se puede salir un momento.
        _charge = Mathf.Max(0, _charge + (Inside.Any() ? 2 : -1));
        State.EventValue = Mathf.Min(100, _charge * 100 / full);
        if (_charge < full) return true;
        Stage.Tell("¡Zona completada! No queda ni uno");
        foreach (Player p in Inside.ToList()) Stage.Earn(p, "zone");
        Stage.ClearWave(State.EventSpot);
        return false;
    }

    public override IEnumerable<Player> Lures => Inside.ToList() is { Count: > 0 } inside ? inside : null;

    public override EventGoal? GoalFor(Player bot) => IsNearest(bot, State.EventSpot) ? new EventGoal(State.EventSpot, Radius * 0.6f, false) : null;

    public override string Status(Player me) => $"Zona al {State.EventValue} %";

    public override void Draw(Node2D canvas)
    {
        canvas.DrawCircle(State.EventSpot, Radius, new Color(Tint, 0.12f));
        canvas.DrawArc(State.EventSpot, Radius, 0, Mathf.Tau, 64, new Color(Tint, 0.45f), 4);
        canvas.DrawArc(State.EventSpot, Radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * State.EventValue / 100f, 64, Tint, 10);
    }
}
