using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Ciclo de la partida: sala, partida, resultados y revancha. Solo el servidor decide. No
/// sabe a qué se juega: eso es cosa de GameMode.
/// </summary>
public partial class SessionSystem : Node
{
    [Export] public WaveSystem WaveSystem { get; set; }
    [Export] public SpawnSystem SpawnSystem { get; set; }

    private readonly int _minPlayers = LaunchOptions.MinPlayers ?? 2;
    private readonly HashSet<long> _connectedPeerIds = new();
    private Node _playersContainer;
    private HUD _hud;
    private LobbyScreen _lobbyScreen;
    private GameStateManager _gameState;
    private ProjectileSystem _projectiles;
    private FogOverlay _fog;
    private Player LocalPlayer => _playersContainer.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public NetcodeSystem Netcode { get; private set; }
    public GameMode Mode { get; private set; }
    public Level Level { get; private set; }
    public GameStateManager GameState => _gameState;
    private bool IsOffline => Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer;

    // Se cuenta en el momento, en lugar de llevar un contador que haya que mantener
    // al día con cada muerte, desconexión o reinicio.
    public IEnumerable<Player> Players =>
        _playersContainer.GetChildren().OfType<Player>().Where(p => !p.IsQueuedForDeletion());
    public int AlivePlayers => Players.Count(p => p.IsAlive);
    public IEnumerable<Player> Ranking => Players.OrderByDescending(p => p.Kills).ThenBy(p => p.Deaths).ThenBy(p => p.PeerId);

    public override void _Ready()
    {
        _hud = GetNode<HUD>("UI/HUD");
        _lobbyScreen = GetNode<LobbyScreen>("UI/LobbyScreen");
        _gameState = GetNode<GameStateManager>("Managers/GameStateManager");
        _playersContainer = GetNode("World/Entities/Players");
        _projectiles = GetNode<ProjectileSystem>("World/Projectiles");
        Netcode = GetNode<NetcodeSystem>("Managers/NetcodeSystem");
        Node enemies = GetNode("World/Entities/Enemies");
        _fog = new FogOverlay { Name = "Fog", LocalPlayer = () => LocalPlayer };
        GetNode("World").AddChild(_fog);
        _projectiles.Viewpoint = () => LocalPlayer?.Position;

        SpawnSystem.Configure(_playersContainer, enemies);
        _projectiles.Configure(_playersContainer, enemies);
        _projectiles.Hit += OnBulletHit;
        Netcode.Configure(_playersContainer, enemies, _gameState, _projectiles);
        Netcode.ServerTicked += OnServerTick;

        _playersContainer.ChildEnteredTree += OnPlayerNodeAdded;
        WaveSystem.WaveChanged += _hud.OnWaveChanged;
        _hud.RestartRequested += RequestRestart;
        _gameState.StateChanged += OnGameStateChanged;
        _gameState.ModeChanged += LoadMode;
        _gameState.SecondsChanged += _hud.OnSecondsChanged;

        if (NetworkUtils.IsServer()) _gameState.ModeId = LaunchOptions.Mode ?? (IsOffline ? GameMode.Zombies : GameMode.Deathmatch);
        else if (_gameState.ModeId != "") LoadMode(_gameState.ModeId);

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

    /// <summary>Carga reglas y mapa. En los clientes, cuando el servidor dice a qué se juega.</summary>
    private void LoadMode(string id)
    {
        Mode = GameMode.Create(id, this);
        _projectiles.CanHit = LaunchOptions.Sandbox ? (_, _) => true : Mode.CanHit;
        Level?.QueueFree();
        Level = GD.Load<PackedScene>(Mode.LevelPath).Instantiate<Level>();
        GetNode("World/Level").AddChild(Level);
        Netcode.Visibility = _projectiles.Visibility = _fog.Map = Level.Visibility;
        _hud.SetMode(id);
        foreach (Player player in Players) SetUpCamera(player);
        GD.Print($"SessionSystem: Mode {id}");
    }

    // --- Conexiones (servidor) ---

    private void OnPeerConnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Add(id);
        if (_gameState.CurrentState == global::GameState.Playing) SpawnPlayer(id);
        else if (_gameState.CurrentState == global::GameState.WaitingToStart) StartIfEnoughPlayers();
    }

    private void OnPeerDisconnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Remove(id);
        _projectiles.ForgetPlayer((int)id);
        _playersContainer.GetNodeOrNull(id.ToString())?.QueueFree();
        GD.Print($"SessionSystem: Peer {id} left. Alive: {AlivePlayers}");

