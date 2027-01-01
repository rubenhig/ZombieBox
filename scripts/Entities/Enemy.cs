using Godot;
using System;

/// <summary>
/// Un enemigo: qué es y cuánta vida le queda. No decide nada: lo mueve EnemySystem en el servidor
/// y NetcodeSystem en los clientes.
/// </summary>
public partial class Enemy : CharacterBody2D, IDamageable
{
    /// <summary>Muerte, con lo que la causó. Solo servidor.</summary>
    public event Action<Enemy, DamageInfo> Died;

    /// <summary>Identificador en red. Va en el nombre, que ya replica el spawner, con el tipo detrás.</summary>
    public int NetId { get; private set; }
    public EnemyKind Kind { get; private set; }
    public int Health { get; private set; }
    public float Radius => Kind.Radius;

    // Lo que EnemySystem necesita recordar de cada uno.
    /// <summary>Tick desde el que se mueve: antes está saliendo.</summary>
    public int AwakeTick { get; set; }
    /// <summary>Tick desde el que puede volver a atacar.</summary>
    public int ReadyTick { get; set; }
    /// <summary>Tick en que acaba el ataque que está haciendo, o -1.</summary>
    public int StrikeTick { get; set; } = -1;

    /// <summary>A quién persigue y dónde lo vio por última vez (ver EnemySystem.Chase).</summary>
    public Player Prey { get; set; }
    public Vector2 PreySeenAt { get; set; }

    public static string NameFor(int id, int kind) => $"Enemy_{id}_{kind}";

    public override void _EnterTree()
    {
        string[] parts = Name.ToString().Split('_');
        NetId = int.Parse(parts[1]);
        Kind = EnemyKind.All[int.Parse(parts[2])];
        Health = Kind.Health;
    }

    public override void _Ready() =>
        GetNode<CollisionShape2D>("CollisionShape2D").Shape = new CircleShape2D { Radius = Radius };

    public void TakeDamage(DamageInfo damage)
    {
        if (IsQueuedForDeletion()) return;
        Health -= damage.Amount;
        if (Health > 0) return;
        QueueFree();
        Died?.Invoke(this, damage);
    }
}
