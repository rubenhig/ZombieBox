using Godot;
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
        /// <summary>Unos ojos que se mueven más que esto en un tick no han andado: han reaparecido en otro sitio.</summary>
        private const float Jump = 32;

        private readonly CircularBuffer<(HashSet<int> Players, List<(int Player, Vector2 At)> Eyes)> _shown = new(128);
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

        /// <summary>
        /// Juzga los disparos de hace un rato: quien dispara tiene que venir en el snapshot de ese tick. El servidor
        /// cuenta los disparos antes de mover las balas y envía el snapshot después, así que si en medio cayó él, o
        /// alguien por cuyos ojos se veía, o reapareció en otro sitio, o se rompió la cámara que lo enseñaba, no se puede
        /// saber. Tampoco si se perdió un snapshot.
        /// </summary>
        /// <param name="players">Quiénes vienen en él.</param>
        /// <param name="eyes">Por qué ojos se ve: a quien se sigue, los compañeros y las cámaras (jugador 0).</param>
        public void Snapshot(int tick, IEnumerable<int> players, IEnumerable<(int Player, Vector2 At)> eyes, Func<int, bool> alive)
        {
            _shown.Add((uint)tick, (players.ToHashSet(), eyes.ToList()));
            while (_pending.TryPeek(out var shot) && shot.Tick < tick - SettleTicks)
            {
                _pending.Dequeue();
                if (!alive(shot.Shooter) || !_shown.TryGet((uint)shot.Tick, out var then) || !_shown.TryGet((uint)shot.Tick - 1, out var before)) continue;
                if (before.Eyes.All(e => then.Eyes.Any(n => n.Player == e.Player && n.At.DistanceTo(e.At) < Jump)) && !then.Players.Contains(shot.Shooter))
                    Leaked?.Invoke($"llega el disparo de {shot.Shooter}, a quien no veo, en el tick {shot.Tick}");
            }
        }
    }
}
