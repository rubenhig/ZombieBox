using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Tres zonas. Quien se queda solo en una la toma, y cada zona da un punto por segundo a su equipo.</summary>
public class DominationMode : ObjectiveMode
{
    public const int Zones = 3;
    private const float Radius = 120;
    private const int TakeTicks = 4 * TicksPerSecond;
    private static readonly string[] Names = { "A", "B", "C" };

    // Cuánto lleva cada equipo tomando cada zona: positivo el 1 y negativo el 2.
    private readonly int[] _progress = new int[Zones];
    private int _ticks;

    public override string Summary => $"Toma las zonas y mantenlas: gana el equipo que llegue a {Session.ScoreLimit} puntos";
    public override int ScoreLimit { get; } = LaunchOptions.KillLimit ?? 200;
    public override string ScoreName => "puntos";
    public override int Score(Player player) => player.Wins;
    public override ScoreColumn[] Columns { get; } = { new("Zonas", p => p.Wins), new("Bajas", p => p.Kills) };

    private Level _level;
    private Vector2[] _spots;
    /// <summary>Una junto a cada base y otra en medio.</summary>
    private Vector2[] Spots
    {
        get
        {
            if (_level == Session.Level) return _spots;
            _level = Session.Level;
            return _spots = SpotsOf(_level.PlayerSpawns, _level.Visibility);
        }
    }

    public static Vector2[] SpotsOf(IReadOnlyList<Vector2> spawns, VisibilityMap walls)
    {
        Vector2[] bases = Bases(spawns);
        Vector2 middle = (bases[0] + bases[1]) / 2;
        // El sitio libre más cercano al centro.
        middle = Enumerable.Range(0, 400).Select(i => middle + Vector2.FromAngle(i * 2.4f) * 12 * Mathf.Sqrt(i)).FirstOrDefault(p => !walls.IsInsideWall(p, 40), middle);
        return new[] { bases[0], middle, bases[1] };
    }

    /// <summary>De quién es una zona: 1, 2 o 0.</summary>
    private int Owner(int zone) => State.ZoneOwners >> zone * 2 & 3;

    public override void Begin()
    {
        base.Begin();
        foreach (Player p in Session.Players) p.Wins = 0;
        System.Array.Clear(_progress);
        _ticks = State.ZoneOwners = 0;
        State.ZoneProgress = Vector3I.Zero;
    }

    public override void Tick()
    {
        base.Tick();
        Vector3I shown = default;
        for (int z = 0; z < Zones; z++)
        {
            Step(z);
            shown[z] = _progress[z] * 20 / TakeTicks; // a saltos, para no enviarlo en cada tick
        }
        if (State.ZoneProgress != shown) State.ZoneProgress = shown;
        if (++_ticks % TicksPerSecond != 0) return;
        foreach (int team in new[] { 1, 2 }) Score(team, Enumerable.Range(0, Zones).Count(z => Owner(z) == team));
    }

    private void Step(int zone)
    {
        var inside = Alive.Where(p => p.Team != 0 && p.Position.DistanceTo(Spots[zone]) < Radius).ToList();
        int owner = Owner(zone);
        // Con los dos equipos dentro no avanza; sin nadie, vuelve a como estaba.
        if (inside.Select(p => p.Team).Distinct().Count() > 1) return;
        int goal = inside.Count > 0 ? inside[0].Team == 1 ? TakeTicks : -TakeTicks : owner == 1 ? TakeTicks : owner == 2 ? -TakeTicks : 0;
        int speed = inside.Count > 1 ? 2 : 1;
        _progress[zone] = (int)Mathf.MoveToward(_progress[zone], goal, speed);
        if (owner != 0 && _progress[zone] == 0) SetOwner(zone, 0);
        if (inside.Count == 0 || inside[0].Team == owner || _progress[zone] != goal) return;
        SetOwner(zone, inside[0].Team);
        foreach (Player p in inside) p.Wins++;
        Session.Tell(null, $"{inside[0].DisplayName} ha tomado la zona {Names[zone]}");
    }

    public override bool GuardsAlone(Player guard, Player rival) => guard.IsAlive && Enumerable.Range(0, Zones).Any(z => Owner(z) == guard.Team
        && guard.Position.DistanceTo(Spots[z]) < Radius && rival.Position.DistanceTo(Spots[z]) < Radius && !Alive.Any(p => p.IsMate(guard) && p.Position.DistanceTo(Spots[z]) < Radius));

    private void SetOwner(int zone, int team) => State.ZoneOwners = State.ZoneOwners & ~(3 << zone * 2) | team << zone * 2;

    public override IEnumerable<MarkSpot> MarkSpots(Player by) => base.MarkSpots(by).Concat(Spots.Select((s, z) => new MarkSpot(s, Radius, MarkKind.Goal, $"zona {Names[z]}")));

    public override EventGoal? GoalFor(Player bot)
    {
        // Cada uno a la que menos compañeros tengan cerca, de las que no son suyas; y si lo son, a defender.
        var mates = Alive.Where(p => p.IsMate(bot)).ToList();
        int zone = Enumerable.Range(0, Zones).MinBy(z => (Owner(z) == bot.Team ? 1600 : 0) + bot.Position.DistanceTo(Spots[z]) + 500 * mates.Count(m => m.Position.DistanceTo(Spots[z]) < Radius * 1.5f));
        return new EventGoal(Spots[zone], Radius * 0.6f, false);
    }

    /// <summary>La zona en la que está, mientras no sea suya.</summary>
    public override Vector2? CoverFor(Player bot)
    {
        foreach (int z in Enumerable.Range(0, Zones)) if (Owner(z) != bot.Team && bot.Position.DistanceTo(Spots[z]) < Radius * 2.5f) return Spots[z];
        return null;
    }

    public override (Vector2 Center, float Radius)? ZoneAt(Vector2 at)
    {
        foreach (Vector2 spot in Spots) if (at.DistanceTo(spot) < Radius + Smoke.Radius) return (spot, Radius);
        return null;
    }

    public override Notice Notice(int tick, Player me)
    {
        if (me.Team == 0) return default;
        int ours = Enumerable.Range(0, Zones).Count(z => Owner(z) == me.Team), theirs = Enumerable.Range(0, Zones).Count(z => Owner(z) == 3 - me.Team);
        return new Notice(string.Join("   ", Enumerable.Range(0, Zones).Select(z => $"{Names[z]}: {(Owner(z) == 0 ? "libre" : Owner(z) == me.Team ? "vuestra" : "rival")}")), theirs > ours);
    }

    public override void Draw(ObjectiveView view)
    {
        for (int z = 0; z < Zones; z++)
        {
            Color color = view.ColorOf(Owner(z));
            view.DrawCircle(Spots[z], Radius, new Color(color, 0.09f));
            view.DrawArc(Spots[z], Radius, 0, Mathf.Tau, 64, new Color(color, 0.7f), 4);
            int progress = State.ZoneProgress[z];
            if (progress != 0 && Mathf.Abs(progress) < 20) view.DrawArc(Spots[z], Radius - 9, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Abs(progress) / 20, 64, view.ColorOf(progress > 0 ? 1 : 2), 9);
            view.Text(Spots[z], Names[z], 44, new Color(color, 0.8f));
        }
    }
}
