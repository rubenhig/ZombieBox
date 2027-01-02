using Godot;
using System;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// El impulso en la red. Lo decide el servidor con sus ticks; a su dueño le dice en cada estado cuándo fue el último,
    /// por si se perdió el comando. A los demás no se les dice nada: quien lo ve lo nota en que va más deprisa (ver
    /// DashSystem) y quien no, lo oye.
    /// </summary>
    public partial class NetcodeSystem
    {
        /// <summary>Servidor: alguien empieza uno.</summary>
        public event Action<Player> Dashed;

        /// <summary>Servidor: si está en pleno impulso.</summary>
        private bool Dashes(Player p) => p.Standing && p.Dash.IsActive(Tick);

        private void SendDashes()
        {
            foreach (Player player in _players.GetChildren().OfType<Player>())
            {
                if (!player.IsAlive || player.Dash.Ago(Tick) != 0) continue;
                Stats.Dashes++;
                Dashed?.Invoke(player);
                foreach (int peer in Listeners)
                {
                    if (Viewer(peer) is not { } viewer || viewer == player || viewer.Position.DistanceTo(player.Position) >= GameSettings.Current.DashNoise) continue;
                    if (!KnowsBody(peer, Watchers(peer), player.Position)) SendNoise(peer, player.Position, StepNoiseCell, DashNoise);
                }
            }
        }

        private const int ActiveFlag = 0x8000;

        /// <summary>Cuánto hace del último y, solo mientras dura, hacia dónde.</summary>
        private void WriteDash(BinaryWriter w, Player p)
        {
            bool active = p.Dash.IsActive(Tick);
            w.Write((ushort)(p.Dash.Ago(Tick) | (active ? ActiveFlag : 0)));
            if (!active) return;
            Vector2 move = p.Dash.MoveAt(Tick);
            w.Write(PlayerCommand.Pack(move.X));
            w.Write(PlayerCommand.Pack(move.Y));
        }

        private static void ReadDash(BinaryReader r, int tick, Player me)
        {
            int ago = r.ReadUInt16();
            Vector2 move = (ago & ActiveFlag) != 0 ? new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f) : Vector2.Zero;
            me?.Dash.Correct(tick, ago & ~ActiveFlag, move);
        }

        /// <summary>Cliente: me han dado. Mide cuánto me había apartado ya en mi pantalla.</summary>
        private void CountWound(Player me, Vector2 at, Vector2? from)
        {
            if (me is { IsAlive: true }) Stats.AddWound(me.Position.DistanceTo(at), from is { } origin && !Sight.Walls.CanSee(origin, me.Position, 0, ProjectileSystem.PlayerRadius));
        }
    }
}
