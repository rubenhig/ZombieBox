using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace ZombieBox.Netcode
{
    /// <summary>Lo que se usa en un tick: el aparato de uno de los dos huecos o lo que se tiene delante. Viaja en dos bits: no caben más.</summary>
    public enum Use : byte { Nothing, FirstGadget, SecondGadget, Interact }

    /// <summary>Lo que un jugador quiere hacer en un tick. Es lo único que el cliente envía.</summary>
    public struct PlayerCommand
    {
        public const int MaxPerPacket = 16;

        public int Tick;
        public Vector2 Move;
        public float Aim;
        /// <summary>Dispara en este tick. No es "gatillo pulsado": la cadencia ya está aplicada.</summary>
        public bool Fire;
        /// <summary>Está apuntando con el arma (ver Steadiness).</summary>
        public bool Aiming;
        /// <summary>Está recargando. Se repite cada tick, para que perder un paquete no importe.</summary>
        public bool Reload;
        /// <summary>Impulso. Se repite mientras dura, para que perder un paquete no importe: la espera la lleva el servidor.</summary>
        public bool Dash;
        public Use Use;
        /// <summary>A qué distancia lanza el aparato. La dirección es la de apuntar.</summary>
        public float Distance;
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
            c.Distance = PackDistance(Distance) * DistanceStep;
            return c;
        }

        /// <summary>El hueco del aparato que lanza, 1 o 2, o 0.</summary>
        public readonly int Slot => Use is Use.FirstGadget or Use.SecondGadget ? (int)Use : 0;

        /// <summary>
        /// El byte de las órdenes está lleno (disparar, recargar, usar y arma). Apuntar y el impulso van en lo que le sobra al
        /// del retraso, que nunca se usa más allá de 45 ticks (MaxTouchRewindTicks). Con los dos, también está lleno.
        /// </summary>
        private const int LongestDelay = 63, AimingFlag = 64, DashFlag = 128;
        private const float DistanceStep = 2;
        private static byte PackDistance(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp(v / DistanceStep, 0, 255));

        public static sbyte Pack(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);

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
                w.Write((byte)((c.Fire ? 1 : 0) | (c.Reload ? 2 : 0) | (int)c.Use << 2 | c.Weapon << 4));
                w.Write((byte)(Math.Clamp(c.Tick - c.ViewTick, 0, LongestDelay) | (c.Aiming ? AimingFlag : 0) | (c.Dash ? DashFlag : 0)));
                if (c.Slot > 0) w.Write(PackDistance(c.Distance));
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
                    c.Use = (Use)(flags >> 2 & 3);
                    c.Weapon = flags >> 4;
                    byte delay = r.ReadByte();
                    c.ViewTick = c.Tick - (delay & LongestDelay);
                    c.Aiming = (delay & AimingFlag) != 0;
                    c.Dash = (delay & DashFlag) != 0;
                    if (c.Slot > 0) c.Distance = r.ReadByte() * DistanceStep;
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
