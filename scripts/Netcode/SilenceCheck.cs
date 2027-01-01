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

        /// <summary>Disparos de alguien a la vista, y balas que han entrado en la vista sin decir de dónde salieron.</summary>
        public int Seen { get; private set; }
        public int Passing { get; private set; }
        /// <summary>Ha llegado algo que no debía.</summary>
        public event Action<string> Leaked;

        public void Noise(WeaponData weapon)
        {
            if (weapon.Silent) Leaked?.Invoke("se oye");
        }

        public void Shot(WeaponData weapon, int shooter, int tick, int age)
        {
            if (!weapon.Silent) return;
            if (age == ProjectileSystem.HiddenAge) Passing++;
            else if (age > 0) Leaked?.Invoke($"dice que lleva {age} ticks volando");
            else
            {
                Seen++;
                _pending.Enqueue((shooter, tick));
            }
        }

        /// <param name="players">Quiénes venían en él. Si el tirador no está, no se le veía y el sitio del disparo no debió llegar.</param>
        public void Snapshot(int tick, IEnumerable<int> players)
        {
            _shown.Add((uint)tick, players.ToHashSet());
            while (_pending.TryPeek(out var shot) && shot.Tick < tick - SettleTicks)
            {
                _pending.Dequeue();
                // También el tick anterior: pudo morir en el mismo en que disparó. Si alguno se perdió, no se puede juzgar.
                if (_shown.TryGet((uint)shot.Tick, out var then) && _shown.TryGet((uint)shot.Tick - 1, out var before) && !then.Contains(shot.Shooter) && !before.Contains(shot.Shooter))
                    Leaked?.Invoke($"llega el disparo de {shot.Shooter}, a quien no veo, en el tick {shot.Tick}");
            }
        }
    }
}
