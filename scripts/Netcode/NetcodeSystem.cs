using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Reloj y red de todo lo que ocurre cada tick. En el servidor aplica los comandos y envía
    /// el estado; en el cliente lee los controles, predice al jugador local y coloca al resto.
    /// Se ejecuta después del resto de nodos, para que el estado de un tick esté completo.
    /// </summary>
    public partial class NetcodeSystem : Node
    {
        private const int InputRedundancy = 8;
        /// <summary>Ticks de retraso con los que se empieza a dibujar a los demás. Luego se ajusta a la conexión.</summary>
        private const int StartDelay = 3;
        // Los enemigos se envían con menos frecuencia, así que necesitan más margen.
        public const int EnemySendInterval = 3;
        public const int EnemyExtraDelay = 4;
        private const int EnemiesPerPacket = 150;
        private const float EnemyPositionScale = 4f; // cuartos de píxel en 16 bits
        /// <summary>Margen con el que se empieza a enviar comandos, y desvío que se corrige de golpe.</summary>

        private enum Message : byte { Commands = 1, Players = 2, Enemies = 3, Shot = 4, Hit = 5, Noise = 6, Smoke = 7, Barrel = 8, Gadgets = 9, Explosion = 10, Replay = 11, BlindHit = 12, Camera = 13, Loadout = 14, Doll = 18, Flash = 20, SmokeCleared = 21, Mark = 22, Struck = 23 }
        /// <summary>Lo que se oye sin verse se sitúa en el centro de una casilla de este tamaño.</summary>
        private const float ShotNoiseCell = 256, StepNoiseCell = 96;
        // Los números bajos son armas.
        private const byte StepNoise = 255, SmokeNoise = 254, ExplosionNoise = 253, GroanNoise = 252, CameraNoise = 251, FlashNoise = 250;
        /// <summary>Cada cuánto gruñe un enemigo al que no se ve.</summary>
        private const int GroanTicks = 150;
        private const byte InvulnerableFlag = 128, ReloadingFlag = 64, MateFlag = 32, BlindFlag = 16;

        private Node _players, _enemies;
        private GameStateManager _gameState;
        private NetLink _link;
        private ProjectileSystem _projectiles;
        private bool _isServer;

        /// <summary>Qué puede saber cada uno, con las paredes y el humo de ahora. Lo que no se ve no se envía.</summary>
        public Sight Sight { get; } = new();
        /// <summary>Tick en que se ven los demás. En un cliente, el que se está dibujando de ellos.</summary>
        public int SeenTick => _isServer ? Tick : _renderTick;
        /// <summary>Lo mismo en este frame, entre dos ticks: lo que se dibuja según el tick va con él.</summary>
        public float ViewTick => SeenTick - 1 + (float)Engine.GetPhysicsInterpolationFraction();

        /// <summary>Servidor: un tick de partida simulado, antes de enviarlo.</summary>
        public event Action ServerTicked;
        public event Action<Player> ShotFired;
        /// <summary>Servidor: con los ojos de quién mira un muerto.</summary>
        public Func<Player, Player> Spectated { get; set; } = dead => dead;
        /// <summary>Cliente: a quién nos hace seguir el servidor. Vivos, a nosotros mismos.</summary>
        public int ViewedId { get; private set; }
        /// <summary>Cliente: algo que se oye pero no se ve, y con qué sonido.</summary>
        public event Action<Vector2, string> NoiseHeard;
        /// <summary>Cliente: me han dado, y desde qué ángulo.</summary>
        public event Action<float> Wounded;
        /// <summary>Cliente: le he dado a alguien a quien no veo.</summary>
        public event Action BlindHit;
        public BarrelSystem Barrels { get; set; }
        public GadgetSystem Gadgets { get; set; }
        public DollSystem Dolls { get; set; }
        /// <summary>Servidor: por dónde se va a cada sitio, para los muñecos.</summary>
        public Func<Level> Level { get; set; }
        /// <summary>Servidor: alguien ha usado un aparato.</summary>
        public event Action<Player, Gadget> GadgetUsed;
        /// <summary>Servidor: tick en que vuelve un aparato que se usa en otro.</summary>
        public Func<Gadget, int, int> GadgetBack { get; set; } = (_, _) => GadgetSlots.NextTurn;
        private readonly ReplayRecorder _recorder = new();
        /// <summary>Cliente: cómo te han eliminado.</summary>
        public event Action<Replay> ReplayReceived;
        public int ReplaysSent { get; private set; }
        /// <summary>Servidor: un bidón revienta en este tick.</summary>
        public event Action<Barrel> BarrelExploded;
        /// <summary>Cliente: una explosión a la vista y su radio.</summary>
        public event Action<Vector2, float> ExplosionShown;

        /// <summary>Servidor: tick actual. Cliente: tick que está prediciendo, por delante del servidor.</summary>
        /// <summary>
        /// Cliente: ya hay modo y mapa. Hasta entonces no envía nada, y el servidor tampoco le cuenta qué hay:
        /// lo que llegara antes se perdería al cargar el mapa.
        /// </summary>
        public bool Loaded { get; set; }
        /// <summary>Servidor: en este tick alguien tiene pulsado el botón de usar.</summary>
        public event Action<Player> Interacted;
        /// <summary>Si los compañeros se estorban el paso.</summary>
        public bool MatesBlock { get; set; }
        /// <summary>Hasta dónde se ve en esta ronda, o 0 sin límite.</summary>
        public Func<Player, float> SightRange { get; set; } = _ => 0;

        public int Tick { get => _clock.Tick; private set => _clock.Tick = value; }
        private readonly ClientClock _clock = new();
        public NetStats Stats { get; private set; } = new();
        /// <summary>Cliente: vigila que no llegue nada de más sobre las silenciadas.</summary>
        public SilenceCheck Silence { get; } = new();
        private bool Playing => _gameState.CurrentState == GameState.Playing;

        // Servidor
        private readonly Dictionary<int, CommandQueue> _queues = new();
        private readonly List<PlayerCommand> _readBuffer = new();
        private readonly Dictionary<int, float> _walked = new();
        /// <summary>Lo que cada uno lleva ya andado en su pantalla respecto a este tick (ver Eyes.Ahead). En píxeles enteros, que es como se le envía.</summary>
        private readonly Dictionary<int, Vector2I> _ahead = new();
        private readonly Dictionary<int, LookAhead> _lookAhead = new();
        private readonly Dictionary<int, ViewDelay> _viewDelays = new();
        private readonly bool _trustsDelay = LaunchOptions.TrustDelay;
        /// <summary>A quién se envió en cada tick reciente: nadie choca con quien no sabe que está ahí.</summary>
        private readonly Dictionary<int, CircularBuffer<HashSet<int>>> _sent = new();
        /// <summary>Los aparatos que sabe cada conexión de cada jugador: los suyos y los de su equipo.</summary>
        private readonly Dictionary<(int Peer, int Player), GadgetSlots> _toldGadgets = new();
        private readonly Dictionary<(int Peer, int Player), int> _toldLoadouts = new();
        /// <summary>Bots que juegan en el propio servidor. Oyen lo mismo que se enviaría a una persona en su sitio.</summary>
        private readonly Dictionary<int, BotControls> _bots = new();
        private IEnumerable<int> Listeners => _queues.Keys.Concat(_bots.Keys);

        public bool IsBot(int id) => _bots.ContainsKey(id);
        public void AddBot(int id, BotControls controls) => _bots[id] = controls;
        public void RemoveBot(int id)
        {
            _bots.Remove(id);
            _walked.Remove(id);
        }

        // Cliente
        private readonly Predictor _predictor = new();
        private readonly Dictionary<int, RemoteHistory> _remotePlayers = new();
        private readonly EnemyTracks _remoteEnemies = new();
        private int _latestSnapshot = -1, _renderTick = -1, _margin;
        // Todo lo que sobra aquí es retraso: quien dispara ve a los demás más atrás de donde están.
        private readonly Cushion _viewCushion = new(0, 1);
        /// <summary>Lo que le queda a cada uno, según el servidor. De los rivales no se sabe.</summary>
        private readonly Dictionary<int, GadgetSlots> _gadgets = new();
        /// <summary>Las armas que lleva cada uno, según el servidor. De los rivales solo se sabe la que se les ve en la mano.</summary>
        public IReadOnlyDictionary<int, Loadout> KnownLoadouts => _loadouts;
        private readonly Dictionary<int, Loadout> _loadouts = new();
        /// <summary>Cliente: de quién ha contado algo el servidor. Nunca debe haber un rival.</summary>
        public IEnumerable<int> KnownGadgets => _gadgets.Keys;
        private long _bytesInStart, _bytesOutStart;

        public void Configure(Node players, Node enemies, GameStateManager gameState, ProjectileSystem projectiles)
        {
            (_players, _enemies, _gameState, _projectiles) = (players, enemies, gameState, projectiles);
            _projectiles.Hit += SendHit;
            _projectiles.Flew += ShootCameras;
        }

        public override void _Ready()
        {
            ProcessPhysicsPriority = 100;
            _isServer = NetworkUtils.IsServer();
            _link = new NetLink((SceneMultiplayer)Multiplayer);
            Multiplayer.PeerDisconnected += OnPeerDisconnected;
            Silence.Leaked += what =>
            {
                Stats.Leaks++;
                GD.Print($"FUGA de silenciada: {what}");
            };
        }

        public override void _ExitTree()
        {
            Multiplayer.PeerDisconnected -= OnPeerDisconnected;
            _link.Close();
        }

        private void OnPeerDisconnected(long id)
        {
            _queues.Remove((int)id);
            _walked.Remove((int)id);
            _ahead.Remove((int)id);
            _lookAhead.Remove((int)id);
            _viewDelays.Remove((int)id);
            _link.Forget((int)id);
            _sent.Remove((int)id);
            _markLimits.Remove((int)id);
            foreach (var key in _toldGadgets.Keys.Where(k => k.Peer == id || k.Player == id).ToList()) _toldGadgets.Remove(key);
            foreach (var key in _toldLoadouts.Keys.Where(k => k.Peer == id || k.Player == id).ToList()) _toldLoadouts.Remove(key);
        }

        public void ResetStats()
        {
            Stats = new NetStats();
            _projectiles.ResetStats();
            _cheatTicks.Clear();
            (_bytesInStart, _bytesOutStart) = (_link.BytesReceived, _link.BytesSent);
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_isServer)
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                ServerTick();
                double ms = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                Stats.Ticks++;
                Stats.TickMsSum += ms;
                Stats.TickMsMax = Math.Max(Stats.TickMsMax, ms);
            }
            else ClientTick();
            _link.Flush(delta);

            Stats.Seconds += delta;
            Stats.BytesIn = _link.BytesReceived - _bytesInStart;
            Stats.BytesOut = _link.BytesSent - _bytesOutStart;
        }

        /// <summary>Servidor: el personaje cuya vista recibe esta conexión.</summary>
        private Player Viewer(int peer) => FindPlayer(peer) is not { } player ? null : player.IsAlive ? player : Spectated(player);

        /// <summary>
        /// Servidor: los personajes por cuyos ojos ve esta conexión. El primero es el suyo; los demás,
        /// sus compañeros vivos. Vacío si no tiene ninguno.
        /// </summary>
        private List<Player> Watchers(int peer)
        {
            var watchers = new List<Player>();
            if (Viewer(peer) is not { } viewer) return watchers;
            watchers.Add(viewer);
            if (viewer.Team != 0 && !IsBlind(viewer)) watchers.AddRange(_players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion() && viewer.IsMate(p)));
            return watchers;
        }

        private Eyes EyesOf(int peer, Player p) => new(p.Position, p.Rotation, SightRange(p), p.PeerId == peer && _ahead.TryGetValue(peer, out Vector2I ahead) ? ahead : default, IsBlind(p));

        /// <summary>Si alguno de esos ojos sabe lo que hay ahí o está a punto (ver Sight.Knows).</summary>
        private bool Knows(int peer, List<Player> watchers, Vector2 target, float body, float margin = VisibilityMap.PeekMargin)
        {
            foreach (Player p in watchers) if (Sight.Knows(Tick, EyesOf(peer, p), target, body, margin)) return true;
            return KnowsByCamera(watchers, target, body);
        }
        private bool KnowsBody(int peer, List<Player> watchers, Vector2 target) => Knows(peer, watchers, target, BodyReach);
        /// <summary>Un cuerpo también puede moverse de lado y asomar.</summary>
        private const float BodyReach = ProjectileSystem.PlayerRadius + VisibilityMap.PeekMargin;

        /// <summary>El dueño de algo y sus compañeros.</summary>
        private bool IsSide(int peer, int owner) => peer == owner || FindPlayer(peer) is { } p && FindPlayer(owner) is { } o && o.IsMate(p);

        /// <summary>De quién se sabe todo sin tener que verlo: uno mismo y sus compañeros. Un cegado, solo lo suyo.</summary>
        private bool KnowsAllOf(int peer, int owner) => peer == owner || IsSide(peer, owner) && Viewer(peer) is { } viewer && (viewer.PeerId == owner || !IsBlind(viewer));

        private Player FindPlayer(int id) => _players.GetNodeOrNull<Player>(id.ToString());

        // ---------------------------------------------------------------- Servidor

        private void ServerTick()
        {
            while (_link.TryReceive(out int from, out byte[] data)) ReceiveCommands(from, data);

            Tick++;
            Barrels.SetTick(Tick);
            if (Playing)
            {
                foreach (Player player in _players.GetChildren().OfType<Player>())
                {
                    int id = player.PeerId;
                    if (player.IsQueuedForDeletion()) continue;
                    PlayerCommand command;
                    if (id == Multiplayer.GetUniqueId() || _bots.ContainsKey(id)) command = player.Input.Read(Tick, Tick);
                    else if (_queues.TryGetValue(id, out CommandQueue queue))
                    {
                        int missing = queue.Missing;
                        command = queue.Take(Tick);
                        Stats.Missing += queue.Missing - missing;
                        int claimed = Tick - command.ViewTick;
                        command.ViewTick = Tick - Believed(id, claimed, queue.Missing == missing ? queue.Spare : null);
                        if (command.Fire && Math.Min(claimed, ProjectileSystem.MaxRewindTicks) != Math.Min(Tick - command.ViewTick, ProjectileSystem.MaxRewindTicks)) Stats.BoundedShots++;
                    }
                    else continue;
                    player.Weapons.Track(command);
                    player.Controller.RivalsAt = view => _projectiles.RivalsAt(id, view, Tick, (rival, tick) => !_sent.TryGetValue(id, out var sent) || !sent.TryGet((uint)tick, out var seen) || seen.Contains(rival));
                    if (player.Controller.Simulate(command)) FireOnServer(player, command);
                    if (command.Use == Use.Interact && player.IsAlive) Interacted?.Invoke(player);
                    else if (command.Slot > 0) UseGadget(player, command);
                    if (_queues.ContainsKey(id)) LookAheadOf(player, command);
                }
                _projectiles.RecordHistory(Tick);
                foreach (Player p in _players.GetChildren().OfType<Player>()) if (p.IsAlive) _recorder.Record(Tick, p.PeerId, p.Position, p.Rotation);
                TickFlashes();
                RevealBullets();
                SendStepNoises();
                SendGroans();
                foreach (Barrel b in Barrels.All.Where(b => b.GoneTick == Tick).ToList()) BarrelExploded?.Invoke(b);
                _projectiles.ServerStep(Tick);
                TellBarrels();
                TellGadgets();
                TellLoadouts();
                TellBlindHits(_blindHits.Due(Tick));
                ServerTicked?.Invoke();
                ServerCameras();
                TellSmokes();
                TellFlashes();
            }

            if (_queues.Count > 0) SendSnapshots();
        }

        /// <summary>
        /// El retraso con el que de verdad puede estar viendo, a partir del que declara la orden de este tick (ver
        /// ViewDelay). Balas, choques, lanzamientos y el adelanto de visión rebobinan con este, nunca con el declarado.
        /// </summary>
        private int Believed(int id, int claimed, int? spare)
        {
            if (_trustsDelay) return claimed;
            if (!_viewDelays.TryGetValue(id, out ViewDelay delay)) _viewDelays[id] = delay = new ViewDelay();
            return delay.Update(claimed, spare, _link.RoundTripMs(id), Engine.PhysicsTicksPerSecond);
        }

        private void LookAheadOf(Player player, PlayerCommand command)
        {
            int id = player.PeerId;
            if (!_lookAhead.TryGetValue(id, out LookAhead look)) _lookAhead[id] = look = new LookAhead();
            if (player.IsAlive) _ahead[id] = look.Advance(Tick, player.Position, player.Velocity, LookAhead.Delay(_link.RoundTripMs(id), Tick - command.ViewTick));
            else
            {
                look.Clear();
                _ahead.Remove(id);
            }
        }

        /// <summary>Servidor: dispara un enemigo.</summary>
        public void FireFromEnemy(Enemy enemy, float angle, WeaponData weapon) =>
            _projectiles.Fire(ProjectileSystem.ShooterId(enemy), Tick, enemy.Position, angle, weapon, rewind: 0);

        /// <summary>La posición de un enemigo tal como llega a los clientes.</summary>
        public static Vector2 Rounded(Vector2 position) => new Vector2(Pack(position.X), Pack(position.Y)) / EnemyPositionScale;
        private static short Pack(float v) => (short)Mathf.Clamp(v * EnemyPositionScale, short.MinValue, short.MaxValue);

        private void FireOnServer(Player player, PlayerCommand command)
        {
            WeaponData weapon = player.Weapons.Current;
            int viewDelay = Tick - command.ViewTick;
            ShotFired?.Invoke(player);
            Stats.ServerShots++;
            Stats.RewindSum += viewDelay;
            Stats.RewindMax = Math.Max(Stats.RewindMax, viewDelay);
            for (int i = 0; i < weapon.Pellets; i++)
            {
                float angle = player.Weapons.SpreadAngle(command, player.PeerId, i);
                _projectiles.Fire(player.PeerId, Tick, player.Position, angle, weapon, rewind: viewDelay, pellet: i);
                _recorder.RecordShot(Tick, player.PeerId, player.Position, angle, player.Weapons.Index, viewDelay);
            }
        }

        /// <summary>Servidor: dónde estaba alguien en los últimos segundos, o null si no estaba vivo.</summary>
        public (Vector2 Position, float Rotation)? TrackOf(Player player, int tick) => _recorder.At(tick, player.PeerId);

        /// <summary>
        /// Servidor: enseña a quien ha caído cómo ha sido. Solo si ya no vuelve en esta ronda: a quien
        /// reaparece le diría dónde buscar a su rival.
        /// </summary>
        public void SendReplay(Player victim, DamageInfo damage)
        {
            if (damage.Attacker is not { } killer || killer == victim || !_queues.ContainsKey(victim.PeerId)) return;
            Replay replay = _recorder.Build(Tick, killer.PeerId, victim.PeerId);
            int start = Tick - Replay.Ticks;
            Rect2 near = new Rect2(killer.Position, Vector2.Zero).Expand(victim.Position).Grow(400);
            foreach (Barrel b in Barrels.All.Where(b => b.GoneTick > start && near.Intersects(b.Rect))) replay.Barrels.Add(new ReplayBarrel(b.Position, Math.Clamp(b.GoneTick - start, 0, 255)));
            foreach (Smoke s in Gadgets.Smokes.Where(s => s.PopTick < Tick && near.Intersects(new Rect2(s.Position, Vector2.Zero).Grow(Smoke.Radius)))) replay.Smokes.Add(new ReplaySmoke(s.Position, s.PopTick - start + replay.Delay, s.ClearedTick == Smoke.Never ? Smoke.Never : s.ClearedTick - start + replay.Delay));
            if (damage.Weapon is { BlastRadius: > 0 } blast) (replay.BlastAt, replay.BlastRadius) = (damage.Position, blast.BlastRadius);
            Send(victim.PeerId, Message.Replay, replay.Write);
            ReplaysSent++;
        }

        /// <summary>Cuenta a cada jugador las balas que acaban de entrar en su vista.</summary>
        private void RevealBullets()
        {
            foreach (int peer in Listeners)
            {
                if (Watchers(peer) is not { Count: > 0 } watchers) continue;
                Player viewer = watchers[0];
                _projectiles.Reveal(peer, at => Knows(peer, watchers, at, 0), shooter => KnowsAllOf(peer, shooter) || FindPlayer(shooter) is { IsAlive: true } p && KnowsBody(peer, watchers, p.Position), b =>
                    Send(peer, Message.Shot, w =>
                    {
                        w.Write(b.Id);
                        w.Write(b.Shooter);
                        w.Write(b.ShotTick);
                        w.Write(b.Position.X);
                        w.Write(b.Position.Y);
                        w.Write(b.Angle);
                        w.Write((byte)(Array.IndexOf(viewer.Weapons.Weapons, b.Weapon) | b.Pellet << 4));
                        w.Write((ushort)b.Age);
                        w.Write((ushort)b.Life);
                        w.Write((byte)b.Rewind);
                    }));
                foreach (var (position, weapon) in _projectiles.UnseenShots(peer).ToList())
                    if (weapon.Silent) Stats.SilentUntold++; // ni siquiera que ha habido un disparo
                    else if (position.DistanceTo(viewer.Position) < SoundSystem.ShotRange)
                        SendNoise(peer, position, ShotNoiseCell, (byte)Array.IndexOf(viewer.Weapons.Weapons, weapon));
            }
        }

        /// <summary>Un aparato. El cliente solo pide: si puede, si le queda y dónde cae se decide aquí.</summary>
        private void UseGadget(Player player, PlayerCommand command)
        {
            if (!player.Standing || player.Gadgets.Left(command.Slot) == 0 || !player.Controller.CanUse(player.Gadgets[command.Slot], Tick)) return;
            Gadget gadget = player.Gadgets[command.Slot];
            player.Gadgets = player.Gadgets.Spend(command.Slot, GadgetBack(gadget, Tick));
            player.LoseProtection();
            if (gadget == Gadget.Flash) ThrowFlash(player, command);
            else if (gadget == Gadget.Camera) Cameras.Throw(player, command.Aim, command.Distance, Tick, command.ViewTick); // se cuenta en ServerCameras
            else if (gadget == Gadget.Doll) TellDoll(Dolls.Throw(player, Level(), command.Aim, command.Distance, Tick, command.ViewTick));
            else ThrowSmoke(player, command);
            GadgetUsed?.Invoke(player, gadget);
        }

        private void ThrowSmoke(Player player, PlayerCommand command)
        {
            Smoke smoke = Gadgets.Throw(player, command.Aim, command.Distance, Tick);
            foreach (int peer in Listeners) if (KnowsAllOf(peer, player.PeerId)) TellSmoke(peer, smoke, smoke.From, peer == player.PeerId ? Math.Clamp(command.ViewTick, Tick - ProjectileSystem.MaxRewindTicks, Tick) : Tick);
        }

        /// <summary>
        /// Cada uno sabe de un humo cuando lo ve, en el aire o ya abierto. Si no sabe dónde está quien lo lanza,
        /// solo ve caer el final, siempre igual (ver GadgetRules.Falling): con el vuelo entero se sacaría de dónde
        /// salió. Quien no lo ve y está cerca lo oye abrirse. Justo antes del snapshot, como las cámaras.
        /// </summary>
        private void TellSmokes()
        {
            Gadgets.Forget(Tick - Replay.Ticks - ProjectileSystem.MaxRewindTicks); // los que acaban de irse salen en la repetición
            foreach (Smoke s in Gadgets.Smokes)
            {
                if (s.IsOver(Tick)) continue;
                bool flying = Tick < s.PopTick;
                // Una nube no se mueve: basta con mirar cada pocos ticks.
                if (!flying && Tick != s.PopTick && (Tick + s.Id) % 4 != 0) continue;
                foreach (int peer in Listeners)
                {
                    if (s.KnownBy.Contains(peer) || Watchers(peer) is not { Count: > 0 } watchers) continue;
                    bool known = KnowsThrower(peer, watchers, s.Owner);
                    if (!known && s.PopTick - Tick > GadgetRules.FallTicks) continue;
                    Vector2 at = known ? s.InFlight(Tick).Round() : GadgetRules.Falling(s.From, s.Position, s.PopTick - Tick);
                    if (flying ? Knows(peer, watchers, at, FlightBody) : watchers.Select(w => EyesOf(peer, w)).Concat(CamerasOf(watchers).Select(c => c.Eyes)).Any(e => s.Outline(Tick, e.Position).Any(p => Sight.Knows(Tick, e, p, 0)))) TellSmoke(peer, s, at, Math.Min(Tick, s.PopTick));
                    else if (Tick == s.PopTick && watchers[0].Position.DistanceTo(s.Position) < SoundSystem.OtherRange) SendNoise(peer, s.Position, StepNoiseCell, SmokeNoise);
                }
            }
        }

        private bool KnowsThrower(int peer, List<Player> watchers, int owner) =>
            KnowsAllOf(peer, owner) || FindPlayer(owner) is { IsAlive: true } thrower && KnowsBody(peer, watchers, thrower.Position);

        private void TellSmoke(int peer, Smoke s, Vector2 from, int start)
        {
            if (!s.KnownBy.Add(peer) || peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.Smoke, w => s.Write(w, peer, from, start, KnowsAllOf(peer, s.Owner)));
        }

        /// <summary>En Zombies son todos compañeros: se cuenta a todos.</summary>
        private void TellDoll(Doll d)
        {
            foreach (int peer in _queues.Keys)
                Send(peer, Message.Doll, w =>
                {
                    w.Write((ushort)d.Id);
                    w.Write((short)d.Position.X);
                    w.Write((short)d.Position.Y);
                    w.Write(d.LandTick);
                    w.Write((short)d.From.X);
                    w.Write((short)d.From.Y);
                    w.Write(d.StartTick);
                    w.Write(d.Owner);
                });
        }

        /// <summary>Un bidón dañado lo sabe quien lo ve; que va a reventar, todos y antes de que pase: hasta entonces se choca con él.</summary>
        private void TellBarrels()
        {
            foreach (Barrel b in Barrels.All)
            {
                if (b.Health == Barrel.MaxHealth && !b.Renewed || !b.Broken && !b.Renewed && (Tick + b.Id) % 4 != 0) continue;
                foreach (int peer in _queues.Keys)
                {
                    if (b.KnownBy.Contains(peer) || !b.Broken && !b.Renewed && !Knows(peer, Watchers(peer), b.Position, Barrel.Size / 2)) continue;
                    b.KnownBy.Add(peer);
                    Send(peer, Message.Barrel, w =>
                    {
                        w.Write((byte)b.Id);
                        w.Write((byte)b.Health);
                        w.Write(b.GoneTick);
                        w.Write(b.BackTick);
                    });
                }
            }
        }

        /// <summary>Lo que le queda a cada uno y cuándo vuelve, solo a él y a los suyos.</summary>
        private void TellGadgets()
        {
            foreach (Player p in _players.GetChildren().OfType<Player>())
            {
                GadgetSlots slots = p.Gadgets;
                foreach (Player who in _players.GetChildren().OfType<Player>())
                {
                    if (who != p && !who.IsMate(p) || !_queues.ContainsKey(who.PeerId) || _toldGadgets.GetValueOrDefault((who.PeerId, p.PeerId)) == slots) continue;
                    _toldGadgets[(who.PeerId, p.PeerId)] = slots;
                    Send(who.PeerId, Message.Gadgets, w =>
                    {
                        w.Write(p.PeerId);
                        w.Write((ushort)slots.Pack());
                        w.Write(slots.FirstBack);
                        w.Write(slots.SecondBack);
                    });
                }
            }
        }

        /// <summary>
        /// Las armas que lleva cada uno, a él y a su equipo. A los rivales no: si solo uno lleva la silenciada, una
        /// bala suya sin dueño diría quién se esconde.
        /// </summary>
        private void TellLoadouts()
        {
            foreach (Player p in _players.GetChildren().OfType<Player>())
            {
                int packed = p.Weapons.Carried.Pack();
                foreach (int peer in _queues.Keys)
                {
                    if (!IsSide(peer, p.PeerId) || _toldLoadouts.GetValueOrDefault((peer, p.PeerId)) == packed) continue;
                    _toldLoadouts[(peer, p.PeerId)] = packed;
                    Send(peer, Message.Loadout, w =>
                    {
                        w.Write(p.PeerId);
                        w.Write((byte)packed);
                    });
                }
            }
        }

        /// <summary>Servidor: la ve quien la tenga delante; los demás la oyen.</summary>
        public void SendExplosion(Vector2 at, float radius)
        {
            Cameras.Broken(Cameras.Field.Blast(at, radius, Sight.Walls, Tick));
            foreach (int peer in Listeners)
            {
                if (Watchers(peer) is not { Count: > 0 } watchers) continue;
                if (Knows(peer, watchers, at, radius / 2))
                    Send(peer, Message.Explosion, w =>
                    {
                        w.Write((short)at.X);
                        w.Write((short)at.Y);
                        w.Write((short)radius);
                    });
                else if (watchers[0].Position.DistanceTo(at) < SoundSystem.BlastRange) SendNoise(peer, at, StepNoiseCell, ExplosionNoise);
            }
            if (Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer) ExplosionShown?.Invoke(at, radius);
        }

        /// <summary>Los pasos de quien no se ve se oyen, pero solo de cerca.</summary>
        private void SendStepNoises()
        {
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                if (!player.IsAlive) continue;
                float walked = _walked.GetValueOrDefault(player.PeerId);
                bool step = Footsteps.Advance(ref walked, player.Velocity.Length(), Engine.PhysicsTicksPerSecond);
                _walked[player.PeerId] = walked;
                if (!step) continue;
                foreach (int peer in Listeners)
                {
                    if (Viewer(peer) is not { } viewer || viewer == player || viewer.Position.DistanceTo(player.Position) >= SoundSystem.StepRange) continue;
                    if (!KnowsBody(peer, Watchers(peer), player.Position)) SendNoise(peer, player.Position, StepNoiseCell, StepNoise);
                }
            }
        }

        /// <summary>Servidor: a los enemigos que nadie ve se les oye gruñir de cerca. Avisa de los que vienen por detrás.</summary>
        private void SendGroans()
        {
            foreach (Enemy enemy in _enemies.GetChildren().OfType<Enemy>())
            {
                if ((Tick + enemy.NetId * 67) % GroanTicks != 0 || enemy.IsQueuedForDeletion()) continue;
                foreach (int peer in Listeners)
                    if (Viewer(peer) is { } viewer && viewer.Position.DistanceTo(enemy.Position) < SoundSystem.StepRange && !KnowsBody(peer, Watchers(peer), enemy.Position))
                        SendNoise(peer, enemy.Position, StepNoiseCell, GroanNoise);
            }
        }

        private void SendNoise(int peer, Vector2 position, float cell, byte what)
        {
            Vector2 approximate = ((position / cell).Floor() + Vector2.One / 2) * cell;
            if (_bots.TryGetValue(peer, out BotControls bot)) bot.Hear(approximate);
            Send(peer, Message.Noise, w =>
            {
                w.Write((short)approximate.X);
                w.Write((short)approximate.Y);
                w.Write(what);
            });
        }

        /// <summary>
        /// El impacto lo saben la víctima y quienes ven la bala y a quien le da. Quien dispara sabe siempre que
        /// ha dado, pero si no ve a quién, no se le dice dónde: ni con el momento en que se le avisa.
        /// </summary>
        private void SendHit(ProjectileSystem.HitEvent hit)
        {
            Stats.AddHit(hit.SeenAt.DistanceTo(hit.Target.Position), !Sight.Walls.CanSee(hit.From, hit.Target.Position, 0, ProjectileSystem.PlayerRadius));
            ShowHitHere(hit);
            foreach (int peer in Listeners)
            {
                bool victim = (hit.Target as Player)?.PeerId == peer, own = hit.Shooter == peer;
                if (!victim && !hit.KnownBy.Contains(peer)) continue;
                if (!victim && !KnowsBody(peer, Watchers(peer), hit.Target.Position))
                {
                    if (own && hit.Weapon.BlastRadius == 0) _blindHits.Add(peer, hit.ShotTick, hit.Weapon.LifetimeTicks);
                    continue;
                }
                // A quien lo recibe se le dice de dónde viene, aunque no viera al tirador.
                Vector2 back = hit.From - hit.Position;
                if (victim && _bots.TryGetValue(peer, out BotControls bot)) bot.Hear(hit.Position + back.Normalized() * 300);
                Send(peer, Message.Hit, w =>
                {
                    w.Write(own);
                    w.Write(own ? hit.ShotTick : hit.Id);
                    w.Write((byte)(own ? hit.Pellet : 0));
                    w.Write(hit.Position.X);
                    w.Write(hit.Position.Y);
                    w.Write(victim);
                    if (victim) w.Write(back.Angle());
                });
            }
        }

        private readonly BlindHits _blindHits = new();
        private void TellBlindHits(List<(int Peer, int ShotTick)> hits)
        {
            foreach (var (peer, shotTick) in hits)
                if (peer == Multiplayer.GetUniqueId()) BlindHit?.Invoke();
                else if (_queues.ContainsKey(peer)) Send(peer, Message.BlindHit, w => w.Write(shotTick));
        }

        /// <summary>Servidor: la partida acaba. Lo que quedara por avisar se dice ya, que después no hay más ticks.</summary>
        public void FinishBlindHits() => TellBlindHits(_blindHits.Rest());
        /// <summary>Servidor: empieza otra partida u otra ronda. Nada de la anterior se avisa en ella.</summary>
        public void ForgetBlindHits() => _blindHits.Clear();

        private void Send(int peer, Message message, Action<BinaryWriter> write)
        {
            if (_bots.ContainsKey(peer)) return;
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)message);
            write(w);
            _link.Send(peer, stream.ToArray(), reliable: true);
        }

        private void ReceiveCommands(int from, byte[] data)
        {
            // El remitente lo pone la conexión, no el mensaje: nadie puede actuar por otro.
            using var reader = new BinaryReader(new MemoryStream(data));
            if (data.Length > 0 && data[0] == (byte)Message.Mark) { ReceiveMarkRequest(from, data); return; }
            if (data.Length == 0 || (Message)reader.ReadByte() != Message.Commands) return;
            if (!PlayerCommand.TryReadAll(reader, _readBuffer)) return;

            if (!_queues.TryGetValue(from, out CommandQueue queue))
            {
                // Lo último que mandó quien ya se ha ido.
                if (Array.IndexOf(Multiplayer.GetPeers(), from) < 0) return;
                _queues[from] = queue = new CommandQueue();
            }
            queue.Receive(_readBuffer, Tick);
        }

        /// <summary>Lo que cambia hasta dónde se ve y llega por otro lado: la carta, las puertas, el evento, quién lleva la luz y la ronda, que se lleva el humo.</summary>
        private uint Rules => (uint)(_gameState.Card & 255 | (_gameState.Doors & 255) << 8 | (_gameState.Event & 15) << 16 | (_gameState.EventHolder & 4095) << 20) ^ (uint)_gameState.RoundStart * 2654435761u;

        private void SendSnapshots()
        {
            // Los muertos no se envían: quien no aparece en el snapshot no se dibuja.
            var players = _players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion()).ToList();
            // Los compañeros ven los mismos enemigos: se calcula una vez por bando. Con humo no, porque cada uno se adelanta a lo suyo (ver Eyes.Ahead).
            var packets = new Dictionary<int, List<byte[]>>();

            foreach (var (peer, queue) in _queues)
            {
                using var stream = new MemoryStream();
                using var w = new BinaryWriter(stream);
                w.Write((byte)Message.Players);
                w.Write(Tick);
                w.Write((short)Math.Clamp(queue.NewestTick - Tick, short.MinValue, short.MaxValue));
                List<Player> watchers = Watchers(peer);
                Player viewer = watchers.FirstOrDefault();
                w.Write(viewer?.PeerId ?? 0);
                w.Write(Rules);
                Vector2I ahead = viewer?.PeerId == peer ? _ahead.GetValueOrDefault(peer) : default;
                w.Write((sbyte)ahead.X);
                w.Write((sbyte)ahead.Y);
                var seen = players.Where(p => watchers.Contains(p) || KnowsBody(peer, watchers, p.Position)).ToList();
                if (!_sent.TryGetValue(peer, out var sent)) _sent[peer] = sent = new(64);
                sent.Add((uint)Tick, seen.Select(p => p.PeerId).ToHashSet());
                w.Write((byte)seen.Count);
                foreach (Player p in seen)
                {
                    w.Write(p.PeerId);
                    w.Write(p.Position.X);
                    w.Write(p.Position.Y);
                    w.Write(p.Rotation);
                    w.Write((byte)(p.Weapons.Index | (p.Invulnerable ? InvulnerableFlag : 0) | (p.Weapons.Reloading ? ReloadingFlag : 0) | (p != viewer && watchers.Contains(p) ? MateFlag : 0) | (IsBlind(p) ? BlindFlag : 0)));
                    w.Write((byte)Math.Min(p.Health, 255));
                    if (p.PeerId == peer)
                    {
                        (int slowing, int ago) = p.Weapons.LastSlowing(Tick);
                        w.Write((sbyte)slowing);
                        w.Write((byte)ago);
                    }
                    WriteAim(w, p, own: p.PeerId == peer);
                    if (IsBlind(p)) w.Write((byte)Sight.Blind.Left(p.PeerId, Tick));
                }
                WriteCameraEyes(w, watchers);
                _link.Send(peer, stream.ToArray(), reliable: false);
                if (Tick % EnemySendInterval != 0) continue;
                int side = viewer is { Team: > 0 } && Gadgets.Smokes.Count == 0 && !IsBlind(viewer) ? viewer.Team : -peer;
                if (!packets.TryGetValue(side, out List<byte[]> enemies)) packets[side] = enemies = WriteEnemies(peer, watchers);
                foreach (byte[] packet in enemies) _link.Send(peer, packet, reliable: false);
            }
        }

        private List<byte[]> WriteEnemies(int peer, List<Player> watchers)
        {
            var packets = new List<byte[]>();
            foreach (Enemy[] chunk in _enemies.GetChildren().OfType<Enemy>().Where(e => !e.IsQueuedForDeletion() && KnowsBody(peer, watchers, Rounded(e.Position))).Chunk(EnemiesPerPacket))
            {
                using var stream = new MemoryStream();
                using var w = new BinaryWriter(stream);
                w.Write((byte)Message.Enemies);
                w.Write(Tick);
                w.Write((byte)chunk.Length);
                foreach (Enemy e in chunk)
                {
                    w.Write((ushort)e.NetId);
                    w.Write(Pack(e.Position.X));
                    w.Write(Pack(e.Position.Y));
                    w.Write((byte)Mathf.PosMod(Mathf.RoundToInt(e.Rotation / Mathf.Tau * 256f), 256));
                }
                packets.Add(stream.ToArray());
            }
            return packets;
        }

        // ---------------------------------------------------------------- Cliente

        private void ClientTick()
        {
            if (!Loaded || Multiplayer.MultiplayerPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;

            Player me = FindPlayer(Multiplayer.GetUniqueId());
            while (_link.TryReceive(out _, out byte[] data))
            {
                using var reader = new BinaryReader(new MemoryStream(data));
                switch ((Message)reader.ReadByte())
                {
                    case Message.Players: ReceivePlayers(reader, me); break;
                    case Message.Enemies: ReceiveEnemies(reader); break;
                    case Message.Shot: ReceiveShot(reader); break;
                    case Message.Noise:
                        var place = new Vector2(reader.ReadInt16(), reader.ReadInt16());
                        byte what = reader.ReadByte();
                        if (me != null && what < me.Weapons.Weapons.Length) Silence.Noise(me.Weapons.Weapons[what]);
                        if (me != null) NoiseHeard?.Invoke(place, what switch { StepNoise => "step", SmokeNoise => "smoke_pop", ExplosionNoise => "explosion", FlashNoise => "flash_pop", GroanNoise => "groan", CameraNoise => "camera_beep", _ => me.Weapons.Weapons[what].Sound });
                        break;
                    case Message.Smoke:
                        Smoke smoke = Smoke.Read(reader, Multiplayer.GetUniqueId());
                        if (smoke.Owner == 0 && smoke.StartTick < smoke.PopTick) _blindNews.Add((smoke.StartTick, smoke.From, 0, "humo"));
                        // Un aviso retrasado de la ronda anterior dejaría uno que el servidor ya no tiene.
                        if (smoke.Owner == 0 && !smoke.IsMates && smoke.StartTick < smoke.PopTick) ClaimFlight(smoke.StartTick, smoke.From, "humo");
                        if (!smoke.IsBefore(_gameState.RoundStart)) Gadgets.Add(smoke);
                        break;
                    case Message.Flash: ReceiveFlash(reader); break;
                    case Message.SmokeCleared: ReceiveCleared(reader); break;
                    case Message.Camera: ReceiveCamera(reader); break;
                    case Message.Barrel: Barrels.Set(reader.ReadByte(), reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32()); break;
                    case Message.Gadgets: _gadgets[reader.ReadInt32()] = GadgetSlots.Unpack(reader.ReadUInt16()) with { FirstBack = reader.ReadInt32(), SecondBack = reader.ReadInt32() }; break;
                    case Message.Mark: ReceiveMark(reader, me); break;
                    case Message.Loadout: _loadouts[reader.ReadInt32()] = Loadout.Unpack(reader.ReadByte()); break;
                    case Message.Replay: ReplayReceived?.Invoke(Replay.Read(reader)); break;
                    case Message.Doll:
                        var doll = new Doll
                        {
                            Id = reader.ReadUInt16(), Position = new Vector2(reader.ReadInt16(), reader.ReadInt16()), LandTick = reader.ReadInt32(),
                            From = new Vector2(reader.ReadInt16(), reader.ReadInt16()), StartTick = reader.ReadInt32(), Owner = reader.ReadInt32(),
                        };
                        if (doll.LandTick - GadgetRules.FlightTicks >= _gameState.RoundStart) Dolls.Add(doll, doll.Owner == Multiplayer.GetUniqueId());
                        break;
                    case Message.Explosion:
                        ExplosionShown?.Invoke(new Vector2(reader.ReadInt16(), reader.ReadInt16()), reader.ReadInt16());
                        break;
                    case Message.Struck: ReceiveStruck(reader); break;
                    case Message.BlindHit: if (_projectiles.ConfirmBlindHit(reader.ReadInt32())) BlindHit?.Invoke(); break;
                    case Message.Hit:
                        bool own = reader.ReadBoolean();
                        int which = reader.ReadInt32(), pellet = reader.ReadByte();
                        var hitAt = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        bool wounded = reader.ReadBoolean();
                        if (own) _projectiles.ConfirmOwnHit(which, pellet, hitAt, Multiplayer.GetUniqueId());
                        else _projectiles.ConfirmHit(which, hitAt, Multiplayer.GetUniqueId(), wounded);
                        if (!wounded) break;
                        _projectiles.Incoming(which, Tick, hit: true);
                        Wounded?.Invoke(reader.ReadSingle());
                        break;
                }
            }

            foreach (Player p in _players.GetChildren().OfType<Player>()) p.Gadgets = p == me || me?.IsMate(p) == true ? _gadgets.GetValueOrDefault(p.PeerId) : default;
            if (me != null) me.Gadgets = Cameras.WithoutForeseen(Gadgets.WithoutForeseen(me.Gadgets));
            foreach (Player p in _players.GetChildren().OfType<Player>())
                if ((p == me || me?.IsMate(p) == true) && _loadouts.TryGetValue(p.PeerId, out Loadout carried) && carried != p.Weapons.Carried) p.Weapons.Carried = carried;
            Gadgets.Forget(_renderTick);
            Flashes.Forget(Tick);
            Sight.Blind.Forget(_renderTick);
            JudgeCameras();
            JudgeFlights();
            JudgeBlindNews();
            PlaceRemotes(me);
            if (me != null) me.Controller.RivalsAt = RivalsSeenAt;
            for (int steps = ClockSteps(); steps > 0; steps--) Step(me);
            if (Playing) _projectiles.ClientStep(Multiplayer.GetUniqueId(), Tick, _predictor.PositionAt);
            (Stats.Shots, Stats.SeenHits, Stats.ConfirmedHits, Stats.UnseenHits) = _projectiles.HitStats(Tick);
            if (_cheat != null) (Stats.CheatShots, Stats.CheatHits) = (_cheatTicks.Count, _projectiles.ConfirmedAmong(_cheatTicks));
            (Stats.IncomingHits, Stats.IncomingCrossed, Stats.IncomingUntouched) = _projectiles.IncomingStats(Tick);
        }

        private void ReceivePlayers(BinaryReader r, Player me)
        {
            int tick = r.ReadInt32();
            if (tick <= _latestSnapshot) return; // desordenado: ya hay uno más nuevo
            _latestSnapshot = tick;
            _margin = r.ReadInt16();
            ViewedId = r.ReadInt32();
            bool sameRules = r.ReadUInt32() == Rules;
            var ahead = new Vector2(r.ReadSByte(), r.ReadSByte());
            Stats.Snapshots++;

            var received = new Dictionary<int, Vector2>();
            // Por los ojos de quién ha decidido el servidor: los de a quien sigo y los de los compañeros.
            var eyes = new List<Eyes>();
            var watchers = new List<(int Player, Vector2 Camera)>();
            Eyes viewer = default;
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                var position = new Vector2(r.ReadSingle(), r.ReadSingle());
                received[id] = position;
                float rotation = r.ReadSingle();
                byte state = r.ReadByte(), health = r.ReadByte();
                // Lo suyo va detrás de la vida, y lo que le queda de ceguera, al final.
                if (id == Multiplayer.GetUniqueId())
                {
                    int slowing = r.ReadSByte(), ago = r.ReadByte();
                    me?.Weapons.CorrectSlowing(tick, slowing, ago);
                }
                ReadAim(r, tick, FindPlayer(id), own: id == Multiplayer.GetUniqueId());
                bool blind = ReceiveBlindness(r, id, tick, state);
                if (id == ViewedId || (state & MateFlag) != 0)
                {
                    eyes.Add(new Eyes(position, rotation, SightRange(FindPlayer(id)), id == ViewedId ? ahead : default, blind));
                    watchers.Add((id, default));
                }
                if (id == ViewedId) viewer = eyes[^1];
                int weapon = state & 15;
                Player player = FindPlayer(id);
                if (player != null && (state & InvulnerableFlag) != 0 != player.Invulnerable) player.Invulnerable = !player.Invulnerable;
                if (player is { IsAlive: true }) player.Health = health; // que ha muerto o reaparece llega por otro lado
                if (id == Multiplayer.GetUniqueId())
                {
                    if (me != null) Reconcile(me, tick, position); // su arma la elige él: no se corrige
                    continue;
                }
                player?.Weapons.Select(weapon);
                if (player != null) player.Visuals.RemoteReloading = (state & ReloadingFlag) != 0;
                History(_remotePlayers, id).Record(tick, position, rotation);
            }
            ReadCameraEyes(r, eyes);
            watchers.AddRange(eyes.Skip(watchers.Count).Select(camera => (0, camera.Position)));
            if (Playing) Silence.Snapshot(tick, received.Keys, watchers, id => FindPlayer(id) is { IsAlive: true });
            if (Playing && sameRules && received.ContainsKey(ViewedId)) _eyesAt.Add((uint)tick, eyes);
            (_eyes, _eyesTick) = (eyes, Playing && sameRules && eyes.Count > 0 ? tick : -1);
            if (Playing && sameRules) JudgeBlind(tick, viewer, received.Where(p => p.Key != ViewedId).Select(p => p.Value));
            RecordHidden(tick, received, eyes, sameRules);
        }

        /// <summary>Quien no viene en el snapshot está oculto. Comprueba de paso que el servidor no enseña de más.</summary>
        private void RecordHidden(int tick, Dictionary<int, Vector2> received, List<Eyes> eyes, bool sameRules)
        {
            int me = Multiplayer.GetUniqueId();
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                if (player.PeerId == me || received.ContainsKey(player.PeerId)) continue;
                History(_remotePlayers, player.PeerId).RecordHidden(tick);
                if (player.IsAlive) Stats.HiddenRivals++;
            }
            // En el sorteo el mapa ya es otro y las posiciones que llegan son las de la partida anterior.
            // Ni se puede juzgar con las reglas de otra ronda: la carta llega por separado.
            if (Playing && sameRules && received.ContainsKey(ViewedId))
            {
                int leaks = received.Count(r => !eyes.Any(e => e.Position == r.Value || Sight.Knows(tick, e, r.Value, BodyReach)));
                if (leaks > 0) GD.Print($"FUGA tick={tick} ronda={_gameState.RoundStart} estado={_gameState.CurrentState} partida={_gameState.Setup} ojos={string.Join(" ", eyes)} otros={string.Join(" ", received.Values)}");
                Stats.Leaks += leaks;
            }
        }

        private void Reconcile(Player me, int tick, Vector2 position)
        {
            float rotation = me.Rotation;
            Vector2 before = me.Position;
            float error = _predictor.Reconcile(tick, position, Tick, (from, command) =>
            {
                me.Position = from;
                Barrels.SetTick(command.Tick);
                if (Playing && me.IsAlive) me.Controller.Move(command);
                return me.Position;
            }, out Vector2 corrected);
            Barrels.SetTick(Tick);
            if (error == 0) return;

            me.Position = corrected;
            me.Rotation = rotation;
            if (error > RemoteHistory.TeleportDistance) me.ResetPhysicsInterpolation(); // reaparición
            else
            {
                Stats.AddCorrection(error);
                me.Visuals.AbsorbCorrection(corrected - before);
            }
        }

        private void ReceiveShot(BinaryReader r)
        {
            int id = r.ReadInt32(), shooter = r.ReadInt32(), tick = r.ReadInt32();
            var position = new Vector2(r.ReadSingle(), r.ReadSingle());
            float angle = r.ReadSingle();
            int weapon = r.ReadByte(), age = r.ReadUInt16(), life = r.ReadUInt16(), rewind = r.ReadByte();
            if (shooter != 0 && shooter != Multiplayer.GetUniqueId() && FindPlayer(shooter) is { } other)
                _blindNews.Add((tick + age, position - Vector2.FromAngle(angle) * other.Weapons.Weapons[weapon & 15].BulletSpeed / Engine.PhysicsTicksPerSecond * age, BodyReach + age * 8, "disparo"));
            // Un enemigo no lleva armas, y a veces no se sabe quién dispara: la lista es la misma en todos.
            if ((FindPlayer(shooter) ?? FindPlayer(Multiplayer.GetUniqueId())) is not { } player) return;
            WeaponData kind = player.Weapons.Weapons[weapon & 15];
            _projectiles.Add(new ProjectileSystem.BulletNews(id, shooter, tick, weapon >> 4, position, angle, kind, age, life, rewind));
            Silence.Shot(kind, shooter, tick + age, life - age);
        }

        /// <summary>Cliente: olvida lo de la partida anterior.</summary>
        public void ResetForMatch()
        {
            _projectiles.Clear();
            Barrels.Restore();
            Dolls.Clear();
            Gadgets.ForgetBefore(_gameState.RoundStart);
            Cameras.ForgetBefore(_gameState.RoundStart);
            FindPlayer(Multiplayer.GetUniqueId())?.Weapons.Refill();
        }

        private List<Eyes> _eyes = new();
        private int _eyesTick = -1;

        private void ReceiveEnemies(BinaryReader r)
        {
            int tick = r.ReadInt32();
            int count = r.ReadByte();
            // Con los ojos de ese mismo tick; si su paquete se ha perdido, no se puede juzgar.
            bool judge = tick == _eyesTick;
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadUInt16();
                var position = new Vector2(r.ReadInt16(), r.ReadInt16()) / EnemyPositionScale;
                _remoteEnemies.Record(id, tick, position, r.ReadByte() / 256f * Mathf.Tau, 0);
                if (judge && !_eyes.Any(e => Sight.Knows(tick, e, position, BodyReach)))
                {
                    Stats.Leaks++;
                    GD.Print($"FUGA de enemigo tick={tick} en={position} ojos={string.Join(" ", _eyes)}");
                }
            }
        }

        private static RemoteHistory History(Dictionary<int, RemoteHistory> all, int id)
        {
            if (!all.TryGetValue(id, out RemoteHistory history)) all[id] = history = new RemoteHistory();
            return history;
        }

        /// <summary>Cliente: los rivales tal como se veían en un tick, también al repetir comandos.</summary>
        private IEnumerable<(Vector2 Position, float Radius)> RivalsSeenAt(int tick)
        {
            // Al empezar la ronda todos cambian de sitio: donde estaban antes ya no cuenta.
            if (tick <= _gameState.RoundStart) yield break;
            Player me = FindPlayer(Multiplayer.GetUniqueId());
            foreach (Player player in _players.GetChildren().OfType<Player>().OrderBy(p => p.PeerId))
                if (player != me && player.Standing && (MatesBlock || me?.IsMate(player) != true) && _remotePlayers.TryGetValue(player.PeerId, out RemoteHistory history)
                    && history.Sample(tick, out Vector2 position, out _))
                    yield return (position, ProjectileSystem.PlayerRadius);
            foreach (var enemy in _remoteEnemies.At(tick - EnemyExtraDelay)) yield return enemy;
        }

        private void PlaceRemotes(Player me)
        {
            if (_latestSnapshot < 0) return;

            // Avanza un tick por frame. Solo cambia de ritmo si falta o sobra colchón: cada ajuste
            // mueve a los rivales bajo las balas ya disparadas.
            int ahead = _latestSnapshot - _renderTick - 1;
            if (_renderTick < 0 || Math.Abs(ahead - StartDelay) > 20)
            {
                _renderTick = _latestSnapshot - StartDelay;
                _viewCushion.Restart();
            }
            else _renderTick += 1 - _viewCushion.Update(ahead);

            Player view = me is { IsAlive: false } ? FindPlayer(ViewedId) ?? me : me;
            var alive = new HashSet<int>();
            List<Player> watching = view == null ? new() : _players.GetChildren().OfType<Player>().Where(p => p == view || p.IsAlive && view.IsMate(p)).ToList();
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                int id = player.PeerId;
                if (id == Multiplayer.GetUniqueId()) continue;
                alive.Add(id);
                bool wasVisible = player.Visible;
                bool found = Place(player, History(_remotePlayers, id), _renderTick, countStats: player.IsAlive);
                // Sin datos suyos en este tick está muerto o no se le ve.
                // El servidor lo envía un poco antes de que asome; el momento justo se decide aquí.
                player.Visible = found && player.IsAlive && (view == null || watching.Contains(player) || watching.Any(w => Sight.IsOpen(_renderTick, w.Position, player.Position, ProjectileSystem.PlayerRadius)) || Cameras.Sees(view, _renderTick, player.Position, ProjectileSystem.PlayerRadius));
                // Quien está oculto se queda donde se le vio por última vez: que no se choque con él.
                player.Solid = found && player.IsAlive;
                if (player.Visible && !wasVisible) player.ResetPhysicsInterpolation();
            }
            Forget(_remotePlayers, alive);

            foreach (Enemy enemy in _enemies.GetChildren().OfType<Enemy>())
            {
                bool wasVisible = enemy.Visible;
                enemy.Visible = Place(enemy, _remoteEnemies.Follow(enemy.NetId, enemy.Radius), _renderTick - EnemyExtraDelay, countStats: false)
                    && (view == null || watching.Any(w => Sight.IsOpen(_renderTick - EnemyExtraDelay, w.Position, enemy.Position, enemy.Radius)) || Cameras.Sees(view, _renderTick - EnemyExtraDelay, enemy.Position, enemy.Radius));
                if (enemy.Visible && !wasVisible) enemy.ResetPhysicsInterpolation();
            }
            _remoteEnemies.Forget(_latestSnapshot);
        }

        private bool Place(CharacterBody2D body, RemoteHistory history, int tick, bool countStats)
        {
            bool found = history.Sample(tick, out Vector2 position, out float rotation);
            if (countStats && !history.IsHidden(tick))
            {
                Stats.RemoteFrames++;
                if (!found) Stats.RemoteStarved++;
            }
            if (!found) return false; // sin datos: se queda donde estaba

            Vector2 step = position - body.Position;
            body.Position = position;
            body.Rotation = rotation;
            if (step.Length() > RemoteHistory.TeleportDistance)
            {
                body.Velocity = Vector2.Zero;
                body.ResetPhysicsInterpolation();
            }
            else
            {
                if (countStats && FindPlayer(Multiplayer.GetUniqueId()) is { IsAlive: true } me) Stats.MinGap = Math.Min(Stats.MinGap, me.Position.DistanceTo(position));
                if (countStats) Stats.RemoteStepMax = Math.Max(Stats.RemoteStepMax, step.Length());
                body.Velocity = step * Engine.PhysicsTicksPerSecond; // solo para animar
            }
            return true;
        }

        private static void Forget(Dictionary<int, RemoteHistory> all, HashSet<int> alive)
        {
            if (all.Count <= alive.Count) return;
            foreach (int id in all.Keys.Where(id => !alive.Contains(id)).ToList()) all.Remove(id);
        }

        private int ClockSteps()
        {
            Stats.Margin = _margin;
            Stats.Lead = Tick - _latestSnapshot;
            (int adjusts, int jumps) = (_clock.Adjusts, _clock.Jumps);
            int steps = _latestSnapshot < 0 ? 1 : _clock.Steps(_margin);
            Stats.ClockAdjusts += _clock.Adjusts - adjusts;
            Stats.ClockJumps += _clock.Jumps - jumps;
            return steps;
        }

        private void Step(Player me)
        {
            Tick++;
            Barrels.SetTick(Tick);
            var command = new PlayerCommand { Tick = Tick, ViewTick = _renderTick, Weapon = me?.Weapons.Index ?? 0 };
            Vector2 position = default;
            if (me != null)
            {
                bool acts = Playing && me.IsAlive;
                if (acts) command = me.Input.Read(Tick, _renderTick);
                else me.Input.Release();
                me.Weapons.Track(command);
                bool fired = acts && me.Controller.Simulate(command);
                if (_cheat != null) command.ViewTick = CheatedViewTick(me, command, fired);
                if (fired)
                    for (int i = 0; i < me.Weapons.Current.Pellets; i++)
                        _projectiles.Fire(me.PeerId, Tick, me.Position, me.Weapons.SpreadAngle(command, me.PeerId, i), me.Weapons.Current, rewind: 0, own: true, pellet: i);
                if (command.Slot > 0)
                {
                    Vector2 landing = GadgetRules.Landing(Sight.Walls, me.Position, command.Aim, command.Distance);
                    if (me.Gadgets[command.Slot] == Gadget.Flash) Flashes.Foresee(command.Slot, me.Position, landing, Tick);
                    else if (me.Gadgets[command.Slot] == Gadget.Camera) Cameras.Foresee(command.Slot, me.PeerId, me.Position, landing, Tick, _renderTick);
                    else if (me.Gadgets[command.Slot] == Gadget.Doll) Dolls.Foresee(me.Position, landing, Tick, _renderTick);
                    else Gadgets.Foresee(command.Slot, me.Position, landing, Tick, _renderTick);
                    me.Gadgets = me.Gadgets.Spend(command.Slot);
                }
                StepFlashes(me);
                position = me.Position;
            }
            _predictor.Record(command, position);

            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)Message.Commands);
            PlayerCommand.WriteAll(w, _predictor.Latest(Tick, InputRedundancy));
            _link.Send(1, stream.ToArray(), reliable: false);
        }
    }
}
