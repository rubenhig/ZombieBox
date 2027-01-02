using System;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Mantiene justo el colchón que necesita una conexión: ni tanto que añada retraso, ni tan
    /// poco que falten datos. Mira el peor momento reciente, no la media: con buena red el
    /// colchón se queda en lo mínimo y con mala crece solo.
    /// </summary>
    public class Cushion
    {
        /// <summary>Un ajuste tarda un viaje de ida y vuelta en notarse; hasta entonces no se juzga.</summary>
        private const int SettleTicks = 30;
        /// <summary>Cuánto tiene que sobrar colchón para recortarlo.</summary>
        private const int CalmTicks = 180;

        private readonly int _min, _max;
        private int _lowest = int.MaxValue, _ticks, _owed;

        /// <param name="min">Si alguna vez queda menos que esto, crece.</param>
        /// <param name="max">Si el peor momento deja más que esto, se recorta.</param>
        public Cushion(int min, int max) => (_min, _max) = (min, max);

        /// <summary>Se llama cada tick con lo que queda. Devuelve cuánto cambiarlo: 1, 0 o -1.</summary>
        public int Update(int left)
        {
            if (++_ticks <= SettleTicks) return 0;
            // Lo que sobraba de más ya se sabe: se recorta seguido, sin esperar otra vez a que haya calma.
            if (_owed > 0)
            {
                _owed--;
                Reset(settled: false);
                return -1;
            }
            _lowest = Math.Min(_lowest, left);
            int change = _lowest < _min ? 1 : _ticks < SettleTicks + CalmTicks ? 0 : _lowest > _max ? -1 : 0;
            if (change < 0) _owed = _lowest - _max - 1;
            if (change != 0 || _ticks >= SettleTicks + CalmTicks) Reset(settled: change == 0);
            return change;
        }

        /// <summary>Tras un salto de reloj, lo medido antes no sirve.</summary>
        public void Restart()
        {
            _owed = 0;
            Reset(settled: false);
        }

        private void Reset(bool settled) => (_lowest, _ticks) = (int.MaxValue, settled ? SettleTicks : 0);
    }
}
