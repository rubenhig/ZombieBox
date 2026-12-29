using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Ciclo de la partida: sala, partida, final y vuelta a empezar. Solo el servidor decide;
/// los clientes conectan su interfaz a lo que les llega replicado.
/// </summary>
public partial class SessionSystem : Node
{
    [Export] public PackedScene LevelScene { get; set; }
    [Export] public WaveSystem WaveSystem { get; set; }
    [Export] public SpawnSystem SpawnSystem { get; set; }

    private const int MinPlayersToStart = 2; // TODO: configurable por argumentos
    private static readonly Vector2 PlayerSpawnCenter = new(960, 540);

    private readonly HashSet<long> _connectedPeerIds = new();
    private Node _playersContainer;
    private HUD _hud;
    private LobbyScreen _lobbyScreen;
    private GameStateManager _gameState;

    public NetcodeSystem Netcode { get; private set; }
    private bool IsOffline => Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer;

    // Se cuenta en el momento, en lugar de llevar un contador que haya que mantener
    // al día con cada muerte, desconexión o reinicio.
    public IEnumerable<Player> Players =>
        _playersContainer.GetChildren().OfType<Player>().Where(p => !p.IsQueuedForDeletion());
    public int AlivePlayers => Players.Count(p => p.IsAlive);

    public override void _Ready()
    {
        _hud = GetNode<HUD>("UI/HUD");
        _lobbyScreen = GetNode<LobbyScreen>("UI/LobbyScreen");
        _gameState = GetNode<GameStateManager>("Managers/GameStateManager");
        _playersContainer = GetNode("World/Entities/Players");

        SpawnSystem.Configure(_playersContainer, GetNode("World/Entities/Enemies"), GetNode("World/Entities/Bullets"));
        Netcode = GetNode<NetcodeSystem>("Managers/NetcodeSystem");
        Netcode.Configure(_playersContainer, GetNode("World/Entities/Enemies"), _gameState);
        _playersContainer.ChildEnteredTree += OnPlayerNodeAdded;

        LevelScene ??= GD.Load<PackedScene>("res://scenes/modes/Arena01.tscn");
        var level = LevelScene.Instantiate<Level>();
        GetNode("World/Level").AddChild(level);

        WaveSystem.Configure(level.SpawnPoints, SpawnSystem);
        WaveSystem.WaveChanged += _hud.OnWaveChanged;
        _hud.RestartRequested += RequestRestart;

        _gameState.StateChanged += OnGameStateChanged;
        _gameState.Initialize(GetNode("World"));
        OnGameStateChanged((long)_gameState.CurrentState);

        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;

        if (!NetworkUtils.IsServer()) return;

        // Un servidor dedicado no juega; en un jugador, sí.
        if (!GetNode<NetworkSystem>("/root/NetworkSystem").IsDedicatedServer) OnPeerConnected(1);
        foreach (int id in Multiplayer.GetPeers()) OnPeerConnected(id);
    }

    public override void _ExitTree()
    {
        // Multiplayer sobrevive a esta escena.
        Multiplayer.PeerConnected -= OnPeerConnected;
        Multiplayer.PeerDisconnected -= OnPeerDisconnected;
    }

    // --- Conexiones (servidor) ---

    private void OnPeerConnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Add(id);
        if (_gameState.CurrentState == GameState.Playing) SpawnPlayer(id);
        else if (_gameState.CurrentState == GameState.WaitingToStart) StartIfEnoughPlayers();
    }

    private void OnPeerDisconnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Remove(id);
        _playersContainer.GetNodeOrNull(id.ToString())?.QueueFree();
        GD.Print($"SessionSystem: Peer {id} left. Alive: {AlivePlayers}");

        if (_connectedPeerIds.Count == 0) ReturnToLobby();
        else if (_gameState.CurrentState == GameState.Playing) EndIfNobodyAlive();
        else UpdateLobby();
    }

    // --- Ciclo de la partida (servidor) ---

    private void StartIfEnoughPlayers()
    {
        if (IsOffline || _connectedPeerIds.Count >= MinPlayersToStart) StartMatch();
        else UpdateLobby();
    }

    private void StartMatch()
    {
        SpawnSystem.ClearEnemiesAndBullets();
        int index = 0;
        foreach (long id in _connectedPeerIds)
        {
            Vector2 position = SpawnPosition(index++);
            var player = _playersContainer.GetNodeOrNull<Player>(id.ToString());
            if (player != null) player.ResetForMatch(position);
            else SpawnSystem.SpawnPlayer(id, position);
        }

        GD.Print($"SessionSystem: Match started with {_connectedPeerIds.Count} player(s)");
        _gameState.SetState(GameState.Playing);
        if (!LaunchOptions.Sandbox) WaveSystem.StartWaves();
    }

    private void EndIfNobodyAlive()
    {
        if (_gameState.CurrentState != GameState.Playing || AlivePlayers > 0) return;

        GD.Print("SessionSystem: Nobody alive, match over");
        WaveSystem.StopWaves();
        _gameState.SetState(GameState.GameOver);
    }

    private void ReturnToLobby()
    {
        WaveSystem.StopWaves();
        SpawnSystem.ClearEnemiesAndBullets();
        foreach (Player player in Players) player.QueueFree();
        _gameState.SetState(GameState.WaitingToStart);
    }

    /// <summary>Lo pide cualquier jugador desde la pantalla final.</summary>
    public void RequestRestart() => RpcId(1, nameof(ServerRestart));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerRestart()
    {
        if (!NetworkUtils.IsServer() || _gameState.CurrentState != GameState.GameOver) return;

        if (IsOffline || _connectedPeerIds.Count >= MinPlayersToStart) StartMatch();
        else ReturnToLobby();
    }

    private void SpawnPlayer(long id) => SpawnSystem.SpawnPlayer(id, SpawnPosition(_connectedPeerIds.Count - 1));

    private static Vector2 SpawnPosition(int index) =>
        PlayerSpawnCenter + Vector2.FromAngle(index * Mathf.Tau / 8) * 150;

    // --- Reacción a lo que ocurre (servidor y clientes) ---

    private void OnGameStateChanged(long stateIdx)
    {
        var state = (GameState)stateIdx;
        _lobbyScreen.Visible = state == GameState.WaitingToStart;
        _hud.SetGameOverVisible(state == GameState.GameOver);
        UpdateLobby();
    }

    private void UpdateLobby() => _lobbyScreen.UpdateStatus(_connectedPeerIds.Count, MinPlayersToStart);

    private void OnPlayerNodeAdded(Node node)
    {
        if (node is not Player player) return;

        if (NetworkUtils.IsServer())
        {
            player.Died += EndIfNobodyAlive;
            player.WeaponFired += (position, direction, shooter) =>
                SpawnSystem.OnPlayerWeaponFired(player, position, direction, shooter);
        }

        if (player.Name == Multiplayer.GetUniqueId().ToString()) _hud.RegisterPlayer(player);
    }
}
