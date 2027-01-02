using System.IO;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Apuntar en la red. En qué ticks se apunta lo dicen los comandos; a su dueño se le confirma en cada estado, y
    /// quien lo ve sabe solo si apunta ahora, para la postura.
    /// </summary>
    public partial class NetcodeSystem
    {
        private void WriteAim(BinaryWriter w, Player p, bool own)
        {
            if (own) w.Write(p.Weapons.Aim.Bits(Tick));
            else w.Write(p.Standing && p.Weapons.Aim.IsOn(Tick));
        }

        private static void ReadAim(BinaryReader r, int tick, Player p, bool own)
        {
            if (own)
            {
                ushort bits = r.ReadUInt16();
                p?.Weapons.Aim.Correct(tick, bits);
                return;
            }
            bool aims = r.ReadBoolean();
            if (p != null) p.Visuals.RemoteAiming = aims;
        }
    }
}
