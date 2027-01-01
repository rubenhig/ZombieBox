using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Jugador automático, para rellenar la sala (--bots) o para probar (--bot). Patrulla, reacciona con
/// retraso, apunta con error, dispara a ráfagas y se cubre para recargar. Solo sabe lo que ve en su
/// pantalla y lo que oye.
/// Con --bot-peaceful no dispara y va hacia los enemigos.
/// </summary>
public class BotControls : IControlSource
{
    private const int ReactionTicks = 24, RememberTicks = 240;
    private static readonly Vector2 HalfScreen = new(960, 540);
    private const float FarDistance = 520, NearDistance = 220, AimErrorDegrees = 8;
    /// <summary>Con la principal vacía y alguien más cerca que esto, saca la pistola.</summary>
    private const float PistolDistance = 350;

    private readonly Random _rng = new();
    private readonly bool _peaceful;
    private AStarGrid2D _grid;
    private Level _gridLevel;
    private int _gridVersion;
    private List<Vector2> _path = new();
    private Vector2 _strafe = Vector2.Right, _lastPosition, _lastSeen;
    private float _aimError, _aimErrorTarget;
    private int _tick, _strafeUntil, _seenSince = -1, _lastSeenTick = -10000, _burstUntil, _pauseUntil, _stuck;

    /// <summary>Lo activan las pruebas para pedir un cambio de arma.</summary>
    public bool SwitchWeapon { get; set; }

    /// <param name="plansItems">Usa los objetos cuando le convienen; si no, cada pocos segundos, para probarlos.</param>
    public BotControls(bool peaceful, bool plansItems = false) => (_peaceful, _plansItems) = (peaceful, plansItems);

    private readonly bool _plansItems;
    private int _heardTick = -10000, _itemsAt;

    /// <summary>Un ruido de alguien a quien no ve: si no tiene nada mejor, va a mirar.</summary>
    public void Hear(Vector2 at)
    {
        if (_seenSince >= 0 || _tick - _heardTick < 30) return;
        (_lastSeen, _lastSeenTick, _heardTick) = (at, _tick, _tick);
        _path.Clear();
    }

