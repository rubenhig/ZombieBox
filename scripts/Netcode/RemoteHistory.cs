using Godot;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Estados recibidos de una entidad ajena. Da dónde estaba en un tick pasado,
    /// interpolando si ese tick no llegó o no se envía.
    /// </summary>
    public class RemoteHistory
    {
        /// <summary>Un salto mayor que esto es una reaparición: no se dibuja el recorrido.</summary>
        public const float TeleportDistance = 100f;
        private const int MaxGap = 15;

        private struct State { public Vector2 Position; public float Rotation; public bool Hidden; }
        private readonly CircularBuffer<State> _states = new(64);

        public void Record(int tick, Vector2 position, float rotation) =>
            _states.Add((uint)tick, new State { Position = position, Rotation = rotation });

        /// <summary>
        /// En ese tick el servidor no lo envió: no se le ve. Así, al reaparecer no se desliza
        /// desde el último sitio donde se le vio.
        /// </summary>
        public void RecordHidden(int tick) => _states.Add((uint)tick, new State { Hidden = true });

        /// <summary>True si no se le ve en ese tick o en los de alrededor: no es que falten datos.</summary>
        public bool IsHidden(int tick) =>
            Find(tick, -1, out State before, out _) && before.Hidden || Find(tick, 1, out State after, out _) && after.Hidden;

        public void Clear() => _states.Clear();

        /// <summary>Posición en ese tick justo, sin interpolar. Para el servidor, que los tiene todos.</summary>
        public bool SampleExact(int tick, out Vector2 position)
        {
            bool found = _states.TryGet((uint)System.Math.Max(0, tick), out State state);
            position = state.Position;
            return found;
        }

        public bool Sample(int tick, out Vector2 position, out float rotation)
        {
            position = default;
            rotation = 0;
            if (tick < 0) return false;

            if (!Find(tick, -1, out State before, out int back) || before.Hidden) return false;
            if (back == 0)
            {
                (position, rotation) = (before.Position, before.Rotation);
                return true;
            }
            if (!Find(tick, 1, out State after, out int ahead) || after.Hidden) return false;

            if (before.Position.DistanceTo(after.Position) > TeleportDistance) before = after;
            float weight = back / (float)(back + ahead);
            position = before.Position.Lerp(after.Position, weight);
            rotation = Mathf.LerpAngle(before.Rotation, after.Rotation, weight);
            return true;
        }

        private bool Find(int tick, int step, out State state, out int distance)
        {
            for (distance = 0; distance <= MaxGap; distance++)
            {
                int t = tick + step * distance;
                if (t >= 0 && _states.TryGet((uint)t, out state)) return true;
            }
            state = default;
            return false;
        }
    }
}
