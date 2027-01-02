using System;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Servidor: con cuánto retraso ve un jugador a los demás. Lo declara él en cada orden, y con eso se
    /// rebobinan sus balas, sus choques y sus lanzamientos: un programa modificado elegiría en cada disparo
    /// contra qué posición pasada se comprueba. Aquí se deja en lo creíble: dentro de lo que sale de lo que el
    /// servidor mide de esa conexión, y sin cambiar de golpe. Una por conexión, una llamada por tick.
    /// Las cifras están medidas con tools/netcode-bench.sh (docs/decisions.md, D1).
    /// </summary>
    public class ViewDelay
    {
        /// <summary>
        /// Lo mínimo entre que sale un estado y se aplica una orden decidida al verlo, además del viaje y de lo
        /// que la orden llegó de sobra. Medido, nunca baja de 3.
        /// </summary>
        public const int Nearest = 1;
        /// <summary>
        /// Lo máximo: el colchón de estados y las esperas. Medido, casi siempre de 4 a 10; hasta 13 mientras se
        /// recorta lo que sobra tras un tirón, y entonces el viaje medido también ha subido.
        /// </summary>
        public const int Widest = 12;
        /// <summary>Un cliente limpio cambia de tick en tick, como mucho dos veces seguidas (sus dos colchones) cada 31 ticks.</summary>
        private const int StepEvery = 15, StepsSaved = 2;
        /// <summary>
        /// Un salto (el arranque, un tirón) vale cuando lo declarado lleva este rato quieto. Con lo que tarda en
        /// llegarle lo que ve (4 ticks o más), suma más de lo que se rebobina: no se elige sabiendo ya dónde estaba el rival.
        /// </summary>
        public const int HoldTicks = 20;
        private const int SpareTicks = 60, TripSeconds = 8;

        // El viaje que mide ENet sube mucho con un tirón y tarda segundos en bajar: el suelo sale del más corto
        // de los últimos segundos (al principio, cero) y el techo, del más largo.
        private readonly double[] _trips = new double[TripSeconds];
        private readonly int[] _spares = new int[SpareTicks];
        private int _calls, _spareCount, _steps = StepsSaved, _sinceStep, _anchor, _held;
        private bool _started;

        /// <summary>El retraso que se da por bueno.</summary>
        public int Accepted { get; private set; }
        public int Low { get; private set; }
        public int High { get; private set; }

        /// <summary>Entre qué retrasos cabe lo que se ha medido.</summary>
        /// <param name="spare">Con cuántos ticks de sobra llegan sus órdenes, en el peor momento reciente.</param>
        public static (int Low, int High) Bounds(double shortestTripMs, double longestTripMs, int spare, int ticksPerSecond = 60) =>
            ((int)Math.Floor(shortestTripMs * ticksPerSecond / 1000) + spare + Nearest, (int)Math.Ceiling(longestTripMs * ticksPerSecond / 1000) + spare + Widest);

        /// <param name="claimed">El retraso que declara la orden de este tick.</param>
        /// <param name="spare">Con cuántos ticks de sobra llegó (CommandQueue.Spare), o null si no ha llegado.</param>
        /// <param name="roundTripMs">El viaje de ida y vuelta que mide la conexión.</param>
        public int Update(int claimed, int? spare, double roundTripMs, int ticksPerSecond = 60)
        {
            if (_calls++ % ticksPerSecond == 0) _trips[_calls / ticksPerSecond % TripSeconds] = roundTripMs;
            if (spare is { } s) _spares[_spareCount++ % SpareTicks] = s;
            int worst = _spareCount == 0 ? 0 : int.MaxValue;
            for (int i = 0; i < Math.Min(_spareCount, SpareTicks); i++) worst = Math.Min(worst, _spares[i]);
            double shortest = double.MaxValue, longest = 0;
            foreach (double trip in _trips) (shortest, longest) = (Math.Min(shortest, trip), Math.Max(longest, trip));
            (Low, High) = Bounds(shortest, longest, worst, ticksPerSecond);

            int wanted = Math.Clamp(claimed, Low, High);
            if (_steps < StepsSaved && ++_sinceStep >= StepEvery) (_steps, _sinceStep) = (_steps + 1, 0);
            if (!_started || Math.Abs(wanted - _anchor) > 1) (_anchor, _held) = (wanted, 0);
            else _held++;

            if (!_started) (Accepted, _started) = (wanted, true);
            else if (wanted != Accepted)
            {
                if (_held >= HoldTicks) (Accepted, _held) = (wanted, 0);
                else
                {
                    int step = Math.Clamp(wanted - Accepted, -_steps, _steps);
                    (Accepted, _steps) = (Accepted + step, _steps - Math.Abs(step));
                }
            }
            // Los límites mandan: si se mueven, lo aceptado va con ellos.
            return Accepted = Math.Clamp(Accepted, Low, High);
        }
    }
}
