using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una alarma en el suelo. Suena una sola vez.</summary>
public class Alarm
{
    public int Id, Owner, PlacedTick, RangTick = -1;
    public Vector2 Position;
    /// <summary>Servidor: quién sabe que está ahí.</summary>
    public readonly HashSet<int> KnownBy = new();
    public bool Rang => RangTick >= 0;
}

/// <summary>
/// Alarmas: saltan cuando pasa cerca alguien que no es su dueño. Él lo sabe esté donde esté; los
/// demás solo lo oyen si están cerca.
/// </summary>
public partial class AlarmSystem : Node2D
{
    public const float PlaceReach = 70;
    private const float TriggerRange = 130;
    /// <summary>Lo que tarda en activarse, y lo que se ve después de saltar.</summary>
    private const int ArmTicks = 60, RingTicks = 180;

    private readonly Dictionary<int, Alarm> _all = new();
    private int _nextId;

    public VisibilityMap Visibility { get; set; } = new(Array.Empty<Rect2>());
    public Func<int> CurrentTick { get; set; } = () => 0;
    /// <summary>Cliente: quién soy, para distinguir las mías.</summary>
    public Func<int> Me { get; set; } = () => 0;
    public IEnumerable<Alarm> All => _all.Values;
    public int Placed { get; private set; }
    public int Triggered { get; private set; }

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public void Clear() => _all.Clear();

    public Alarm Set(int id, int owner, Vector2 position, int placedTick, int rangTick)
    {
        if (!_all.TryGetValue(id, out Alarm alarm)) _all[id] = alarm = new Alarm { Id = id };
        (alarm.Owner, alarm.Position, alarm.PlacedTick, alarm.RangTick) = (owner, position, placedTick, rangTick);
        return alarm;
    }

    public Alarm Place(int owner, Vector2 position, int tick)
    {
        Placed++;
        return Set(++_nextId, owner, position, tick, -1);
    }

    /// <summary>Servidor: las que saltan en este tick.</summary>
    public List<Alarm> Step(int tick, IEnumerable<Player> players, Func<int, Player, bool> isRival)
    {
        Forget(tick);
        List<Player> alive = players.Where(p => p.IsAlive).ToList();
        var ringing = _all.Values.Where(a => !a.Rang && tick > a.PlacedTick + ArmTicks && alive.Any(p =>
            p.PeerId != a.Owner && isRival(a.Owner, p) && p.Position.DistanceTo(a.Position) < TriggerRange && Visibility.LineOfSight(a.Position, p.Position))).ToList();
        foreach (Alarm a in ringing) a.RangTick = tick;
        Triggered += ringing.Count;
        return ringing;
    }

    public void Forget(int tick)
    {
        foreach (Alarm a in _all.Values.Where(a => a.Rang && tick > a.RangTick + RingTicks).ToList()) _all.Remove(a.Id);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        int tick = CurrentTick();
        foreach (Alarm a in _all.Values.Where(a => !a.Rang || tick <= a.RangTick + RingTicks))
        {
            bool mine = a.Owner == Me();
            DrawCircle(a.Position + new Vector2(1, 2), 9, new Color(0, 0, 0, 0.35f));
            DrawCircle(a.Position, 8, new Color("2f3947"));
            DrawCircle(a.Position, 4, a.Rang || !mine ? Ui.Danger : tick > a.PlacedTick + ArmTicks ? Ui.Good : Ui.Muted);
            if (mine && !a.Rang) DrawArc(a.Position, TriggerRange, 0, Mathf.Tau, 48, new Color(Ui.Good, 0.16f), 2);
            if (!a.Rang) continue;
            float t = (tick - a.RangTick) % 45 / 45f;
            DrawArc(a.Position, 12 + 90 * t, 0, Mathf.Tau, 40, new Color(Ui.Danger, 1 - t), 5);
        }
    }
}
