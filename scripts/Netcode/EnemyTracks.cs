using Godot;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Dónde ha estado cada enemigo, según lo que se envía a los clientes. Lo llevan igual el servidor
    /// y los clientes, para que un jugador choque en los dos sitios con lo mismo y en el mismo orden.
    /// Por eso un enemigo muerto sigue contando en los ticks en que aún estaba.
    /// </summary>
    public class EnemyTracks
    {
        private const int KeepTicks = 60;

        private class Track { public RemoteHistory History = new(); public float Radius; public int Last; }
        private readonly SortedDictionary<int, Track> _all = new();

        public void Clear() => _all.Clear();

        public void Record(int id, int tick, Vector2 position, float rotation, float radius)
        {
            if (!_all.TryGetValue(id, out Track track)) _all[id] = track = new Track();
            track.History.Record(tick, position, rotation);
            if (radius > 0) track.Radius = radius;
            track.Last = Mathf.Max(track.Last, tick);
        }

        /// <summary>El recorrido de uno que se tiene delante. El tamaño no viaja con la posición.</summary>
        public RemoteHistory Follow(int id, float radius)
        {
            if (!_all.TryGetValue(id, out Track track)) return new RemoteHistory();
            track.Radius = radius;
            return track.History;
        }

        public bool Sample(int id, int tick, out Vector2 position, out float rotation)
        {
            (position, rotation) = (default, 0);
            return _all.TryGetValue(id, out Track track) && track.History.Sample(tick, out position, out rotation);
        }

        /// <summary>Los que estorban en un tick.</summary>
        public IEnumerable<(Vector2 Position, float Radius)> At(int tick)
        {
            foreach (Track track in _all.Values)
                if (track.Radius > 0 && track.History.Sample(tick, out Vector2 position, out _)) yield return (position, track.Radius);
        }

        /// <summary>Olvida a los que hace tiempo que no se ven ni existen.</summary>
        public void Forget(int now)
        {
            foreach (int id in _all.Where(t => t.Value.Last < now - KeepTicks).Select(t => t.Key).ToList()) _all.Remove(id);
        }
    }
}
