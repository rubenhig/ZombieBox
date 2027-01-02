using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Servidor: mueve a los enemigos y decide cuándo atacan. A quién persiguen y qué pasa cuando
/// mueren lo dice el modo.
/// </summary>
public partial class EnemySystem : Node
{
    /// <summary>Lo que tarda en salir del suelo.</summary>
    public const int EmergeTicks = 45;
    private const int FieldTicks = 10, WindupTicks = 18, BiteCooldownTicks = 60, SpitCooldownTicks = 110;
    /// <summary>Tras un mordisco, los demás no muerden a la vez: rodeado no es lo mismo que muerto.</summary>
    private const int MercyTicks = 36;
    private const float Reach = 12, Slack = 14, BurstDistance = 62, GatherGap = 25;
    private const float SpitFar = 460, SpitNear = 260;

    private Node _container;
    public Node Container
    {
        get => _container;
        set
        {
            _container = value;
            _container.ChildOrderChanged += () => _all = null;
        }
    }
    private Enemy[] _all; // se pregunta muchas veces por frame: se olvida en cuanto entra o sale uno
    public Func<int> CurrentTick { get; set; } = () => 0;
    public Func<bool> Playing { get; set; } = () => false;
    /// <summary>A quién se puede perseguir ahora.</summary>
    public Func<IEnumerable<Player>> Targets { get; set; } = () => Array.Empty<Player>();
    /// <summary>Lo que atrae a un enemigo más que los jugadores: dónde está y por dónde se va. O null.</summary>
    public Func<Enemy, (Vector2 At, Vector2 Way)?> Lure { get; set; } = _ => null;
    /// <summary>Si el humo les deja verse, o null si esta vez van a por alguien esté donde esté.</summary>
    public Func<Vector2, Vector2, bool> CanSee { get; set; }
    public Action<Enemy, Player> Bite { get; set; }
    public Action<Enemy, float> Spit { get; set; }
    public Action<Enemy> Burst { get; set; }

    private Level _level;
    private FlowField _field;
    private int _fieldTick;
    private readonly Dictionary<Player, int> _bitten = new();

    public IEnumerable<Enemy> All => (_all ??= Container.GetChildren().OfType<Enemy>().ToArray()).Where(e => !e.IsQueuedForDeletion());

    public void Configure(Level level)
    {
        _level = level;
        _field = level.Bounds is { } bounds ? new FlowField(level.Visibility, bounds) : null;
        _fieldTick = 0;
        _bitten.Clear();
    }

    /// <summary>Casillas hasta el jugador más cercano por el camino, o infinito si no hay ninguno.</summary>
    public float PathLength(Vector2 from) => _field?.Distance(from) ?? 0;

    /// <summary>Pone el camino al día. Hace falta antes de elegir por dónde sale alguien.</summary>
    public void Refresh()
    {
        _fieldTick = CurrentTick() + FieldTicks;
        _field?.Update(Targets().Select(p => p.Position));
    }

    // Antes que NetcodeSystem, que guarda y envía las posiciones de este tick.
    public override void _PhysicsProcess(double delta)
    {
        if (!NetworkUtils.IsServer() || !Playing() || _level == null) return;
        int tick = CurrentTick();
        if (tick >= _fieldTick) Refresh();

        List<Player> targets = Targets().ToList();
        List<Enemy> all = All.ToList();
        for (int i = 0; i < all.Count; i++)
        {
            Enemy enemy = all[i];
            if (tick < enemy.AwakeTick || enemy.IsQueuedForDeletion()) { enemy.Velocity = Vector2.Zero; continue; }
            Player target = Chase(enemy, targets);
            enemy.Velocity = Lure(enemy) is { } lure ? Gather(enemy, lure.At, lure.Way) : target != null ? Decide(enemy, target, tick) : enemy.Prey != null ? Search(enemy) : Vector2.Zero;
            if (enemy.IsQueuedForDeletion()) continue;
            if (enemy.Velocity != Vector2.Zero) enemy.Velocity = (enemy.Velocity + Apart(enemy, all)).LimitLength(enemy.Kind.Speed);
            enemy.MoveAndSlide();
        }
    }

    /// <summary>El más cercano de los que no le tapa el humo, o null si los tapa a todos. Las paredes no cuentan: los huelen.</summary>
    private Player Chase(Enemy enemy, List<Player> targets)
    {
        Player seen = targets.Where(t => t.Standing && CanSee?.Invoke(enemy.Position, t.Position) != false).MinBy(t => t.Position.DistanceSquaredTo(enemy.Position));
        if (seen != null) (enemy.Prey, enemy.PreySeenAt) = (seen, seen.Position);
        // Recién salido y con humo por medio: sabe por dónde andaban, como todos.
        else if (enemy.Prey == null && targets.Where(t => t.Standing).MinBy(t => t.Position.DistanceSquaredTo(enemy.Position)) is { } near) (enemy.Prey, enemy.PreySeenAt) = (near, near.Position);
        return seen;
    }

