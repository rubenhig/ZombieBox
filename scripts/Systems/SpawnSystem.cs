using Godot;
using System;

/// <summary>
/// Centralized spawning system for all game entities.
/// Server-authoritative: only the server can spawn entities.
/// </summary>
public partial class SpawnSystem : Node
{
    [Export]
    public PackedScene PlayerScene { get; set; }

    [Export]
    public PackedScene EnemyScene { get; set; }

    private int _nextEnemyId = 1;
    private Node _playersContainer;
    private Node _enemiesContainer;

    public override void _Ready()
    {
        // Load default scenes if not assigned via Editor
        if (PlayerScene == null)
            PlayerScene = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn");

        if (EnemyScene == null)
            EnemyScene = GD.Load<PackedScene>("res://scenes/entities/enemy/enemy.tscn");
    }

    /// <summary>
    /// Configure the spawn containers. Called by SessionSystem after scene setup.
    /// </summary>
    public void Configure(Node playersContainer, Node enemiesContainer)
    {
        _playersContainer = playersContainer;
        _enemiesContainer = enemiesContainer;
    }

    /// <summary>
    /// Spawns a player for the given peer ID.
    /// Server-only.
    /// </summary>
    /// <returns>The spawned Player instance, or null if spawn failed.</returns>
    public Player SpawnPlayer(long peerId)
    {
        if (!NetworkUtils.IsServer()) return null;

        if (_playersContainer == null)
        {
            GD.PrintErr("SpawnSystem: Players container not configured!");
            return null;
        }

        if (_playersContainer.HasNode(peerId.ToString()))
        {
            GD.PrintErr($"SpawnSystem: Player {peerId} already exists. Skipping spawn.");
            return null;
        }

        GD.Print($"SpawnSystem: Spawning Player for Peer {peerId}");

        Player player = PlayerScene.Instantiate<Player>();
        player.Name = peerId.ToString();

        _playersContainer.AddChild(player, true);
        return player;
    }

    /// <summary>
    /// Spawns an enemy at the given position.
    /// Server-only.
    /// </summary>
    /// <returns>The spawned Enemy instance, or null if spawn failed.</returns>
    public Enemy SpawnEnemy(Vector2 position)
    {
        if (!NetworkUtils.IsServer()) return null;

        if (_enemiesContainer == null)
        {
            GD.PrintErr("SpawnSystem: Enemies container not configured!");
            return null;
        }

        Enemy enemy = EnemyScene.Instantiate<Enemy>();
        enemy.Name = $"Enemy_{_nextEnemyId}";
        _nextEnemyId = _nextEnemyId % ushort.MaxValue + 1;
        enemy.Position = position;

        _enemiesContainer.AddChild(enemy, true);

        GD.Print($"SpawnSystem: Spawned Enemy at {position}");
        return enemy;
    }

    /// <summary>Elimina enemigos para empezar otra partida. Solo servidor.</summary>
    public void ClearEnemies()
    {
        if (!NetworkUtils.IsServer()) return;
        foreach (Node node in _enemiesContainer.GetChildren()) node.QueueFree();
    }
}
