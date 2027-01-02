using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Solo para pruebas (--cheat-delay): un cliente modificado que miente con el retraso con el que ve. Sirve
    /// para medir si el servidor se lo cree (tools/delay-cheat.sh). En una partida normal no hace nada.
    /// </summary>
    public partial class NetcodeSystem
    {
        private readonly string _cheat = LaunchOptions.CheatDelay;
        private readonly Random _cheatRng = new();
        private int _cheatDelay = -1;
        /// <summary>Los ticks de los disparos en los que "best" ha mentido.</summary>
        private readonly List<int> _cheatTicks = new();

        /// <summary>El tick que dice ver, en vez del de verdad.</summary>
        private int CheatedViewTick(Player me, PlayerCommand command, bool fired)
        {
            const int max = ProjectileSystem.MaxRewindTicks;
            int honest = command.Tick - command.ViewTick;
            switch (_cheat)
            {
                case "max": return command.Tick - max;
                case "random":
                    if (fired || _cheatDelay < 0) _cheatDelay = _cheatRng.Next(max + 1);
                    return command.Tick - _cheatDelay;
                case "best":
                    // De los retrasos con los que esta bala da seguro a alguien, con lo que ya se sabe, el más parecido al de verdad.
                    if (!fired) return command.ViewTick;
                    float angle = me.Weapons.SpreadAngle(command, me.PeerId);
                    foreach (int delay in Enumerable.Range(0, max + 1).OrderBy(d => Math.Abs(d - honest)))
                        if (SureHit(me, angle, command.Tick, delay))
                        {
                            if (delay != honest) _cheatTicks.Add(command.Tick);
                            return command.Tick - delay;
                        }
                    return command.ViewTick;
                default: return command.ViewTick;
            }
        }

        /// <summary>Si la bala que sale ahora tocaría a un rival donde el servidor lo buscará con ese retraso. Solo cuenta lo ya recibido.</summary>
        private bool SureHit(Player me, float angle, int tick, int delay)
        {
            WeaponData weapon = me.Weapons.Current;
            Vector2 direction = Vector2.FromAngle(angle), from = me.Position;
            for (int age = 0; age < weapon.LifetimeTicks && tick + age - delay <= _latestSnapshot; age++)
            {
                Vector2 to = from + direction * weapon.StepAt(age);
                foreach (Player rival in _players.GetChildren().OfType<Player>())
                    if (rival != me && rival.IsAlive && _remotePlayers.TryGetValue(rival.PeerId, out RemoteHistory history) && history.Sample(tick + age - delay, out Vector2 at, out _)
                        && Geometry2D.GetClosestPointToSegment(at, from, to).DistanceTo(at) <= ProjectileSystem.PlayerRadius)
                        return true;
                from = to;
            }
            return false;
        }
    }
}
