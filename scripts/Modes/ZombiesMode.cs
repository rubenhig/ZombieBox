using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Cooperativo por oleadas: se pierde cuando no queda nadie en pie.</summary>
public class ZombiesMode : GameMode
{
    private const int FirstWaveSeconds = 5, RestSeconds = 6;
    /// <summary>Un corazón de los tres.</summary>
    public const int Heart = 34;
    /// <summary>Nadie sale del suelo más cerca que esto, si hay otro sitio.</summary>
    private const float SpawnDistance = 380;
    /// <summary>Entre dos del mismo grupo: salen en fila, no uno encima de otro.</summary>
    private const int FileTicks = 10;

    public override string Summary => "Aguantad juntos todas las oleadas que podáis";
    public override string DefaultMap => MapInfo.Laboratory;
    public override Loadout? FixedLoadout => new Loadout(0);
    /// <summary>Entre compañeros no hay daño. Las explosiones van aparte.</summary>
    public override bool CanHit(int shooter, Player victim) => ZombieBox.Netcode.ProjectileSystem.IsEnemy(shooter);
    public override bool IsOver => !Session.Players.Any(p => p.Standing);
    /// <summary>Todos en el mismo bando: comparten lo que ven.</summary>
    public override int TeamOf(Player player) => 1;
    public override bool MatesBlock => true;
    public override bool ChainsBlasts => true;
    /// <summary>Si el evento tiene a todos detrás de alguien: entonces el muñeco no los distrae.</summary>
    public bool IsHunt => Event?.Lures != null;
    public override ScoreColumn[] Columns { get; } = { new("Bajas", p => p.Kills), new("Caídas", p => p.Deaths) };

    /// <summary>Todos llevan los mismos: uno de cada por oleada, sin guardar los que no se usan.</summary>
    public override Gadget[] Gadgets { get; } = { Gadget.Smoke, Gadget.Doll };
    public override string NextTurn => "próxima oleada";

    private GameStateManager State => Session.GameState;
    private int Now => Session.Netcode.Tick;
    private readonly Random _random = new();
    private readonly Queue<int> _waiting = new();
    private int _nextSpawn, _restUntil, _boxUses, _renewUntil;
    private readonly WaveDirector _director;
    private readonly Dictionary<Player, Tension> _tensions = new();
    /// <summary>Del grupo que está saliendo: cuántos faltan y por dónde.</summary>
    private int _leaving;
    private readonly List<Vector2> _hatches = new();
    private List<Station> _stations = new();
    private readonly Dictionary<Player, int> _pressed = new();

    private readonly Rescue _rescue = new();

    public ZombiesMode() => _director = new WaveDirector(_random);

    // --- Eventos ---

    private const int AnnounceMs = 4500;
    private readonly WeaponData _potatoBlast = GD.Load<WeaponData>("res://resources/weapons/potato.tres");
    private readonly WeaponData _dollBlast = GD.Load<WeaponData>("res://resources/weapons/doll.tres");
    private WaveEvent[] _events;
    private (int Before, int Last) _recent;
    private int _announced;
    private ulong _announcedAt;

    private WaveEvent[] Events => _events ??= WaveEvent.Create(new EventStage
    {
        State = State,
        Players = () => Session.Players,
        IsBusy = p => Near(p.Position) != null,
        Tell = text => Session.Tell(null, text),
        FreeSpot = FreeSpot,
        Explode = (at, by) =>
        {
            int before = Session.Enemies.All.Count();
            Session.Explode(at, by, _potatoBlast);
            return before - Session.Enemies.All.Count();
        },
        Earn = (player, id) => Session.Feats.Earned(player, id),
        ClearWave = ClearWave,
    });

    /// <summary>El de esta oleada, o null.</summary>
    public WaveEvent Event => State.Event > 0 && State.Event <= Events.Length ? Events[State.Event - 1] : null;

