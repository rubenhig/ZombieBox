using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Hace sonar lo que pasa en Zombies. Solo compara el estado con el del frame anterior: ni el
/// servidor ni las reglas saben que existe.
/// </summary>
public partial class ZombiesCues : Node
{
    public SessionSystem Session { get; set; }
    public List<Station> Stations { get; set; } = new();

    private int _wave, _event, _doors, _points, _spot;
    private readonly HashSet<Player> _down = new();

    public override void _Process(double delta)
    {
        GameStateManager state = Session.GameState;
        if (state.CurrentState != GameState.Playing || Session.LocalPlayer is not { } me)
        {
            _down.Clear();
            (_wave, _event, _doors, _points, _spot) = (state.Wave, state.Event, state.Doors, 0, state.BoxSpot);
            return;
        }
        if (state.Wave > _wave) Session.Sound.Play("wave");
        if (state.Event != 0 && state.Event != _event) Session.Sound.Play("event");
        foreach (Station door in Stations.Where(s => s.Kind == StationKind.Door && (state.Doors & ~_doors & s.Value) != 0)) Session.Sound.PlayAt("door", door.Center);
        // Al empezar también cambian los puntos y el sitio de la caja, pero aún no hay oleada.
        if (me.Points < _points && state.Wave > 0) Session.Sound.Play("buy");
        if (state.BoxSpot != _spot && state.Wave > 0) Session.Sound.Play("box");
        (_wave, _event, _doors, _points, _spot) = (state.Wave, state.Event, state.Doors, me.Points, state.BoxSpot);

        foreach (Player p in Session.Players)
            if (p.Downed) { if (_down.Add(p)) Session.Sound.Play("fallen"); }
            else if (_down.Remove(p) && p.Standing) Session.Sound.Play("revive");
        _down.RemoveWhere(p => !IsInstanceValid(p) || p.IsQueuedForDeletion());
    }
}
