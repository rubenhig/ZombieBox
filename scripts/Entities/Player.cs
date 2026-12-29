using Godot;
using System;

public enum WeaponType { Pistol, MachineGun }

public partial class Player : CharacterBody2D, IDamageable
{
    [Export]
    public float Speed { get; set; } = 300.0f;

    [Export] public float PistolFireRate { get; set; } = 4.0f;
    [Export] public float MachineGunFireRate { get; set; } = 5.0f;
    private int _nextFireTick;

    // Signals for external systems (SessionSystem, HUD, SpawnSystem, etc.)
    [Signal]
    public delegate void HealthChangedEventHandler(int newHealth);

    [Signal]
    public delegate void EnemyKilledEventHandler(int newKills);

    [Signal]
    public delegate void WeaponSwitchedEventHandler(WeaponType newWeapon);

    [Signal]
    public delegate void WeaponFiredEventHandler(Vector2 position, Vector2 direction, string shooterName);

    // IDamageable Implementation
    public event Action Died;

    // Godot signal version of Died (for editor connections)
    [Signal]
    public delegate void DiedSignalEventHandler();

    // State properties - synchronized via MultiplayerSynchronizer
    public const int MaxHealth = 3;
    private int _health = MaxHealth;
    [Export]
    public int Health
    {
        get => _health;
        set
        {
            if (_health != value)
            {
                _health = value;
                EmitSignal(SignalName.HealthChanged, _health);

                if (_health <= 0)
                {
                    Die();
                }
            }
        }
    }

    public bool IsAlive => _health > 0;

    private WeaponType _currentWeapon = WeaponType.Pistol;
    [Export]
    public WeaponType CurrentWeapon
    {
        get => _currentWeapon;
        set
        {
            if (_currentWeapon != value)
            {
                _currentWeapon = value;
                EmitSignal(SignalName.WeaponSwitched, (int)_currentWeapon);
            }
        }
    }

    // Kill tracking (synchronized for UI)
    private int _kills = 0;
    [Export]
    public int Kills
    {
        get => _kills;
        set
        {
            if (_kills != value)
            {
                _kills = value;
                EmitSignal(SignalName.EnemyKilled, _kills);
            }
        }
    }

    [Export] public PlayerInput Input { get; private set; }
    [Export] public PlayerController Controller { get; private set; }

    public override void _Ready()
    {
        if (Input == null || Controller == null)
            GD.PrintErr($"Player {Name}: faltan Input o Controller en player.tscn");
    }

    /// <summary>
    /// Re-emits all UI-related signals for components that connect after _Ready().
    /// Called by SessionSystem after HUD connects.
    /// </summary>
    public void RefreshUI()
    {
        EmitSignal(SignalName.HealthChanged, Health);
        EmitSignal(SignalName.EnemyKilled, Kills);
        EmitSignal(SignalName.WeaponSwitched, (int)CurrentWeapon);
    }

    // --- Server-side Actions ---

    /// <summary>
    /// Dispara si ha pasado la recarga del último disparo. Solo servidor.
    /// La recarga la fija el arma que disparó, así que cambiar de arma no se la salta.
    /// </summary>
    public bool TryFire(int tick, Vector2 direction)
    {
        if (!IsAlive || tick < _nextFireTick) return false;

        float shotsPerSecond = CurrentWeapon == WeaponType.Pistol ? PistolFireRate : MachineGunFireRate;
        _nextFireTick = tick + Mathf.RoundToInt(Engine.PhysicsTicksPerSecond / shotsPerSecond);
        EmitSignal(SignalName.WeaponFired, GlobalPosition, direction, Name);
        return true;
    }

    /// <summary>Deja al jugador como al empezar una partida. Solo servidor.</summary>
    public void ResetForMatch(Vector2 position)
    {
        Position = position;
        Velocity = Vector2.Zero;
        Health = MaxHealth;
        Kills = 0;
        CurrentWeapon = WeaponType.Pistol;
        Show();
    }

    /// <summary>
    /// Switches the current weapon. Server-only.
    /// </summary>
    public void SwitchWeapon()
    {
        CurrentWeapon = CurrentWeapon == WeaponType.Pistol ? WeaponType.MachineGun : WeaponType.Pistol;
    }

    /// <summary>
    /// Applies damage to the player. Server-only.
    /// Implements IDamageable interface.
    /// </summary>
    public void TakeDamage(int damage)
    {
        // Server authority check
        if (!NetworkUtils.IsServer()) return;

        if (Health <= 0) return;

        Health -= damage;  // Setter emits HealthChanged signal automatically
        GD.Print($"{Name} took damage. Health: {Health}");

        // Die() is called by Health setter if health <= 0
    }

    // --- Event Handlers ---

    /// <summary>
    /// Called when a bullet owned by this player kills an enemy.
    /// Server-only.
    /// </summary>
    public void OnEnemyKilledByBullet()
    {
        if (!NetworkUtils.IsServer()) return;

        Kills++;  // Setter emits EnemyKilled signal automatically
    }

    /// <summary>
    /// Handles player death. Server-only.
    /// Emits Died signal for systems to listen to.
    /// </summary>
    private void Die()
    {
        GD.Print($"{Name} died!");

        // Hide the player
        Hide();

        // Emit signals for systems to react
        EmitSignal(SignalName.DiedSignal);
        Died?.Invoke();
    }
}
