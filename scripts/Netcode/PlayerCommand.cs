using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace ZombieBox.Netcode
{
    /// <summary>Lo que un jugador quiere hacer en un tick. Es lo único que el cliente envía.</summary>
    public struct PlayerCommand
    {
        public const int MaxPerPacket = 16;

        public int Tick;
        public Vector2 Move;
        public float Aim;
        /// <summary>Dispara en este tick. No es "gatillo pulsado": la cadencia ya está aplicada.</summary>
        public bool Fire;
        /// <summary>Está recargando. Se repite cada tick, para que perder un paquete no importe.</summary>
        public bool Reload;
        /// <summary>Objeto que coloca en este tick.</summary>
        public Item Use;
        public int Weapon;
        /// <summary>Tick de los rivales que el jugador tenía en pantalla.</summary>
        public int ViewTick;

        /// <summary>
        /// Redondea igual que el envío. El cliente debe simular con esto: si usara el valor
        /// original, su movimiento no coincidiría con el del servidor.
        /// </summary>
        public PlayerCommand Quantized()
        {
            var c = this;
            c.Move = new Vector2(Pack(Move.X) / 127f, Pack(Move.Y) / 127f);
            return c;
        }

        private static sbyte Pack(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);

        /// <summary>Escribe comandos de ticks consecutivos, del más nuevo al más antiguo.</summary>
        public static void WriteAll(BinaryWriter w, IReadOnlyList<PlayerCommand> newestFirst)
        {
            w.Write(newestFirst[0].Tick);
            w.Write((byte)newestFirst.Count);
            foreach (PlayerCommand c in newestFirst)
            {
                w.Write(Pack(c.Move.X));
                w.Write(Pack(c.Move.Y));
                w.Write(c.Aim);
                w.Write((byte)((c.Fire ? 1 : 0) | (c.Reload ? 2 : 0) | (int)c.Use << 2 | c.Weapon << 5));
                w.Write((byte)Math.Clamp(c.Tick - c.ViewTick, 0, 255));
            }
        }

        /// <summary>Lee lo que envía un cliente. No se fía: descarta el paquete entero si no es válido.</summary>
        public static bool TryReadAll(BinaryReader r, List<PlayerCommand> result)
        {
            result.Clear();
            try
            {
                int newest = r.ReadInt32();
                int count = r.ReadByte();
                if (count > MaxPerPacket || newest < 0) return false;
                for (int i = 0; i < count; i++)
                {
                    var c = new PlayerCommand { Tick = newest - i };
                    c.Move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f);
                    c.Aim = r.ReadSingle();
                    byte flags = r.ReadByte();
                    c.Fire = (flags & 1) != 0;
                    c.Reload = (flags & 2) != 0;
                    c.Use = (Item)(flags >> 2 & 7);
                    c.Weapon = flags >> 5;
                    c.ViewTick = c.Tick - r.ReadByte();
                    if (!float.IsFinite(c.Aim)) return false;
                    result.Add(c);
                }
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
        }
    }
}
