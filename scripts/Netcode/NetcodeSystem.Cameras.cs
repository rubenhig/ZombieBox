using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Qué sabe cada uno de las cámaras. Los suyos ven por ellas, así que van con los ojos del snapshot. A un
    /// rival se le cuenta solo la que ve, y nunca de quién es ni cuándo se acaba.
    /// </summary>
    public partial class NetcodeSystem
    {
        public CameraSystem Cameras { get; set; }
        /// <summary>Servidor: si la cámara de alguien sigue encendida.</summary>
        public Func<Player, bool> KeepsCamera { get; set; } = _ => true;
        /// <summary>Lo que se recuerda que una cámara ayudó a alguien a encontrar a otro.</summary>
        private const int SpiedTicks = 150;
        private readonly Dictionary<(int Watcher, int Target), (int Tick, int Owner)> _spied = new();

        /// <summary>Las cámaras encendidas por las que ve esta conexión: las de a quien sigue y las de sus compañeros. Cegado, ninguna.</summary>
        private IEnumerable<SpyCamera> CamerasOf(List<Player> watchers) =>
            watchers.Count == 0 || Cameras.Field.All.Count == 0 || IsBlind(watchers[0]) ? Enumerable.Empty<SpyCamera>() : Cameras.Field.Of(watchers[0].PeerId, Tick);

        private bool KnowsByCamera(List<Player> watchers, Vector2 target, float body)
        {
            foreach (SpyCamera c in CamerasOf(watchers)) if (Sight.Knows(Tick, c.Eyes, target, body)) return true;
            return false;
        }

        /// <summary>Servidor: si hace nada una cámara le enseñó a alguien a quien él no veía.</summary>
        public bool WasSpied(Player watcher, Player target) => SpyFor(watcher, target) != 0;
        /// <summary>Servidor: de quién era esa cámara, o 0.</summary>
        public int SpyFor(Player watcher, Player target) => _spied.TryGetValue((watcher.PeerId, target.PeerId), out var spied) && Tick - spied.Tick <= SpiedTicks ? spied.Owner : 0;

        public void ClearCameras()
        {
            Cameras.Clear();
            _spied.Clear();
            _claims.Clear();
        }

        private void ShootCameras(int shooter, Vector2 from, Vector2 to)
        {
            if (Cameras.Field.All.Count > 0) Cameras.Broken(Cameras.Field.Shoot(shooter, from, to, Tick));
        }

        /// <summary>Justo antes del snapshot y con las mismas posiciones, para que el cliente pueda comprobarlo.</summary>
        private void ServerCameras()
        {
            CameraField field = Cameras.Field;
            if (field.All.Count == 0) return;
            foreach (SpyCamera c in field.All.ToList()) if (!c.IsOver(Tick) && (FindPlayer(c.Owner) is not { } owner || !KeepsCamera(owner))) field.EndOf(c.Owner, Tick);
            Spy();
            foreach (int peer in Listeners) if (Watchers(peer) is { Count: > 0 } watchers) TellCameras(peer, watchers);
            // Una apagada espera a que pase por allí quien cree que sigue puesta.
            field.Remove(c => c.IsOver(Tick) && !c.Told.Any(t => t.Value.EndTick == int.MaxValue && _queues.ContainsKey(t.Key)));
        }

        /// <summary>Apunta a quién descubren, para explicarlo al caer.</summary>
        private void Spy()
        {
            if (Tick % 6 != 0) return;
            List<Player> alive = _players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion()).ToList();
            foreach (Player watcher in alive)
                foreach (Player target in alive)
                    if (watcher != target && !watcher.IsMate(target) && Cameras.SeenBy(watcher, Tick, target.Position, ProjectileSystem.PlayerRadius) is { } camera
                        && Sight.Clarity(Tick, EyesOf(watcher.PeerId, watcher), target.Position, ProjectileSystem.PlayerRadius) == 0) _spied[(watcher.PeerId, target.PeerId)] = (Tick, camera.Owner);
        }

        private void TellCameras(int peer, List<Player> watchers)
        {
            Player viewer = watchers[0];
            bool blind = IsBlind(viewer);
            foreach (SpyCamera c in Cameras.Field.All)
            {
                bool told = c.Told.TryGetValue(peer, out CameraNews last), over = c.IsOver(Tick), flying = Tick < c.OnTick;
                Vector2 from = c.From;
                int start = c.StartTick, on = c.OnTick;
                CameraNews news;
                if (Cameras.Field.IsSide(viewer.PeerId, c, Tick))
                {
                    // Cegado, lo de sus compañeros le llega después: diría dónde está quien la lanza.
                    if (blind && c.Owner != viewer.PeerId) continue;
                    news = CameraNews.ForSide(c);
                }
                else
                {
                    bool near = !over && viewer.Position.DistanceTo(c.Position) < SpyCamera.BeepRange && c.BeepsAt(Tick);
                    bool wasSide = told && last.Owner != 0;
                    if (told && !near && last == CameraNews.ForRival(c, Tick)) continue; // ya sabe todo lo que hay que saber
                    // En el aire solo se le cuenta a quien la ve salir de la mano: con un trozo del vuelo se
                    // calcularía dónde está escondido quien la lanza. Los demás la descubren ya puesta.
                    if (flying && !wasSide && Tick != c.OnTick - GadgetRules.FlightTicks) continue;
                    // Una cámara no se mueve: basta con mirar cada pocos ticks.
                    if (!flying && !near && !wasSide && (Tick + c.Id) % 4 != 0) continue;
                    Vector2 at = flying ? c.From : c.Position;
                    bool sees = Knows(peer, watchers, at, SpyCamera.Size);
                    if (near && !sees) SendNoise(peer, c.Position, StepNoiseCell, CameraNoise);
                    if (!sees && !wasSide) continue;
                    // Al empezar a mirar por otros ojos, lo que solo sabían los de antes se olvida.
                    news = sees ? CameraNews.ForRival(c, Tick) : CameraNews.Forget;
                    // Ni de dónde salió: allí estaba quien la lanzó.
                    (from, start, on) = flying ? (c.From, Tick, c.OnTick) : (c.Position, Tick, Tick);
                }
                if (told ? last == news : over) continue;
                c.Told[peer] = news;
                Send(peer, Message.Camera, w =>
                {
                    w.Write((ushort)c.Id);
                    w.Write(Tick);
                    w.Write((short)c.Position.X);
                    w.Write((short)c.Position.Y);
                    w.Write((short)from.X);
                    w.Write((short)from.Y);
                    w.Write(start);
                    w.Write(on);
                    w.Write(news.Owner);
                    w.Write(news.EndTick);
                    w.Write(news.BlindUntil);
                    w.Write(news.Broken);
                });
            }
        }

        /// <summary>Los ojos de las cámaras, detrás de los jugadores del snapshot.</summary>
        private void WriteCameraEyes(BinaryWriter w, List<Player> watchers)
        {
            List<SpyCamera> on = CamerasOf(watchers).ToList();
            w.Write((byte)on.Count);
            foreach (SpyCamera c in on)
            {
                w.Write((short)c.Position.X);
                w.Write((short)c.Position.Y);
            }
        }

        // ---------------------------------------------------------------- Cliente

        private static void ReadCameraEyes(BinaryReader r, List<Eyes> eyes)
        {
            for (int n = r.ReadByte(); n > 0; n--) eyes.Add(SpyCamera.EyesAt(new Vector2(r.ReadInt16(), r.ReadInt16())));
        }

        /// <summary>Los ojos de los últimos snapshots, y las cámaras rivales recibidas que faltan por comprobar con ellos.</summary>
        private readonly CircularBuffer<List<Eyes>> _eyesAt = new(128);
        private readonly List<(int Tick, Vector2 At)> _claims = new();
        /// <summary>Cámaras rivales recibidas y comprobadas.</summary>
        public int CamerasJudged { get; private set; }

        private void ReceiveCamera(BinaryReader r)
        {
            int id = r.ReadUInt16(), tick = r.ReadInt32();
            Vector2 position = new(r.ReadInt16(), r.ReadInt16()), from = new(r.ReadInt16(), r.ReadInt16());
            int start = r.ReadInt32(), on = r.ReadInt32();
            var news = new CameraNews(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
            // Un aviso retrasado de la ronda anterior dejaría una que el servidor ya no tiene.
            if (tick < _gameState.RoundStart) return;
            Cameras.Tell(new SpyCamera { Id = id, Position = position, From = from, StartTick = start, OnTick = on }, news);
            if (news.Owner != 0 && news.EndTick <= tick) Silence.CameraEnded(news.EndTick);
            if (news.Owner != 0 && news.Owner != Multiplayer.GetUniqueId()) _blindNews.Add((tick, Vector2.Inf, 0, "cámara")); // de un compañero, nada
            if (news.Owner == 0 && news != CameraNews.Forget) _claims.Add((tick, tick < on ? from : position));
        }

        /// <summary>Comprueba que cada cámara rival que llega la veía alguien de los míos en ese tick.</summary>
        private void JudgeCameras()
        {
            Cameras.Field.Remove(c => c.IsOver(_renderTick));
            foreach (var claim in _claims.ToList())
            {
                if (_eyesAt.TryGet((uint)claim.Tick, out List<Eyes> eyes))
                {
                    CamerasJudged++;
                    if (!eyes.Any(e => Sight.Knows(claim.Tick, e, claim.At, SpyCamera.Size)))
                    {
                        Stats.Leaks++;
                        GD.Print($"FUGA de cámara tick={claim.Tick} en={claim.At} ojos={string.Join(" ", eyes)}");
                    }
                }
                else if (_latestSnapshot - claim.Tick < 60) continue;
                _claims.Remove(claim);
            }
        }
    }
}
