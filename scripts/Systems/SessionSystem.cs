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
    public ProjectileSystem Projectiles => _projectiles;
    public FogOverlay Fog => _fog;
    public EffectsSystem Effects => _effects;
    /// <summary>La explosión de un explosivo.</summary>
    private WeaponData _enemyBurst;
    public EnemySystem Enemies { get; private set; }
    public BarricadeSystem Barricades { get; private set; }
    public DecoySystem Decoys { get; private set; }
    public AlarmSystem Alarms { get; private set; }
    public ReplayView Replay { get; private set; }

    public SoundSystem Sound { get; private set; }
    public Player LocalPlayer => _playersContainer.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    /// <summary>A quién seguimos: a nosotros mismos o, al caer, a quien diga el servidor.</summary>
    public Player Viewed => LocalPlayer is not { IsAlive: false } me ? LocalPlayer : _playersContainer.GetNodeOrNull<Player>(Netcode.ViewedId.ToString()) ?? me;

    private readonly Dictionary<long, string> _names = new();
    /// <summary>Servidor: bots que ocupan los sitios libres. Sus números son negativos; los de una conexión, no.</summary>
    private readonly Dictionary<long, string> _bots = new();
    private static readonly string[] BotNames = { "Ada", "Bruno", "Carla", "Dani", "Elsa", "Fito", "Gala", "Hugo" };
    private bool _greeted, _wasReloading;

    public int ScoreLimit => _gameState.ScoreLimit;
    public MatchSetup Setup { get; private set; }
    /// <summary>Servidor: ticks hasta que acaba el sorteo o la pantalla de resultados.</summary>
    private int _countdown;
    private bool UsesRaffle => !IsOffline && LaunchOptions.Mode == null;
    private readonly System.Random _random = new();
    private RaffleScreen _raffle;
    /// <summary>Servidor: armas, objetos y personaje que prefiere cada uno.</summary>
    private readonly Dictionary<long, (Loadout Loadout, Pockets Items, int Skin, int Trail, int Badge)> _choices = new();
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
    public IEnumerable<Player> Ranking => Players.OrderByDescending(p => p.Team == 0 ? 0 : Mode.TeamScore(p.Team)).ThenBy(p => p.Team).ThenByDescending(p => Mode.Score(p)).ThenBy(p => p.Deaths).ThenBy(p => p.PeerId);

    public override void _Ready()
    {
        _hud = GetNode<HUD>("UI/HUD");
        _hud.Bind(this);
        _lobbyScreen = GetNode<LobbyScreen>("UI/LobbyScreen");
        _lobbyScreen.Changed = SendChoicesIfOnline;
        _hud.LoadoutChanged = SendChoicesIfOnline;
        _raffle = new RaffleScreen { Name = "RaffleScreen" };
        _raffle.Bind(this);
        GetNode("UI").AddChild(_raffle);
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
            Preview = () => LocalPlayer is { IsAlive: true } me && me.Input.Holding is Item.Decoy or Item.Alarm ? (LocalPlayer.Position, Decoys.Landing(LocalPlayer, LocalPlayer.Input.Holding)) : null,
        };
        GetNode("World").AddChild(Decoys);
        Netcode.Decoys = Decoys;
        Alarms = new AlarmSystem { Name = "Alarms", CurrentTick = () => Netcode.Tick, Me = () => Multiplayer.GetUniqueId() };
        GetNode("World").AddChild(Alarms);
        Netcode.Alarms = Alarms;
        // Se guardan: si se cargan en cada uso, el recolector puede liberarlos a la vez y el servidor se cae.
        WeaponData barrelBlast = Blast.Barrel, spit = GD.Load<WeaponData>("res://resources/weapons/spit.tres");
        _enemyBurst = GD.Load<WeaponData>("res://resources/weapons/burst.tres");
        Netcode.BarrelExploded += barrel => Explode(barrel.Rect.GetCenter(), FindPlayer(barrel.BrokenBy), barrelBlast);
        Netcode.ExplosionShown += (position, radius) =>
        {
            _effects.Blast(position, radius);
            Sound.PlayAt("explosion", position);
        };
        Netcode.AlarmRang += alarm =>
        {
            if (alarm.Owner == Multiplayer.GetUniqueId()) Sound.Play("alarm");
            else Sound.PlayAt("alarm", alarm.Position);
        };
        Replay = new ReplayView { Name = "Replay" };
        AddChild(Replay);
        Netcode.ReplayReceived += replay => Replay.Play(replay, Level, FindPlayer(replay.KillerId), FindPlayer(replay.VictimId));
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
        _projectiles.Clarity = at => ClarityAt(at, 0);
        _effects.Clarity = at => ClarityAt(at, null);
        _effects.InSight = at => Viewed == null || Level == null || Watching.Any(w => Level.Visibility.CanSee(w.Position, at, 0, 4));
        _effects.Eyes = () => _fog.Eyes;
        Netcode.Wounded += _effects.Wounded;

        SpawnSystem.Configure(_playersContainer, enemies);
        Enemies = new EnemySystem
        {
            Name = "Enemies", Container = enemies, CurrentTick = () => Netcode.Tick, Playing = () => _gameState.CurrentState == global::GameState.Playing,
            Targets = () => Mode.Targets,
            Bite = (enemy, victim) =>
            {
                victim.TakeDamage(new DamageInfo(enemy.Kind.Damage, null, enemy.Position));
                Mode.Bitten(victim);
            },
            Spit = (enemy, angle) => Netcode.FireFromEnemy(enemy, angle, spit),
            Burst = enemy => enemy.TakeDamage(new DamageInfo(enemy.Health, null, enemy.Position)),
        };
        AddChild(Enemies);
        // Hasta que el servidor diga dónde está, no se ve.
        if (!NetworkUtils.IsServer()) enemies.ChildEnteredTree += node => ((Enemy)node).Visible = false;
        _projectiles.Configure(_playersContainer, enemies);
        _projectiles.Hit += OnBulletHit;
        if (NetworkUtils.IsServer()) _projectiles.Burst += (at, weapon, shooter) => Explode(at, FindPlayer(shooter), weapon);
        Feats = new Feats { Earned = Award };
        _projectiles.TrailOf = shooter => Trail.Get(FindPlayer(shooter)?.Trail ?? 0);
        Netcode.Interacted += player => Mode.Interact(player);
        _gameState.DoorsChanged += () => Level?.SetDoors(_gameState.Doors);
        Netcode.Configure(_playersContainer, enemies, _gameState, _projectiles);
        Netcode.ServerTicked += OnServerTick;
        Netcode.Spectated = dead => Mode.Spectated(dead);
        Netcode.NoiseHeard += (position, sound) => Sound.PlayAt(sound, position, hidden: true);
        Netcode.BarricadeChanged += (position, sound) => Sound.PlayAt(sound, position);
        if (NetworkUtils.IsServer()) _projectiles.WallHit += (body, weapon, shooter) => { if (Mode.AllowsDamage) Netcode.DamageBarricade(body, weapon.Damage, shooter); };
        Netcode.ShotFired += player => Log.Shot(player, Netcode.Tick);
        Tuning = GetNode<TuningSystem>("Managers/TuningSystem");
        AddChild(new TuningPanel { Name = "TuningPanel", Tuning = Tuning });

        _playersContainer.ChildEnteredTree += OnPlayerNodeAdded;
        _hud.RestartRequested += RequestRestart;
        _gameState.StateChanged += OnGameStateChanged;
        _gameState.SetupChanged += LoadSetup;
        _gameState.RoundStarted += OnRoundStarted;

        if (NetworkUtils.IsServer()) _gameState.Setup = FirstSetup().ToString();
        else if (_gameState.Setup != "") LoadSetup(_gameState.Setup);

        // Sin pantalla solo se crea para medir lo que trabaja el procesador (--crowd).
        if (LaunchOptions.View3D && (DisplayServer.GetName() != "headless" || LaunchOptions.Crowd > 0) && !GetNode<NetworkSystem>("/root/NetworkSystem").IsDedicatedServer) AddChild(new View3D { Name = "View3D", Session = this });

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

    private MatchSetup FirstSetup()
    {
        // Con sorteo, algo hay que tener cargado mientras se espera en la sala.
        if (UsesRaffle) return Raffle.Pick(_minPlayers, default, _random, LaunchOptions.Map);
        string mode = LaunchOptions.Mode ?? GameMode.Zombies;
        return new MatchSetup(mode, LaunchOptions.Map ?? GameMode.Create(mode, this).DefaultMap);
    }

    /// <summary>Carga reglas y mapa. En los clientes, cuando el servidor dice a qué se juega.</summary>
    private void LoadSetup(string setup)
    {
        Setup = MatchSetup.Parse(setup);
        Mode = GameMode.Create(Setup.Mode, this);
        Netcode.IsRival = Mode.CanHit;
        Netcode.SightRange = Mode.SightOf;
        _fog.SightRange = () => Mode.SightOf(Viewed);
        _projectiles.CanHit = LaunchOptions.Sandbox ? (_, _) => true : Mode.CanHit;
        Level?.QueueFree();
        Level = GD.Load<PackedScene>(MapInfo.Get(Setup.Map).Path).Instantiate<Level>();
        GetNode("World/Level").AddChild(Level);
        Level.SetDoors(_gameState.Doors);
        Mode.Dress(Level);
        Netcode.Visibility = _fog.Map = Decoys.Visibility = Alarms.Visibility = Level.Visibility;
        Barricades.Configure(Level);
        Enemies.Configure(Level);
        Netcode.MatesBlock = _projectiles.MatesBlock = Mode.MatesBlock;
        Netcode.Loaded = true;
        Decoys.Clear();
        Alarms.Clear();
        if (NetworkUtils.IsServer()) _gameState.ScoreLimit = Mode.ScoreLimit;
        _cameraOwner = null; // los límites son los del mapa
        // Si ha llegado el modo, el servidor ya tiene la partida cargada y puede atendernos.
        if (!_greeted && !NetworkUtils.IsServer())
        {
            _greeted = true;
            RpcId(1, nameof(ServerSetName), MyName);
            SendChoices();
            Tuning.AskForValues();
        }
        GD.Print($"SessionSystem: Setup {Setup}");
    }

    // --- Conexiones (servidor) ---

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    private void ServerSetName(string name)
    {
        if (!NetworkUtils.IsServer()) return;
        int id = Multiplayer.GetRemoteSenderId();
        if (!_connectedPeerIds.Contains(id)) return;
        _names.Remove(id);
        if (TicketOf(id) is { } ticket) name = ticket.Name;
        name = new string(name.Where(c => !char.IsControl(c)).Take(16).ToArray()).Trim();
        if (name == "") name = "Jugador";
        // Dos iguales no se distinguirían en el marcador.
        string unique = name;
        for (int i = 2; _names.ContainsValue(unique) || _bots.ContainsValue(unique); i++) unique = $"{name} {i}";
        _names[id] = unique;
        if (_playersContainer.GetNodeOrNull<Player>(id.ToString()) is { } player) player.DisplayName = unique;
        UpdateLobby();
    }

    /// <summary>Cuenta al servidor qué personaje y armas quiero. Los bots de prueba las eligen al azar.</summary>
    public void SendChoices()
    {
        (Loadout loadout, Pockets items, int skin) = LaunchOptions.Bot ? (RandomLoadout(), LaunchOptions.Items, 0) : (PlayerSettings.Loadout, PlayerSettings.Items, PlayerSettings.Skin);
        (int trail, int badge) = LaunchOptions.Bot ? (_random.Next(Trail.All.Length), _random.Next(Achievement.All.Length + 1)) : (PlayerSettings.Trail, PlayerSettings.Badge);
        RpcId(1, nameof(ServerSetChoices), loadout.Pack(), items.Pack(), skin, trail, badge);
    }

    /// <summary>Si aún se está conectando no hace falta: se envía al entrar.</summary>
    private void SendChoicesIfOnline()
    {
        if (_greeted || NetworkUtils.IsServer()) SendChoices();
    }

    private Loadout RandomLoadout()
    {
        int[] two = Enumerable.Range(0, LoadoutScreen.Catalog.Length).Where(i => LoadoutScreen.Catalog[i].Selectable).OrderBy(_ => _random.Next()).Take(2).ToArray();
        return new Loadout(two[0], two[1]);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerSetChoices(int packed, int packedItems, int skin, int trail, int badge)
    {
        if (!NetworkUtils.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        Loadout loadout = Loadout.Unpack(packed);
        if (!_connectedPeerIds.Contains(id) || !loadout.IsValid(LoadoutScreen.Catalog)) return;
        Pockets items = Pockets.Unpack(packedItems);
        if (!items.IsValid) return;
        bool first = !_choices.ContainsKey(id);
        if (TicketOf(id) is { } ticket)
        {
            if (!ticket.Has(Trail.Get(trail).Unlock)) trail = 0;
            if (badge > 0 && badge <= Achievement.All.Length && !ticket.Has(Achievement.All[badge - 1].Id)) badge = 0;
        }
        // Sin pase no se puede saber si se los ha ganado de verdad. No dan ventaja.
        _choices[id] = (loadout, items, Mathf.PosMod(skin, CharacterSkins.Count), Mathf.Clamp(trail, 0, Trail.All.Length - 1), Mathf.Clamp(badge, 0, Achievement.All.Length));
        if (FindPlayer(id) is not { } player) return;
        DressUp(player);
        player.NextLoadout = Mode.FixedLoadout ?? loadout;
        // Quien entra con la partida empezada aparece antes de decir qué quiere.
        if (!first) return;
        player.Weapons.Carried = player.NextLoadout;
        FillPockets(player);
        if (Players.All(p => p.Skin != _choices[id].Skin)) player.Skin = _choices[id].Skin;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority)]
    private void ClientLobby(string[] names, int needed) => _lobbyScreen.ShowPlayers(names, needed);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientKill(string killer, string victim, string weapon, int killerId, int victimId)
    {
        _hud.ShowKill(killer, victim, weapon, victimId == Multiplayer.GetUniqueId());
        if (killerId != Multiplayer.GetUniqueId() || killerId == victimId) return;
        Sound.Play("kill");
        _hud.ShowMyKill();
    }

    private void OnPeerConnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Add(id);
        if (id == 1)
        {
            _names[id] = MyName == "" ? "Jugador" : MyName;
            _choices[id] = (PlayerSettings.Loadout, PlayerSettings.Items, PlayerSettings.Skin, PlayerSettings.Trail, PlayerSettings.Badge);
        }
        if (_gameState.CurrentState == global::GameState.Playing)
        {
            // Si espera a la siguiente ronda, el bot le cede el sitio entonces.
            if (Mode.JoinsAlive) FillWithBots();
            JoinMatch(id);
        }
        else if (_gameState.CurrentState == global::GameState.WaitingToStart) StartIfEnoughPlayers();
    }

    private void OnPeerDisconnected(long id)
    {
        if (!NetworkUtils.IsServer() || !_connectedPeerIds.Remove(id)) return;

        _projectiles.ForgetPlayer((int)id);
        _names.Remove(id);
        _choices.Remove(id);
        if (_playersContainer.GetNodeOrNull<Player>(id.ToString()) is { } gone)
        {
            Log.Left(gone);
            GameHost.Current?.Count(TicketOf(id), gone, won: false);
            gone.QueueFree();
        }
        GD.Print($"SessionSystem: Peer {id} left. Alive: {AlivePlayers}");

        if (_connectedPeerIds.Count == 0) ReturnToLobby();
        else if (_gameState.CurrentState == global::GameState.Playing)
        {
            FillWithBots();
            EndIfOver();
        }
        else UpdateLobby();
    }

    // --- Ciclo de la partida (servidor) ---

    private void StartIfEnoughPlayers()
    {
        if (EnoughPlayers) Next();
        else UpdateLobby();
    }

    /// <summary>Personas y los bots que completan la sala.</summary>
    private int Participants => Mathf.Max(_connectedPeerIds.Count, LaunchOptions.Bots);
    private bool EnoughPlayers => IsOffline || _connectedPeerIds.Count > 0 && Participants >= _minPlayers && (GameHost.Current?.MayStart(_connectedPeerIds.Count) ?? true);
    /// <summary>Servidor de salas: con qué pase ha entrado, o null.</summary>
    private Ticket TicketOf(long id) => GetNode<NetworkSystem>("/root/NetworkSystem").Tickets.GetValueOrDefault(id);
    public void StartWhenReady()
    {
        if (_gameState.CurrentState == global::GameState.WaitingToStart && EnoughPlayers) Next();
    }

    public bool HasWon(Player p) => Mode is not ZombiesMode && (Mode.HasTeams ? Mode.TeamScore(p.Team) > Mode.TeamScore(3 - p.Team) : Ranking.First() == p);

    /// <summary>Entra con la partida empezada.</summary>
    private void JoinMatch(long id)
    {
        SpawnPlayer(id);
        if (!Mode.JoinsAlive) _playersContainer.GetNode<Player>(id.ToString()).Health = 0;
    }

    /// <summary>Pone o quita bots para que haya los justos. Se van antes los que ya han caído y los que van peor.</summary>
    private void FillWithBots()
    {
        int wanted = Participants - _connectedPeerIds.Count;
        while (_bots.Count > wanted)
        {
            long id = _bots.Keys.OrderBy(b => FindPlayer(b) is { IsAlive: true } ? 1 : 0).ThenBy(b => FindPlayer(b) is { } p ? Mode.Score(p) : 0).First();
            _bots.Remove(id);
            Netcode.RemoveBot((int)id);
            _projectiles.ForgetPlayer((int)id);
            if (FindPlayer(id) is not { } leaving) continue;
            Log.Left(leaving);
            // El nombre queda libre ya, por si vuelve en este mismo tick.
            _playersContainer.RemoveChild(leaving);
            leaving.QueueFree();
        }
        while (_bots.Count < wanted)
        {
            int i = Enumerable.Range(0, BotNames.Length).First(n => !_bots.ContainsKey(-n - 1));
            _bots[-i - 1] = $"Bot {BotNames[i]}";
            JoinMatch(-i - 1);
        }
    }

    public Player FindPlayer(long id) => _playersContainer.GetNodeOrNull<Player>(id.ToString());

    /// <summary>Siguiente partida con quienes están: sorteo, si lo hay, y a jugar.</summary>
    private void Next()
    {
        _gameState.NextIn = -1;
        if (!EnoughPlayers) ReturnToLobby();
        else if (!UsesRaffle) StartMatch();
        else
        {
            _gameState.Setup = Raffle.Pick(Participants, Setup, _random, LaunchOptions.Map).ToString();
            _countdown = Mathf.RoundToInt(RaffleScreen.Seconds * Engine.PhysicsTicksPerSecond);
            _gameState.SetState(global::GameState.Drawing);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_countdown <= 0) return;
        _countdown--;
        bool results = _gameState.CurrentState == global::GameState.GameOver;
        if (results) _gameState.NextIn = Mathf.CeilToInt(_countdown / (float)Engine.PhysicsTicksPerSecond);
        // Al acabar el paso de física: el mundo no se activa hasta entonces y nadie podría moverse.
        if (_countdown == 0) Callable.From(results ? Next : EnoughPlayers ? StartMatch : ReturnToLobby).CallDeferred();
    }

    private void StartMatch()
    {
        SpawnSystem.ClearEnemies();
        _projectiles.Clear();
        Barricades.Clear();
        Decoys.Clear();
        Alarms.Clear();
        Log.Start(Netcode.Tick);
        Feats.MatchStarted();
        Mode.Prepare();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        foreach (Player player in Players) player.Health = 0;
        FillWithBots();
        foreach (Player player in Players) player.Team = 0;
        // Primero quien ha elegido equipo, luego las demás personas y después los bots, cada grupo barajado: así quedan repartidos.
        foreach (long id in _connectedPeerIds.OrderBy(id => TicketOf(id) is { Team: > 0 } ? 0 : 1).ThenBy(_ => _random.Next()).Concat(_bots.Keys.OrderBy(_ => _random.Next())).ToList()) SpawnPlayer(id);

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
        Alarms.Clear();
        FillWithBots();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        List<Player> players = Players.ToList();
        foreach (Player player in players) player.Health = 0;
        foreach (Player player in players)
        {
            Log.Born(player, Netcode.Tick);
            ChooseLoadout(player);
            player.Respawn(Mode.SpawnPosition(player), 0);
            FillPockets(player);
            player.Health = Mode.Card.Health;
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
        if (LaunchOptions.MatchLog) MatchLog.Write($"{GameMode.TitleOf(Setup.Mode)} en {MapInfo.Get(Setup.Map).Title}\n" + Log.Report(Netcode.Tick, Ranking, Tuning.Snapshot()));
        Mode.End();
        if (UsesRaffle) _countdown = LaunchOptions.ResultsSeconds * Engine.PhysicsTicksPerSecond;
        _gameState.SetState(global::GameState.GameOver);
    }

    private void ReturnToLobby()
    {
        _countdown = 0;
        _gameState.NextIn = -1;
        Mode.End();
        SpawnSystem.ClearEnemies();
        _projectiles.Clear();
        foreach (long id in _bots.Keys) Netcode.RemoveBot((int)id);
        _bots.Clear();
        foreach (Player player in Players) player.QueueFree();
        _gameState.SetState(global::GameState.WaitingToStart);
    }

    /// <summary>Lo pide cualquier jugador desde la pantalla final.</summary>
    public void RequestRestart() => RpcId(1, nameof(ServerRestart));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerRestart()
    {
        if (!NetworkUtils.IsServer() || _gameState.CurrentState != global::GameState.GameOver || GameHost.Current != null) return;

        _countdown = 0;
        Next();
    }

    /// <summary>Crea al jugador con un personaje que nadie más tenga.</summary>
    private Player AddPlayer(long id)
    {
        var used = Players.Select(p => p.Skin).ToHashSet();
        Player player = SpawnSystem.SpawnPlayer(id);
        // Los bots, por el final, para dejar libres los que la gente suele elegir.
        var free = Enumerable.Range(0, CharacterSkins.Count).Where(s => !used.Contains(s)).ToList();
        player.Skin = _choices.TryGetValue(id, out var choice) && free.Contains(choice.Skin) ? choice.Skin : _bots.ContainsKey(id) ? free.LastOrDefault() : free.FirstOrDefault();
        return player;
    }

    private void SpawnPlayer(long id)
    {
        Player player = _playersContainer.GetNodeOrNull<Player>(id.ToString()) ?? AddPlayer(id);
        if (_names.TryGetValue(id, out string name) || _bots.TryGetValue(id, out name)) player.DisplayName = name;
        if (!Mode.HasTeams) player.Team = Mode.TeamOf(player);
        else if (player.Team == 0 && TicketOf(id) is { Team: > 0 } ticket) player.Team = ticket.Team;
        else if (player.Team == 0) player.Team = Players.Count(p => p.Team == 1) <= Players.Count(p => p.Team == 2) ? 1 : 2;
        if (_bots.ContainsKey(id) && player.Input.Controls is not BotControls)
        {
            var controls = new BotControls(peaceful: false, plansItems: true);
            player.Input.Controls = controls;
            Netcode.AddBot((int)id, controls);
        }
        ChooseLoadout(player);
        DressUp(player);
        Log.Born(player, Netcode.Tick);
        player.FallSeconds = 0;
        Mode.Joined(player);
        player.ResetForMatch(Mode.SpawnPosition(player));
        FillPockets(player);
        player.Health = Mode.Card.Health;
    }

    private void ChooseLoadout(Player player) =>
        player.NextLoadout = Mode.FixedLoadout ?? (_choices.TryGetValue(player.PeerId, out var choice) ? choice.Loadout : _bots.ContainsKey(player.PeerId) ? RandomLoadout() : Loadout.Default);

    private void DressUp(Player player)
    {
        if (_choices.TryGetValue(player.PeerId, out var choice)) (player.Trail, player.Badge) = (choice.Trail, choice.Badge);
    }

    // --- Logros ---

    /// <summary>Servidor: lo que merece un logro.</summary>
    public Feats Feats { get; private set; }
    /// <summary>Los conseguidos en esta partida por quien juega aquí.</summary>
    public List<string> EarnedNow { get; } = new();
    private readonly HashSet<(long, string)> _awarded = new();

    /// <summary>Una vez por conexión: el cliente ya sabe si lo tenía de antes.</summary>
    private void Award(Player player, string achievement)
    {
        if (!_connectedPeerIds.Contains(player.PeerId) || !_awarded.Add((player.PeerId, achievement))) return;
        if (GameHost.Current != null && !GameHost.Current.Earned(player.PeerId, achievement)) return;
        RpcId(player.PeerId, nameof(ClientEarned), Achievement.IndexOf(achievement));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientEarned(int index)
    {
        if (index < 0 || index >= Achievement.All.Length || !Profile.Earn(Achievement.All[index].Id)) return;
        string title = Achievement.All[index].Title;
        EarnedNow.Add(title);
        _hud.ShowAchievement(title);
        Sound.Play("achievement");
    }

    /// <summary>Servidor: alguien ha reanimado a otro. Los dos llevan la cuenta.</summary>
    public void Rescued(Player helper, Player fallen)
    {
        Feats.Rescued(helper);
        GameHost.Current?.Rescued(helper.PeerId, fallen.DisplayName);
        foreach (var (me, mate, byMe) in new[] { (helper, fallen, true), (fallen, helper, false) })
            if (_connectedPeerIds.Contains(me.PeerId)) RpcId(me.PeerId, nameof(ClientRescue), mate.DisplayName, byMe);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientRescue(string mate, bool byMe) => Profile.Rescue(mate, byMe);

    private void FillPockets(Player player)
    {
        Item[] two = ItemInfo.All.OrderBy(_ => _random.Next()).Take(2).ToArray();
        Pockets items = _choices.TryGetValue(player.PeerId, out var choice) ? choice.Items : _bots.ContainsKey(player.PeerId) ? Pockets.Full(two[0], two[1]) : Pockets.Default;
        player.Pockets = Mode.ItemRefills == 0 ? default : items.Refilled(Mode.ItemRefills);
    }

    private void OnBulletHit(ProjectileSystem.HitEvent hit)
    {
        // Lo que explota hace el daño al explotar.
        if (!Mode.AllowsDamage || hit.Weapon.BlastRadius > 0) return;
        Node2D target = hit.Target;
        var attacker = _playersContainer.GetNodeOrNull<Player>(hit.Shooter.ToString());
        if (target is Player { IsAlive: true, Invulnerable: false } victim && attacker != null) Log.Hit(attacker, victim, hit.Weapon, Netcode.Tick);
        if (!LaunchOptions.Sandbox) ((IDamageable)target).TakeDamage(new DamageInfo(Mode.DamageOf(hit.Weapon, attacker, target), attacker, hit.Position, hit.Weapon));
    }

    /// <summary>Servidor: un aviso para un jugador, o para todos si es null.</summary>
    public void Tell(Player player, string text)
    {
        if (player != null && _bots.ContainsKey(player.PeerId)) return;
        if (player != null) RpcId(player.PeerId, nameof(ClientTell), text);
        else Rpc(nameof(ClientTell), text);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientTell(string text) => _hud.ShowMessage(text);

    /// <summary>Servidor: hace salir a un enemigo (ver EnemyKind).</summary>
    public void SpawnEnemy(Vector2 at, int kind)
    {
        Enemy enemy = SpawnSystem.SpawnEnemy(at, kind);
        enemy.AwakeTick = Netcode.Tick + EnemySystem.EmergeTicks;
        enemy.Died += (dead, damage) =>
        {
            if (damage.Attacker != null) Mode.EnemyKilled(damage.Attacker, dead);
            if (dead.Kind.Behaviour == EnemyBehaviour.Bomber) Explode(dead.Position, damage.Attacker, _enemyBurst);
        };
    }

    /// <summary>Servidor: daña a todo lo que haya cerca y no esté tras una pared, también a quien la provocó.</summary>
    public void Explode(Vector2 at, Player attacker, WeaponData weapon)
    {
        Netcode.SendExplosion(at, weapon.BlastRadius);
        if (!Mode.AllowsDamage) return;
        int DamageTo(Vector2 target) => Level.Visibility.LineOfSight(at, target) ? Blast.Damage(weapon, at.DistanceTo(target)) : 0;
        foreach (Player p in Players.Where(p => p.IsAlive).ToList())
            if (DamageTo(p.Position) is > 0 and var damage && (attacker == null || p == attacker || weapon.HurtsMates || Mode.CanHit(attacker.PeerId, p)))
                p.TakeDamage(new DamageInfo(Mathf.Min(damage, weapon.MaxPlayerDamage), attacker, at, weapon));
        foreach (Enemy e in Enemies.All.ToList())
            if (DamageTo(e.Position) is > 0 and var damage) e.TakeDamage(new DamageInfo(damage, attacker, at, weapon));
        Netcode.DamageBarricadesAround(at, weapon, attacker?.PeerId ?? 0);
    }

    // --- Reacción a lo que ocurre (servidor y clientes) ---

    private void OnGameStateChanged(long stateIdx)
    {
        var state = (GameState)stateIdx;
        _lobbyScreen.Visible = state == global::GameState.WaitingToStart;
        _hud.OnStateChanged(state);
        Replay.Stop();
        if (state == global::GameState.Playing)
        {
            _effects.Clear();
            EarnedNow.Clear();
        }
        if (state == global::GameState.GameOver && LocalPlayer is { } me)
            Profile.Finished(me, Mode is ZombiesMode, HasWon(me), _gameState.Wave);
        if (state is global::GameState.Playing or global::GameState.GameOver) Sound.Play(state == global::GameState.Playing ? "match_start" : "match_end");
        if (state == global::GameState.Drawing) _raffle.Start();
        else _raffle.Visible = false;
        if (state == global::GameState.Playing && !NetworkUtils.IsServer()) Netcode.ResetForMatch();
        UpdateLobby();
    }

    private void OnRoundStarted()
    {
        Replay.Stop();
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

        if (NetworkUtils.IsServer()) player.Fell += fallen => Mode.PlayerFell(fallen);
        if (NetworkUtils.IsServer())
            player.Died += (victim, damage) =>
            {
                Log.Death(victim, damage.Attacker, damage.Weapon, Netcode.Tick);
                Mode.PlayerDied(victim, damage);
                Feats.Killed(victim, damage);
                if (Mode.OneLife) Netcode.SendReplay(victim, damage);
                foreach (long id in _names.Keys)
                    RpcId(id, nameof(ClientKill), damage.Attacker?.DisplayName ?? "", victim.DisplayName, damage.Weapon?.DisplayName ?? "", damage.Attacker?.PeerId ?? 0, victim.PeerId);
            };

        player.Controller.CanShoot = tick => Mode?.CanFire(player, tick) ?? true;
        _effects.Watch(player);
        player.Visuals.Stepped += () => { if (!Footsteps.AreQuiet(player.Velocity.Length())) Sound.PlayAt("step", player.Position); };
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

        foreach (Player p in Players)
        {
            bool mate = Viewed?.IsMate(p) == true;
            p.Visuals.Clarity = p == Viewed || mate ? 1 : ClarityAt(p.Position, ProjectileSystem.PlayerRadius);
            // A los compañeros, y a lo que solo ven ellos, no los tapa la niebla.
            p.ZIndex = mate || p.Team != 0 && p != Viewed && !SeenByMe(p.Position, ProjectileSystem.PlayerRadius) ? FogOverlay.Layer + 1 : 0;
        }

        foreach (Enemy e in Enemies.All)
        {
            if (!e.Visible) continue;
            float clarity = ClarityAt(e.Position, e.Radius);
            e.Modulate = new Color(1, 1, 1, clarity);
            e.ZIndex = SeenByMe(e.Position, e.Radius) ? 0 : FogOverlay.Layer + 1;
            // Los que no se ven los hace oír el servidor.
            if (clarity > 0.3f && GD.Randf() < delta / GroanSeconds) Sound.PlayAt("groan", e.Position);
        }

        if (Viewed is { } viewed && viewed != _cameraOwner && viewed.IsInsideTree()) SetUpCamera(viewed);
        if (IsInstanceValid(_camera) && Level?.Bounds is { } bounds) FitCamera(bounds);
    }

    /// <summary>Cada cuánto gruñe un enemigo, de media.</summary>
    private const float GroanSeconds = 6;

    /// <summary>Por los ojos de quién se ve: los de a quien se sigue y los de sus compañeros vivos.</summary>
    private IEnumerable<Player> Watching => Players.Where(p => p.IsAlive && p.Visible && Viewed?.IsMate(p) == true).Prepend(Viewed);

    private bool SeenByMe(Vector2 at, float margin) => Viewed == null || Level == null || Level.Visibility.CanSee(Viewed.Position, at, 0, margin) && _fog.ClarityAt(at) > 0;

    /// <summary>Con qué claridad se ve un punto, por uno mismo o por un compañero.</summary>
    /// <param name="margin">Lo que sobresale lo que hay en ese punto, o null para no contar las paredes.</param>
    private float ClarityAt(Vector2 at, float? margin)
    {
        if (Viewed == null || Level == null) return 1; // aún cargando
        float best = 0;
        foreach (Player w in Watching)
        {
            float clarity = w == Viewed ? _fog.ClarityAt(at) : Gaze.Clarity(w.Position, w.Rotation, at, Mode.SightOf(w));
            if (clarity > best && (margin is not { } m || Level.Visibility.CanSee(w.Position, at, 0, m))) best = clarity;
        }
        return best;
    }

    private (Rect2 Rect, bool Fits)? _preview;
    private (Rect2, int) _previewFor;

    /// <summary>Silueta de la barricada que se va a colocar. </summary>
    private (Rect2, bool)? PreviewBarricade()
    {
        if (LocalPlayer is not { IsAlive: true } me || !ItemInfo.IsSolid(me.Input.Holding)) return _preview = null;
        // Comprobarlo lleva unos milisegundos: basta con hacerlo si cambia de sitio o de vez en cuando.
        var now = (BarricadeRules.Place(me.Position, me.Rotation, me.Input.Holding), Netcode.Tick / 10);
        if (_preview == null || now != _previewFor) _preview = Barricades.Plan(me, Players.Where(p => p.Visible), me.Input.Holding);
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
        _camera = new Camera2D { Name = "Camera" };
        FitCamera(bounds);
        player.AddChild(_camera);
        _camera.MakeCurrent();
    }

    /// <summary>No enseña más allá del mapa y, si cabe entero, lo deja centrado.</summary>
    private void FitCamera(Rect2 bounds)
    {
        _camera.Zoom = Vector2.One * GameSettings.Current.CameraZoom;
        Vector2 spare = (GetViewport().GetVisibleRect().Size / _camera.Zoom - bounds.Size).Max(Vector2.Zero) / 2;
        (_camera.LimitLeft, _camera.LimitTop) = ((int)(bounds.Position.X - spare.X), (int)(bounds.Position.Y - spare.Y));
        (_camera.LimitRight, _camera.LimitBottom) = ((int)(bounds.End.X + spare.X), (int)(bounds.End.Y + spare.Y));
    }
}
