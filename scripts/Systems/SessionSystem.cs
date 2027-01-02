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
    public BarrelSystem Barrels { get; private set; }
    public GadgetSystem Gadgets { get; private set; }
    public DollSystem Dolls { get; private set; }
    /// <summary>Servidor: explosiones en cadena, en los modos que las tienen.</summary>
    public ChainReactions Chains { get; } = new();
    public MarkSystem Marks { get; private set; }
    public ReplayView Replay { get; private set; }

    public SoundSystem Sound { get; private set; }
    public Player LocalPlayer => _local ??= _playersContainer.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
    // Se preguntan muchas veces por frame. Se olvidan en cuanto entra o sale alguien.
    private Player _local;
    private Player[] _roster;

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
    /// <summary>Servidor: armas, aparatos y personaje que prefiere cada uno.</summary>
    private readonly Dictionary<long, (Loadout Loadout, GadgetSlots Gadgets, int Skin, int Trail, int Badge)> _choices = new();
    private static string MyName => LaunchOptions.PlayerName ?? (LaunchOptions.Bot ? "Bot" : PlayerSettings.Name);

    public PlayerCamera PlayerCamera { get; private set; }
    public MatchLog Log { get; } = new();
    /// <summary>Lo que se siente al jugar: bajas, rachas, objetivos y finales.</summary>
    public MomentSystem Moments { get; private set; }
    public TuningSystem Tuning { get; private set; }
    public DashSystem Dashes { get; private set; }
    public NetcodeSystem Netcode { get; private set; }
    public GameMode Mode { get; private set; }
    public Level Level { get; private set; }
    public GameStateManager GameState => _gameState;
    private bool IsOffline => Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer;

    // Se cuenta en el momento, en lugar de llevar un contador que haya que mantener
    // al día con cada muerte, desconexión o reinicio.
    public IEnumerable<Player> Players =>
        (_roster ??= _playersContainer.GetChildren().OfType<Player>().ToArray()).Where(p => !p.IsQueuedForDeletion());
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
        _playersContainer.ChildOrderChanged += () => (_local, _roster) = (null, null);
        Keyboard.Forget();
        _projectiles = GetNode<ProjectileSystem>("World/Projectiles");
        Netcode = GetNode<NetcodeSystem>("Managers/NetcodeSystem");
        Node enemies = GetNode("World/Entities/Enemies");
        _fog = new FogOverlay { Name = "Fog", Viewed = () => Viewed };
        GetNode("World").AddChild(_fog);
        GetNode("World").AddChild(new BoxOverlay { Name = "Box", Session = this });
        _effects = new EffectsSystem { Name = "Effects", LocalPlayer = () => LocalPlayer, Viewed = () => Viewed, Players = () => Players };
        GetNode("World").AddChild(_effects);
        AddChild(PlayerCamera = new PlayerCamera { Name = "PlayerCamera", Session = this });
        Barrels = new BarrelSystem { Name = "Barrels", CurrentTick = () => Netcode.Tick };
        Netcode.Barrels = Barrels;
        Gadgets = new GadgetSystem { Name = "Gadgets", Sight = Netcode.Sight, ViewTick = () => Netcode.ViewTick, Me = () => Multiplayer.GetUniqueId(), Eyes = () => _fog.Eyes, Aiming = Aiming };
        GetNode("World").AddChild(Gadgets);
        Gadgets.Flashes = new FlashSystem
        {
            Name = "Flashes", Sight = Netcode.Sight, ViewTick = () => Netcode.ViewTick, Viewed = () => Viewed, Players = () => Players,
            OwnTick = () => Netcode.Tick - 1 + (float)Engine.GetPhysicsInterpolationFraction(),
        };
        GetNode("World").AddChild(Gadgets.Flashes);
        _fog.Blindness = () => Gadgets.Flashes.Blindness.Strength;
        Gadgets.Flashes.Launched += flash => Sound.PlayAt("smoke_throw", flash.From);
        Gadgets.Flashes.Landed += flash => Sound.PlayAt("flash_land", flash.Position);
        Gadgets.Flashes.Popped += flash => Sound.PlayAt("flash_pop", flash.Position);
        Gadgets.Flashes.Blinded += () => Sound.Play("flash_blind");
        GetNode("World").AddChild(Barrels); // después del humo: se dibujan encima
        Netcode.Gadgets = Gadgets;
        Marks = new MarkSystem { Name = "Marks", ViewTick = () => Netcode.ViewTick, FindPlayer = id => FindPlayer(id), LocalPlayer = () => LocalPlayer, Sound = name => Sound.Play(name) };
        AddChild(Marks);
        UnderHud(new MarkOverlay { Name = "MarkOverlay", Marks = Marks, ToScreen = at => Cameras.ToScreen(at), Taken = () => _hud.Written });
        Netcode.MarkShown += Marks.Add;
        Netcode.MarkSpots = player => Mode.MarkSpots(player);
        Netcode.MapBounds = () => Level?.Bounds;
        _fog.Smokes = () => Gadgets.Clouds.Select(c => new Vector3(c.Position.X, c.Position.Y, c.Radius));
        Dolls = new DollSystem { Name = "Dolls", ViewTick = () => Netcode.ViewTick };
        GetNode("World").AddChild(Dolls);
        Netcode.Dolls = Dolls;
        Netcode.Level = () => Level;
        Dolls.Launched += doll => Sound.PlayAt("smoke_throw", doll.From);
        Dolls.Landed += doll => Sound.PlayAt("doll", doll.Position);
        Gadgets.Launched += smoke => Sound.PlayAt("smoke_throw", smoke.From);
        Gadgets.Popped += smoke => Sound.PlayAt("smoke_pop", smoke.Position);
        Netcode.GadgetBack = (gadget, tick) => Mode.BackAt(gadget, tick);
        SetUpCameras();
        Netcode.GadgetUsed += (player, gadget) => Log.GadgetUsed(player, gadget);
        // Se guardan: si se cargan en cada uso, el recolector puede liberarlos a la vez y el servidor se cae.
        WeaponData barrelBlast = Blast.Barrel, spit = GD.Load<WeaponData>("res://resources/weapons/spit.tres");
        _enemyBurst = GD.Load<WeaponData>("res://resources/weapons/burst.tres");
        Netcode.BarrelExploded += barrel => Explode(barrel.Position, FindPlayer(barrel.BrokenBy), barrelBlast, Chains.Of(barrel));
        Netcode.ExplosionShown += (position, radius) =>
        {
            _effects.Blast(position, radius);
            Sound.PlayAt("explosion", position);
        };
        Replay = new ReplayView { Name = "Replay" };
        AddChild(Replay);
        Netcode.ReplayReceived += replay => Replay.Play(replay, Level, FindPlayer(replay.KillerId), FindPlayer(replay.VictimId));
        Sound = new SoundSystem { Name = "Sound", Viewed = () => Viewed };
        AddChild(Sound);
        AddChild(Moments = new MomentSystem { Name = "Moments", Session = this, Hud = _hud });
        _projectiles.ShotShown += (id, angle, weapon, seen) =>
        {
            if (_playersContainer.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
            _effects.Shot(p, angle);
            // Si no se vio salir, el servidor ya mandó el ruido por su cuenta.
            // Una silenciada tampoco se oye en el instante en que el servidor ya lo cuenta y aún no ha asomado.
            if (seen && (!weapon.Silent || p.Visible)) Sound.PlayAt(weapon.Sound, p.Position);
        };
        _projectiles.ImpactShown += (position, direction, body, mine) =>
        {
            _effects.Impact(position, direction, body);
            Sound.PlayAt(body ? "body_hit" : "wall_hit", position);
            if (body && mine) Struck(HitKind.Bullet, 1);
        };
        _projectiles.Clarity = at => ClarityAt(at, 0);
        _effects.Clarity = at => ClarityAt(at, null);
        _effects.InSight = at => Viewed == null || Level == null || Cameras.Sees(Viewed, Netcode.ViewTick, at, 4) || Watching.Any(w => Netcode.Sight.IsOpen(Netcode.ViewTick, EyesOf(w), at, 4));
        Netcode.BlindHit += () => Struck(HitKind.Bullet, 1);
        Netcode.Struck += Struck;
        _effects.Eyes = () => _fog.Eyes;
        Netcode.Wounded += _effects.Wounded;

        SpawnSystem.Configure(_playersContainer, enemies);
        Enemies = new EnemySystem
        {
            Name = "Enemies", Container = enemies, CurrentTick = () => Netcode.Tick, Playing = () => _gameState.CurrentState == global::GameState.Playing,
            Targets = () => Mode.Targets,
            Lure = enemy => Mode is ZombiesMode { IsHunt: false } ? Dolls.Lure(enemy.Position, Netcode.Tick) : null,
            CanSee = (from, to) => Mode is ZombiesMode { Event.Lures: not null } || Netcode.Sight.Smokes.IsClear(Netcode.Tick, from, to),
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
        Medals = new MedalJudge
        {
            Tick = () => Netcode.Tick, Sight = Netcode.Sight, SightRange = p => Mode.SightOf(p), Track = Netcode.TrackOf,
            GuardsAlone = (guard, rival) => Mode.GuardsAlone(guard, rival), Won = TellMedals,
            LookoutFor = (killer, victim) => FindPlayer(Netcode.SpyFor(killer, victim)),
        };
        _projectiles.TrailOf = shooter => Trail.Get(FindPlayer(shooter)?.Trail ?? 0);
        Netcode.Interacted += player => Mode.Interact(player);
        _gameState.DoorsChanged += () => Level?.SetDoors(_gameState.Doors);
        Netcode.Configure(_playersContainer, enemies, _gameState, _projectiles);
        Netcode.Dashed += player => Log.Dashed(player);
        AddChild(Dashes = new DashSystem { Name = "Dashes", Session = this });
        Dashes.Started += player => Sound.PlayAt("dash", player.Position);
        Netcode.ServerTicked += OnServerTick;
        Netcode.Spectated = dead => Mode.Spectated(dead);
        Netcode.NoiseHeard += (position, sound) => Sound.PlayAt(sound, position, hidden: true);
        if (NetworkUtils.IsServer()) _projectiles.WallHit += (body, weapon, shooter) => { if (Mode.AllowsDamage) Barrels.Damage(body, weapon.Damage, Netcode.Tick, shooter); };
        Netcode.ShotFired += player =>
        {
            Log.Shot(player, Netcode.Tick);
            Enemies.HearShot(player);
        };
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
        Network.ReturnFailed += AfterLeaving;

        if (!NetworkUtils.IsServer()) return;

        // Un servidor dedicado no juega; en un jugador, sí.
        if (!Network.IsDedicatedServer) OnPeerConnected(1);
        foreach (int id in Multiplayer.GetPeers()) OnPeerConnected(id);
    }

    public override void _ExitTree()
    {
        // Multiplayer sobrevive a esta escena.
        Multiplayer.PeerConnected -= OnPeerConnected;
        Multiplayer.PeerDisconnected -= OnPeerDisconnected;
        Network.ReturnFailed -= AfterLeaving;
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
        Netcode.SightRange = Mode.SightOf;
        _fog.SightRange = () => Mode.SightOf(Viewed);
        _projectiles.CanHit = LaunchOptions.Sandbox ? (_, _) => true : Mode.CanHit;
        Level?.QueueFree();
        Level = GD.Load<PackedScene>(MapInfo.Get(Setup.Map).Path).Instantiate<Level>();
        GetNode("World/Level").AddChild(Level);
        Level.SetDoors(_gameState.Doors);
        Netcode.Sight.Walls = _fog.Map = Level.Visibility;
        Barrels.Configure(Level); // antes que el modo, que reparte sus cosas donde no estorben
        Barrels.TakeTurns = Mode.ChainsBlasts;
        Mode.Dress(Level);
        Enemies.Configure(Level);
        Netcode.MatesBlock = _projectiles.MatesBlock = Mode.MatesBlock;
        Netcode.Loaded = true;
        Marks.Clear();
        Gadgets.Clear();
        Dolls.Clear();
        Netcode.ClearCameras();
        if (NetworkUtils.IsServer()) _gameState.ScoreLimit = Mode.ScoreLimit;
        _cameraOwner = null; // los límites son los del mapa
        // Si ha llegado el modo, el servidor ya tiene la partida cargada y puede atendernos.
        if (!_greeted && !NetworkUtils.IsServer())
        {
            _greeted = true;
            RpcId(1, nameof(ServerSetName), MyName);
            if (!LaunchOptions.LateChoices) SendChoices();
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
        (Loadout loadout, GadgetSlots gadgets, int skin) = LaunchOptions.Bot ? (RandomLoadout(Multiplayer.GetUniqueId()), RandomGadgets(), 0) : (PlayerSettings.Loadout, PlayerSettings.Gadgets, PlayerSettings.Skin);
        (int trail, int badge) = LaunchOptions.Bot ? (_random.Next(Trail.All.Length), _random.Next(Achievement.All.Length + 1)) : (PlayerSettings.Trail, PlayerSettings.Badge);
        RpcId(1, nameof(ServerSetChoices), loadout.Pack(), gadgets.Pack(), skin, trail, badge);
    }

    /// <summary>Si aún se está conectando no hace falta: se envía al entrar.</summary>
    private void SendChoicesIfOnline()
    {
        if (_greeted || NetworkUtils.IsServer()) SendChoices();
    }

    /// <summary>Para los bots: una principal al azar. En el servidor, entre las que menos llevan los demás; un cliente no sabe qué llevan.</summary>
    private Loadout RandomLoadout(long id)
    {
        WeaponData[] all = LoadoutScreen.Catalog;
        int[] mains = Enumerable.Range(0, all.Length).Where(i => all[i].Selectable).ToArray();
        return Loadout.WithPistol(mains.OrderBy(i => LaunchOptions.Main == null || all[i].Id == LaunchOptions.Main ? 0 : 1)
            .ThenBy(i => NetworkUtils.IsServer() ? Players.Count(p => p.PeerId != id && p.Weapons.Carried.Has(i)) : 0).ThenBy(_ => _random.Next()).First());
    }

    private GadgetSlots RandomGadgets()
    {
        Gadget[] two = GadgetInfo.All.OrderBy(_ => _random.Next()).Take(2).ToArray();
        return GadgetSlots.Full(two[0], two[1]);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerSetChoices(int packed, int packedGadgets, int skin, int trail, int badge)
    {
        if (!NetworkUtils.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        Loadout loadout = Loadout.Unpack(packed);
        if (!_connectedPeerIds.Contains(id) || !loadout.IsValid(LoadoutScreen.Catalog)) return;
        GadgetSlots gadgets = GadgetSlots.Unpack(packedGadgets);
        if (!gadgets.IsValid) return;
        if (TicketOf(id) is { } ticket)
        {
            if (!ticket.Has(Trail.Get(trail).Unlock)) trail = 0;
            if (badge > 0 && badge <= Achievement.All.Length && !ticket.Has(Achievement.All[badge - 1].Id)) badge = 0;
        }
        // Sin pase no se puede saber si se los ha ganado de verdad. No dan ventaja.
        _choices[id] = (loadout, gadgets, Mathf.PosMod(skin, CharacterSkins.Count), Mathf.Clamp(trail, 0, Trail.All.Length - 1), Mathf.Clamp(badge, 0, Achievement.All.Length));
        if (FindPlayer(id) is not { } player) return;
        DressUp(player);
        player.NextLoadout = Mode.FixedLoadout ?? loadout;
        // Quien acaba de entrar aparece antes de decir qué quiere. Una vez y sin haber gastado nada; si no, para la próxima vida.
        if (!player.CanStillEquip) return;
        player.CloseChoices();
        player.Weapons.Carried = player.NextLoadout;
        EquipGadgets(player);
        if (Players.All(p => p.Skin != _choices[id].Skin)) player.Skin = _choices[id].Skin;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority)]
    private void ClientLobby(string[] names, int needed) => _lobbyScreen.ShowPlayers(names, needed);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientKill(string killer, string victim, string weapon, int killerId, int victimId, DeathCause cause)
    {
        _hud.ShowKill(killer, victim, weapon, victimId == Multiplayer.GetUniqueId(), cause, TeamColor(killerId), TeamColor(victimId));
        Moments.Killed(victim, victimId, weapon, killerId);
    }

    /// <summary>Quien juega aquí ha dado a alguien: se ve y se oye, distinto según con qué.</summary>
    private void Struck(HitKind kind, int count)
    {
        if (kind == HitKind.Kill)
        {
            Moments.KilledEnemy();
            return;
        }
        _hud.Hits.Show(kind, count);
        if (_clock - _struckAt[(int)kind] < HitKindInfo.Quiet(kind)) return;
        _struckAt[(int)kind] = _clock;
        Sound.Play(HitKindInfo.Sound(kind));
    }
    private readonly double[] _struckAt = { -1, -1, -1, -1 };
    private double _clock;

    /// <summary>De compañero o de rival, como en los letreros, o null si no se juega por equipos.</summary>
    private Color? TeamColor(int id) => FindPlayer(id) is not { Team: not 0 } p || LocalPlayer == null ? null : p == LocalPlayer || LocalPlayer.IsMate(p) ? Ui.Mate : Ui.Rival;

    private void OnPeerConnected(long id)
    {
        if (!NetworkUtils.IsServer()) return;

        _connectedPeerIds.Add(id);
        if (id == 1)
        {
            _names[id] = MyName == "" ? "Jugador" : MyName;
            _choices[id] = (PlayerSettings.Loadout, PlayerSettings.Gadgets, PlayerSettings.Skin, PlayerSettings.Trail, PlayerSettings.Badge);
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
            Medals.Left(gone);
            _pockets.Leave(TicketOf(id)?.User, gone.Gadgets);
            GameHost.Current?.Count(TicketOf(id), gone, won: false);
            gone.QueueFree();
        }
        GD.Print($"SessionSystem: Peer {id} left. Alive: {AlivePlayers}");

        AfterLeaving();
    }

    private void AfterLeaving()
    {
        // Ha vuelto a entrar sin cerrar la conexión anterior: cuando esté dentro, todo sigue igual.
        if (Network.SomeoneReturns) return;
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
    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");
    /// <summary>Servidor de salas: con qué pase ha entrado, o null.</summary>
    private Ticket TicketOf(long id) => Network.Tickets.GetValueOrDefault(id);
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
            Medals.Left(leaving);
            // El nombre queda libre ya, por si vuelve en este mismo tick.
            _playersContainer.RemoveChild(leaving);
            leaving.QueueFree();
        }
        while (_bots.Count < wanted)
        {
            int i = Enumerable.Range(0, BotNames.Length).First(n => !_bots.ContainsKey(-n - 1));
            _bots[-i - 1] = $"Bot {BotNames[i]}";
            _botGadgets[-i - 1] = RandomGadgets();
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
        Netcode.ForgetBlindHits();
        Barrels.Restore();
        Gadgets.Clear();
        Dolls.Clear();
        Netcode.ClearCameras();
        Log.Start(Netcode.Tick);
        Feats.MatchStarted();
        _pockets.Clear();
        Medals.MatchStarted();
        Mode.Prepare();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        foreach (Player player in Players) player.Health = 0;
        FillWithBots();
        foreach (Player player in Players) player.Team = 0;
        // Primero quien ha elegido equipo, luego las demás personas y después los bots, cada grupo barajado: así quedan repartidos.
        foreach (long id in _connectedPeerIds.OrderBy(id => TicketOf(id) is { Team: > 0 } ? 0 : 1).ThenBy(_ => _random.Next()).Concat(_bots.Keys.OrderBy(_ => _random.Next())).ToList()) SpawnPlayer(id);

        GD.Print($"SessionSystem: Match started with {_connectedPeerIds.Count} player(s)");
        // Con esto cada cliente sabe qué es de esta partida y qué de la anterior.
        _gameState.RoundStart = Netcode.Tick;
        Mode.Begin();
        _gameState.SetState(global::GameState.Playing);
    }

    /// <summary>Todos vivos y repartidos, para empezar otra ronda.</summary>
    public void RespawnAll()
    {
        _projectiles.Clear();
        Netcode.ForgetBlindHits();
        Barrels.Restore();
        Gadgets.Clear();
        Dolls.Clear();
        Netcode.ClearCameras();
        FillWithBots();
        // Todos fuera antes de colocarlos, para que el reparto de apariciones empiece de cero.
        List<Player> players = Players.ToList();
        foreach (Player player in players) player.Health = 0;
        foreach (Player player in players)
        {
            Log.Born(player, Netcode.Tick);
            ChooseLoadout(player);
            player.Respawn(Mode.SpawnPosition(player), 0);
            player.StartWith(Mode.Card.Health);
        }
        RefillGadgets();
    }

    private void OnServerTick()
    {
        Mode.Tick();
        // En el tick anunciado ya se puede usar.
        foreach (Player player in Players) player.Gadgets = player.Gadgets.Refill(Netcode.Tick + 1, Mode.FullUses);
        NoteSmokes();
        _gameState.SecondsLeft = Mode.SecondsLeft;
        EndIfOver();
    }

    private void EndIfOver()
    {
        if (_gameState.CurrentState != global::GameState.Playing || !Mode.IsOver) return;

        GD.Print("SessionSystem: Match over. " + string.Join(", ", Ranking.Select(p => $"{p.Name}: {Mode.Score(p)} ({p.Kills}/{p.Deaths})")));
        if (LaunchOptions.MatchLog) MatchLog.Write($"{GameMode.TitleOf(Setup.Mode)} en {MapInfo.Get(Setup.Map).Title}\n" + Log.Report(Netcode.Tick, Ranking, Tuning.Snapshot()));
        Mode.End();
        Netcode.FinishBlindHits();
        TellAllMedals();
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
        if (_bots.ContainsKey(id) && !Netcode.IsBot((int)id))
        {
            var controls = new BotControls(peaceful: false, plansGadgets: true);
            player.Input.Controls = controls;
            Netcode.AddBot((int)id, controls);
        }
        ChooseLoadout(player);
        DressUp(player);
        Log.Born(player, Netcode.Tick);
        player.FallSeconds = 0;
        Mode.Joined(player);
        player.ResetForMatch(Mode.SpawnPosition(player));
        // Quien entra con la partida empezada no puede saltarse así la espera.
        bool started = _gameState.CurrentState == global::GameState.Playing;
        player.Gadgets = _pockets.Enter(TicketOf(id)?.User, Mode.Equip(ChosenGadgets(player)), started, gadget => Mode.BackAt(gadget, Netcode.Tick));
        player.StartWith(Mode.Card.Health);
        if (_connectedPeerIds.Contains(id) && !_choices.ContainsKey(id)) player.AwaitChoices();
    }

    private void ChooseLoadout(Player player) =>
        player.NextLoadout = Mode.FixedLoadout ?? (_choices.TryGetValue(player.PeerId, out var choice) ? choice.Loadout : _bots.ContainsKey(player.PeerId) ? RandomLoadout(player.PeerId) : Loadout.Default);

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
        if (LaunchOptions.Practice || index < 0 || index >= Achievement.All.Length || !Profile.Earn(Achievement.All[index].Id)) return;
        string title = Achievement.All[index].Title;
        EarnedNow.Add(title);
        _hud.ShowAchievement(title);
        Sound.Play("achievement");
    }

    // --- Medallas ---

    /// <summary>Servidor: las buenas jugadas de esta partida.</summary>
    public MedalJudge Medals { get; private set; }
    /// <summary>Al acabar, cuántas ha ganado cada uno de cada una (ver Medal.All). Hasta entonces, vacío.</summary>
    public Dictionary<int, int[]> MedalTable { get; } = new();

    /// <summary>Solo a quien las gana: lo que premian no le incumbe a nadie más hasta que acabe la partida.</summary>
    private void TellMedals(Player player, int[] medals)
    {
        if (_connectedPeerIds.Contains(player.PeerId)) RpcId(player.PeerId, nameof(ClientMedals), medals);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientMedals(int[] medals) => _hud.Medals.Show(medals);

    private void TellAllMedals()
    {
        if (Mode is ZombiesMode) return;
        // Jugador, medalla y cuántas, seguido.
        int[] table = Players.SelectMany(p => Medals.Of(p).SelectMany((count, i) => count > 0 ? new[] { p.PeerId, i, count } : System.Array.Empty<int>())).ToArray();
        GD.Print("SessionSystem: Medals. " + string.Join(", ", Medal.All.Select((m, i) => $"{m.Id}: {Players.Sum(p => Medals.Of(p)[i])}")));
        foreach (long id in _names.Keys) RpcId(id, nameof(ClientMedalTable), table);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientMedalTable(int[] table)
    {
        MedalTable.Clear();
        for (int i = 0; i + 2 < table.Length; i += 3)
        {
            if (table[i + 1] < 0 || table[i + 1] >= Medal.All.Length) continue;
            if (!MedalTable.TryGetValue(table[i], out int[] counts)) MedalTable[table[i]] = counts = new int[Medal.All.Length];
            counts[table[i + 1]] = table[i + 2];
        }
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
    private void ClientRescue(string mate, bool byMe)
    {
        if (!LaunchOptions.Practice) Profile.Rescue(mate, byMe);
    }

    private readonly GadgetPockets _pockets = new();
    /// <summary>Lo que lleva cada bot, para que entre todos se vean los tres.</summary>
    private readonly Dictionary<long, GadgetSlots> _botGadgets = new();
    private GadgetSlots ChosenGadgets(Player player) =>
        _choices.TryGetValue(player.PeerId, out var choice) ? choice.Gadgets : _botGadgets.GetValueOrDefault(player.PeerId, GadgetSlots.Default);

    /// <summary>Servidor: le da lo que ha elegido, sin quitarle la espera a ningún hueco.</summary>
    public void EquipGadgets(Player player) => player.Gadgets = player.Gadgets.Change(Mode.Equip(ChosenGadgets(player)));

    /// <summary>Servidor: otra ronda u oleada. Todos con todo.</summary>
    public void RefillGadgets()
    {
        _pockets.Clear();
        foreach (Player player in Players) player.Gadgets = Mode.Equip(ChosenGadgets(player));
    }

    /// <summary>Servidor: apunta los humos que han tapado de verdad a alguien, para el resumen de la partida.</summary>
    private void NoteSmokes()
    {
        if (Netcode.Tick % 6 != 0) return;
        List<Player> alive = Players.Where(p => p.IsAlive).ToList();
        Log.Look(Gadgets.Smokes.Count(s => s.RadiusAt(Netcode.Tick) > 0), alive.Count, alive.Count(p => Gadgets.Smokes.Any(s => s.Position.DistanceTo(p.Position) < s.RadiusAt(Netcode.Tick))));
        if (Gadgets.Smokes.All(s => s.HasCut)) return;
        foreach (Player a in alive)
            foreach (Player b in alive)
                if (a != b && !a.IsMate(b) && a.Position.DistanceTo(b.Position) >= SmokeField.Near && Gaze.Clarity(a.Position, a.Rotation, b.Position, Mode.SightOf(a)) > 0
                    && Netcode.Sight.Smokes.Between(Netcode.Tick, a.Position, b.Position) is { HasCut: false } smoke && Level.Visibility.LineOfSight(a.Position, b.Position))
                {
                    smoke.HasCut = true;
                    if (FindPlayer(smoke.Owner) is { } owner) Log.SmokeCut(owner);
                }
    }

    private void OnBulletHit(ProjectileSystem.HitEvent hit)
    {
        // Lo que explota hace el daño al explotar.
        if (!Mode.AllowsDamage || hit.Weapon.BlastRadius > 0) return;
        Node2D target = hit.Target;
        var attacker = _playersContainer.GetNodeOrNull<Player>(hit.Shooter.ToString());
        if (target is Player { IsAlive: true, Invulnerable: false } victim && attacker != null) Log.Hit(attacker, victim, hit.Weapon, Netcode.Tick);
        if (!LaunchOptions.Sandbox) ((IDamageable)target).TakeDamage(new DamageInfo(Mode.DamageOf(hit.Weapon, attacker, target), attacker, hit.Position, hit.Weapon, CauseOf(hit, attacker), new ShotInfo(hit.Origin, hit.SeenAt, hit.ShotTick, hit.Rewind)));
    }

    /// <summary>Por qué no se esperaba una bala quien la recibe.</summary>
    private DeathCause CauseOf(ProjectileSystem.HitEvent hit, Player attacker)
    {
        if (attacker == null) return DeathCause.None;
        if (hit.Target is Player victim && Netcode.Sight.Blind.IsBlind(victim.PeerId, Netcode.Tick)) return DeathCause.Flash;
        if (hit.Target is Player seen && Netcode.WasSpied(attacker, seen)) return DeathCause.Camera;
        return hit.ThroughSmoke(Netcode.Sight.Smokes, Netcode.Tick) ? DeathCause.Smoke : DeathCause.None;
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
            // Con una explosión ya se dice que ha dado.
            if (damage.Attacker != null && damage.Weapon is not { BlastRadius: > 0 }) Netcode.TellStruck(damage.Attacker.PeerId, HitKind.Kill, 1);
            if (dead.Kind.Behaviour == EnemyBehaviour.Bomber)
            {
                // Lo ha reventado otra explosión: le toca un poco después.
                if (Chains.Current != null) Chains.Add(dead.Position, _enemyBurst, Netcode.Tick);
                else Explode(dead.Position, damage.Attacker, _enemyBurst);
            }
        };
    }

    /// <summary>Servidor: daña a todo lo que haya cerca y no esté tras una pared, también a quien la provocó.</summary>
    /// <param name="chain">La cadena a la que pertenece, o null si empieza ella.</param>
    public void Explode(Vector2 at, Player attacker, WeaponData weapon, Chain chain = null)
    {
        Netcode.SendExplosion(at, weapon.BlastRadius);
        if (!Mode.AllowsDamage) return;
        if (Mode.ChainsBlasts) Chains.Link(chain ??= new Chain(attacker), Netcode.Tick, () => Blow(at, chain.Starter, weapon, chain));
        else Blow(at, attacker, weapon, null);
    }

    private void Blow(Vector2 at, Player attacker, WeaponData weapon, Chain chain)
    {
        int struck = 0;
        int DamageTo(Vector2 target) => Level.Visibility.LineOfSight(at, target) ? Blast.Damage(weapon, at.DistanceTo(target)) : 0;
        foreach (Player p in Players.Where(p => p.IsAlive).ToList())
            if (DamageTo(p.Position) is > 0 and var damage && (attacker == null || p == attacker || weapon.HurtsMates || Mode.ChainsBlasts || Mode.CanHit(attacker.PeerId, p)))
            {
                int before = p.Health;
                HurtByBlast(p, Mathf.Min(damage, weapon.MaxPlayerDamage), attacker, at, weapon, chain);
                if (p.Health < before && p != attacker && attacker != null && Mode.CanHit(attacker.PeerId, p)) struck++;
            }
        foreach (Enemy e in Enemies.All.ToList())
            if (DamageTo(e.Position) is > 0 and var damage)
            {
                if (e.Health > 0) struck++;
                e.TakeDamage(new DamageInfo(damage, attacker, at, weapon));
            }
        if (attacker != null) Netcode.TellStruck(attacker.PeerId, HitKind.Blast, struck);
        foreach (Barrel b in Barrels.All)
            if (Blast.Damage(weapon, at.DistanceTo(at.Clamp(b.Rect.Position, b.Rect.End))) is > 0 and var damage && !b.Broken)
            {
                Barrels.Damage(b, damage, Netcode.Tick, attacker?.PeerId ?? 0);
                if (b.Broken && chain != null) Chains.Lit(b);
            }
    }

    /// <summary>En una cadena, el daño tiene un límite y se dice de quién era.</summary>
    private void HurtByBlast(Player victim, int damage, Player attacker, Vector2 at, WeaponData weapon, Chain chain)
    {
        bool first = false, stood = victim.Standing;
        if (chain != null)
        {
            if (victim.Invulnerable) return;
            (damage, first) = chain.Take(victim, damage);
            if (damage <= 0) return;
        }
        victim.TakeDamage(new DamageInfo(damage, attacker, at, weapon));
        if (chain == null || attacker == null || attacker == victim) return;
        if (stood && !victim.Standing) Tell(null, $"{attacker.DisplayName} ha tumbado a {victim.DisplayName} con una explosión");
        else if (first) Tell(victim, $"Te ha dado una explosión de {attacker.DisplayName}");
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
            Marks.Clear();
            EarnedNow.Clear();
            MedalTable.Clear();
        }
        if (state == global::GameState.GameOver && !LaunchOptions.Practice && LocalPlayer is { } me)
            Profile.Finished(me, Mode is ZombiesMode, HasWon(me), _gameState.Wave);
        if (state == global::GameState.Playing) Sound.Play("match_start"); // el final lo cuenta MomentSystem
        if (state == global::GameState.Drawing) _raffle.Start();
        else _raffle.Visible = false;
        if (state == global::GameState.Playing && !NetworkUtils.IsServer()) Netcode.ResetForMatch();
        UpdateLobby();
    }

    private void OnRoundStarted()
    {
        Replay.Stop();
        _effects.Clear();
        Marks.Clear();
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

        if (NetworkUtils.IsServer()) player.Hurt += (victim, damage) => Medals.Hurt(victim, damage);
        if (NetworkUtils.IsServer()) player.Fell += fallen => Mode.PlayerFell(fallen);
        if (NetworkUtils.IsServer())
            player.Died += (victim, damage) =>
            {
                Log.Death(victim, damage.Attacker, damage.Weapon, Netcode.Tick);
                Mode.PlayerDied(victim, damage);
                Feats.Killed(victim, damage);
                if (Mode is not ZombiesMode) Medals.Killed(victim, damage);
                if (Mode.OneLife) Netcode.SendReplay(victim, damage);
                // La causa, solo a quien cae: a los demás les diría cómo está puesto quien lo mató.
                foreach (long id in _names.Keys)
                    RpcId(id, nameof(ClientKill), damage.Attacker?.DisplayName ?? "", victim.DisplayName, damage.Weapon?.DisplayName ?? "", damage.Attacker?.PeerId ?? 0, victim.PeerId, (int)(id == victim.PeerId ? damage.Cause : DeathCause.None));
            };

        player.Controller.CanShoot = tick => Mode?.CanFire(player, tick) ?? true;
        player.Controller.CanUse = (gadget, tick) => Mode?.CanUse(gadget, tick) ?? true;
        player.Input.TooSoon += () => _hud.ShowMessage("En la preparación todavía no se puede lanzar");
        player.Input.Marked += (kind, place, seenTick) => { if (MarkRules.CanMark(player)) Netcode.AskMark(kind, Level?.Bounds is { } map ? place.Clamp(map.Position, map.End - Vector2.One) : place, seenTick); };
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
        _clock += delta;
        // Recargar suena para uno mismo: el cargador lo lleva el dueño.
        bool reloading = LocalPlayer?.Weapons.Reloading ?? false;
        if (reloading && !_wasReloading) Sound.Play("reload");
        _wasReloading = reloading;

        foreach (Player p in Players)
        {
            bool mate = Viewed?.IsMate(p) == true;
            p.Visuals.Clarity = p == Viewed || mate && !ViewedBlind ? 1 : ClarityAt(p.Position, ProjectileSystem.PlayerRadius);
            // A los compañeros, y a lo que solo ven ellos, no los tapa la niebla.
            p.ZIndex = mate || (p.Team != 0 || Cameras.Field.All.Count > 0) && p != Viewed && !SeenByMe(p.Position, ProjectileSystem.PlayerRadius) ? FogOverlay.Layer + 1 : 0;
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
    private IEnumerable<Player> Watching => Players.Where(p => !ViewedBlind && p.IsAlive && p.Visible && Viewed?.IsMate(p) == true).Prepend(Viewed);

    private bool IsBlind(Player p) => p != null && Netcode.Sight.Blind.IsBlind(p.PeerId, Netcode.ViewTick);
    /// <summary>Cegado no se ve tampoco lo que ven los compañeros, ni a ellos.</summary>
    private bool ViewedBlind => IsBlind(Viewed);

    /// <summary>Por dónde mira cada uno en este frame.</summary>
    private Eyes EyesOf(Player p) => p == Viewed ? new Eyes(_fog.Eyes, _fog.Facing, Mode.SightOf(p), Blind: IsBlind(p)) : new Eyes(p.Position, p.Rotation, Mode.SightOf(p), Blind: IsBlind(p));

    private bool SeenByMe(Vector2 at, float margin) => Viewed == null || Level == null || Netcode.Sight.Clarity(Netcode.ViewTick, EyesOf(Viewed), at, margin) > 0;

    /// <summary>Con qué claridad se ve un punto, por uno mismo o por un compañero.</summary>
    /// <param name="margin">Lo que sobresale lo que hay en ese punto, o null para no contar las paredes.</param>
    private float ClarityAt(Vector2 at, float? margin)
    {
        if (Viewed is not { } me || Level == null) return 1; // aún cargando
        float tick = Netcode.ViewTick;
        if (Cameras.Field.All.Count > 0 && Cameras.Sees(me, tick, at, margin)) return 1;
        float best = Netcode.Sight.Clarity(tick, EyesOf(me), at, margin);
        if (me.Team == 0 || ViewedBlind) return best;
        foreach (Player p in Watching) if (best < 1 && p != me) best = Mathf.Max(best, Netcode.Sight.Clarity(tick, EyesOf(p), at, margin));
        return best;
    }

    private AimView? Aiming()
    {
        if (LocalPlayer is not { Standing: true, Input.Holding: > 0 } me) return null;
        // Con ratón, dónde está ahora mismo: esperar al siguiente tick se nota.
        Vector2 way = me.Input.Controls is KeyboardMouseControls ? KeyboardMouseControls.ToCursor(me, true) : Vector2.FromAngle(me.Rotation) * me.Input.Distance;
        Vector2 wanted = me.Position + way.LimitLength(GadgetRules.MaxReach);
        // Redondeada como viaja: si no, junto a una pared podría enseñar un lado y caer en el otro.
        float distance = new PlayerCommand { Distance = way.Length() }.Quantized().Distance;
        Gadget gadget = me.Gadgets[me.Input.Holding];
        return new(_fog.Eyes, GadgetRules.Landing(Level.Visibility, me.Position, way.Angle(), distance), GadgetRules.MaxReach, GadgetInfo.Radius(gadget), Mode.CanUse(gadget, Netcode.Tick), wanted, gadget);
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
        _camera.Zoom = Vector2.One * GameSettings.Current.CameraZoom * PlayerCamera.Zoom;
        Vector2 spare = (GetViewport().GetVisibleRect().Size / _camera.Zoom - bounds.Size).Max(Vector2.Zero) / 2;
        (_camera.LimitLeft, _camera.LimitTop) = ((int)(bounds.Position.X - spare.X), (int)(bounds.Position.Y - spare.Y));
        (_camera.LimitRight, _camera.LimitBottom) = ((int)(bounds.End.X + spare.X), (int)(bounds.End.Y + spare.Y));
    }
}
