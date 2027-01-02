using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Las marcas por la red. El cliente dice dónde ha tocado o qué mensaje ha elegido; qué hay ahí lo decide
    /// el servidor con lo que ese jugador ve, y solo lo cuenta a los suyos.
    /// </summary>
    public partial class NetcodeSystem
    {
        /// <summary>Una marca de mi equipo, o mía.</summary>
        public event Action<TeamMark> MarkShown;
        /// <summary>Servidor: lo que se puede señalar en este modo y el tamaño del mapa.</summary>
        public Func<Player, IEnumerable<MarkSpot>> MarkSpots { get; set; } = _ => Array.Empty<MarkSpot>();
        public Func<Rect2?> MapBounds { get; set; } = () => null;
        /// <summary>Servidor: marcas aceptadas y rechazadas, para las pruebas.</summary>
        public int MarksPlaced { get; private set; }
        public int MarksRefused { get; private set; }

        private readonly Dictionary<int, MarkLimit> _markLimits = new();

        /// <summary>El jugador de esta pantalla quiere marcar.</summary>
        /// <param name="seenTick">Tick en que veía a los demás al pulsar. Si no se dice, el de ahora.</param>
        public void AskMark(MarkKind kind, Vector2 at, int? seenTick = null)
        {
            int seen = seenTick ?? SeenTick;
            if (_isServer)
            {
                // Las teclas se leen antes de mover a nadie: lo que hay en pantalla es el tick anterior.
                PlaceMark(Multiplayer.GetUniqueId(), kind, at, Math.Min(seen, Tick - 1));
                return;
            }
            Send(1, Message.Mark, w =>
            {
                w.Write((byte)kind);
                w.Write(at.X);
                w.Write(at.Y);
                w.Write(seen);
            });
        }

        private void ReceiveMarkRequest(int from, byte[] data)
        {
            if (data.Length != 1 + 1 + 4 + 4 + 4) return;
            using var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
            PlaceMark(from, (MarkKind)r.ReadByte(), new Vector2(r.ReadSingle(), r.ReadSingle()), r.ReadInt32());
        }

        private void PlaceMark(int id, MarkKind kind, Vector2 at, int viewTick)
        {
            if (!Playing || FindPlayer(id) is not { } author || author.IsQueuedForDeletion() || !MarkRules.CanMark(author)) return;
            if (!MarkRules.CanAsk(kind) || !MarkRules.IsInside(at, MapBounds())) { MarksRefused++; return; }
            if (!_markLimits.TryGetValue(id, out MarkLimit limit)) _markLimits[id] = limit = new MarkLimit();
            if (!limit.Take(Tick)) { MarksRefused++; return; }

            string what = "";
            if (kind == MarkKind.Here) (kind, at, what) = MarkRules.Pointed(at, RivalsOnScreen(id, viewTick), MarkSpots(author).Concat(OwnGadgets(id)));
            MarksPlaced++;
            var mark = new TeamMark(id, kind, at.Round(), Tick, what);
            foreach (int peer in Listeners)
            {
                if (!IsSide(peer, id)) continue;
                if (_bots.TryGetValue(peer, out BotControls bot) && peer != id) bot.Called(mark);
                Send(peer, Message.Mark, w =>
                {
                    w.Write(mark.Author);
                    w.Write((byte)mark.Kind);
                    w.Write((short)mark.Position.X);
                    w.Write((short)mark.Position.Y);
                    w.Write(mark.Born);
                    w.Write(mark.What);
                });
            }
            // Quien juega en el propio servidor no recibe paquetes.
            int me = Multiplayer.GetUniqueId();
            if (!_queues.ContainsKey(me) && FindPlayer(me) != null && IsSide(me, id)) MarkShown?.Invoke(mark);
        }

        /// <summary>
        /// Los rivales que tenía en pantalla en ese tick, por sus ojos, los de un compañero o una cámara del
        /// equipo, y dónde. Cuentan solo los que ya se le habían enviado y veía de verdad: no los que están a
        /// punto de asomar. Si estaba cegado entonces o lo está ahora, solo los que tuviera al lado.
        /// </summary>
        private List<(Vector2 Position, float Radius)> RivalsOnScreen(int id, int viewTick)
        {
            int tick = MarkRules.Rewound(viewTick, Tick);
            List<Player> watchers = Watchers(id);
            if (watchers.Count == 0) return new();
            Eyes mine = EyesOf(id, watchers[0]);
            mine = mine with { Blind = mine.Blind || Sight.Blind.IsBlind(id, tick) };
            // Quien corre pegado a una esquina se esconde un instante suelto: cuenta también si se le veía justo antes.
            return SeenAt(tick).Concat(SeenAt(tick - MarkRules.GlimpseTicks)).ToList();

            List<(Vector2 Position, float Radius)> SeenAt(int tick)
            {
                // Por sus compañeros veía en su pantalla lo que miraban entonces, aunque alguno haya caído desde que pulsó.
                IEnumerable<Eyes> mates = _players.GetChildren().OfType<Player>().Where(p => p.PeerId != id && !p.IsQueuedForDeletion() && watchers[0].IsMate(p))
                    .Select(p => TrackOf(p, tick) is { } then ? new Eyes(then.Position, then.Rotation, SightRange(p), Blind: Sight.Blind.IsBlind(p.PeerId, tick)) : (Eyes?)null).OfType<Eyes>();
                List<Eyes> eyes = MarkRules.EyesFor(mine, mates, Cameras.Field.Of(id, tick).Select(c => c.Eyes));
                bool Knew(int rival) => !_sent.TryGetValue(id, out var sent) || sent.TryGet((uint)Math.Max(0, tick), out var seen) && seen.Contains(rival);
                return _projectiles.BodiesAt(id, tick, Knew).Where(b => MarkRules.Sees(Sight, tick, eyes, b.Position, b.Radius)).ToList();
            }
        }

        private IEnumerable<MarkSpot> OwnGadgets(int id) => Gadgets.Smokes.Where(s => s.Owner == id && Tick >= s.PopTick)
            .Select(s => new MarkSpot(s.Position, s.RadiusAt(Tick) / 2, MarkKind.Gadget, GadgetInfo.Title(Gadget.Smoke)))
            .Concat(Cameras.Field.All.Where(c => c.Owner == id && Tick >= c.OnTick && !c.IsOver(Tick)).Select(c => new MarkSpot(c.Position, CameraReach, MarkKind.Gadget, GadgetInfo.Title(Gadget.Camera))));
        private const float CameraReach = 40;

        private void ReceiveMark(BinaryReader r, Player me)
        {
            var mark = new TeamMark(r.ReadInt32(), (MarkKind)r.ReadByte(), new Vector2(r.ReadInt16(), r.ReadInt16()), r.ReadInt32(), r.ReadString());
            if (me != null && FindPlayer(mark.Author) is { } author && author != me && !me.IsMate(author))
            {
                Stats.Leaks++;
                GD.Print($"FUGA de marca de un rival: {mark}");
            }
            // Una retrasada de la ronda anterior ya no dice nada.
            if (mark.Born < _gameState.RoundStart) return;
            if (me?.Input.Controls is BotControls bot && mark.Author != me.PeerId) bot.Called(mark);
            MarkShown?.Invoke(mark);
        }
    }
}
