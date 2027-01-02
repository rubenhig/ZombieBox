using System;
using System.IO;
using Godot;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Avisa a cada uno de que ha dado, aparte de con sus balas: a cuántos ha cegado, que le ha dado una explosión
    /// suya o que ha eliminado a un zombi. Solo dice con qué y a cuántos, nunca a quién ni dónde: puede que no los vea.
    /// </summary>
    public partial class NetcodeSystem
    {
        /// <summary>En la pantalla de quien ha dado: con qué y a cuántos.</summary>
        public event Action<HitKind, int> Struck;

        /// <summary>Servidor: se lo dice solo a él. A un bot no hace falta.</summary>
        public void TellStruck(int peer, HitKind kind, int count)
        {
            if (count <= 0) return;
            if (peer == Multiplayer.GetUniqueId()) Struck?.Invoke(kind, count); // juega en el propio servidor
            else if (_queues.ContainsKey(peer)) Send(peer, Message.Struck, w => WriteStruck(w, kind, count));
        }

        /// <summary>Todo lo que viaja.</summary>
        public static void WriteStruck(BinaryWriter w, HitKind kind, int count)
        {
            w.Write((byte)kind);
            w.Write((byte)Math.Min(count, 255));
        }

        private void ReceiveStruck(BinaryReader r) => Struck?.Invoke((HitKind)r.ReadByte(), r.ReadByte());

        /// <summary>
        /// Quien juega en el propio servidor, solo o con bots, no recibe mensajes: lo mismo que dirían se le enseña aquí.
        /// </summary>
        private void ShowHitHere(ProjectileSystem.HitEvent hit)
        {
            int me = Multiplayer.GetUniqueId();
            if (FindPlayer(me) == null) return;
            bool victim = (hit.Target as Player)?.PeerId == me, own = hit.Shooter == me;
            if (!victim && !KnowsBody(me, Watchers(me), hit.Target.Position))
            {
                if (own && hit.Weapon.BlastRadius == 0) _blindHits.Add(me, hit.ShotTick, hit.Weapon.LifetimeTicks);
                return;
            }
            _projectiles.ShowHit(hit, own);
            if (victim) Wounded?.Invoke((hit.From - hit.Position).Angle());
        }
    }
}
