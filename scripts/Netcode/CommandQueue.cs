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

        private readonly Dictionary<int, (PlayerCommand Command, int Spare)> _pending = new();
        private PlayerCommand _last;

        /// <summary>
        /// Con cuántos ticks de sobra llegó la última orden aplicada, contando desde la última vez que cambió. Lo
        /// mide el servidor: no pudo decidirla viendo nada posterior a ese momento.
        /// </summary>
        public int Spare { get; private set; }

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
            if (command.Tick <= serverTick) return;
            // Las copias repetidas son iguales y no cuentan. Si cambia, cuenta desde ahora: quien la corrigiera al
            // final habría elegido tarde pareciendo que llegó pronto.
            if (!_pending.TryGetValue(command.Tick, out var known) || !known.Command.Matches(command))
                _pending[command.Tick] = (command, command.Tick - serverTick - 1);
        }

        /// <summary>
        /// Comando del tick indicado. Si no ha llegado, sigue moviéndose igual, pero sin
        /// disparar ni lanzar nada.
        /// </summary>
        public PlayerCommand Take(int tick)
        {
            if (_pending.Remove(tick, out var arrived))
            {
                (_last, Spare) = arrived;
                Applied++;
                return arrived.Command;
            }

            if (NewestTick >= 0) Missing++;
            _last.ViewTick += tick - _last.Tick;
            _last.Tick = tick;
            _last.Fire = false;
            _last.Use = Use.Nothing;
            return _last;
        }
    }
}