    /// <summary>Barricada para recargar o curarse de un mal duelo, y en la preparación; señuelo si hay alguien cerca sin localizar.</summary>
    private void PlanItems(Player player, SessionSystem session, ref ControlState state)
    {
        if (_tick < _itemsAt) return;
        Item item = Item.None;
        Vector2 toRival = _lastSeen - player.Position;
        bool preparing = session?.Mode?.CanShoot(session.Netcode.Tick) == false;
        if (_seenSince >= 0 && toRival.Length() > NearDistance && (player.Weapons.Reloading || player.Health < 60)) (item, state.Aim) = (Item.Barricade, toRival);
        // Lo que se deja preparado, antes de que empiece o con calma.
        else if (_seenSince < 0 && _rng.Next(preparing ? 200 : 900) == 0) item = _rng.Next(2) == 0 ? Item.Barrel : Item.Alarm;
        else if (preparing && _rng.Next(500) == 0) item = Item.Barricade;
        else if (!preparing && _seenSince < 0 && _tick - _heardTick < RememberTicks && _rng.Next(90) == 0)
            (item, state.Aim) = (Item.Decoy, Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau)));
        if (player.Pockets.Left(item) == 0) return;
        (state.Holding, state.Use, state.Fire) = (item, true, false);
        _itemsAt = _tick + 90;
    }

    public ControlState Read(Player player)
    {
        ControlState state = Decide(player);
        if (LaunchOptions.BotPush) return state;
        var session = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
        if (_plansItems) PlanItems(player, session, ref state);
        else
        {
            Item next = player.Pockets[_tick / 240 % 3 == 1 ? 1 : 0];
            if (player.Pockets.Left(next) > 0 && _tick % 240 is >= 40 and <= 100) (state.Holding, state.Use) = (next, _tick % 240 == 100);
        }
        if (_peaceful) return state;
        if (session?.Mode is ZombiesMode zombies && !Help(player, zombies, ref state) && !JoinEvent(player, zombies, ref state) && _seenSince < 0) RunErrand(player, zombies, ref state);
        else if (session?.Mode is ObjectiveMode objective && player.IsAlive) JoinEvent(player, objective, ref state);
        // Mejor el bidón que tenga al lado, si a él no le alcanza.
        if (state.Fire && session?.Barricades.All.FirstOrDefault(b => b.Kind == Item.Barrel && !b.Broken && b.Rect.GetCenter().DistanceTo(_lastSeen) < 110) is { } barrel
            && barrel.Rect.GetCenter().DistanceTo(player.Position) > Blast.Barrel.BlastRadius) state.Aim = barrel.Rect.GetCenter() - player.Position;
        // Con un ruido cerca se acerca sin hacerlo él.
        if (_seenSince < 0 && _tick - _heardTick < RememberTicks && _lastSeen.DistanceTo(player.Position) < 500) state.Move *= Footsteps.WalkShare;
        // Lo primero es no quedarse fuera de la caja.
        bool outside = session?.Mode?.SafeArea(session.Netcode.Tick) is { } area && !area.Grow(-120).HasPoint(player.Position)
            && player.Position.DistanceTo(session.GameState.BoxCenter) > 60 && area != session.Level.Bounds;
        if (outside != _goingInside) _path.Clear();
        _goingInside = outside;
        if (outside) state.Move = Patrol(player, session.GameState.BoxCenter);
        return state;
    }

    private Station _errand;
    private Player _helping;

    /// <summary>En Zombies, si alguien ha caído y puede: va a levantarlo. Dispara por el camino.</summary>
    private bool Help(Player player, ZombiesMode mode, ref ControlState state)
    {
        Player fallen = mode.Fallen(player);
        if (fallen != _helping) _path.Clear();
        _helping = fallen;
        if (fallen == null) return false;
        if (player.Position.DistanceTo(fallen.Position) < Rescue.Reach - 20) (state.Move, state.Interact) = (Vector2.Zero, true);
        else state.Move = Patrol(player, fallen.Position);
        return true;
    }

    private Vector2 _eventGoal;

    /// <summary>Va a por el objetivo del modo o del evento de la oleada, sin dejar de disparar.</summary>
    private bool JoinEvent(Player player, GameMode mode, ref ControlState state)
    {
        if (mode.GoalFor(player) is not { } goal) return false;
        if (goal.At.DistanceTo(_eventGoal) > 40) _path.Clear();
        if (_path.Count == 0) _eventGoal = goal.At;
        if (player.Position.DistanceTo(goal.At) < goal.Near) (state.Move, state.Interact) = (Vector2.Zero, goal.Use && _tick % 30 < 5);
        else state.Move = Patrol(player, goal.At);
        return true;
    }

    /// <summary>En Zombies, sin nadie a la vista: va a gastar sus puntos.</summary>
    private void RunErrand(Player player, ZombiesMode mode, ref ControlState state)
    {
        if (_tick % 60 == 0)
        {
            Station next = mode.Errand(player);
            if (next != _errand) _path.Clear();
            _errand = next;
        }
        if (_errand == null) return;
        if (_errand.DistanceTo(player.Position) < Shop.Reach - 15) (state.Move, state.Interact) = (Vector2.Zero, _tick % 30 < 5);
        else
        {
            // A una puerta se llega por el lado en que está uno: su casilla es pared.
            Vector2 goal = _errand.Center;
            if (_errand.Kind == StationKind.Door) goal += (_errand.Area.Size.X < _errand.Area.Size.Y ? new Vector2(Mathf.Sign(player.Position.X - goal.X), 0) : new Vector2(0, Mathf.Sign(player.Position.Y - goal.Y))) * TextLevel.Cell;
            state.Move = Patrol(player, goal);
        }
    }

    private bool _goingInside;

    private ControlState Decide(Player player)
    {
        _tick++;
        _stuck = player.Position.DistanceTo(_lastPosition) < 1 ? _stuck + 1 : 0;
        _lastPosition = player.Position;
        if (_tick >= _strafeUntil || _stuck > 5)
        {
            _strafeUntil = _tick + _rng.Next(25, 70);
            _strafe = Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau));
            _aimErrorTarget = (float)(_rng.NextDouble() * 2 - 1) * Mathf.DegToRad(AimErrorDegrees);
            if (_stuck > 5) _path.Clear();
        }
        _aimError = Mathf.Lerp(_aimError, _aimErrorTarget, 0.05f);

        var state = new ControlState { SwitchWeapon = SwitchWeapon };
        SwitchWeapon = false;

        CharacterBody2D target = FindTarget(player);
        if (LaunchOptions.BotPush && target != null)
        {
            // Empuja con un vaivén lateral, como quien intenta pasar.
            Vector2 toward = (target.Position - player.Position).Normalized();
            return new ControlState { Aim = toward, Move = (toward + toward.Orthogonal() * 0.6f * Mathf.Sin(_tick / 40f)).LimitLength(1) };
        }
        if (target == null)
        {
            _seenSince = -1;
            state.Move = Patrol(player);
            // Si acaba de oír algo, mira hacia allí: puede estar a su espalda.
            state.Aim = _tick - _heardTick < 60 ? _lastSeen - player.Position : state.Move;
            if (!_peaceful && HoldsSecond(player.Weapons)) state.SwitchWeapon = true; // en calma, la principal, que se recarga sola
            state.Reload = !_peaceful && player.Weapons.Ammo < player.Weapons.Current.MagazineSize / 2;
            return state;
        }

        if (_seenSince < 0) _seenSince = _tick;
        (_lastSeen, _lastSeenTick) = (target.Position, _tick);
        Vector2 offset = target.Position - player.Position;
        float distance = offset.Length();
        if (_peaceful)
        {
            // Se deja atrapar, para que la partida de prueba acabe siempre pronto.
            state.Move = target is Enemy ? offset.Normalized() : _strafe;
            state.Aim = offset;
            return state;
        }

        Vector2 lead = offset + target.Velocity * (distance / player.Weapons.Current.BulletSpeed);
        state.Aim = lead.Rotated(_aimError);
        // Cada arma tiene su distancia: con una escopeta hay que acercarse.
        WeaponHolder weapons = player.Weapons;
        bool rival = target is Player;
        float reach = weapons.Current.Range, best = weapons.Current.BestDistance;
        float far = rival ? best * 1.4f : Mathf.Min(FarDistance, reach * 0.6f), near = rival ? best * 0.6f : Mathf.Min(NearDistance, far * 0.4f);
        if (HoldsSecond(weapons)) state.SwitchWeapon = distance > PistolDistance * 1.4f;
        else state.SwitchWeapon |= weapons.Carried.Count == 2 && weapons.Ammo == 0 && distance < PistolDistance && weapons.AmmoOf(weapons.Carried.Second) > 0;
        // Recargando se aleja; si no, mantiene la distancia.
        float approach = player.Weapons.Reloading ? -1.2f : distance > far ? 0.9f : distance < near ? -0.9f : 0;
        state.Move = (_strafe * 0.8f + offset.Normalized() * approach).LimitLength(1);

        if (rival && weapons.Current.MovingSpreadDegrees > NeedsStillness && distance > NearDistance)
        {
            // Con un rifle se para justo antes de poder disparar, apunta y sigue.
            int now = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession")?.Netcode.Tick ?? 0;
            if (_tick < Math.Max(_seenSince + ReactionTicks, _pauseUntil) - RecentMovement.Ticks || !weapons.CanFire(now + RecentMovement.Ticks)) return state;
            state.Move = Vector2.Zero;
            state.Fire = _tick >= _pauseUntil && distance < reach && weapons.CanFire(now) && weapons.Spread < weapons.Current.SpreadDegrees + 1;
            if (state.Fire) _pauseUntil = _tick + weapons.Current.CooldownTicks + _rng.Next(12, 35);
        }
        else if (_tick - _seenSince >= ReactionTicks && _tick >= _pauseUntil)
        {
            if (_tick >= _burstUntil + 1 && _burstUntil <= _pauseUntil) _burstUntil = _tick + _rng.Next(15, 40);
            if (_tick < _burstUntil) state.Fire = distance < reach && (player.Weapons.Current.Automatic || _tick % 20 < 3);
            else _pauseUntil = _tick + _rng.Next(12, 35);
        }
        return state;
    }

    /// <summary>A partir de esta dispersión al moverse, para disparar hay que pararse.</summary>
    private const float NeedsStillness = 10;

    /// <summary>Si tiene en la mano la que no es la principal.</summary>
    private static bool HoldsSecond(WeaponHolder weapons) => weapons.Carried.Count == 2 && weapons.Index == weapons.Carried.Second;

    /// <summary>Va hacia donde vio a alguien por última vez o, si no, a un sitio cualquiera.</summary>
    private Vector2 Patrol(Player player, Vector2? towards = null)
    {
        Level level = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession")?.Level;
        if (level?.Bounds is not { } bounds)
        {
            // Mapa abierto: que no se pierda.
            Vector2 toCenter = new Vector2(960, 540) - player.Position;
            return toCenter.Length() > 350 ? toCenter.Normalized() : _strafe;
        }

        if (_gridLevel != level || _gridVersion != level.Visibility.Version) BuildGrid(level, bounds);
        if (_path.Count == 0)
        {
            bool chase = _tick - _lastSeenTick < RememberTicks;
            _lastSeenTick = -10000;
            Vector2 goal = towards ?? (chase ? _lastSeen : bounds.Position + bounds.Size * new Vector2((float)_rng.NextDouble(), (float)_rng.NextDouble()));
            Vector2I to = Cell(goal);
            if (!_grid.IsPointSolid(to)) _path = _grid.GetPointPath(Cell(player.Position), to).ToList();
        }
        while (_path.Count > 0 && _path[0].DistanceTo(player.Position) < 24) _path.RemoveAt(0);
        return _path.Count > 0 ? (_path[0] - player.Position).Normalized() : _strafe;
    }

    private Vector2I Cell(Vector2 position) =>
        ((Vector2I)(position / _grid.CellSize).Floor()).Clamp(_grid.Region.Position, _grid.Region.End - Vector2I.One);

    private void BuildGrid(Level level, Rect2 bounds)
    {
        const int cell = TextLevel.Cell;
        _gridLevel = level;
        _gridVersion = level.Visibility.Version;
        _path.Clear();
        _grid = new AStarGrid2D
        {
            Region = new Rect2I((Vector2I)(bounds.Position / cell), (Vector2I)(bounds.Size / cell)),
            CellSize = new Vector2(cell, cell),
            Offset = new Vector2(cell, cell) / 2,
            DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles,
        };
        _grid.Update();
        for (int y = _grid.Region.Position.Y; y < _grid.Region.End.Y; y++)
            for (int x = _grid.Region.Position.X; x < _grid.Region.End.X; x++)
                _grid.SetPointSolid(new Vector2I(x, y), level.Visibility.IsInsideWall((new Vector2(x, y) + Vector2.One / 2) * cell, 21));
    }

    private static CharacterBody2D FindTarget(Player player)
    {
        var space = player.GetWorld2D().DirectSpaceState;
        float range = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession")?.Mode?.SightOf(player) ?? 0;
        bool InSight(Vector2 to) => space.IntersectRay(PhysicsRayQueryParameters2D.Create(player.Position, to, 1)).Count == 0;
        return player.GetTree().GetNodesInGroup("enemies").Concat(player.GetTree().GetNodesInGroup("players")).OfType<CharacterBody2D>()
            .Where(b => b != player && b.Visible && (b is not Player p || p.IsAlive && !p.IsMate(player) && Gaze.Clarity(player.Position, player.Rotation, p.Position, range) > 0.3f))
            .OrderBy(b => b is Enemy ? 0 : 1).ThenBy(b => b.Position.DistanceSquaredTo(player.Position))
            .FirstOrDefault(b => (b.Position - player.Position).Abs() is var d && d.X < HalfScreen.X && d.Y < HalfScreen.Y && InSight(b.Position));
    }
}
