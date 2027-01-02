using Godot;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Lo que vuela por encima de las paredes. Un rival solo sabe de ello mientras pasa por donde alguien de los suyos
    /// mira: entero si sabe quién lo lanza y, si no, los últimos ticks de la caída, iguales vengan de donde vengan.
    /// Al descubrirlo se le cuenta también dónde cae, aunque no vea ese sitio: todos los vuelos duran lo mismo, así
    /// que con el trozo que ve ya se puede calcular.
    /// </summary>
    public partial class NetcodeSystem
    {
        /// <summary>Cliente: vuelos de rivales recibidos que faltan por comprobar, y desde dónde se han visto.</summary>
        private readonly List<(int Tick, Vector2 At, string What)> _flightClaims = new();
        /// <summary>Cliente: los ya comprobados.</summary>
        public int FlightsJudged { get; private set; }

        private void ClaimFlight(int tick, Vector2 at, string what) => _flightClaims.Add((tick, at, what));

        /// <summary>
        /// Cliente: lo que lanza un rival llega solo si alguien de los míos lo veía en ese tick. Vale también el
        /// anterior: el servidor lo cuenta antes de acabar el tick, y en él alguien puede quedar cegado o reaparecer.
        /// </summary>
        private void JudgeFlights()
        {
            foreach (var claim in _flightClaims.ToList())
            {
                bool now = _eyesAt.TryGet((uint)claim.Tick, out List<Eyes> eyes), before = _eyesAt.TryGet((uint)claim.Tick - 1, out List<Eyes> old);
                bool Seen(int tick, List<Eyes> by) => by.Any(e => Sight.Knows(tick, e, claim.At, FlightBody));
                bool seen = now && Seen(claim.Tick, eyes) || before && Seen(claim.Tick - 1, old);
                if (!seen && !(now && before) && _latestSnapshot - claim.Tick < 60) continue; // aún puede llegar
                _flightClaims.Remove(claim);
                if (!seen && !(now && before)) continue; // se ha perdido: no se puede juzgar
                FlightsJudged++;
                if (seen) continue;
                Stats.Leaks++;
                GD.Print($"FUGA de {claim.What} en el aire tick={claim.Tick} en={claim.At} ojos={string.Join(" ", eyes)}");
            }
        }

        /// <summary>Lo que mide lo que vuela, con lo que se pierde al redondear dónde está.</summary>
        private const float FlightBody = 9;
    }
}
