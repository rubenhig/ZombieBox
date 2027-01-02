using Godot;
using System.Linq;

/// <summary>
/// Cada equipo tiene una bandera en su base. Se puntúa llevando la del rival a la propia, si la tuya está
/// en casa. Todos saben quién lleva una bandera, pero no dónde está: para eso hay que verlo.
/// </summary>
public class CaptureFlagMode : ObjectiveMode
{
    public const int ReturnTicks = 20 * TicksPerSecond;
    /// <summary>Quien la lleva más que esto se ve en el mapa cada pocos segundos, solo en qué casilla está. Así no basta con esconderse.</summary>
    private const int HideTicks = 30 * TicksPerSecond, SeenTicks = 5 * TicksPerSecond;
    public const float SeenCell = 256;

    private readonly int[] _dropped = new int[2], _carried = new int[2];

    public override string Summary => $"Lleva la bandera rival a tu base: gana el equipo que lo haga {Session.ScoreLimit} veces";
    public override int ScoreLimit { get; } = LaunchOptions.KillLimit ?? 3;
    public override string ScoreName => "capturas";
    public override int Score(Player player) => player.Wins;
    public override ScoreColumn[] Columns { get; } = { new("Capturas", p => p.Wins), new("Bajas", p => p.Kills) };

    public Player Holder(int team) => State.FlagHolders[team - 1] is not 0 and var id ? Session.FindPlayer(id) : null;
    public Vector2 Spot(int team) => team == 1 ? State.FlagA : State.FlagB;
    /// <summary>En su base, sin que nadie la haya tocado.</summary>
    private bool Home(int team) => State.FlagHolders[team - 1] == 0 && Spot(team) == Base(team);

    public override void Begin()
    {
        base.Begin();
        foreach (Player p in Session.Players) p.Wins = 0;
        foreach (int team in new[] { 1, 2 }) Put(team, Base(team));
        State.FlagReturns = Vector2I.Zero;
    }

    /// <summary>La deja en un sitio, sin nadie que la lleve.</summary>
    private void Put(int team, Vector2 at)
    {
        Take(team, 0);
        if (team == 1) State.FlagA = at;
        else State.FlagB = at;
        _dropped[team - 1] = 0;
    }

    private void Take(int team, int holder)
    {
        Vector2I holders = State.FlagHolders;
        holders[team - 1] = holder;
        State.FlagHolders = holders;
        _carried[team - 1] = 0;
        See(team, Vector2.Zero);
    }

    public override void Tick()
    {
        base.Tick();
        Vector2I returns = default;
        foreach (int team in new[] { 1, 2 })
        {
            Step(team);
            if (State.FlagHolders[team - 1] == 0 && !Home(team)) returns[team - 1] = (ReturnTicks - _dropped[team - 1]) / TicksPerSecond + 1;
        }
        if (State.FlagReturns != returns) State.FlagReturns = returns;
    }

    /// <summary>Dónde se vio a quien la lleva, o null. Lo saben todos: los suyos ya lo ven y a los rivales es a quien se avisa.</summary>
    public Vector2? Seen(int team) => (team == 1 ? new Vector2(State.FlagsSeen.X, State.FlagsSeen.Y) : new Vector2(State.FlagsSeen.Z, State.FlagsSeen.W)) is var at && at != Vector2.Zero ? at : null;
    private void See(int team, Vector2 at) =>
        State.FlagsSeen = team == 1 ? State.FlagsSeen with { X = at.X, Y = at.Y } : State.FlagsSeen with { Z = at.X, W = at.Y };

    public static bool IsSeenAt(int carriedTicks) => carriedTicks >= HideTicks && (carriedTicks - HideTicks) % SeenTicks == 0;
    public static Vector2 CellOf(Vector2 at) => ((at / SeenCell).Floor() + Vector2.One / 2) * SeenCell;

    private void Step(int team)
    {
        int id = State.FlagHolders[team - 1];
        if (id != 0)
        {
            Player holder = Session.FindPlayer(id);
            if (holder is not { IsAlive: true }) Put(team, Base(team)); // se ha ido de la partida
            else if (Home(3 - team) && holder.Position.DistanceTo(Base(holder.Team)) < Touch)
            {
                holder.Wins++;
                Score(holder.Team);
                Put(team, Base(team));
                Session.Tell(null, $"¡{holder.DisplayName} ha capturado la bandera!");
            }
            else if (IsSeenAt(++_carried[team - 1])) See(team, CellOf(holder.Position));
            return;
        }
        Player near = Alive.Where(p => p.Team != 0 && p.Position.DistanceTo(Spot(team)) < Touch).MinBy(p => p.Position.DistanceSquaredTo(Spot(team)));
        if (near != null && near.Team != team)
        {
            Put(team, Base(team)); // que no quede escrito dónde se cogió
            Take(team, (int)near.PeerId);
            Session.Tell(null, $"{near.DisplayName} tiene la bandera");
        }
        else if (!Home(team) && (near != null || ++_dropped[team - 1] > ReturnTicks))
        {
            Put(team, Base(team));
            if (near != null) Session.Medals.Give(near, Medal.Flag);
            Session.Tell(null, near != null ? $"{near.DisplayName} ha recuperado su bandera" : "Una bandera vuelve a su base");
        }
    }

