using Godot;
using System;
using System.Collections.Generic;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Envía y recibe los mensajes propios. Puede simular mala red (--sim-rtt, --sim-jitter y
    /// --sim-loss), que afecta solo a estos mensajes y no a lo que replica Godot.
    /// </summary>
    public class NetLink
    {
        private struct Pending { public double Due; public int To; public byte[] Data; public bool Reliable; }

        private readonly SceneMultiplayer _multiplayer;
        // Los paquetes llegan fuera del frame de física. Se guardan y se procesan dentro del
        // tick, porque fuera de él MoveAndSlide usa el tiempo de render y avanza de menos.
        private readonly Queue<(int From, byte[] Data)> _inbox = new();
        private readonly List<Pending> _outbox = new();
        private readonly Random _rng = new();
        private double _clock, _lastReliableDue;

        public long BytesSent { get; private set; }
        public long BytesReceived { get; private set; }

        public NetLink(SceneMultiplayer multiplayer)
        {
            _multiplayer = multiplayer;
            _multiplayer.PeerPacket += OnPeerPacket;
        }

        public void Close() => _multiplayer.PeerPacket -= OnPeerPacket;

        private void OnPeerPacket(long from, byte[] data)
        {
            BytesReceived += data.Length;
            _inbox.Enqueue(((int)from, data));
        }

        public bool TryReceive(out int from, out byte[] data)
        {
            bool any = _inbox.TryDequeue(out var message);
            (from, data) = message;
            return any;
        }

        public void Send(int to, byte[] data, bool reliable)
        {
            BytesSent += data.Length;
            if (!reliable && _rng.NextDouble() < LaunchOptions.SimLoss) return;

            double due = _clock + LaunchOptions.SimRttMs / 2000 + (_rng.NextDouble() * 2 - 1) * LaunchOptions.SimJitterMs / 1000;
            // Los fiables conservan el orden, como en una red real.
            if (reliable) due = _lastReliableDue = Math.Max(due, _lastReliableDue);
            _outbox.Add(new Pending { Due = due, To = to, Data = data, Reliable = reliable });
        }

        /// <summary>Godot tarda en avisar de que alguien se va; enviarle algo mientras tanto da error.</summary>
        private bool IsConnected(int peer) =>
            Array.IndexOf(_multiplayer.GetPeers(), peer) >= 0
            && _multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet
            && enet.GetPeer(peer) is { } p && p.GetState() == ENetPacketPeer.PeerState.Connected;

        private readonly Dictionary<int, (double At, double Ms)> _roundTrips = new();
        public void Forget(int peer) => _roundTrips.Remove(peer);

        /// <summary>Lo que tarda en ir y volver un mensaje, medido por la conexión y no por lo que diga el otro. Se renueva cada segundo.</summary>
        public double RoundTripMs(int peer)
        {
            if (_roundTrips.TryGetValue(peer, out var known) && _clock - known.At < 1) return known.Ms;
            double ms = IsConnected(peer) ? ((ENetMultiplayerPeer)_multiplayer.MultiplayerPeer).GetPeer(peer).GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime) + LaunchOptions.SimRttMs : 0;
            _roundTrips[peer] = (_clock, ms);
            return ms;
        }

        /// <summary>Entrega lo que toca. Se llama una vez por tick, al final.</summary>
        public void Flush(double delta)
        {
            for (int i = 0; i < _outbox.Count;)
            {
                Pending p = _outbox[i];
                if (p.Due > _clock) { i++; continue; }
                _outbox.RemoveAt(i);
                if (!IsConnected(p.To)) continue;
                _multiplayer.SendBytes(p.Data, p.To,
                    p.Reliable ? MultiplayerPeer.TransferModeEnum.Reliable : MultiplayerPeer.TransferModeEnum.Unreliable, 0);
            }
            _clock += delta;
        }
    }
}