    private void StartEvent()
    {
        StopEvent();
        bool themed = WavePlan.HasTheme(State.Wave);
        List<int> options = Enumerable.Range(1, Events.Length).Where(i => Events[i - 1].MinPlayers <= Session.Players.Count()).ToList();
        if (LaunchOptions.Event is { } id) options.RemoveAll(i => Events[i - 1].Id != id);
        else if (!themed && !WavePlan.HasEvent(State.Wave)) return;
        // Se alternan evento y tema: el anterior de cada uno es de los dos últimos.
        else options.RemoveAll(i => i == _recent.Before || i == _recent.Last || Events[i - 1] is WaveTheme != themed || Events[i - 1].FromWave > State.Wave);
        if (options.Count == 0) return;
        State.Event = options[_random.Next(options.Count)];
        _recent = (_recent.Last, State.Event);
        Event.Start();
        GD.Print($"ZombiesMode: Event {Event.Id}");
    }

    private void StopEvent()
    {
        State.Event = State.EventHolder = State.EventValue = State.EventCount = 0;
        State.EventSpot = Vector2.Zero;
    }

    /// <summary>Un sitio con espacio al que se llegue andando. Entre varios, el más apartado.</summary>
    private Vector2 FreeSpot()
    {
        Session.Enemies.Refresh();
        Vector2 fallback = Session.Level.PlayerSpawns[0];
        if (Session.Level.Bounds is not { } bounds) return fallback;
        var free = new List<Vector2>();
        for (int i = 0; i < 400 && free.Count < 6; i++)
        {
            Vector2 at = bounds.Position + bounds.Size * new Vector2(_random.NextSingle(), _random.NextSingle());
            if (!Session.Level.Visibility.IsInsideWall(at, 50) && float.IsFinite(Session.Enemies.PathLength(at)) && _stations.All(s => s.DistanceTo(at) > Shop.Reach * 2)) free.Add(at);
        }
        return free.Count == 0 ? fallback : free.MaxBy(at => Session.Enemies.PathLength(at));
    }

    /// <summary>Desaparecen todos, los que están y los que faltaban por salir.</summary>
    private void ClearWave(Vector2 at)
    {
        _waiting.Clear();
        _leaving = 0;
        foreach (Enemy e in Session.Enemies.All.ToList()) e.QueueFree();
        Session.Netcode.SendExplosion(at, SacrificeZone.Radius);
    }

    public override IEnumerable<Player> Targets => Event?.Lures ?? base.Targets;
    public override void Bitten(Player victim) => Event?.Bitten(victim);
    public override float SightOf(Player player) => Event?.SightOf(player) ?? 0;
    public override bool CanFire(Player player, int tick) => Event?.CanFire(player) ?? true;
    /// <summary>Para los bots: lo que pide el evento, o null.</summary>
    public override System.Collections.Generic.IEnumerable<MarkSpot> MarkSpots(Player by) => base.MarkSpots(by).Concat(_stations.Where(s => Shop.IsActive(s, State.Doors, State.BoxSpot))
        .Select(s => new MarkSpot(s.Center, s.Area.Size.Length() / 2 + 20, MarkKind.Goal, Shop.NameOf(s))));

    public override EventGoal? GoalFor(Player bot) => bot.Standing ? Event?.GoalFor(bot) : null;

    public override (string Title, string Rule, bool Big) Banner(int tick, Player me)
    {
        if (_announced != State.Event) (_announced, _announcedAt) = (State.Event, Time.GetTicksMsec());
        if (Event is not { } now) return ("", "", false);
        bool fresh = Time.GetTicksMsec() - _announcedAt < AnnounceMs;
        return (now.Title, fresh ? now.Description : now.Status(me), fresh);
    }

    public override void Prepare() => _rescue.Clear();

    public override void Joined(Player player) => player.FallSeconds = Rescue.BleedSeconds;

    public override void PlayerFell(Player player)
    {
        player.Deaths++;
        if (Session.Players.Any(p => p.Standing)) Session.Tell(null, $"{player.DisplayName} ha caído");
    }

    public override void Begin()
    {
        _waiting.Clear();
        _leaving = 0;
        State.Wave = 0;
        State.Doors = 0;
        StopEvent();
        Session.Chains.Clear();
        Session.Chains.Grew = chain => Session.Tell(null, $"Cadena x{chain.Links}");
        Session.Chains.Ended = PayChain;
        State.BoxSpot = _random.Next(Math.Max(1, _stations.Count(s => s.Kind == StationKind.Box)));
        _boxUses = 0;
        foreach (Player p in Session.Players) p.Points = LaunchOptions.Points;
        Rest(FirstWaveSeconds);
    }

