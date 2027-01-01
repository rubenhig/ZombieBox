using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Cliente: comprueba que el servidor no cuenta de más sobre las armas silenciadas (ver D2). No cambia
    /// nada de la partida; es lo que miran las pruebas.
    /// </summary>
    public class SilenceCheck
    {
        /// <summary>Lo que se espera a que lleguen el disparo y el snapshot de su mismo tick, que van por separado.</summary>
        private const int SettleTicks = 30;

        private readonly CircularBuffer<HashSet<int>> _shown = new(128);
        private readonly Queue<(int Shooter, int Tick)> _pending = new();

        /// <summary>Balas de alguien a la vista, y las que han entrado en ella sin decir de quién son.</summary>
        public int Seen { get; private set; }
        public int Passing { get; private set; }
        /// <summary>Ha llegado algo que no debía.</summary>
        public event Action<string> Leaked;

        public void Noise(WeaponData weapon)
        {
            if (weapon.Silent) Leaked?.Invoke("se oye");
        }

        /// <param name="tick">En el que entra en mi vista. Si se dice quién dispara, él también tiene que estar en ella.</param>
        /// <param name="left">Ticks que dice que le quedan. Si no se sabe quién dispara, siempre los mismos: los de verdad dirían de cuán lejos viene.</param>
        public void Shot(WeaponData weapon, int shooter, int tick, int left)
        {
            if (!weapon.Silent) return;
            if (shooter == ProjectileSystem.Nobody)
            {
                Passing++;
                if (left != weapon.LifetimeTicks) Leaked?.Invoke($"dice que le quedan {left} ticks");
            }
            else
            {
                Seen++;
                _pending.Enqueue((shooter, tick));
            }
        }

        /// <param name="players">Quiénes venían en él. Si el tirador no está, no se le veía y no debió llegar que era suya.</param>
        /// <param name="alive">Si alguien sigue vivo. Quien asoma, dispara y cae en el mismo tick sí se veía, pero ya no viene en el snapshot.</param>
        public void Snapshot(int tick, IEnumerable<int> players, Func<int, bool> alive)
        {
            _shown.Add((uint)tick, players.ToHashSet());
            while (_pending.TryPeek(out var shot) && shot.Tick < tick - SettleTicks)
            {
                _pending.Dequeue();
                if (!alive(shot.Shooter)) continue;
                // También el tick anterior: pudo caer quien mira, que pasa a ver por los ojos de otro. Si alguno se perdió, no se puede juzgar.
                if (_shown.TryGet((uint)shot.Tick, out var then) && _shown.TryGet((uint)shot.Tick - 1, out var before) && !then.Contains(shot.Shooter) && !before.Contains(shot.Shooter))
                    Leaked?.Invoke($"llega el disparo de {shot.Shooter}, a quien no veo, en el tick {shot.Tick}");
            }
        }
    }
}
