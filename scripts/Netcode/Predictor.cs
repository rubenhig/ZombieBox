using Godot;
using System;
using System.Collections.Generic;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Predicción del jugador local: recuerda qué comando aplicó y dónde acabó en cada tick,
    /// y corrige cuando el servidor dice otra cosa. No depende de la red ni de la escena.
    /// </summary>
    public class Predictor
    {
        public const float ErrorThreshold = 0.5f;
        private const int History = 256;

        private readonly CircularBuffer<PlayerCommand> _commands = new(History);
        private readonly CircularBuffer<Vector2> _positions = new(History);

        public void Record(PlayerCommand command, Vector2 position)
        {
            _commands.Add((uint)command.Tick, command);
            _positions.Add((uint)command.Tick, position);
        }

        /// <summary>Dónde acabé en un tick, o null si ya no se recuerda.</summary>
        public Vector2? PositionAt(int tick) => tick >= 0 && _positions.TryGet((uint)tick, out Vector2 position) ? position : null;

        /// <summary>Los últimos comandos, del más nuevo al más antiguo, para repetirlos en el envío.</summary>
        public List<PlayerCommand> Latest(int newestTick, int count)
        {
            var result = new List<PlayerCommand>(count);
            for (int t = newestTick; t >= 0 && result.Count < count && _commands.TryGet((uint)t, out var c); t--)
                result.Add(c);
            return result;
        }

        /// <summary>
        /// Compara la posición del servidor con la que se predijo para ese mismo tick.
        /// Si no coinciden, parte de la del servidor y repite los comandos posteriores.
        /// </summary>
        /// <param name="move">Coloca al jugador en una posición, aplica un comando y devuelve dónde acaba.</param>
        /// <returns>El error, o 0 si la predicción era correcta.</returns>
        public float Reconcile(int serverTick, Vector2 serverPosition, int currentTick,
            Func<Vector2, PlayerCommand, Vector2> move, out Vector2 corrected)
        {
            corrected = serverPosition;
            if (!_positions.TryGet((uint)serverTick, out Vector2 predicted)) return 0;

            float error = predicted.DistanceTo(serverPosition);
            if (error <= ErrorThreshold) return 0;

            _positions.Add((uint)serverTick, serverPosition);
            PlayerCommand last = default;
            for (int t = serverTick + 1; t <= currentTick; t++)
            {
                // Al ajustar el reloj puede faltar un tick; el servidor repite el anterior.
                if (_commands.TryGet((uint)t, out var c)) last = c;
                else if (last.Tick > 0) (last.ViewTick, last.Tick, last.Dash) = (last.ViewTick + t - last.Tick, t, false);
                corrected = move(corrected, last);
                _positions.Add((uint)t, corrected);
            }
            return error;
        }
    }
}
