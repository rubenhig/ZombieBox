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

    /// <summary>Cuándo apunta el arma. Lo normal es de lejos; lo demás es para medir si compensa.</summary>
    public enum Aiming { Far, Never, Always }
    public Aiming Aims { get; set; }
    /// <summary>Más cerca que esto, apuntar solo lo haría más lento.</summary>
    private const float AimDistance = 350;

    /// <param name="plansGadgets">Usa los aparatos cuando le convienen; si no, cada pocos segundos, para probarlos.</param>
    public BotControls(bool peaceful, bool plansGadgets = false) => (_peaceful, _plansGadgets, _cameras, _flashes, _cover) = (peaceful, plansGadgets, new BotCameras(_rng), new BotFlashes(_rng), new BotCover(_rng));

    private readonly BotCameras _cameras;
    private readonly BotFlashes _flashes;
    private readonly BotCover _cover;

    /// <summary>Le han dado, desde allí.</summary>
    public void Struck(Vector2 from)
    {
        Hear(from);
        _cover.Struck();
    }

    private readonly bool _plansGadgets;
    private int _heardTick = -10000, _seenTick = -10000;
    /// <summary>Hasta cuándo huye tras su humo y hasta cuándo dispara a quien ha perdido detrás de uno.</summary>
    private int _fleeUntil, _blindFireUntil;

    /// <summary>Un ruido de alguien a quien no ve: si no tiene nada mejor, va a mirar.</summary>
    public void Hear(Vector2 at)
    {
        if (_seenSince >= 0 || _tick - _heardTick < 30) return;
        (_lastSeen, _lastSeenTick, _heardTick) = (at, _tick, _tick);
        _path.Clear();
    }

    /// <summary>Que no los gasten todos a la vez: si un compañero acaba de lanzar uno, o donde caería ya hay otro que conoce, espera.</summary>
    private static bool IsCrowded(Player player, SessionSystem session, Vector2 at)
    {
        int tick = session.Netcode.SeenTick;
        // En una zona que hay que tomar, con que la toque una ya basta: si no, se pelea siempre a oscuras.
        (Vector2 center, float room) = session.Mode.ZoneAt(at) ?? (at, Smoke.Radius / 2);
        return session.Gadgets.Smokes.Any(s => (!NetworkUtils.IsServer() || s.KnownBy.Contains(player.PeerId)) && !s.IsOver(tick)
            && (s.Position.DistanceTo(center) < room + Smoke.Radius || tick < s.PopTick + MateWaitTicks && (s.Owner == player.PeerId || session.FindPlayer(s.Owner)?.IsMate(player) == true)));
    }
    private const int MateWaitTicks = 240;

    /// <summary>Humo para escapar si está herido y lo ven, para acercarse en campo abierto a alguien que sabe por dónde anda o para tapar lo que pida el modo. No siempre: depende de la suerte.</summary>
    private void PlanGadget(Player player, SessionSystem session, ref ControlState state)
    {
        if (PlanFlash(player, session, ref state) || PlanDoll(player, session, ref state)) return;
        int slot = SlotOf(player, Gadget.Smoke);
        if (slot == 0 || session?.Mode?.CanUse(player.Gadgets[slot], session.Netcode.Tick) != true) return;
        Vector2 toRival = _lastSeen - player.Position;
        float distance = toRival.Length();
        bool escapes = _seenSince >= 0 && player.Health < player.FullHealth / 2 && distance > NearDistance && _rng.Next(25) == 0;
        bool crosses = _seenSince < 0 && _tick - Math.Max(_heardTick, _seenTick) < RememberTicks && distance is > 350 and < 900
            && session.Level.Visibility.LineOfSight(player.Position, _lastSeen) && _rng.Next(150) == 0;
        // Con alguien cerca, lo que hay que tomar, coger o llevar.
        Vector2? cover = _tick - Math.Max(_heardTick, _seenTick) < RememberTicks && distance < 900 && _rng.Next(_seenSince >= 0 ? 60 : 180) == 0 ? session.Mode.CoverFor(player) : null;
        if (!escapes && !crosses && cover == null) return;
        Vector2 throwTo = escapes || crosses ? toRival * 0.45f : cover.Value - player.Position;
        if (throwTo.Length() > GadgetRules.MaxReach || IsCrowded(player, session, player.Position + throwTo)) return;
        if (escapes) _fleeUntil = _tick + 120;
        (state.Aim, state.Holding, state.Distance, state.Throw, state.Fire) = (throwTo, slot, throwTo.Length(), true, false);
    }

    /// <summary>Rodeado, el muñeco: cae detrás de los que lo rodean y él sale por el otro lado.</summary>
    private bool PlanDoll(Player player, SessionSystem session, ref ControlState state)
    {
        int slot = SlotOf(player, Gadget.Doll);
        if (slot == 0 || !player.Standing || session?.Mode is not ZombiesMode { IsHunt: false } mode || !mode.CanUse(Gadget.Doll, session.Netcode.Tick) || session.Dolls.All.Count > 0) return false;
        List<Vector2> near = session.Enemies.All.Where(e => e.Visible && e.Position.DistanceTo(player.Position) < 280).Select(e => e.Position).ToList();
        if (near.Count < (player.Health <= ZombiesMode.Heart ? 3 : 5)) return false;
        Vector2 toThem = near.Aggregate((a, b) => a + b) / near.Count - player.Position;
        // Entre una reacción y otra, que no todos los bots lo lancen en el mismo tick.
        if (_rng.Next(20) != 0) return false;
        _lastSeen = player.Position + toThem;
        _fleeUntil = _tick + 120;
        // Detrás de una pared no lo oirían: se queda de este lado.
        float reach = session.Level.Visibility.FreeDistance(player.Position, toThem.Normalized() * (340 + GadgetRules.WallMargin)) - GadgetRules.WallMargin;
        (state.Aim, state.Holding, state.Distance, state.Throw, state.Fire) = (toThem, slot, Mathf.Max(0, reach), true, false);
        return true;
    }

    /// <summary>En qué hueco le queda uno de esos, o 0.</summary>
    private static int SlotOf(Player player, Gadget gadget) => player.Gadgets[1] == gadget && player.Gadgets.Left(1) > 0 ? 1 : player.Gadgets[2] == gadget && player.Gadgets.Left(2) > 0 ? 2 : 0;

    private int _flashUntil;
    private Vector2 _flashAt, _flashedRival;

    /// <summary>
    /// Cegadora antes de entrar donde sabe que hay alguien a quien no ve, también por encima de una pared. Espera a
    /// que estalle y entonces va: de espaldas, o ya mirando hacia él si una pared lo cubre.
    /// </summary>
    private bool PlanFlash(Player player, SessionSystem session, ref ControlState state)
    {
        if (_tick < _flashUntil)
        {
            _lastSeenTick = _tick; // parado no avanza: que no se le olvide a dónde iba
            // Si aparece alguien, lo primero es disparar.
            if (_seenSince < 0) (state.Aim, state.Move, state.Fire) = (session.Level.Visibility.LineOfSight(player.Position, _flashAt) ? player.Position - _flashAt : _flashedRival - player.Position, Vector2.Zero, false);
            return true;
        }
        int slot = SlotOf(player, Gadget.Flash);
        if (slot == 0 || _seenSince >= 0 || _tick - Math.Max(_heardTick, _seenTick) > RememberTicks || session?.Mode?.CanUse(Gadget.Flash, session.Netcode.Tick) != true) return false;
        if (_rng.Next(40) != 0 || BotFlashes.Landing(session.Level.Visibility, player.Position, _lastSeen) is not { } landing) return false;
        Vector2 toRival = _lastSeen - player.Position;
        (_flashAt, _flashedRival, _flashUntil) = (landing, _lastSeen, _tick + Flash.TotalTicks + 2);
        _path.Clear();
        (state.Aim, state.Holding, state.Distance, state.Throw, state.Fire) = (toRival, slot, toRival.Length(), true, false);
        return true;
    }

    /// <summary>Ve caer una de un rival: le da la espalda y se aleja hasta que estalle. Con alguien encima, no: sería peor.</summary>
    private void DodgeFlash(Player player, SessionSystem session, ref ControlState state)
    {
        if (session?.Level == null || !player.IsAlive) return;
        IEnumerable<Flash> seen = session.Gadgets.Flashes.All.Where(f => f.Owner != player.PeerId && !f.IsMine && !f.IsMates
            && (!NetworkUtils.IsServer() || f.KnownBy.Contains(player.PeerId)) && !f.Spares(player.PeerId, player.Team));
        if (_flashes.Dodging(session.Netcode.Tick, seen, player.Position, session.Level.Visibility) is not { } flash) return;
        if (_seenSince >= 0 && _lastSeen.DistanceTo(player.Position) < NearDistance) return;
        Vector2 away = player.Position - flash.Position;
        (state.Aim, state.Move, state.Fire, state.Throw, state.Holding) = (away, away.Normalized(), false, false, 0);
        _lastSeenTick = _tick; // después vuelve a por quien fuera
    }

    /// <summary>Los lanza por turnos cada cuatro segundos, a una distancia distinta, para probarlos. En la preparación, el que se pueda.</summary>
    private void TestGadget(Player player, SessionSystem session, ref ControlState state)
    {
        bool Ready(int s) => player.Gadgets.Left(s) > 0 && session?.Mode?.CanUse(player.Gadgets[s], session.Netcode.Tick) == true;
        int slot = _tick / 240 % 2 + 1;
        if (!Ready(slot)) slot = 3 - slot;
        if (!Ready(slot) || _tick % 240 is < 40 or > 100) return;
        (state.Holding, state.Distance, state.Throw) = (slot, 100 + _tick / 240 % 4 * 100, _tick % 240 == 100);
    }

    public ControlState Read(Player player)
    {
        ControlState state = Decide(player);
        if (LaunchOptions.BotPush) return state;
        var session = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
        if (_seenSince < 0 && !_peaceful)
        {
            // Lo que ven sus cámaras lo sabe como si lo oyera; y las rivales, a veces las rompe.
            if (player.IsAlive && session?.Cameras.SpottedBy(player, session.Netcode.SeenTick) is { } spotted) Hear(spotted.Position);
            else if (player.IsAlive) _cameras.Shoot(player, session, _tick, ref state);
        }
        if (_plansGadgets)
        {
            PlanGadget(player, session, ref state);
            if (_seenSince < 0 && !state.Throw && _tick >= _flashUntil) _cameras.Plan(player, session, ref state);
        }
        else TestGadget(player, session, ref state);
        if (_peaceful) return state;
        if (session?.Mode is ZombiesMode zombies && !Help(player, zombies, ref state) && !AnswerCall(player, session.Netcode.Tick, session.GameState, ref state) && !JoinEvent(player, zombies, ref state) && _seenSince < 0) RunErrand(player, zombies, ref state);
        else if (session?.Mode is TeamDeathmatchMode teams && player.IsAlive && !AnswerCall(player, session.Netcode.Tick, session.GameState, ref state) && teams is ObjectiveMode) JoinEvent(player, teams, ref state);
        // Mejor el bidón que tenga al lado, si a él no le alcanza.
        if (state.Fire && session?.Barrels.All.FirstOrDefault(b => !b.Broken && b.Position.DistanceTo(_lastSeen) < 110) is { } barrel
            && barrel.Position.DistanceTo(player.Position) > session.Barrels.SafeDistance
            && (!session.Mode.ChainsBlasts || session.Players.All(p => !p.Standing || p.Position.DistanceTo(barrel.Position) > session.Barrels.SafeDistance))) state.Aim = barrel.Position - player.Position;
        // A través de un bidón pegado a él, no: le estallaría encima. Se aparta hasta tener tiro.
        if (state.Fire && session?.Barrels.WouldBackfire(player.Position, state.Aim) == true) (state.Fire, state.Move) = (false, state.Aim.Normalized().Orthogonal() * (_strafeUntil % 2 == 0 ? 1 : -1));
        if (_tick < _fleeUntil) state.Move = ((player.Position - _lastSeen).Normalized() + _strafe * 0.4f).LimitLength(1);
        if (session?.Level != null) _cover.Plan(player, session, _seenSince >= 0, _lastSeen, ref state);
        // Lo primero es no quedarse fuera de la caja.
        bool outside = session?.Mode?.SafeArea(session.Netcode.Tick) is { } area && !area.Grow(-120).HasPoint(player.Position)
            && player.Position.DistanceTo(session.GameState.BoxCenter) > 60 && area != session.Level.Bounds;
        if (outside != _goingInside) _path.Clear();
        _goingInside = outside;
        if (outside) state.Move = Patrol(player, session.GameState.BoxCenter);
        if (_plansGadgets) DodgeFlash(player, session, ref state);
        return state;
    }

    private const float CallReach = 900;
    private TeamMark? _call;

    /// <summary>Un compañero ha marcado algo: si le pilla cerca y no tiene a nadie delante, va o mira.</summary>
    public void Called(TeamMark mark)
    {
        if (mark.Kind == MarkKind.Coming) return; // ya va él
        _call = mark;
        _path.Clear();
    }

    /// <returns>Si va hacia allí, y por tanto no a otra cosa.</returns>
    public bool AnswerCall(Player player, int now, GameStateManager match, ref ControlState state)
    {
        if (_call is not { } call) return false;
        float distance = player.Position.DistanceTo(call.Position);
        Vector2I flags = match.FlagHolders;
        // Al llegar lo da por visto. Quien lleva una bandera tiene algo mejor que hacer.
        if (call.IsOver(now) || call.Born < match.RoundStart || distance > CallReach || distance < 70 || !player.Standing || flags.X == player.PeerId || flags.Y == player.PeerId)
        {
            _call = null;
            _path.Clear();
            return false;
        }
        // Con alguien delante, o de espaldas a su propia cegadora, no.
        if (_seenSince >= 0 || _tick < _flashUntil) return false;
        // Lo que ya ha decidido disparar o lanzar va a donde iba.
        if (!state.Fire && !state.Throw) state.Aim = call.Position - player.Position;
        // A un peligro no se acerca: lo vigila.
        if (call.Kind == MarkKind.Danger) return false;
        state.Move = Patrol(player, call.Position);
        return true;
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

        SessionSystem session = player.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
        CharacterBody2D target = FindTarget(player, session);
        if (LaunchOptions.BotPush && target != null)
        {
            // Empuja con un vaivén lateral, como quien intenta pasar.
            Vector2 toward = (target.Position - player.Position).Normalized();
            return new ControlState { Aim = toward, Move = (toward + toward.Orthogonal() * 0.6f * Mathf.Sin(_tick / 40f)).LimitLength(1) };
        }
        if (target == null)
        {
            // Lo acaba de perder detrás del humo: a veces dispara a ciegas un momento a donde estaba. Luego va a mirar.
            if (_seenSince >= 0 && session?.Netcode.Sight.Smokes.Between(session.Netcode.SeenTick, player.Position, _lastSeen) != null && _rng.Next(2) == 0) _blindFireUntil = _tick + 45;
            _seenSince = -1;
            state.Move = Patrol(player);
            // Si acaba de oír algo, mira hacia allí: puede estar a su espalda.
            state.Aim = _tick - _heardTick < 60 ? _lastSeen - player.Position : state.Move;
            if (_tick < _blindFireUntil) (state.Aim, state.Fire) = ((_lastSeen - player.Position).Rotated(_aimError), !_peaceful && (player.Weapons.Current.Automatic || _tick % 20 < 3));
            else
            {
                if (!_peaceful && HoldsSecond(player.Weapons)) state.SwitchWeapon = true; // en calma, la principal, que se recarga sola
                state.Reload = !_peaceful && player.Weapons.Ammo < player.Weapons.Current.MagazineSize / 2;
            }
            return state;
        }

        if (_seenSince < 0) _seenSince = _tick;
        (_lastSeen, _lastSeenTick, _seenTick) = (target.Position, _tick, _tick);
        Vector2 offset = target.Position - player.Position;
        float distance = offset.Length();
        if (_peaceful)
        {
            // Se deja atrapar, para que la partida de prueba acabe siempre pronto.
            state.Move = target is Enemy ? offset.Normalized() : _strafe;
            state.Aim = offset;
            return state;
        }

        // A dónde va un impulso no lo adivina nadie.
        Vector2 lead = offset + target.Velocity.LimitLength(GameSettings.Current.PlayerSpeed * 1.2f) * (distance / player.Weapons.Current.BulletSpeed);
        // Quien se planta a apuntar tiene también mejor pulso.
        state.Aim = lead.Rotated(_aimError * (1 - 0.5f * player.Weapons.Aim.Precision(session?.Netcode.Tick - 1 ?? 0)));
        // Cada arma tiene su distancia: con una escopeta hay que acercarse.
        WeaponHolder weapons = player.Weapons;
        bool rival = target is Player;
        float reach = weapons.Current.Range * (rival ? 0.6f : 1), best = weapons.Current.BestDistance;
        float far = rival ? best * 1.4f : Mathf.Min(FarDistance, reach * 0.6f), near = rival ? best * 0.6f : Mathf.Min(NearDistance, far * 0.4f);
        if (HoldsSecond(weapons)) state.SwitchWeapon = distance > PistolDistance * 1.4f;
        else state.SwitchWeapon |= weapons.Carried.Count == 2 && weapons.Ammo == 0 && distance < PistolDistance && weapons.AmmoOf(weapons.Carried.Second) > 0;
        // Recargando se aleja; si no, mantiene la distancia.
        float approach = player.Weapons.Reloading ? -1.2f : distance > far ? 0.9f : distance < near ? -0.9f : 0;
        state.Move = (_strafe * 0.8f + offset.Normalized() * approach).LimitLength(1);

        // De lejos apunta y, si ya está a su distancia, se queda quieto.
        state.Aiming = !weapons.Reloading && rival && (Aims == Aiming.Always || Aims == Aiming.Far && distance > AimDistance);
        if (state.Aiming && Aims == Aiming.Far && approach == 0) state.Move = Vector2.Zero;

        int now = session?.Netcode.Tick ?? 0;
        if (rival && weapons.Current.MovingSpreadDegrees > NeedsStillness && distance > NearDistance)
        {
            // Con un rifle se para justo antes de poder disparar, apunta y sigue.
            if (_tick < Math.Max(_seenSince + ReactionTicks, _pauseUntil) - RecentMovement.Ticks || !weapons.CanFire(now + RecentMovement.Ticks)) return state;
            state.Move = Vector2.Zero;
            state.Fire = _tick >= _pauseUntil && distance < reach && weapons.CanFire(now) && weapons.Spread < weapons.Current.SpreadDegrees + 1;
            if (state.Fire) _pauseUntil = _tick + weapons.Current.CooldownTicks + _rng.Next(45, 90); // lo que le cuesta volver a apuntar
        }
        else if (_tick - _seenSince >= ReactionTicks && _tick >= _pauseUntil)
        {
            if (_tick >= _burstUntil + 1 && _burstUntil <= _pauseUntil) _burstUntil = _tick + _rng.Next(15, 40);
            if (_tick < _burstUntil) state.Fire = distance < reach && (weapons.Current.Automatic || (rival && weapons.Current.CooldownTicks > 20 ? weapons.CanFire(now) : _tick % 20 < 3));
            else if (!rival || distance > far) _pauseUntil = _tick + _rng.Next(12, 35);
            else _burstUntil = _tick + 20; // a la distancia de su arma no suelta el gatillo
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

    /// <summary>A quién ve, con las mismas paredes, mirada, humo y ceguera que una persona.</summary>
    private static CharacterBody2D FindTarget(Player player, SessionSystem session)
    {
        if (session?.Mode == null) return null;
        (Sight sight, int tick) = (session.Netcode.Sight, session.Netcode.SeenTick);
        var eyes = new Eyes(player.Position, player.Rotation, session.Mode.SightOf(player), Blind: sight.Blind.IsBlind(player.PeerId, tick));
        bool Sees(CharacterBody2D b) => b is Player p ? p.IsAlive && !p.IsMate(player) && sight.Clarity(tick, eyes, p.Position, 0) > 0.3f : sight.IsOpen(tick, eyes, b.Position, 0);
        return player.GetTree().GetNodesInGroup("enemies").Concat(player.GetTree().GetNodesInGroup("players")).OfType<CharacterBody2D>()
            .Where(b => b != player && b.Visible)
            .OrderBy(b => b is Enemy ? 0 : 1).ThenBy(b => b.Position.DistanceSquaredTo(player.Position))
            .FirstOrDefault(b => (b.Position - player.Position).Abs() is var d && d.X < HalfScreen.X && d.Y < HalfScreen.Y && Sees(b));
    }
}
