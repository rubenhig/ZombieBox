using Godot;
using System;

/// <summary>
/// Enemy entity - Server-authoritative zombie with simple chase AI.
/// Implements IDamageable for damage handling.
/// </summary>
public partial class Enemy : CharacterBody2D, IDamageable
{
    [Export]
    public float Speed { get; set; } = 150.0f;

    [Export]
    public int Health { get; private set; } = 1;

    /// <summary>Un corazón de los tres que tiene un jugador.</summary>
    private const int ContactDamage = 34;

    /// <summary>Identificador en red. Va en el nombre, que ya replica el spawner.</summary>
    public int NetId { get; private set; }

    // IDamageable Implementation
    public event Action Died;

    // Godot signal version of Died (for editor connections)
    [Signal]
    public delegate void DiedSignalEventHandler();

    private Player _target;
    private NavigationAgent2D _navAgent;

    public override void _Ready()
    {
        NetId = int.Parse(Name.ToString().Split('_')[1]);
        _navAgent = GetNode<NavigationAgent2D>("NavigationAgent2D");

        // Connect avoidance callback
        _navAgent.VelocityComputed += OnVelocityComputed;
    }

    /// <summary>
    /// Applies damage to the enemy. Server-only.
    /// Implements IDamageable interface.
    /// </summary>
    public void TakeDamage(DamageInfo damage)
    {
        // Server authority check
        if (!NetworkUtils.IsServer()) return;

        if (IsQueuedForDeletion()) return;
        Health -= damage.Amount;
        if (Health <= 0)
        {
            Die();
        }
    }

    /// <summary>
    /// Handles enemy death. Server-only.
    /// Emits Died signal for systems (like WaveSystem) to listen to.
    /// </summary>
    private void Die()
    {
        if (!NetworkUtils.IsServer()) return;

        // Emit signals for systems to react
        EmitSignal(SignalName.DiedSignal);
        Died?.Invoke();

        // Remove from game
        QueueFree();
    }

    /// <summary>
    /// Server-side physics process - handles AI and movement.
    /// Simple chase AI: finds nearest player and navigates towards them.
    /// </summary>
    public override void _PhysicsProcess(double delta)
    {
        // Server authority - only server calculates AI and physics
        if (!NetworkUtils.IsServer()) return;

        _target = FindNearestAlivePlayer();
        if (_target == null)
        {
            Velocity = Vector2.Zero;
            return;
        }

        // Update navigation target
        _navAgent.TargetPosition = _target.GlobalPosition;

        // Get next point in path
        Vector2 nextPathPosition = _navAgent.GetNextPathPosition();
        Vector2 currentAgentPosition = GlobalPosition;

        // Calculate desired velocity
        Vector2 newVelocity = (nextPathPosition - currentAgentPosition).Normalized() * Speed;

        // Rotate towards movement direction
        if (newVelocity != Vector2.Zero)
        {
            Rotation = newVelocity.Angle();
        }

        // Send to avoidance system (triggers OnVelocityComputed callback)
        _navAgent.Velocity = newVelocity;
    }

    /// <summary>
    /// Callback from NavigationAgent2D with collision-avoided velocity.
    /// </summary>
    private void OnVelocityComputed(Vector2 safeVelocity)
    {
        if (!NetworkUtils.IsServer()) return;

        Velocity = safeVelocity;
        MoveAndSlide();
    }

    private Player FindNearestAlivePlayer()
    {
        Player nearest = null;
        float best = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("players"))
        {
            if (node is not Player player || !player.IsAlive || player.IsQueuedForDeletion()) continue;
            float distance = GlobalPosition.DistanceSquaredTo(player.GlobalPosition);
            if (distance < best) (nearest, best) = (player, distance);
        }
        return nearest;
    }

    /// <summary>
    /// Called when enemy's damage area collides with a player.
    /// Deals damage to the player and destroys the enemy.
    /// </summary>
    private void _on_damage_area_body_entered(Node2D body)
    {
        if (!NetworkUtils.IsServer()) return;

        if (body is Player { IsAlive: true } target)
        {
            target.TakeDamage(new DamageInfo(ContactDamage, null, GlobalPosition));
            Die(); // Zombie attacks once then dies
        }
    }
}
