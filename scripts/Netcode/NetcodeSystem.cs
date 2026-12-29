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
        /// <summary>Ticks de retraso con los que se dibuja a los demás, para tener entre qué interpolar.</summary>
        public const int InterpolationDelay = 4;
        // Los enemigos se envían con menos frecuencia, así que necesitan más margen.
        private const int EnemySendInterval = 3;
        private const int EnemyExtraDelay = 4;
        private const int EnemiesPerPacket = 150;
        private const float EnemyPositionScale = 4f; // cuartos de píxel en 16 bits
        // Margen con el que deben llegar los comandos al servidor.
        private const int MinMargin = 2, MaxMargin = 5, JumpMargin = 8;
        private const int ClockAdjustInterval = 30;

        private enum Message : byte { Commands = 1, Players = 2, Enemies = 3 }

        private Node _players, _enemies;
        private GameStateManager _gameState;
        private NetLink _link;
        private bool _isServer;

        /// <summary>Servidor: tick actual. Cliente: tick que está prediciendo, por delante del servidor.</summary>
        public int Tick { get; private set; }
        public NetStats Stats { get; private set; } = new();
        private bool Playing => _gameState.CurrentState == GameState.Playing;

        // Servidor
        private readonly Dictionary<int, CommandQueue> _queues = new();
        private readonly List<PlayerCommand> _readBuffer = new();

        // Cliente
        private readonly Predictor _predictor = new();
        private readonly Dictionary<int, RemoteHistory> _remotePlayers = new(), _remoteEnemies = new();
        private int _latestSnapshot = -1, _renderTick = -1, _margin, _framesSinceAdjust;
        private long _bytesInStart, _bytesOutStart;

        public void Configure(Node players, Node enemies, GameStateManager gameState)
        {
            (_players, _enemies, _gameState) = (players, enemies, gameState);
        }

        public override void _Ready()
        {
            ProcessPhysicsPriority = 100;
            _isServer = NetworkUtils.IsServer();
            _link = new NetLink((SceneMultiplayer)Multiplayer);
            Multiplayer.PeerDisconnected += OnPeerDisconnected;
        }

        public override void _ExitTree()
        {
            Multiplayer.PeerDisconnected -= OnPeerDisconnected;
            _link.Close();
        }

        private void OnPeerDisconnected(long id) => _queues.Remove((int)id);

        public void ResetStats()
        {
            Stats = new NetStats();
            (_bytesInStart, _bytesOutStart) = (_link.BytesReceived, _link.BytesSent);
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_isServer) ServerTick();
            else ClientTick();
            _link.Flush(delta);

            Stats.Seconds += delta;
            Stats.BytesIn = _link.BytesReceived - _bytesInStart;
            Stats.BytesOut = _link.BytesSent - _bytesOutStart;
        }

        private Player FindPlayer(int id) => _players.GetNodeOrNull<Player>(id.ToString());

        // ---------------------------------------------------------------- Servidor

        private void ServerTick()
        {
            while (_link.TryReceive(out int from, out byte[] data)) ReceiveCommands(from, data);

            Tick++;
            if (Playing)
            {
                foreach (Player player in _players.GetChildren().OfType<Player>())
                {
                    if (!int.TryParse(player.Name, out int id) || player.IsQueuedForDeletion()) continue;
                    PlayerCommand command;
                    bool received = true;
                    if (id == Multiplayer.GetUniqueId()) command = player.Input.Read(Tick, Tick);
                    else if (_queues.TryGetValue(id, out CommandQueue queue)) command = queue.Take(Tick, out received);
                    else continue;
                    player.Controller.Simulate(command, received);
                }
            }

            if (_queues.Count > 0) SendSnapshots();
        }

        private void ReceiveCommands(int from, byte[] data)
        {
            // El remitente lo pone la conexión, no el mensaje: nadie puede actuar por otro.
            using var reader = new BinaryReader(new MemoryStream(data));
            if (data.Length == 0 || (Message)reader.ReadByte() != Message.Commands) return;
            if (!PlayerCommand.TryReadAll(reader, _readBuffer)) return;

            if (!_queues.TryGetValue(from, out CommandQueue queue)) _queues[from] = queue = new CommandQueue();
            foreach (PlayerCommand command in _readBuffer) queue.Add(command, Tick);
        }

        private void SendSnapshots()
        {
            var players = _players.GetChildren().OfType<Player>().Where(p => !p.IsQueuedForDeletion()).ToList();
            List<byte[]> enemies = Tick % EnemySendInterval == 0 ? WriteEnemies() : null;

            foreach (var (peer, queue) in _queues)
            {
                using var stream = new MemoryStream();
                using var w = new BinaryWriter(stream);
                w.Write((byte)Message.Players);
                w.Write(Tick);
                w.Write((short)Math.Clamp(queue.NewestTick - Tick, short.MinValue, short.MaxValue));
                w.Write((byte)players.Count);
                foreach (Player p in players)
                {
                    w.Write(int.Parse(p.Name));
                    w.Write(p.Position.X);
                    w.Write(p.Position.Y);
                    w.Write(p.Rotation);
                }
                _link.Send(peer, stream.ToArray(), reliable: false);
                if (enemies != null) foreach (byte[] packet in enemies) _link.Send(peer, packet, reliable: false);
            }
        }

        private List<byte[]> WriteEnemies()
        {
            var packets = new List<byte[]>();
            foreach (Enemy[] chunk in _enemies.GetChildren().OfType<Enemy>().Where(e => !e.IsQueuedForDeletion()).Chunk(EnemiesPerPacket))
            {
                using var stream = new MemoryStream();
                using var w = new BinaryWriter(stream);
                w.Write((byte)Message.Enemies);
                w.Write(Tick);
                w.Write((byte)chunk.Length);
                foreach (Enemy e in chunk)
                {
                    w.Write((ushort)e.NetId);
                    w.Write((short)Mathf.Clamp(e.Position.X * EnemyPositionScale, short.MinValue, short.MaxValue));
                    w.Write((short)Mathf.Clamp(e.Position.Y * EnemyPositionScale, short.MinValue, short.MaxValue));
                    w.Write((byte)Mathf.PosMod(Mathf.RoundToInt(e.Rotation / Mathf.Tau * 256f), 256));
                }
                packets.Add(stream.ToArray());
            }
            return packets;
        }

        // ---------------------------------------------------------------- Cliente

        private void ClientTick()
        {
            if (Multiplayer.MultiplayerPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;

            Player me = FindPlayer(Multiplayer.GetUniqueId());
            while (_link.TryReceive(out _, out byte[] data))
            {
                using var reader = new BinaryReader(new MemoryStream(data));
                switch ((Message)reader.ReadByte())
                {
                    case Message.Players: ReceivePlayers(reader, me); break;
                    case Message.Enemies: ReceiveEnemies(reader); break;
                }
            }

            PlaceRemotes();
            for (int steps = ClockSteps(); steps > 0; steps--) Step(me);
        }

        private void ReceivePlayers(BinaryReader r, Player me)
        {
            int tick = r.ReadInt32();
            if (tick <= _latestSnapshot) return; // desordenado: ya hay uno más nuevo
            _latestSnapshot = tick;
            _margin = r.ReadInt16();
            Stats.Snapshots++;

            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                var position = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rotation = r.ReadSingle();
                if (id == Multiplayer.GetUniqueId())
                {
                    if (me != null) Reconcile(me, tick, position);
                }
                else History(_remotePlayers, id).Record(tick, position, rotation);
            }
        }

        private void Reconcile(Player me, int tick, Vector2 position)
        {
            float rotation = me.Rotation;
            float error = _predictor.Reconcile(tick, position, Tick, (from, command) =>
            {
                me.Position = from;
                if (Playing && me.IsAlive) me.Controller.Move(command);
                return me.Position;
            }, out Vector2 corrected);
            if (error == 0) return;

            me.Position = corrected;
            me.Rotation = rotation;
            if (error > RemoteHistory.TeleportDistance) me.ResetPhysicsInterpolation(); // reaparición
            else Stats.AddCorrection(error);
        }

        private void ReceiveEnemies(BinaryReader r)
        {
            int tick = r.ReadInt32();
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadUInt16();
                var position = new Vector2(r.ReadInt16(), r.ReadInt16()) / EnemyPositionScale;
                History(_remoteEnemies, id).Record(tick, position, r.ReadByte() / 256f * Mathf.Tau);
            }
        }

        private static RemoteHistory History(Dictionary<int, RemoteHistory> all, int id)
        {
            if (!all.TryGetValue(id, out RemoteHistory history)) all[id] = history = new RemoteHistory();
            return history;
        }

        private void PlaceRemotes()
        {
            if (_latestSnapshot < 0) return;

            // Avanza un tick por frame y corrige poco a poco, para que no se note.
            int target = _latestSnapshot - InterpolationDelay;
            if (_renderTick < 0 || Math.Abs(target - _renderTick) > 20) _renderTick = target;
            else if (Engine.GetPhysicsFrames() % ClockAdjustInterval == 0) _renderTick += 1 + Math.Sign(target - _renderTick);
            else _renderTick++;

            var alive = new HashSet<int>();
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                if (!int.TryParse(player.Name, out int id) || id == Multiplayer.GetUniqueId()) continue;
                alive.Add(id);
                Place(player, History(_remotePlayers, id), _renderTick, countStats: true);
            }
            Forget(_remotePlayers, alive);

            alive.Clear();
            foreach (Enemy enemy in _enemies.GetChildren().OfType<Enemy>())
            {
                alive.Add(enemy.NetId);
                Place(enemy, History(_remoteEnemies, enemy.NetId), _renderTick - EnemyExtraDelay, countStats: false);
            }
            Forget(_remoteEnemies, alive);
        }

        private void Place(CharacterBody2D body, RemoteHistory history, int tick, bool countStats)
        {
            bool found = history.Sample(tick, out Vector2 position, out float rotation);
            if (countStats)
            {
                Stats.RemoteFrames++;
                if (!found) Stats.RemoteStarved++;
            }
            if (!found) return; // sin datos: se queda donde estaba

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
                if (countStats) Stats.RemoteStepMax = Math.Max(Stats.RemoteStepMax, step.Length());
                body.Velocity = step * Engine.PhysicsTicksPerSecond; // solo para animar
            }
        }

        private static void Forget(Dictionary<int, RemoteHistory> all, HashSet<int> alive)
        {
            if (all.Count <= alive.Count) return;
            foreach (int id in all.Keys.Where(id => !alive.Contains(id)).ToList()) all.Remove(id);
        }

        /// <summary>
        /// Cuántos ticks avanza el cliente en este frame. Lo normal es uno; se salta o repite
        /// alguno para que sus comandos lleguen al servidor con el margen justo.
        /// </summary>
        private int ClockSteps()
        {
            Stats.Margin = _margin;
            Stats.Lead = Tick - _latestSnapshot;
            if (_latestSnapshot < 0) return 1;

            // El efecto de un ajuste tarda un viaje de ida y vuelta en verse.
            if (++_framesSinceAdjust < ClockAdjustInterval) return 1;
            if (_margin >= MinMargin && _margin <= MaxMargin) return 1;

            _framesSinceAdjust = 0;
            int target = (MinMargin + MaxMargin + 1) / 2;
            if (Math.Abs(_margin - target) > JumpMargin)
            {
                Tick = Math.Max(0, Tick + target - _margin);
                Stats.ClockJumps++;
                return 1;
            }

            Stats.ClockAdjusts++;
            return _margin < MinMargin ? 2 : 0;
        }

        private void Step(Player me)
        {
            Tick++;
            var command = new PlayerCommand { Tick = Tick, ViewTick = _renderTick };
            Vector2 position = default;
            if (me != null)
            {
                if (Playing && me.IsAlive)
                {
                    command = me.Input.Read(Tick, _renderTick);
                    me.Controller.Move(command);
                }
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