    public override void End()
    {
        _waiting.Clear();
        State.Resting = false;
        StopEvent();
        foreach (Player p in Session.Players.Where(p => p.Downed).ToList()) p.Die();
    }

    private void Rest(int seconds)
    {
        State.Resting = true;
        _restUntil = Now + seconds * Engine.PhysicsTicksPerSecond;
    }

    private void PayChain(Chain chain)
    {
        int bonus = ChainReactions.Bonus(chain.Links);
        if (chain.Starter is { } starter) starter.Points += bonus;
        Session.Tell(null, $"Cadena x{chain.Links}" + (chain.Starter is { } by ? $" de {by.DisplayName} · +{bonus}" : ""));
    }

    /// <summary>Si ahí cabe un bidón sin dejar a nadie dentro.</summary>
    private bool IsFree(Vector2 at) =>
        Session.Players.All(p => !p.IsAlive || p.Position.DistanceTo(at) > 90) && Session.Enemies.All.All(e => e.Position.DistanceTo(at) > 70);

    public override void Tick()
    {
        foreach (Doll doll in Session.Dolls.TakeEnded(Now)) Session.Explode(doll.Position, Session.Players.FirstOrDefault(p => p.PeerId == doll.Owner), _dollBlast);
        Session.Chains.Step(Now, (at, weapon, chain) => Session.Explode(at, chain.Starter, weapon, chain));
        if (_renewUntil > Now && Now % 30 == 0) Session.Barrels.Renew(Now, IsFree);
        if (LaunchOptions.Sandbox) return;
        _rescue.Step(Session.Players, Now);
        if (State.Resting)
        {
            if (Now >= _restUntil) StartWave();
            return;
        }
        if (Event?.Step() == false) StopEvent();
        List<Enemy> enemies = Session.Enemies.All.ToList();
        float tension = HighestTension(enemies);
        if (_waiting.Count == 0)
        {
            if (enemies.Count == 0) EndWave();
            return;
        }
        if (_director.Step(Now, _waiting.Count - _leaving, enemies.Count + _leaving, tension) is > 0 and var group)
        {
            _leaving += group;
            _hatches.Clear();
        }
        if (_leaving == 0 || Now < _nextSpawn) return;
        _nextSpawn = Now + FileTicks;
        Session.SpawnEnemy(NextHatch(), _waiting.Dequeue());
        _leaving--;
    }

    /// <summary>La del jugador más apurado: con uno en las últimas, el grupo entero necesita el respiro.</summary>
    private float HighestTension(List<Enemy> enemies)
    {
        float highest = 0;
        foreach (Player p in Session.Players.Where(p => p.IsAlive))
        {
            Tension tension = TensionOf(p);
            tension.Step(p.Health, p.Downed, enemies.Any(e => e.Position.DistanceTo(p.Position) < Tension.Near));
            highest = Mathf.Max(highest, tension.Value);
        }
        return highest;
    }

    private Tension TensionOf(Player player) => _tensions.TryGetValue(player, out Tension t) ? t : _tensions[player] = new Tension();

    private void StartWave()
    {
        State.Resting = false;
        State.Wave = Math.Max(State.Wave + 1, LaunchOptions.Wave);
        // Quien cayó vuelve con la oleada, y con lo puesto.
        foreach (Player p in Session.Players.Where(p => !p.IsAlive).ToList()) p.Respawn(SpawnPosition(p), Engine.PhysicsTicksPerSecond * 2);
        Session.RefillGadgets();
        // Los bidones gastados vuelven. Si hay alguien encima, en cuanto se aparte.
        _renewUntil = Now + 10 * Engine.PhysicsTicksPerSecond;
        StartEvent();
        foreach (int kind in WavePlan.Enemies(State.Wave, Session.Players.Count(), _random, Event as WaveTheme)) _waiting.Enqueue(kind);
        _tensions.Clear();
        _director.Start(State.Wave, Session.Players.Count(), Now);
        GD.Print($"ZombiesMode: Wave {State.Wave}, {_waiting.Count} enemies");
    }

    private void EndWave()
    {
        Event?.WaveWon();
        Session.Feats.WaveSurvived(State.Wave, Session.Players.Where(p => p.Standing));
        StopEvent();
        foreach (Player p in Session.Players.Where(p => p.Standing)) p.Health = Mathf.Min(p.Health + Heart, p.FullHealth);
        Rest(RestSeconds);
    }

