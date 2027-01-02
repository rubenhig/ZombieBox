using System;
using System.Collections.Generic;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Comandos recibidos de un jugador, a la espera de su tick. Da exactamente uno por tick.
    /// </summary>
    public class CommandQueue
    {
        /// <summary>Más adelantados que esto se descartan: nadie puede llenar la memoria.</summary>
        public const int MaxTicksAhead = 120;

        private readonly Dictionary<int, PlayerCommand> _pending = new();
        private PlayerCommand _last;

        /// <summary>
        /// Tick del último paquete, aunque haya que descartarlo: con él ajusta el cliente su reloj. Si se
        /// callara lo que va demasiado adelantado, el cliente creería que va tarde y se adelantaría
        /// más, sin recuperarse nunca.
        /// </summary>
        public int NewestTick { get; private set; } = -1;
        /// <summary>Un paquete que llega algo desordenado no significa que el reloj haya retrocedido.</summary>
        private const int ReorderTicks = 6;
        public int Applied { get; private set; }
        public int Missing { get; private set; }

        /// <summary>Los comandos de un paquete, el más nuevo primero.</summary>
        public void Receive(IReadOnlyList<PlayerCommand> newestFirst, int serverTick)
        {
            if (newestFirst.Count == 0) return;
            int newest = newestFirst[0].Tick;
            if (newest > NewestTick || newest < NewestTick - ReorderTicks) NewestTick = newest;
            foreach (PlayerCommand command in newestFirst) Add(command, serverTick);
        }

        private void Add(PlayerCommand command, int serverTick)
        {
            if (command.Tick >= serverTick + MaxTicksAhead) return;
            if (command.Tick > serverTick) _pending[command.Tick] = command;
        }

        /// <summary>
        /// Comando del tick indicado. Si no ha llegado, sigue moviéndose igual, pero sin
        /// disparar, lanzar ni impulsarse.
        /// </summary>
        public PlayerCommand Take(int tick)
        {
            if (_pending.Remove(tick, out PlayerCommand command))
            {
                _last = command;
                Applied++;
                return command;
            }

            if (NewestTick >= 0) Missing++;
            _last.ViewTick += tick - _last.Tick;
            _last.Tick = tick;
            _last.Fire = false;
            _last.Use = Use.Nothing;
            _last.Dash = false;
            return _last;
        }
    }
}