        if (_connectedPeerIds.Count == 0) ReturnToLobby();
        else if (_gameState.CurrentState == global::GameState.Playing) EndIfOver();
        else UpdateLobby();
    }

    // --- Ciclo de la partida (servidor) ---

    private void StartIfEnoughPlayers()
    {
        if (IsOffline || _connectedPeerIds.Count >= _minPlayers) StartMatch();
        else UpdateLobby();
    }

    private void StartMatch()
    {
        SpawnSystem.ClearEnemies();
        _projectiles.Clear();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        foreach (Player player in Players) player.Health = 0;
        foreach (long id in _connectedPeerIds) SpawnPlayer(id);

        GD.Print($"SessionSystem: Match started with {_connectedPeerIds.Count} player(s)");
        Mode.Begin();
        _gameState.SetState(global::GameState.Playing);
    }

    private void OnServerTick()
    {
        Mode.Tick();
        _gameState.SecondsLeft = Mode.SecondsLeft;
        EndIfOver();
    }

    private void EndIfOver()
    {
        if (_gameState.CurrentState != global::GameState.Playing || !Mode.IsOver) return;

        GD.Print("SessionSystem: Match over. " + string.Join(", ", Ranking.Select(p => $"{p.Name}: {p.Kills}/{p.Deaths}")));
        Mode.End();
        _gameState.SetState(global::GameState.GameOver);
    }

    private void ReturnToLobby()
    {
        Mode.End();
        SpawnSystem.ClearEnemies();
        _projectiles.Clear();
        foreach (Player player in Players) player.QueueFree();
        _gameState.SetState(global::GameState.WaitingToStart);
    }

    /// <summary>Lo pide cualquier jugador desde la pantalla final.</summary>
    public void RequestRestart() => RpcId(1, nameof(ServerRestart));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerRestart()
    {
        if (!NetworkUtils.IsServer() || _gameState.CurrentState != global::GameState.GameOver) return;

        if (IsOffline || _connectedPeerIds.Count >= _minPlayers) StartMatch();
        else ReturnToLobby();
    }

    private void SpawnPlayer(long id)
    {
        Player player = _playersContainer.GetNodeOrNull<Player>(id.ToString()) ?? SpawnSystem.SpawnPlayer(id);
        player.ResetForMatch(Mode.SpawnPosition(player));
    }

    private void OnBulletHit(ProjectileSystem.HitEvent hit)
    {
        Node2D target = hit.Target;
        var attacker = _playersContainer.GetNodeOrNull<Player>(hit.Shooter.ToString());
        bool wasAlive = target is Enemy && !target.IsQueuedForDeletion();
        if (!LaunchOptions.Sandbox) ((IDamageable)target).TakeDamage(new DamageInfo(hit.Weapon.Damage, attacker, hit.Position));
        if (wasAlive && target.IsQueuedForDeletion() && attacker != null) Mode.EnemyKilled(attacker);
    }

    // --- Reacción a lo que ocurre (servidor y clientes) ---

    private void OnGameStateChanged(long stateIdx)
    {
        var state = (GameState)stateIdx;
        _lobbyScreen.Visible = state == global::GameState.WaitingToStart;
        _hud.SetGameOver(state == global::GameState.GameOver, this);
        if (state == global::GameState.Playing && !NetworkUtils.IsServer()) Netcode.ResetForMatch();
        UpdateLobby();
    }

    private void UpdateLobby() => _lobbyScreen.UpdateStatus(_connectedPeerIds.Count, _minPlayers);

    private void OnPlayerNodeAdded(Node node)
    {
        if (node is not Player player) return;

        if (NetworkUtils.IsServer())
            player.Died += (victim, damage) => Mode.PlayerDied(victim, damage);

        if (player.PeerId == Multiplayer.GetUniqueId()) _hud.RegisterPlayer(player);
        // El nodo aún está entrando en el árbol.
        Callable.From(() => { if (IsInstanceValid(player)) SetUpCamera(player); }).CallDeferred();
    }

    /// <summary>La cámara sigue al jugador local, si el mapa no cabe en una pantalla.</summary>
    private void SetUpCamera(Player player)
    {
        if (player.PeerId != Multiplayer.GetUniqueId() || Level == null) return;
        player.GetNodeOrNull("Camera")?.Free();
        if (Level.Bounds is not { } bounds) return;
        var camera = new Camera2D
        {
            Name = "Camera",
            LimitLeft = (int)bounds.Position.X, LimitTop = (int)bounds.Position.Y,
            LimitRight = (int)bounds.End.X, LimitBottom = (int)bounds.End.Y,
        };
        player.AddChild(camera);
        camera.MakeCurrent();
    }
}