    public override void PlayerDied(Player victim, DamageInfo damage)
    {
        base.PlayerDied(victim, damage);
        foreach (int team in new[] { 1, 2 })
            if (State.FlagHolders[team - 1] == victim.PeerId) Put(team, victim.Position);
    }

    /// <summary>En su mitad, para que haya que cruzar el mapa y para defender.</summary>
    public override Vector2 SpawnPosition(Player player) => player.Team == 0 ? base.SpawnPosition(player)
        : FarthestSpawn(player, s => s.DistanceSquaredTo(Base(player.Team)) < s.DistanceSquaredTo(Base(3 - player.Team)));

    public override Notice Notice(int tick, Player me)
    {
        if (me.Team == 0) return default;
        bool ours = !Home(me.Team);
        if (Holder(3 - me.Team) == me && Seen(3 - me.Team) != null) return new Notice("Llevas mucho con la bandera: tus rivales saben por dónde andas", true);
        if (Holder(3 - me.Team) == me) return new Notice(ours ? "Llevas la bandera, pero falta la tuya en casa" : "¡Llévala a tu base!", true);
        if (Holder(me.Team) is { } thief) return new Notice($"{thief.DisplayName} se lleva vuestra bandera{(Seen(me.Team) != null ? ": está por la zona marcada" : "")}", true);
        if (ours) return new Notice("Vuestra bandera está en el suelo: tócala para recuperarla", true);
        return Holder(3 - me.Team) is { } mate ? new Notice($"{mate.DisplayName} lleva la bandera: ayúdale", false) : default;
    }

    /// <summary>La que alguien lleva no: no todos saben dónde está.</summary>
    public override System.Collections.Generic.IEnumerable<MarkSpot> MarkSpots(Player by) => base.MarkSpots(by).Concat(new[] { 1, 2 }.Where(t => State.FlagHolders[t - 1] == 0)
        .Select(t => new MarkSpot(Spot(t), Touch, MarkKind.Goal, t == by.Team ? "nuestra bandera" : "su bandera")));

    public override EventGoal? GoalFor(Player bot)
    {
        int rival = 3 - bot.Team;
        if (Holder(rival) == bot) return new EventGoal(Base(bot.Team), 10, false);
        // La propia en el suelo, quien esté más cerca; a por la otra va el resto, salvo uno que defiende.
        var mates = Alive.Where(p => p.IsMate(bot) || p == bot).ToList();
        if (State.FlagHolders[bot.Team - 1] == 0 && !Home(bot.Team) && mates.MinBy(p => p.Position.DistanceSquaredTo(Spot(bot.Team))) == bot) return new EventGoal(Spot(bot.Team), 10, false);
        // Si se la han llevado, a por el ladrón: donde se le ha visto o, si no, tiene que volver a su base.
        if (State.FlagHolders[bot.Team - 1] != 0 && Seen(bot.Team) is { } place && !Session.Level.Visibility.IsInsideWall(place, 24)) return new EventGoal(place, 90, false);
        if (State.FlagHolders[bot.Team - 1] != 0) return new EventGoal(Base(rival), 60, false);
        bool defends = mates.Count > 2 && mates.Min(p => p.PeerId) == bot.PeerId;
        if (defends || State.FlagHolders[rival - 1] != 0) return new EventGoal(Base(bot.Team), 260, false);
        return new EventGoal(Spot(rival), 10, false);
    }

    /// <summary>Quien la lleva, su propio camino; quien va a por ella, la bandera.</summary>
    public override Vector2? CoverFor(Player bot)
    {
        int rival = 3 - bot.Team;
        if (Holder(rival) == bot) return bot.Position + bot.Velocity.LimitLength(120);
        return State.FlagHolders[rival - 1] == 0 && Spot(rival).DistanceTo(bot.Position) < 420 ? Spot(rival) : null;
    }

    public override void Draw(ObjectiveView view)
    {
        // Solo a quien se la han quitado: los otros ya ven a su compañero.
        if (Session.LocalPlayer is { Team: > 0 } me && Holder(me.Team) != null && Seen(me.Team) is { } seen)
        {
            view.DrawRect(new Rect2(seen, Vector2.Zero).Grow(SeenCell / 2), new Color(Ui.Rival, 0.1f));
            view.DrawRect(new Rect2(seen, Vector2.Zero).Grow(SeenCell / 2), new Color(Ui.Rival, 0.7f), false, 4);
            view.Flag(seen, new Color(Ui.Rival, 0.6f));
        }
        foreach (int team in new[] { 1, 2 })
        {
            Color color = view.ColorOf(team);
            view.DrawArc(Base(team), Touch, 0, Mathf.Tau, 40, new Color(color, 0.7f), 4);
            // Quien la lleva y no se ve, no se dibuja: su posición ni siquiera ha llegado.
            if (State.FlagHolders[team - 1] == 0) view.Flag(Spot(team), color);
            else if (Holder(team) is { IsAlive: true, Visible: true } holder && (holder == Session.Viewed || holder.Visuals.Clarity > 0.3f)) view.Flag(holder.GlobalPosition + new Vector2(0, -26), color);
        }
    }
}
