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
    private EffectsSystem _effects;
    public BarricadeSystem Barricades { get; private set; }
    public DecoySystem Decoys { get; private set; }

    public SoundSystem Sound { get; private set; }
    public Player LocalPlayer => _playersContainer.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    /// <summary>A quién seguimos: a nosotros mismos o, al caer, a quien diga el servidor.</summary>
    public Player Viewed => LocalPlayer is not { IsAlive: false } me ? LocalPlayer : _playersContainer.GetNodeOrNull<Player>(Netcode.ViewedId.ToString()) ?? me;

    private readonly Dictionary<long, string> _names = new();
    private bool _greeted, _wasReloading;

    /// <summary>Puntos para ganar, según el servidor.</summary>
    public int ScoreLimit { get; private set; }
    private static string MyName => LaunchOptions.PlayerName ?? (LaunchOptions.Bot ? "Bot" : PlayerSettings.Name);

    public MatchLog Log { get; } = new();
    public TuningSystem Tuning { get; private set; }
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
    public IEnumerable<Player> Ranking => Players.OrderByDescending(p => Mode.Score(p)).ThenBy(p => p.Deaths).ThenBy(p => p.PeerId);

    public override void _Ready()
    {
        _hud = GetNode<HUD>("UI/HUD");
        _hud.Bind(this);
        _lobbyScreen = GetNode<LobbyScreen>("UI/LobbyScreen");
        _gameState = GetNode<GameStateManager>("Managers/GameStateManager");
        _playersContainer = GetNode("World/Entities/Players");
        _projectiles = GetNode<ProjectileSystem>("World/Projectiles");
        Netcode = GetNode<NetcodeSystem>("Managers/NetcodeSystem");
        Node enemies = GetNode("World/Entities/Enemies");
        _fog = new FogOverlay { Name = "Fog", Viewed = () => Viewed };
        GetNode("World").AddChild(_fog);
        GetNode("World").AddChild(new BoxOverlay { Name = "Box", Session = this });
        _effects = new EffectsSystem { Name = "Effects", LocalPlayer = () => LocalPlayer, Viewed = () => Viewed, Players = () => Players };
        GetNode("World").AddChild(_effects);
        Barricades = new BarricadeSystem { Name = "Barricades", CurrentTick = () => Netcode.Tick, Preview = PreviewBarricade };
        GetNode("World").AddChild(Barricades);
        Netcode.Barricades = Barricades;
        Decoys = new DecoySystem
        {
            Name = "Decoys", CurrentTick = () => Netcode.Tick,
            Preview = () => LocalPlayer is { IsAlive: true } me && me.Input.Holding == Item.Decoy ? (me.Position, Decoys.Landing(me)) : null,
        };
        GetNode("World").AddChild(Decoys);
        Netcode.Decoys = Decoys;
        Sound = new SoundSystem { Name = "Sound", Viewed = () => Viewed };
        AddChild(Sound);
        _projectiles.ShotShown += (id, angle, weapon, seen) =>
        {
            if (_playersContainer.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
            _effects.Shot(p, angle);
            // Si no se vio salir, el servidor ya mandó el ruido por su cuenta.
            if (seen) Sound.PlayAt(weapon.Sound, p.Position);
        };
        _projectiles.ImpactShown += (position, direction, body, mine) =>
        {
            _effects.Impact(position, direction, body);
            Sound.PlayAt(body ? "body_hit" : "wall_hit", position);
            if (!body || !mine) return;
            _hud.ShowHit();
            Sound.Play("hit_marker");
        };
        _projectiles.Viewpoint = () => Viewed?.Position;

        SpawnSystem.Configure(_playersContainer, enemies);
        _projectiles.Configure(_playersContainer, enemies);
        _projectiles.Hit += OnBulletHit;
        Netcode.Configure(_playersContainer, enemies, _gameState, _projectiles);
        Netcode.ServerTicked += OnServerTick;
        Netcode.Spectated = dead => Mode.Spectated(dead);
        Netcode.NoiseHeard += (position, sound) => Sound.PlayAt(sound, position, hidden: true);
        Netcode.BarricadeChanged += (position, sound) => Sound.PlayAt(sound, position);
        if (NetworkUtils.IsServer()) _projectiles.WallHit += (body, weapon) => { if (Mode.AllowsDamage) Netcode.DamageBarricade(body, weapon.Damage); };
        Netcode.ShotFired += player => Log.Shot(player, Netcode.Tick);
        Tuning = GetNode<TuningSystem>("Managers/TuningSystem");
        AddChild(new TuningPanel { Name = "TuningPanel", Tuning = Tuning });

        _playersContainer.ChildEnteredTree += OnPlayerNodeAdded;
        WaveSystem.WaveChanged += _hud.OnWaveChanged;
        _hud.RestartRequested += RequestRestart;
        _gameState.StateChanged += OnGameStateChanged;
        _gameState.ModeChanged += LoadMode;
        _gameState.RoundStarted += OnRoundStarted;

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
        Netcode.Visibility = _projectiles.Visibility = _fog.Map = _effects.Visibility = Decoys.Visibility = Level.Visibility;
        Barricades.Configure(Level);
        ScoreLimit = Mode.ScoreLimit;
        _cameraOwner = null; // los límites son los del mapa
        // Si ha llegado el modo, el servidor ya tiene la partida cargada y puede atendernos.
        if (!_greeted && !NetworkUtils.IsServer())
        {
            _greeted = true;
            RpcId(1, nameof(ServerSetName), MyName);
            Tuning.AskForValues();
        }
        GD.Print($"SessionSystem: Mode {id}");
    }

    // --- Conexiones (servidor) ---

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    private void ServerSetName(string name)
    {
        if (!NetworkUtils.IsServer()) return;
        int id = Multiplayer.GetRemoteSenderId();
        if (!_connectedPeerIds.Contains(id)) return;
        _names.Remove(id);
        name = new string(name.Where(c => !char.IsControl(c)).Take(16).ToArray()).Trim();
        if (name == "") name = "Jugador";
        // Dos iguales no se distinguirían en el marcador.
        string unique = name;
        for (int i = 2; _names.ContainsValue(unique); i++) unique = $"{name} {i}";
        _names[id] = unique;
        if (_playersContainer.GetNodeOrNull<Player>(id.ToString()) is { } player) player.DisplayName = unique;
        RpcId(id, nameof(ClientRules), Mode.ScoreLimit);
        UpdateLobby();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority)]
    private void ClientRules(int scoreLimit) => ScoreLimit = scoreLimit;

    [Rpc(MultiplayerApi.RpcMode.Authority)]
    private void ClientLobby(string[] names, int needed) => _lobbyScreen.ShowPlayers(names, needed);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientKill(string killer, string victim, string weapon, int killerId, int victimId)
    {
        _hud.ShowKill(killer, victim, weapon, victimId == Multiplayer.GetUniqueId());
        if (killerId == Multiplayer.GetUniqueId() && killerId != victimId) Sound.Play("kill");
    }

    private void OnPeerConnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Add(id);
        if (id == 1) _names[id] = MyName == "" ? "Jugador" : MyName;
        if (_gameState.CurrentState == global::GameState.Playing)
        {
            SpawnPlayer(id);
            if (!Mode.JoinsAlive) _playersContainer.GetNode<Player>(id.ToString()).Health = 0;
        }
        else if (_gameState.CurrentState == global::GameState.WaitingToStart) StartIfEnoughPlayers();
    }

    private void OnPeerDisconnected(long id)
    {
        if (!NetworkUtils.IsServer() || !_connectedPeerIds.Remove(id)) return;

        _projectiles.ForgetPlayer((int)id);
        _names.Remove(id);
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
        Barricades.Clear();
        Decoys.Clear();
        Log.Start(Netcode.Tick);
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        foreach (Player player in Players) player.Health = 0;
        foreach (long id in _connectedPeerIds) SpawnPlayer(id);

        GD.Print($"SessionSystem: Match started with {_connectedPeerIds.Count} player(s)");
        Mode.Begin();
        _gameState.SetState(global::GameState.Playing);
    }

    /// <summary>Todos vivos y repartidos, para empezar otra ronda.</summary>
    public void RespawnAll()
    {
        _projectiles.Clear();
        Barricades.Clear();
        Decoys.Clear();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        List<Player> players = Players.ToList();
        foreach (Player player in players) player.Health = 0;
        foreach (Player player in players)
        {
            Log.Born(player, Netcode.Tick);
            player.Respawn(Mode.SpawnPosition(player), 0);
            (player.Barricades, player.Decoys) = (Mode.Barricades, Mode.Decoys);
        }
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

        GD.Print("SessionSystem: Match over. " + string.Join(", ", Ranking.Select(p => $"{p.Name}: {Mode.Score(p)} ({p.Kills}/{p.Deaths})")));
        if (LaunchOptions.MatchLog) MatchLog.Write(Log.Report(Netcode.Tick, Ranking, Tuning.Snapshot()));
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

    /// <summary>Crea al jugador con un personaje que nadie más tenga.</summary>
    private Player AddPlayer(long id)
    {
        var used = Players.Select(p => p.Skin).ToHashSet();
        Player player = SpawnSystem.SpawnPlayer(id);
        player.Skin = Enumerable.Range(0, CharacterSkins.Count).FirstOrDefault(s => !used.Contains(s));
        return player;
    }

    private void SpawnPlayer(long id)
    {
        Player player = _playersContainer.GetNodeOrNull<Player>(id.ToString()) ?? AddPlayer(id);
        if (_names.TryGetValue(id, out string name)) player.DisplayName = name;
        Log.Born(player, Netcode.Tick);
        player.ResetForMatch(Mode.SpawnPosition(player));
        (player.Barricades, player.Decoys) = (Mode.Barricades, Mode.Decoys);
    }

    private void OnBulletHit(ProjectileSystem.HitEvent hit)
    {
        if (!Mode.AllowsDamage) return;
        Node2D target = hit.Target;
        var attacker = _playersContainer.GetNodeOrNull<Player>(hit.Shooter.ToString());
        bool wasAlive = target is Enemy && !target.IsQueuedForDeletion();
        if (target is Player { IsAlive: true, Invulnerable: false } victim && attacker != null) Log.Hit(attacker, victim, hit.Weapon, Netcode.Tick);
        if (!LaunchOptions.Sandbox) ((IDamageable)target).TakeDamage(new DamageInfo(hit.Weapon.Damage, attacker, hit.Position, hit.Weapon));
        if (wasAlive && target.IsQueuedForDeletion() && attacker != null) Mode.EnemyKilled(attacker);
    }

    // --- Reacción a lo que ocurre (servidor y clientes) ---

    private void OnGameStateChanged(long stateIdx)
    {
        var state = (GameState)stateIdx;
        _lobbyScreen.Visible = state == global::GameState.WaitingToStart;
        _hud.OnStateChanged(state);
        if (state == global::GameState.Playing) _effects.Clear();
        if (state != global::GameState.WaitingToStart) Sound.Play(state == global::GameState.Playing ? "match_start" : "match_end");
        if (state == global::GameState.Playing && !NetworkUtils.IsServer()) Netcode.ResetForMatch();
        UpdateLobby();
    }

    private void OnRoundStarted()
    {
        _effects.Clear();
        if (_gameState.CurrentState == global::GameState.Playing) Sound.Play("match_start");
        if (!NetworkUtils.IsServer()) Netcode.ResetForMatch();
    }

    /// <summary>Servidor: cuenta a quien está en la sala quién más hay.</summary>
    private void UpdateLobby()
    {
        if (!NetworkUtils.IsServer() || IsOffline || _gameState.CurrentState != global::GameState.WaitingToStart) return;
        // Solo a quien ya se ha presentado: los demás aún están cargando.
        string[] names = _names.Values.ToArray();
        foreach (long id in _names.Keys) RpcId(id, nameof(ClientLobby), names, _minPlayers);
    }

    private void OnPlayerNodeAdded(Node node)
    {
        if (node is not Player player) return;

        if (NetworkUtils.IsServer())
            player.Died += (victim, damage) =>
            {
                Log.Death(victim, damage.Attacker, damage.Weapon, Netcode.Tick);
                Mode.PlayerDied(victim, damage);
                foreach (long id in _names.Keys)
                    RpcId(id, nameof(ClientKill), damage.Attacker?.DisplayName ?? "", victim.DisplayName, damage.Weapon?.DisplayName ?? "", damage.Attacker?.PeerId ?? 0, victim.PeerId);
            };

        player.Controller.CanShoot = tick => Mode?.CanShoot(tick) ?? true;
        _effects.Watch(player);
        player.Visuals.Stepped += () => Sound.PlayAt("step", player.Position);
        int last = player.Health;
        player.HealthChanged += health =>
        {
            if (player == LocalPlayer && health != last) Sound.Play(health <= 0 ? "death" : health < last ? "hurt" : "respawn");
            last = health;
        };
    }

    public override void _Process(double delta)
    {
        // Recargar suena para uno mismo: el cargador lo lleva el dueño.
        bool reloading = LocalPlayer?.Weapons.Reloading ?? false;
        if (reloading && !_wasReloading) Sound.Play("reload");
        _wasReloading = reloading;

        if (Viewed is { } viewed && viewed != _cameraOwner && viewed.IsInsideTree()) SetUpCamera(viewed);
        if (IsInstanceValid(_camera)) _camera.Zoom = Vector2.One * GameSettings.Current.CameraZoom;
    }

    private (Rect2 Rect, bool Fits)? _preview;
    private (Rect2, int) _previewFor;

    /// <summary>Silueta de la barricada que se va a colocar. </summary>
    private (Rect2, bool)? PreviewBarricade()
    {
        if (LocalPlayer is not { IsAlive: true } me || me.Input.Holding != Item.Barricade) return _preview = null;
        // Comprobarlo lleva unos milisegundos: basta con hacerlo si cambia de sitio o de vez en cuando.
        var now = (BarricadeRules.Place(me.Position, me.Rotation), Netcode.Tick / 10);
        if (_preview == null || now != _previewFor) _preview = Barricades.Plan(me, Players.Where(p => p.Visible));
        _previewFor = now;
        me.Input.PlacementFits = _preview.Value.Fits;
        return _preview;
    }

    private Player _cameraOwner;
    private Camera2D _camera;

    /// <summary>La cámara sigue a un personaje, si el mapa no cabe en una pantalla.</summary>
    private void SetUpCamera(Player player)
    {
        if (Level == null) return;
        _cameraOwner = player;
        if (IsInstanceValid(_camera)) _camera.Free();
        if (Level.Bounds is not { } bounds) return;
        _camera = new Camera2D
        {
            Name = "Camera",
            LimitLeft = (int)bounds.Position.X, LimitTop = (int)bounds.Position.Y,
            LimitRight = (int)bounds.End.X, LimitBottom = (int)bounds.End.Y,
        };
        player.AddChild(_camera);
        _camera.MakeCurrent();
    }
}
