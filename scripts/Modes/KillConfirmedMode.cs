using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Quien cae deja una placa. La baja solo cuenta si un rival la recoge; un compañero la anula.</summary>
public class KillConfirmedMode : ObjectiveMode
{
    private const int LastTicks = 30 * TicksPerSecond;
    /// <summary>Dónde, de qué equipo era quien cayó y cuánto le queda.</summary>
    private readonly List<(Vector2 At, int Team, int Until)> _tags = new();
    private int _ticks;

    public override string Summary => $"Recoge la placa de quien elimines: gana el equipo que llegue a {Session.ScoreLimit}";
    public override int ScoreLimit { get; } = LaunchOptions.KillLimit ?? 20;
    public override string ScoreName => "placas";
    public override int Score(Player player) => player.Wins;
    public override ScoreColumn[] Columns { get; } = { new("Placas", p => p.Wins), new("Bajas", p => p.Kills) };

    public override void Begin()
    {
        base.Begin();
        foreach (Player p in Session.Players) p.Wins = 0;
        _tags.Clear();
        Publish();
    }

    private void Publish() => State.Tags = _tags.Select(t => new Vector3(t.At.X, t.At.Y, t.Team)).ToArray();

    public override void PlayerDied(Player victim, DamageInfo damage)
    {
        base.PlayerDied(victim, damage);
        if (victim.Team == 0 || damage.Attacker == null || damage.Attacker == victim) return;
        _tags.Add((victim.Position, victim.Team, _ticks + LastTicks));
        Publish();
    }

    public override void Tick()
    {
        base.Tick();
        _ticks++;
        int before = _tags.Count;
        foreach (var tag in _tags.ToList())
        {
            Player near = Alive.Where(p => p.Team != 0 && p.Position.DistanceTo(tag.At) < Touch).MinBy(p => p.Position.DistanceSquaredTo(tag.At));
            if (near == null && _ticks < tag.Until) continue;
            _tags.Remove(tag);
            if (near == null) continue;
            if (near.Team != tag.Team)
            {
                near.Wins++;
                Score(near.Team);
            }
            else Session.Tell(near, "Baja anulada"); // la confirmada la cuenta MomentSystem
        }
        if (_tags.Count != before) Publish();
    }

    public override IEnumerable<MarkSpot> MarkSpots(Player by) => base.MarkSpots(by).Concat(State.Tags.Select(t => new MarkSpot(new Vector2(t.X, t.Y), Touch, MarkKind.Goal, "placa")));

    public override EventGoal? GoalFor(Player bot) => State.Tags.Length == 0 ? null
        : State.Tags.Select(t => new Vector2(t.X, t.Y)).MinBy(t => t.DistanceSquaredTo(bot.Position)) is var at && at.DistanceTo(bot.Position) < 900 ? new EventGoal(at, 10, false) : null;

    /// <summary>La placa a la que va, para cogerla.</summary>
    public override Vector2? CoverFor(Player bot) => State.Tags.Select(t => new Vector2(t.X, t.Y)).Where(t => t.DistanceTo(bot.Position) < 400).Select(t => (Vector2?)t).FirstOrDefault();

    public override void Draw(ObjectiveView view)
    {
        float bob = Mathf.Sin(Time.GetTicksMsec() / 250f) * 3;
        foreach (Vector3 tag in State.Tags)
        {
            var at = new Vector2(tag.X, tag.Y + bob);
            view.DrawCircle(at, 17, new Color("20262e"));
            view.DrawCircle(at, 14, view.ColorOf((int)tag.Z));
            view.DrawArc(at + new Vector2(0, -20), 7, 0, Mathf.Tau, 20, new Color("d8dee6"), 3);
        }
    }
}
