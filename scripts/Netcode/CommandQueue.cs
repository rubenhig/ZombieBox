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

        public int NewestTick { get; private set; } = -1;
        public int Applied { get; private set; }
        public int Missing { get; private set; }

        public void Add(PlayerCommand command, int serverTick)
        {
            if (command.Tick >= serverTick + MaxTicksAhead) return;
            NewestTick = Math.Max(NewestTick, command.Tick);
            if (command.Tick > serverTick) _pending[command.Tick] = command;
        }

        /// <summary>
        /// Comando del tick indicado. Si no ha llegado, sigue moviéndose igual, pero sin
        /// disparar ni colocar nada.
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
            _last.Use = Item.None;
            return _last;
        }
    }
}
