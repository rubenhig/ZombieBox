using Godot;
using System;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Servidor: lo que un jugador lleva ya andado en su pantalla respecto a lo último que se sabe de él
    /// (ver Eyes.Ahead). Es una suposición sobre quien mira, así que no se fía de lo que diga su programa:
    /// el retraso lo mide el servidor, con un tope, y solo cuenta lo que de verdad ha avanzado en ese tiempo.
    /// Ir y venir en el sitio no adelanta nada.
    /// </summary>
    public class LookAhead
    {
        /// <summary>0,2 s. A la velocidad normal, 48 px.</summary>
        public const int MaxTicks = 12;
        /// <summary>Lo que se tarda en enseñar y en responder aunque la red no tarde nada.</summary>
        private const int Cushion = 6;

        private readonly CircularBuffer<Vector2> _path = new(MaxTicks + 1);

        /// <param name="claimed">El retraso que se le da por bueno (ver ViewDelay). Aquí, además, nunca más que el viaje y el colchón.</param>
        public static int Delay(double roundTripMs, int claimed) =>
            Math.Clamp(Math.Min(claimed, (int)Math.Ceiling(roundTripMs * Engine.PhysicsTicksPerSecond / 1000) + Cushion), 0, MaxTicks);

        /// <summary>Se llama una vez por tick, ya movido. En píxeles enteros, que es como se le envía.</summary>
        public Vector2I Advance(int tick, Vector2 position, Vector2 velocity, int delay)
        {
            _path.Add((uint)tick, position);
            if (velocity == Vector2.Zero || !_path.TryGet((uint)(tick - delay), out Vector2 before)) return default;
            Vector2 forward = velocity.Normalized();
            float foreseen = velocity.Length() / Engine.PhysicsTicksPerSecond * delay;
            return (Vector2I)(forward * Mathf.Clamp((position - before).Dot(forward), 0, foreseen)).Round();
        }

        /// <summary>Ha caído o cambia de sitio.</summary>
        public void Clear() => _path.Clear();
    }
}