    /// <summary>Lo ha perdido en el humo: va al último sitio donde lo vio y allí da vueltas.</summary>
    private Vector2 Search(Enemy enemy)
    {
        enemy.StrikeTick = -1;
        Vector2 offset = enemy.PreySeenAt - enemy.Position;
        Vector2 toward = offset.Length() < 30 ? Vector2.FromAngle(CurrentTick() / 40f + enemy.NetId) * 0.4f
            : Clear(enemy, enemy.PreySeenAt) ? offset.Normalized() : _field?.Direction(enemy.Position) ?? offset.Normalized();
        if (toward != Vector2.Zero) enemy.Rotation = Mathf.LerpAngle(enemy.Rotation, toward.Angle(), 0.2f);
        return toward * enemy.Kind.Speed;
    }

    /// <summary>Un disparo desde dentro del humo los atrae: saben de dónde ha salido.</summary>
    public void HearShot(Player shooter)
    {
        foreach (Enemy enemy in All)
            if (enemy.Position.DistanceTo(shooter.Position) < SoundSystem.ShotRange) (enemy.Prey, enemy.PreySeenAt) = (shooter, shooter.Position);
    }

    /// <summary>La velocidad que quiere llevar. De paso, ataca.</summary>
    private Vector2 Decide(Enemy enemy, Player target, int tick)
    {
        Vector2 offset = target.Position - enemy.Position;
        float distance = offset.Length();
        bool clear = Clear(enemy, target.Position);
        Vector2 toward = clear ? offset.Normalized() : _field?.Direction(enemy.Position) ?? offset.Normalized();
        if (toward != Vector2.Zero) enemy.Rotation = Mathf.LerpAngle(enemy.Rotation, toward.Angle(), 0.2f);

        switch (enemy.Kind.Behaviour)
        {
            case EnemyBehaviour.Bomber when clear && distance < BurstDistance:
                Burst(enemy);
                return Vector2.Zero;
            case EnemyBehaviour.Shooter when clear && distance < SpitFar:
                enemy.Rotation = offset.Angle();
                if (enemy.StrikeTick < 0 && tick >= enemy.ReadyTick) enemy.StrikeTick = tick + WindupTicks;
                if (enemy.StrikeTick >= 0 && tick >= enemy.StrikeTick)
                {
                    Spit(enemy, offset.Angle());
                    (enemy.StrikeTick, enemy.ReadyTick) = (-1, tick + SpitCooldownTicks);
                }
                return distance < SpitNear ? -toward * enemy.Kind.Speed : Vector2.Zero;
        }

        float contact = enemy.Radius + ProjectileSystem.PlayerRadius + Reach;
        if (enemy.Kind.Behaviour != EnemyBehaviour.Chaser || !clear || distance > contact + (enemy.StrikeTick >= 0 ? Slack : 0))
        {
            enemy.StrikeTick = -1;
            return toward * enemy.Kind.Speed;
        }
        if (enemy.StrikeTick < 0 && tick >= enemy.ReadyTick) enemy.StrikeTick = tick + WindupTicks;
        if (enemy.StrikeTick >= 0 && tick >= enemy.StrikeTick)
        {
            (enemy.StrikeTick, enemy.ReadyTick) = (-1, tick + BiteCooldownTicks);
            if (tick >= _bitten.GetValueOrDefault(target))
            {
                _bitten[target] = tick + MercyTicks;
                Bite(enemy, target);
            }
        }
        return Vector2.Zero;
    }

    /// <summary>Va hacia lo que lo atrae y se queda alrededor, sin atacar.</summary>
    private Vector2 Gather(Enemy enemy, Vector2 at, Vector2 way)
    {
        enemy.StrikeTick = -1;
        Vector2 offset = at - enemy.Position, toward = Clear(enemy, at) ? offset.Normalized() : way;
        if (offset != Vector2.Zero) enemy.Rotation = Mathf.LerpAngle(enemy.Rotation, offset.Angle(), 0.2f);
        return offset.Length() < enemy.Radius + GatherGap ? Vector2.Zero : toward * enemy.Kind.Speed;
    }

    /// <summary>Si puede ir en línea recta sin engancharse en una esquina ni en un bidón.</summary>
    private bool Clear(Enemy enemy, Vector2 to)
    {
        Vector2 from = enemy.Position, side = (to - from).Normalized().Orthogonal() * enemy.Radius;
        VisibilityMap map = _level.Visibility;
        return !map.LowBetween(from, to, enemy.Radius) && map.LineOfSight(from, to) && map.LineOfSight(from + side, to + side) && map.LineOfSight(from - side, to - side);
    }

    /// <summary>Para que no vayan todos en el mismo sitio.</summary>
    private static Vector2 Apart(Enemy enemy, List<Enemy> all)
    {
        Vector2 push = Vector2.Zero;
        foreach (Enemy other in all)
        {
            if (other == enemy) continue;
            Vector2 away = enemy.Position - other.Position;
            float room = enemy.Radius + other.Radius, distance = away.Length();
            if (distance >= room) continue;
            push += (distance > 0.1f ? away / distance : Vector2.FromAngle(enemy.NetId)) * (1 - distance / room);
        }
        return push * enemy.Kind.Speed * 1.5f;
    }
}