    /// <summary>Por dónde sale el siguiente: cada grupo usa una o dos trampillas, y las cambia si alguien se acerca.</summary>
    private Vector2 NextHatch()
    {
        List<Vector2> usable = UsableHatches();
        _hatches.RemoveAll(h => !usable.Contains(h));
        if (_hatches.Count == 0) _hatches.AddRange(usable.OrderBy(_ => _random.Next()).Take(_random.Next(1, 3)));
        return _hatches[_leaving % _hatches.Count];
    }

    /// <summary>Las trampillas desde las que se puede llegar a alguien y que nadie tiene al lado. Si no hay, la más lejana.</summary>
    private List<Vector2> UsableHatches()
    {
        Session.Enemies.Refresh();
        List<Vector2> reachable = Session.Level.EnemySpawns.Where(h => float.IsFinite(Session.Enemies.PathLength(h))).ToList();
        if (reachable.Count == 0) reachable = Session.Level.EnemySpawns.ToList();
        List<Vector2> players = Session.Players.Where(p => p.IsAlive).Select(p => p.Position).ToList();
        float Nearest(Vector2 hatch) => players.Count == 0 ? 0 : players.Min(p => p.DistanceTo(hatch));
        List<Vector2> far = reachable.Where(h => Nearest(h) > SpawnDistance).ToList();
        return far.Count > 0 ? far : new List<Vector2> { reachable.MaxBy(Nearest) };
    }

    public override void EnemyKilled(Player attacker, Enemy enemy)
    {
        attacker.Kills++;
        attacker.Points += enemy.Kind.Points;
        if (attacker.Position.DistanceTo(enemy.Position) < Tension.CloseKill) TensionOf(attacker).KilledClose();
    }

    // --- Compras ---

    /// <summary>Tras estos usos, como poco, la caja se va a otro sitio.</summary>
    private const int BoxUses = 3;

    public override void Dress(Level level)
    {
        _stations = Shop.Stations(level);
        foreach (bool above in new[] { false, true }) level.AddChild(new ShopView { Session = Session, Stations = _stations, Above = above });
        level.AddChild(new RescueView { Session = Session });
        level.AddChild(new EventView { Mode = this });
        level.AddChild(new ZombiesCues { Session = Session, Stations = _stations });
    }

    public override int DamageOf(WeaponData weapon, Player attacker, Node2D target) =>
        target is Enemy && attacker?.Has(Perk.Heavy) == true ? Mathf.RoundToInt(weapon.Damage * PerkInfo.DamageShare) : weapon.Damage;

    /// <summary>Lo que tiene a mano, o null.</summary>
    private Station Near(Vector2 at) => _stations.Where(s => Shop.IsActive(s, State.Doors, State.BoxSpot) && s.DistanceTo(at) < Shop.Reach).MinBy(s => s.DistanceTo(at));

    public override string Prompt(Player me)
    {
        if (me.Downed) return me.ReviveShare > 0 ? "Te están reanimando" : $"Has caído. Te quedan {me.BleedSeconds} segundos";
        if (Rescue.Near(me, Session.Players) is { } fallen)
            return $"{KeyMap.Hint("interact")} Mantén para reanimar a {fallen.DisplayName}" + (me.Has(Perk.Medic) ? "" : me.Health > Heart ? " · te cuesta un corazón" : " · caerás tú en su lugar");
        return Event?.Prompt(me) is { Length: > 0 } text ? text : StationPrompt(me);
    }

    private string StationPrompt(Player me) => Near(me.Position) is { } s ? Shop.For(s, me).Text : "";

