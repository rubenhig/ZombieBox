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

        private enum Message : byte { Commands = 1, Players = 2, Enemies = 3, Shot = 4, Hit = 5, Noise = 6, Barricade = 7, Decoy = 8, Alarm = 9, Explosion = 10, Replay = 11 }
        /// <summary>Lo que se oye sin verse se sitúa en el centro de una casilla de este tamaño.</summary>
        private const float ShotNoiseCell = 256, StepNoiseCell = 96;
        // Los números bajos son armas.
        private const byte StepNoise = 255, BuildNoise = 254, BreakNoise = 253, ExplosionNoise = 252, AlarmNoise = 251, GroanNoise = 250;
        /// <summary>Cada cuánto gruñe un enemigo al que no se ve.</summary>
        private const int GroanTicks = 150;
        private const byte InvulnerableFlag = 128, ReloadingFlag = 64, MateFlag = 32;

        private Node _players, _enemies;
        private GameStateManager _gameState;
        private NetLink _link;
        private ProjectileSystem _projectiles;
        private bool _isServer;

        /// <summary>Paredes del mapa actual. Lo que no se ve no se envía.</summary>
        public VisibilityMap Visibility { get; set; } = new(Array.Empty<Rect2>());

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
        /// <summary>Cliente: una barricada que se monta o se rompe a la vista.</summary>
        public event Action<Vector2, string> BarricadeChanged;
        public BarricadeSystem Barricades { get; set; }
        public DecoySystem Decoys { get; set; }
        public AlarmSystem Alarms { get; set; }
        private readonly ReplayRecorder _recorder = new();
        /// <summary>Cliente: cómo te han eliminado.</summary>
        public event Action<Replay> ReplayReceived;
        public int ReplaysSent { get; private set; }
        /// <summary>Servidor: un bidón revienta en este tick.</summary>
        public event Action<Barricade> BarrelExploded;
        /// <summary>Cliente: una explosión a la vista y su radio.</summary>
        public event Action<Vector2, float> ExplosionShown;
        public event Action<Alarm> AlarmRang;
        /// <summary>Servidor: si a alguien le interesa saber que ese otro pasa cerca.</summary>
        public Func<int, Player, bool> IsRival { get; set; } = (_, _) => true;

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
        /// <summary>Bots que juegan en el propio servidor. Oyen lo mismo que se enviaría a una persona en su sitio.</summary>
        private readonly Dictionary<int, BotControls> _bots = new();
        private IEnumerable<int> Listeners => _queues.Keys.Concat(_bots.Keys);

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
        private long _bytesInStart, _bytesOutStart;

        public void Configure(Node players, Node enemies, GameStateManager gameState, ProjectileSystem projectiles)
        {
            (_players, _enemies, _gameState, _projectiles) = (players, enemies, gameState, projectiles);
            _projectiles.Hit += SendHit;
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
        }

        public void ResetStats()
        {
            Stats = new NetStats();
            _projectiles.ResetStats();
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
        private List<Player> Eyes(int peer)
        {
            var eyes = new List<Player>();
            if (Viewer(peer) is not { } viewer) return eyes;
            eyes.Add(viewer);
            if (viewer.Team != 0) eyes.AddRange(_players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion() && viewer.IsMate(p)));
            return eyes;
        }

        private bool AnySees(List<Player> eyes, Vector2 target, float viewerMargin, float targetMargin) =>
            eyes.Any(e => Sees(e.Position, e.Rotation, SightRange(e), target, viewerMargin, targetMargin));
        private bool AnyCanSee(List<Player> eyes, Vector2 target) => eyes.Any(e => CanSee(e, target));

        /// <summary>El dueño de un objeto y sus compañeros.</summary>
        private bool IsSide(int peer, int owner) => peer == owner || FindPlayer(peer) is { } p && FindPlayer(owner) is { } o && o.IsMate(p);

        private Player FindPlayer(int id) => _players.GetNodeOrNull<Player>(id.ToString());

        // ---------------------------------------------------------------- Servidor

        private void ServerTick()
        {
            while (_link.TryReceive(out int from, out byte[] data)) ReceiveCommands(from, data);

            Tick++;
            Barricades.SetTick(Tick);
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
                    }
                    else continue;
                    player.Weapons.Track(command);
                    player.Controller.RivalsAt = view => _projectiles.RivalsAt(id, view, Tick);
                    if (player.Controller.Simulate(command)) FireOnServer(player, command);
                    if (command.Use == Item.Interact && player.IsAlive) Interacted?.Invoke(player);
                    else if (command.Use != Item.None && player.IsAlive && player.Pockets.Left(command.Use) > 0) UseItem(player, command.Use);
                }
                _projectiles.RecordHistory(Tick);
                foreach (Player p in _players.GetChildren().OfType<Player>()) if (p.IsAlive) _recorder.Record(Tick, p.PeerId, p.Position, p.Rotation);
                RevealBullets();
                SendStepNoises();
                SendGroans();
                SendDecoys();
                SendAlarms();
                foreach (Barricade b in Barricades.All.Where(b => b.Kind == Item.Barrel && b.GoneTick == Tick).ToList()) BarrelExploded?.Invoke(b);
                _projectiles.ServerStep(Tick);
                RevealBarricades();
                ServerTicked?.Invoke();
            }

            if (_queues.Count > 0) SendSnapshots();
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
            foreach (Barricade b in Barricades.All.Where(b => b.GoneTick > start && near.Intersects(b.Rect)))
                replay.Blocks.Add(new ReplayBlock(b.Rect, b.Kind == Item.Barrel, Math.Clamp(b.ReadyTick - start, 0, 255), Math.Clamp(b.GoneTick - start, 0, 255)));
            if (damage.Weapon is { BlastRadius: > 0 } blast) (replay.BlastAt, replay.BlastRadius) = (damage.Position, blast.BlastRadius);
            Send(victim.PeerId, Message.Replay, replay.Write);
            ReplaysSent++;
        }

        /// <summary>Cuenta a cada jugador las balas que acaban de entrar en su vista.</summary>
        private void RevealBullets()
        {
            foreach (int peer in Listeners)
            {
                if (Eyes(peer) is not { Count: > 0 } eyes) continue;
                Player viewer = eyes[0];
                _projectiles.Reveal(peer, at => AnySees(eyes, at, VisibilityMap.PeekMargin, 0), (shooter, tick, pellet, position, angle, weapon, age, rewind) =>
                    Send(peer, Message.Shot, w =>
                    {
                        w.Write(shooter);
                        w.Write(tick);
                        w.Write(position.X);
                        w.Write(position.Y);
                        w.Write(angle);
                        w.Write((byte)(Array.IndexOf(viewer.Weapons.Weapons, weapon) | pellet << 4));
                        w.Write((ushort)age);
                        w.Write((byte)rewind);
                    }));
                foreach (var (position, weapon) in _projectiles.UnseenShots(peer).ToList())
                    if (weapon.Silent) Stats.SilentUntold++; // ni siquiera que ha habido un disparo
                    else if (position.DistanceTo(viewer.Position) < SoundSystem.ShotRange)
                        SendNoise(peer, position, ShotNoiseCell, (byte)Array.IndexOf(viewer.Weapons.Weapons, weapon));
            }
        }

        private void UseItem(Player player, Item item)
        {
            if (ItemInfo.IsSolid(item)) PlaceBarricade(player, item);
            else
            {
                player.Pockets = player.Pockets.Spend(item);
                Decoy decoy = item == Item.Decoy ? Decoys.Throw(player, Tick) : null;
                Alarm alarm = item == Item.Alarm ? Alarms.Place(player.PeerId, Decoys.Landing(player, item), Tick) : null;
                foreach (int peer in Listeners.Where(peer => IsSide(peer, player.PeerId)).ToList())
                {
                    if (decoy != null) TellDecoy(peer, decoy);
                    if (alarm != null) TellAlarm(peer, alarm);
                }
            }
        }

        private void PlaceBarricade(Player player, Item item)
        {
            (Rect2 rect, bool fits) = Barricades.Plan(player, _players.GetChildren().OfType<Player>(), item);
            if (!fits) return;
            player.Pockets = player.Pockets.Spend(item);
            Barricade built = Barricades.Build(rect, Tick, item);
            TellBarricade(player.PeerId, built);
            MakeNoise(built, BuildNoise);
        }

        /// <summary>Servidor: daño a lo que haya parado una bala, si era una barricada.</summary>
        public void DamageBarricade(GodotObject collider, int amount, int attacker) => Tell(Barricades.Damage(collider, amount, Tick, attacker));

        /// <summary>Servidor: una explosión también rompe barricadas y hace estallar otros bidones.</summary>
        public void DamageBarricadesAround(Vector2 at, WeaponData weapon, int attacker)
        {
            foreach (Barricade b in Barricades.All.Where(b => !b.Broken && Tick >= b.ReadyTick).ToList())
                if (Blast.Damage(weapon, at.DistanceTo(at.Clamp(b.Rect.Position, b.Rect.End))) is > 0 and var damage) Tell(Barricades.Damage(b, damage, Tick, attacker));
        }

        private void Tell(Barricade hit)
        {
            if (hit == null) return;
            foreach (int peer in hit.KnownBy.ToList()) if (_queues.ContainsKey(peer)) TellBarricade(peer, hit);
            if (hit.Broken && hit.Kind == Item.Barricade) MakeNoise(hit, BreakNoise);
        }

        /// <summary>Cada uno sabe de una barricada cuando la ve: conocerlas todas delataría a los rivales.</summary>
        /// <param name="all">Todas ahora, o solo las que tocan: mirar unas pocas por tick basta, porque se avisa antes de que asomen.</param>
        private void RevealBarricades(bool all = false)
        {
            Barricades.Forget(Tick);
            foreach (int peer in Listeners)
            {
                List<Player> eyes = Eyes(peer);
                foreach (Barricade b in Barricades.All)
                    if ((all || (Tick + b.Id) % 4 == 0) && !b.KnownBy.Contains(peer) && !b.Broken && b.Outline().Any(p => AnySees(eyes, p, VisibilityMap.PeekMargin, 0)))
                        TellBarricade(peer, b);
            }
        }

        /// <summary>El dueño y los suyos saben siempre lo que hace su alarma; los demás, si la ven o la oyen.</summary>
        private void SendAlarms()
        {
            foreach (Alarm a in Alarms.Step(Tick, _players.GetChildren().OfType<Player>(), IsRival))
                foreach (int peer in Listeners)
                {
                    if (Viewer(peer) is not { } viewer) continue;
                    if (IsSide(peer, a.Owner) && _bots.TryGetValue(peer, out BotControls bot)) bot.Hear(a.Position);
                    if (IsSide(peer, a.Owner) || a.KnownBy.Contains(peer)) TellAlarm(peer, a);
                    else if (viewer.Position.DistanceTo(a.Position) < SoundSystem.OtherRange) SendNoise(peer, a.Position, StepNoiseCell, AlarmNoise);
                }
            foreach (int peer in Listeners)
                if (Eyes(peer) is { Count: > 0 } eyes)
                    foreach (Alarm a in Alarms.All)
                        if (!a.KnownBy.Contains(peer) && AnySees(eyes, a.Position, 0, 8)) TellAlarm(peer, a);
        }

        private void TellAlarm(int peer, Alarm a)
        {
            a.KnownBy.Add(peer);
            if (peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.Alarm, w =>
            {
                w.Write((ushort)a.Id);
                w.Write((short)a.Position.X);
                w.Write((short)a.Position.Y);
                w.Write(a.PlacedTick);
                w.Write(a.RangTick);
                w.Write(IsSide(peer, a.Owner));
            });
        }

        /// <summary>Servidor: la ve quien la tenga delante; los demás la oyen.</summary>
        public void SendExplosion(Vector2 at, float radius)
        {
            foreach (int peer in Listeners)
            {
                if (Eyes(peer) is not { Count: > 0 } eyes) continue;
                if (AnySees(eyes, at, VisibilityMap.PeekMargin, radius / 2))
                    Send(peer, Message.Explosion, w =>
                    {
                        w.Write((short)at.X);
                        w.Write((short)at.Y);
                        w.Write((short)radius);
                    });
                else if (eyes[0].Position.DistanceTo(at) < SoundSystem.BlastRange) SendNoise(peer, at, StepNoiseCell, ExplosionNoise);
            }
            if (Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer) ExplosionShown?.Invoke(at, radius);
        }

        /// <summary>
        /// Quien ve un señuelo sabe que lo es. Los demás solo reciben ruidos, con las mismas
        /// condiciones y el mismo mensaje que los de un jugador al que no ven.
        /// </summary>
        private void SendDecoys()
        {
            Decoys.Forget(Tick);
            foreach (int peer in Listeners)
                if (Eyes(peer) is { Count: > 0 } eyes)
                    foreach (Decoy d in Decoys.All)
                        if (!d.KnownBy.Contains(peer) && AnySees(eyes, d.Position, 0, 12)) TellDecoy(peer, d);

            foreach (var (decoy, position, shot) in Decoys.Noises(Tick))
                foreach (int peer in Listeners)
                {
                    if (Viewer(peer) is not { } viewer || viewer.Position.DistanceTo(position) >= (shot ? SoundSystem.ShotRange : SoundSystem.StepRange)) continue;
                    if (!decoy.KnownBy.Contains(peer) && AnyCanSee(Eyes(peer), position)) continue;
                    SendNoise(peer, position, shot ? ShotNoiseCell : StepNoiseCell, shot ? (byte)decoy.Weapon : StepNoise);
                }
        }

        private void TellDecoy(int peer, Decoy d)
        {
            d.KnownBy.Add(peer);
            if (peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.Decoy, w =>
            {
                w.Write((ushort)d.Id);
                w.Write((short)d.Position.X);
                w.Write((short)d.Position.Y);
                w.Write(d.StartTick);
            });
        }

        private void TellBarricade(int peer, Barricade b)
        {
            b.KnownBy.Add(peer);
            if (peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.Barricade, w =>
            {
                w.Write((ushort)b.Id);
                w.Write((short)b.Rect.Position.X);
                w.Write((short)b.Rect.Position.Y);
                w.Write((byte)((int)b.Kind << 1 | (b.Rect.Size.Y > b.Rect.Size.X ? 1 : 0)));
                w.Write(b.ReadyTick);
                w.Write(b.GoneTick);
                w.Write((byte)b.Health);
            });
        }

        /// <summary>A quien la ve se lo cuenta la propia barricada; los demás, si están cerca, lo oyen.</summary>
        private void MakeNoise(Barricade b, byte what)
        {
            RevealBarricades(all: true);
            Vector2 center = b.Rect.GetCenter();
            foreach (int peer in Listeners)
                if (!b.KnownBy.Contains(peer) && Viewer(peer) is { } viewer && viewer.Position.DistanceTo(center) < SoundSystem.OtherRange)
                    SendNoise(peer, center, StepNoiseCell, what);
        }

        private void ReceiveBarricade(BinaryReader r)
        {
            int id = r.ReadUInt16();
            var position = new Vector2(r.ReadInt16(), r.ReadInt16());
            byte shape = r.ReadByte();
            var kind = (Item)(shape >> 1);
            Vector2 size = kind == Item.Barrel ? new Vector2(BarricadeRules.BarrelSize, BarricadeRules.BarrelSize)
                : (shape & 1) != 0 ? new Vector2(BarricadeRules.Thickness, BarricadeRules.Length) : new Vector2(BarricadeRules.Length, BarricadeRules.Thickness);
            int ready = r.ReadInt32(), gone = r.ReadInt32(), health = r.ReadByte();
            // Un aviso retrasado de la ronda anterior crearía una que el servidor ya no tiene.
            if (ready - BarricadeSystem.BuildTicks < _gameState.RoundStart) return;
            bool isNew = Barricades.All.All(b => b.Id != id);
            Barricade b = Barricades.Set(id, new Rect2(position, size), ready, gone, health, kind);
            // Las que se descubren ya montadas no suenan.
            if (isNew && Tick < ready + 5) BarricadeChanged?.Invoke(b.Rect.GetCenter(), "build");
            if (b.Broken && kind == Item.Barricade) BarricadeChanged?.Invoke(b.Rect.GetCenter(), "break");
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
                    if (!AnyCanSee(Eyes(peer), player.Position)) SendNoise(peer, player.Position, StepNoiseCell, StepNoise);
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
                    if (Viewer(peer) is { } viewer && viewer.Position.DistanceTo(enemy.Position) < SoundSystem.StepRange && !AnyCanSee(Eyes(peer), enemy.Position))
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

        /// <summary>El impacto lo saben quienes ya veían la bala, y la víctima.</summary>
        private void SendHit(ProjectileSystem.HitEvent hit)
        {
            Stats.AddHit(hit.SeenAt.DistanceTo(hit.Target.Position), !Visibility.CanSee(hit.From, hit.Target.Position, 0, ProjectileSystem.PlayerRadius));
            foreach (int peer in Listeners)
            {
                if (!hit.KnownBy.ContainsKey(peer) && (hit.Target as Player)?.PeerId != peer) continue;
                // La misma bala que se le contó. Si es silenciada y no llegó a verla, un 0: su tick diría de cuán lejos viene.
                (int shotTick, int pellet) = hit.KnownBy.TryGetValue(peer, out var known) ? known : hit.Weapon.Silent ? default : (hit.ShotTick, hit.Pellet);
                // A quien lo recibe se le dice de dónde viene, aunque no viera al tirador.
                bool victim = (hit.Target as Player)?.PeerId == peer;
                Vector2 back = hit.From - hit.Position;
                if (victim && _bots.TryGetValue(peer, out BotControls bot)) bot.Hear(hit.Position + back.Normalized() * 300);
                Send(peer, Message.Hit, w =>
                {
                    w.Write(hit.Shooter);
                    w.Write(shotTick);
                    w.Write((byte)pellet);
                    w.Write(hit.Position.X);
                    w.Write(hit.Position.Y);
                    w.Write(victim);
                    if (victim) w.Write(back.Angle());
                });
            }
        }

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
            if (data.Length == 0 || (Message)reader.ReadByte() != Message.Commands) return;
            if (!PlayerCommand.TryReadAll(reader, _readBuffer)) return;

            if (!_queues.TryGetValue(from, out CommandQueue queue)) _queues[from] = queue = new CommandQueue();
            queue.Receive(_readBuffer, Tick);
        }

        /// <summary>Lo que cambia hasta dónde se ve y llega por otro lado: la carta, las puertas, el evento y quién lleva la luz.</summary>
        private uint Rules => (uint)(_gameState.Card & 255 | (_gameState.Doors & 255) << 8 | (_gameState.Event & 15) << 16 | (_gameState.EventHolder & 4095) << 20);

        private void SendSnapshots()
        {
            // Los muertos no se envían: quien no aparece en el snapshot no se dibuja.
            var players = _players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion()).ToList();
            // Los compañeros ven lo mismo: se calcula una vez por bando.
            var packets = new Dictionary<int, List<byte[]>>();

            foreach (var (peer, queue) in _queues)
            {
                using var stream = new MemoryStream();
                using var w = new BinaryWriter(stream);
                w.Write((byte)Message.Players);
                w.Write(Tick);
                w.Write((short)Math.Clamp(queue.NewestTick - Tick, short.MinValue, short.MaxValue));
                List<Player> eyes = Eyes(peer);
                Player viewer = eyes.FirstOrDefault();
                w.Write(viewer?.PeerId ?? 0);
                w.Write(Rules);
                var seen = players.Where(p => eyes.Contains(p) || AnyCanSee(eyes, p.Position)).ToList();
                w.Write((byte)seen.Count);
                foreach (Player p in seen)
                {
                    w.Write(p.PeerId);
                    w.Write(p.Position.X);
                    w.Write(p.Position.Y);
                    w.Write(p.Rotation);
                    w.Write((byte)(p.Weapons.Index | (p.Invulnerable ? InvulnerableFlag : 0) | (p.Weapons.Reloading ? ReloadingFlag : 0) | (p != viewer && eyes.Contains(p) ? MateFlag : 0)));
                }
                _link.Send(peer, stream.ToArray(), reliable: false);
                if (Tick % EnemySendInterval != 0) continue;
                int side = viewer is { Team: > 0 } ? viewer.Team : -peer;
                if (!packets.TryGetValue(side, out List<byte[]> enemies)) packets[side] = enemies = WriteEnemies(eyes);
                foreach (byte[] packet in enemies) _link.Send(peer, packet, reliable: false);
            }
        }

        /// <summary>Si alguien ve a un jugador ahí, o está a punto de verlo.</summary>
        private bool CanSee(Player viewer, Vector2 target) => CanSee(viewer.Position, viewer.Rotation, SightRange(viewer), target);
        private bool CanSee(Vector2 eyes, float facing, float range, Vector2 target) => Sees(eyes, facing, range, target,
            VisibilityMap.PeekMargin, ProjectileSystem.PlayerRadius + VisibilityMap.PeekMargin);

        /// <summary>Ni paredes de por medio ni a la espalda. En un mapa sin paredes no hay niebla.</summary>
        private bool Sees(Vector2 eyes, float facing, float range, Vector2 target, float viewerMargin, float targetMargin) =>
            !Visibility.HasWalls || Gaze.Reaches(eyes, facing, target, range) && Visibility.CanSee(eyes, target, viewerMargin, targetMargin);

        private List<byte[]> WriteEnemies(List<Player> eyes)
        {
            var packets = new List<byte[]>();
            foreach (Enemy[] chunk in _enemies.GetChildren().OfType<Enemy>().Where(e => !e.IsQueuedForDeletion() && AnyCanSee(eyes, Rounded(e.Position))).Chunk(EnemiesPerPacket))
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
                        if (me != null) NoiseHeard?.Invoke(place, what switch { StepNoise => "step", BuildNoise => "build", BreakNoise => "break", ExplosionNoise => "explosion", AlarmNoise => "alarm", GroanNoise => "groan", _ => me.Weapons.Weapons[what].Sound });
                        break;
                    case Message.Barricade: ReceiveBarricade(reader); break;
                    case Message.Decoy:
                        int id = reader.ReadUInt16();
                        var fallen = new Vector2(reader.ReadInt16(), reader.ReadInt16());
                        int start = reader.ReadInt32();
                        if (start - DecoySystem.LandTicks >= _gameState.RoundStart) Decoys.Set(id, fallen, start);
                        break;
                    case Message.Replay: ReplayReceived?.Invoke(Replay.Read(reader)); break;
                    case Message.Alarm:
                        int alarmId = reader.ReadUInt16();
                        var where = new Vector2(reader.ReadInt16(), reader.ReadInt16());
                        int placed = reader.ReadInt32(), rang = reader.ReadInt32(), owner = reader.ReadBoolean() ? Multiplayer.GetUniqueId() : 0;
                        if (placed < _gameState.RoundStart) break;
                        Alarm alarm = Alarms.Set(alarmId, owner, where, placed, rang);
                        if (alarm.Rang) AlarmRang?.Invoke(alarm);
                        break;
                    case Message.Explosion:
                        ExplosionShown?.Invoke(new Vector2(reader.ReadInt16(), reader.ReadInt16()), reader.ReadInt16());
                        break;
                    case Message.Hit:
                        int shooter = reader.ReadInt32(), shotTick = reader.ReadInt32(), pellet = reader.ReadByte();
                        var hitAt = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        bool wounded = reader.ReadBoolean();
                        _projectiles.ConfirmHit(shooter, shotTick, pellet, hitAt, Multiplayer.GetUniqueId(), wounded);
                        if (!wounded) break;
                        _projectiles.Incoming(shooter, shotTick, pellet, hit: true);
                        Wounded?.Invoke(reader.ReadSingle());
                        break;
                }
            }

            PlaceRemotes(me);
            if (me != null) me.Controller.RivalsAt = RivalsSeenAt;
            for (int steps = ClockSteps(); steps > 0; steps--) Step(me);
            if (Playing) _projectiles.ClientStep(Multiplayer.GetUniqueId(), Tick, _predictor.PositionAt);
            (Stats.Shots, Stats.SeenHits, Stats.ConfirmedHits, Stats.UnseenHits) = _projectiles.HitStats(Tick);
            (Stats.IncomingHits, Stats.IncomingCrossed, Stats.IncomingUntouched) = _projectiles.IncomingStats(Tick);
        }

        private void ReceivePlayers(BinaryReader r, Player me)
        {
            int tick = r.ReadInt32();
            if (tick <= _latestSnapshot) return; // desordenado: ya hay uno más nuevo
            _latestSnapshot = tick;
            _margin = r.ReadInt16();
            ViewedId = r.ReadInt32();
            bool sameCard = r.ReadUInt32() == Rules;
            Stats.Snapshots++;

            var received = new Dictionary<int, Vector2>();
            // Por los ojos de quién ha decidido el servidor: los de a quien sigo y los de los compañeros.
            var eyes = new List<(Vector2 Position, float Facing, float Range)>();
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                var position = new Vector2(r.ReadSingle(), r.ReadSingle());
                received[id] = position;
                float rotation = r.ReadSingle();
                byte state = r.ReadByte();
                if (id == ViewedId || (state & MateFlag) != 0) eyes.Add((position, rotation, SightRange(FindPlayer(id))));
                int weapon = state & 15;
                Player player = FindPlayer(id);
                if (player != null && (state & InvulnerableFlag) != 0 != player.Invulnerable) player.Invulnerable = !player.Invulnerable;
                if (id == Multiplayer.GetUniqueId())
                {
                    if (me != null) Reconcile(me, tick, position); // su arma la elige él: no se corrige
                    continue;
                }
                player?.Weapons.Select(weapon);
                if (player != null) player.Visuals.RemoteReloading = (state & ReloadingFlag) != 0;
                History(_remotePlayers, id).Record(tick, position, rotation);
            }
            if (Playing) Silence.Snapshot(tick, received.Keys);
            (_eyes, _eyesTick) = (eyes, Playing && sameCard && eyes.Count > 0 ? tick : -1);
            RecordHidden(tick, received, eyes, sameCard);
        }

        /// <summary>Quien no viene en el snapshot está oculto. Comprueba de paso que el servidor no enseña de más.</summary>
        private void RecordHidden(int tick, Dictionary<int, Vector2> received, List<(Vector2 Position, float Facing, float Range)> eyes, bool sameCard)
        {
            int me = Multiplayer.GetUniqueId();
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                if (player.PeerId == me || received.ContainsKey(player.PeerId)) continue;
                History(_remotePlayers, player.PeerId).RecordHidden(tick);
                if (player.IsAlive) Stats.HiddenRivals++;
            }
            // Con las barricadas de ese tick, que es con las que decidió el servidor.
            Barricades.SetTick(tick);
            // En el sorteo el mapa ya es otro y las posiciones que llegan son las de la partida anterior.
            // Ni se puede juzgar con las reglas de otra ronda: la carta llega por separado.
            if (Playing && sameCard && received.ContainsKey(ViewedId))
            {
                int leaks = received.Count(r => !eyes.Any(e => e.Position == r.Value || CanSee(e.Position, e.Facing, e.Range, r.Value)));
                if (leaks > 0) GD.Print($"FUGA tick={tick} ronda={_gameState.RoundStart} estado={_gameState.CurrentState} partida={_gameState.Setup} ojos={string.Join(" ", eyes)} otros={string.Join(" ", received.Values)}");
                Stats.Leaks += leaks;
            }
            Barricades.SetTick(Tick);
        }

        private void Reconcile(Player me, int tick, Vector2 position)
        {
            float rotation = me.Rotation;
            Vector2 before = me.Position;
            float error = _predictor.Reconcile(tick, position, Tick, (from, command) =>
            {
                me.Position = from;
                Barricades.SetTick(command.Tick);
                if (Playing && me.IsAlive) me.Controller.Move(command);
                return me.Position;
            }, out Vector2 corrected);
            Barricades.SetTick(Tick);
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
            int shooter = r.ReadInt32(), tick = r.ReadInt32();
            var position = new Vector2(r.ReadSingle(), r.ReadSingle());
            float angle = r.ReadSingle();
            int weapon = r.ReadByte(), age = r.ReadUInt16(), rewind = r.ReadByte();
            // Un enemigo no lleva armas: su disparo está en la lista de cualquiera.
            if ((FindPlayer(shooter) ?? (ProjectileSystem.IsEnemy(shooter) ? FindPlayer(Multiplayer.GetUniqueId()) : null)) is { } player)
                _projectiles.Fire(shooter, tick, position, angle, player.Weapons.Weapons[weapon & 15], rewind: rewind, age: age, pellet: weapon >> 4);
            if (FindPlayer(shooter) is { } seen) Silence.Shot(seen.Weapons.Weapons[weapon & 15], shooter, tick, age);
        }

        /// <summary>Cliente: olvida lo de la partida anterior.</summary>
        public void ResetForMatch()
        {
            _projectiles.Clear();
            Barricades.ForgetBefore(_gameState.RoundStart);
            Decoys.Clear();
            Alarms.Clear();
            FindPlayer(Multiplayer.GetUniqueId())?.Weapons.Reset();
        }

        private List<(Vector2 Position, float Facing, float Range)> _eyes = new();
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
                if (judge && !_eyes.Any(e => CanSee(e.Position, e.Facing, e.Range, position)))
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
                player.Visible = found && player.IsAlive && (view == null || watching.Contains(player) || watching.Any(w => Visibility.CanSee(w.Position, player.Position, 0, ProjectileSystem.PlayerRadius)));
                // Quien está oculto se queda donde se le vio por última vez: que no se choque con él.
                player.Solid = found && player.IsAlive;
                if (player.Visible && !wasVisible) player.ResetPhysicsInterpolation();
            }
            Forget(_remotePlayers, alive);

            foreach (Enemy enemy in _enemies.GetChildren().OfType<Enemy>())
            {
                bool wasVisible = enemy.Visible;
                enemy.Visible = Place(enemy, _remoteEnemies.Follow(enemy.NetId, enemy.Radius), _renderTick - EnemyExtraDelay, countStats: false)
                    && (view == null || watching.Any(w => Visibility.CanSee(w.Position, enemy.Position, 0, enemy.Radius)));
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
            Barricades.SetTick(Tick);
            var command = new PlayerCommand { Tick = Tick, ViewTick = _renderTick, Weapon = me?.Weapons.Index ?? 0 };
            Vector2 position = default;
            if (me != null)
            {
                bool acts = Playing && me.IsAlive;
                if (acts) command = me.Input.Read(Tick, _renderTick);
                me.Weapons.Track(command);
                if (acts && me.Controller.Simulate(command))
                    for (int i = 0; i < me.Weapons.Current.Pellets; i++)
                        _projectiles.Fire(me.PeerId, Tick, me.Position, me.Weapons.SpreadAngle(command, me.PeerId, i), me.Weapons.Current, rewind: 0, own: true, pellet: i);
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
