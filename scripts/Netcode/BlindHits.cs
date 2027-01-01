using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Servidor: avisos pendientes a quien ha dado a alguien que no ve. Uno por disparo, sin decir con qué
    /// perdigones, y cuando la bala ya habría acabado su recorrido: lo que tarda en dar diría a qué distancia está.
    /// </summary>
    public class BlindHits
    {
        private readonly Dictionary<(int Peer, int ShotTick), int> _due = new();

        public void Add(int peer, int shotTick, int lifetimeTicks) => _due[(peer, shotTick)] = shotTick + lifetimeTicks;

        /// <summary>Los que toca enviar ya, que se olvidan.</summary>
        public List<(int Peer, int ShotTick)> Due(int tick)
        {
            List<(int Peer, int ShotTick)> due = _due.Where(d => d.Value <= tick).Select(d => d.Key).ToList();
            foreach (var key in due) _due.Remove(key);
            return due;
        }

        /// <summary>Todos los que quedan, que se olvidan. Al acabar la partida ya no hay a quién esconder.</summary>
        public List<(int Peer, int ShotTick)> Rest() => Due(int.MaxValue);
        public void Clear() => _due.Clear();
    }
}
