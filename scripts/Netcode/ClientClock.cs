using System;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Reloj del cliente. Va por delante del servidor lo justo para que sus comandos lleguen a
    /// tiempo: salta o repite algún tick y, si se ha ido lejos, corrige de golpe.
    /// </summary>
    public class ClientClock
    {
        private const int StartMargin = 3, JumpMargin = 8;
        private readonly Cushion _cushion = new(0, 1);

        public int Tick { get; set; }
        public int Adjusts { get; private set; }
        public int Jumps { get; private set; }

        /// <summary>Cuántos ticks avanzar en este frame. Lo normal es uno.</summary>
        /// <param name="margin">Con cuántos ticks de antelación llegó al servidor el último comando.</param>
        public int Steps(int margin)
        {
            int change = _cushion.Update(margin);
            if (change == 0) return 1;
            Adjusts++;
            if (Math.Abs(margin - StartMargin) <= JumpMargin) return 1 + change;

            Tick = Math.Max(0, Tick + StartMargin - margin);
            Jumps++;
            _cushion.Restart();
            return 1;
        }
    }
}