    public override void Interact(Player player)
    {
        if (player.Downed) return;
        if (Rescue.Near(player, Session.Players) is { } fallen)
        {
            _pressed[player] = Now; // al acabar, no comprar lo que haya al lado
            if (_rescue.Help(player, fallen, Now))
            {
                Session.Tell(null, $"{player.DisplayName} ha reanimado a {fallen.DisplayName}");
                Session.Rescued(player, fallen);
            }
            return;
        }
        // Mantenerlo pulsado no compra dos veces. Se admite que falte algún tick.
        bool held = Now - _pressed.GetValueOrDefault(player, -100) < 6;
        _pressed[player] = Now;
        if (held || Event?.Interact(player) == true) return;
        if (Near(player.Position) is not { } station || Shop.For(station, player) is not { Allowed: true } offer) return;
        player.Points -= offer.Price;
        switch (station.Kind)
        {
            case StationKind.Door:
                State.Doors |= station.Value;
                Session.Tell(null, $"{player.DisplayName} ha abierto una puerta");
                break;
            case StationKind.Weapon: Give(player, station.Value); break;
            case StationKind.Perk:
                int before = player.FullHealth;
                player.Perks |= station.Value;
                player.Health += player.FullHealth - before;
                break;
            case StationKind.Box: OpenBox(player); break;
        }
    }

    private static void Give(Player player, int weapon)
    {
        WeaponHolder weapons = player.Weapons;
        weapons.Carried = Shop.With(weapons.Carried, weapons.Index, weapon);
    }

    private void OpenBox(Player player)
    {
        var options = Shop.BoxWeapons.Where(w => !player.Weapons.Carried.Has(w.Weapon)).ToList();
        int pick = _random.Next(options.Sum(o => o.Weight));
        int weapon = options.First(o => (pick -= o.Weight) < 0).Weapon;
        Give(player, weapon);
        Session.Tell(player, $"Te ha tocado: {player.Weapons.Weapons[weapon].DisplayName}");
        int spots = _stations.Count(s => s.Kind == StationKind.Box);
        if (++_boxUses < BoxUses || spots < 2 || _random.Next(2) == 0) return;
        _boxUses = 0;
        State.BoxSpot = (State.BoxSpot + 1 + _random.Next(spots - 1)) % spots;
        Session.Tell(null, "La caja se ha ido a otro sitio");
    }

    /// <summary>Para los bots: a quién levantar, si no tiene a nadie encima. No se cambia por otro.</summary>
    public Player Fallen(Player bot) => bot.Downed || bot.Health <= Heart && !bot.Has(Perk.Medic) || Session.Enemies.All.Any(e => e.Position.DistanceTo(bot.Position) < 170) ? null :
        Session.Players.Where(p => p.Downed).MinBy(p => p.Position.DistanceSquaredTo(bot.Position));

    /// <summary>Para los bots: adónde ir a gastar lo que tiene, o null. Primero un arma y luego abrir camino.</summary>
    public Station Errand(Player bot)
    {
        if (!State.Resting && Session.Enemies.All.Count() > 3) return null;
        return _stations.Where(s => Shop.IsActive(s, State.Doors, State.BoxSpot) && Shop.For(s, bot).Allowed && (s.Kind != StationKind.Weapon || bot.Weapons.Carried.Count == 1) && s.Kind != StationKind.Box)
            .OrderBy(s => s.Kind == StationKind.Weapon ? 0 : 1).ThenBy(s => s.DistanceTo(bot.Position)).FirstOrDefault(s => CanWalkTo(bot.Position, s));
    }

    /// <summary>Si hay camino hasta al lado. Con lo que hay abierto ahora.</summary>
    private bool CanWalkTo(Vector2 from, Station s)
    {
        if (Session.Level.Bounds is not { } bounds) return true;
        var field = new FlowField(Session.Level.Visibility, bounds);
        field.Update(new[] { from });
        Rect2 around = s.Area.Grow(TextLevel.Cell / 2f);
        return new[] { s.Center, new Vector2(around.Position.X, s.Center.Y), new Vector2(around.End.X, s.Center.Y), new Vector2(s.Center.X, around.Position.Y), new Vector2(s.Center.X, around.End.Y) }
            .Any(p => float.IsFinite(field.Distance(p)));
    }

    public override Player Spectated(Player dead) => Session.Players.OrderBy(p => p.Downed).FirstOrDefault(p => p.IsAlive) ?? dead;

    public override Vector2 SpawnPosition(Player player)
    {
        IReadOnlyList<Vector2> spawns = Session.Level.PlayerSpawns;
        return spawns[player.GetIndex() % spawns.Count];
    }

    public override Notice Notice(int tick, Player me) =>
        !State.Resting ? default : new Notice(State.Wave == 0 ? "Llegan los primeros. ¡Preparaos!" : $"Oleada {State.Wave} superada", false);
}
