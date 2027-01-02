using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Apuntar: más lento a cambio de más preciso, nunca lo uno sin lo otro, e igual en el servidor y en su dueño.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class AimTest
    {
        private static GameSettings Rules => GameSettings.Current;
        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.001f;

        private static Player With(string main)
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = new Loadout(Array.FindIndex(LoadoutScreen.Catalog, w => w.Id == main));
            player.Respawn(new Vector2(-5000, -5000), 0);
            return player;
        }

        /// <summary>Un tick entero, como lo hacen el servidor y su dueño. Devuelve lo que avanza.</summary>
        private static float Tick(Player player, int tick, bool aiming, float move = 1)
        {
            Vector2 before = player.Position;
            var command = new PlayerCommand { Tick = tick, Move = Vector2.Right * move, Aiming = aiming, Weapon = player.Weapons.Index };
            player.Weapons.Track(command);
            player.Controller.Simulate(command);
            return player.Position.DistanceTo(before);
        }

        [TestCase]
        public async Task ItSlowsYouAndHalvesTheSpreadLittleByLittle()
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            Player player = With("machine_gun");
            float free = 0;
            for (int t = 1; t <= 20; t++) free = Tick(player, t, false);
            float loose = player.Weapons.Spread;
            var speeds = new List<float>();
            var spreads = new List<float>();
            for (int t = 21; t <= 20 + Steadiness.Ticks; t++)
            {
                speeds.Add(Tick(player, t, true) / free);
                spreads.Add(player.Weapons.Spread / loose);
            }
            float released = Tick(player, 21 + Steadiness.Ticks, false) / free, open = player.Weapons.Spread / loose;
            player.Free();
            AssertThat(Steadiness.Ticks).IsEqual(9);
            AssertThat(Near(speeds[^1], Rules.AimSpeedShare) && Near(spreads[^1], Rules.AimSpreadShare)).IsTrue();
            for (int i = 1; i < speeds.Count; i++) AssertThat(speeds[i] < speeds[i - 1] && spreads[i] < spreads[i - 1]).IsTrue();
            AssertThat(speeds[0] > 0.9f && spreads[0] > 0.9f).IsTrue();
            // Al soltar, la precisión se va ya y la velocidad vuelve poco a poco.
            AssertThat(Near(open, 1)).IsTrue();
            AssertThat(released < Rules.AimSpeedShare + 0.1f).IsTrue();
        }

        [TestCase]
        public void ThereIsNeverMorePrecisionThanSlowness()
        {
            var random = new Random(5);
            var aim = new Steadiness();
            bool on = false;
            for (int t = 1; t < 5000; t++)
            {
                if (random.Next(1 + random.Next(20)) == 0) on = !on;
                aim.Track(t, on);
                AssertThat(aim.Precision(t) <= aim.Slowness(t)).IsTrue();
            }
        }

        /// <summary>Lo que haría una macro: soltar y apretar entre una bala y otra para no ir siempre frenada.</summary>
        [TestCase]
        public void FlickeringSlowsYouMoreThanItSteadiesYou()
        {
            for (int period = 2; period <= Steadiness.Ticks; period++)
                for (int on = 1; on < period; on++)
                {
                    var aim = new Steadiness();
                    float best = 0, slow = 0;
                    for (int t = 0; t < 20 * period; t++)
                    {
                        aim.Track(t, t % period < on);
                        if (t < 10 * period) continue;
                        best = Mathf.Max(best, aim.Precision(t));
                        slow += aim.Slowness(t) / (10 * period);
                    }
                    if (best > slow + 0.001f) AssertThat($"{on} de cada {period}: {best} de precisión con {slow} de freno").IsEqual("");
                }
        }

        /// <summary>Al servidor no le llega el comando en que empieza, y repite el anterior.</summary>
        [TestCase]
        public async Task ALostStartCostsOneCorrectionAtMost()
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            const int Delay = 10;
            Player client = With("rifle"), server = With("rifle");
            var predictor = new Predictor();
            var snapshots = new List<(int Tick, Vector2 Position, ushort Bits)>();
            int corrections = 0;
            for (int tick = 100; tick < 260; tick++)
            {
                bool aims = tick is >= 120 and < 180;
                Tick(client, tick, aims);
                predictor.Record(new PlayerCommand { Tick = tick, Move = Vector2.Right, Aiming = aims, Weapon = client.Weapons.Index }, client.Position);
                Tick(server, tick, tick is >= 120 and < 126 ? false : tick is >= 180 and < 186 || aims); // seis perdidos en cada extremo
                snapshots.Add((tick, server.Position, server.Weapons.Aim.Bits(tick)));
                if (snapshots.Count <= Delay) continue;
                var old = snapshots[^(Delay + 1)];
                client.Weapons.Aim.Correct(old.Tick, old.Bits);
                float error = predictor.Reconcile(old.Tick, old.Position, tick, (from, c) =>
                {
                    client.Position = from;
                    client.Controller.Move(c);
                    return client.Position;
                }, out Vector2 corrected);
                if (error == 0) continue;
                corrections++;
                client.Position = corrected;
            }
            float apart = client.Position.DistanceTo(server.Position);
            client.Free();
            server.Free();
            AssertThat(apart < 1).IsTrue();
            // Mientras duran los seis ticks perdidos aún no se sabe que se ha perdido nada: unas pocas y se acaba.
            AssertThat(corrections).IsBetween(1, 2 * 7);
        }

        [TestCase]
        public void TheCommandCarriesItWithoutTouchingTheRest()
        {
            var sent = new List<PlayerCommand>();
            foreach (bool aiming in new[] { true, false })
                foreach (int delay in new[] { 0, 21, 63 })
                    for (int weapon = 0; weapon < LoadoutScreen.Catalog.Length; weapon++)
                        foreach (Use use in Enum.GetValues<Use>())
                            sent.Add(new PlayerCommand { Aiming = aiming, ViewTick = -delay, Weapon = weapon, Use = use, Fire = weapon % 2 == 0, Reload = weapon % 3 == 0 });
            foreach (PlayerCommand one in sent)
            {
                PlayerCommand command = one;
                command.Tick = 500;
                command.ViewTick += 500;
                using var stream = new MemoryStream();
                PlayerCommand.WriteAll(new BinaryWriter(stream), new[] { command });
                stream.Position = 0;
                var read = new List<PlayerCommand>();
                AssertThat(PlayerCommand.TryReadAll(new BinaryReader(stream), read)).IsTrue();
                AssertThat((read[0].Aiming, read[0].ViewTick, read[0].Weapon, read[0].Use, read[0].Fire, read[0].Reload) == (command.Aiming, command.ViewTick, command.Weapon, command.Use, command.Fire, command.Reload)).IsTrue();
            }
        }

        /// <summary>La escopeta no debe matar de un disparo a 170 px, lo que queda a la vista con la cegadora, tampoco apuntando.</summary>
        [TestCase]
        public void TheShotgunDoesNotReachFurther()
        {
            Player player = PlayerRulesTest.Spawn();
            int shotgun = Array.FindIndex(LoadoutScreen.Catalog, w => w.Id == "shotgun");
            var measure = new TimeToKill(3);
            double Seconds(float distance, bool moving, bool aiming) => measure.Seconds(player.Weapons, shotgun, distance, moving, 400, aiming);
            double near = Seconds(170, false, true), still = Seconds(300, false, false), walking = Seconds(300, true, true);
            player.Free();
            AssertThat(near > 0.5).IsTrue();
            AssertThat(walking > still * 0.95).IsTrue(); // ni andando mejora a estar quieto
        }

        // --- El gesto ---

        private sealed class Hand
        {
            private readonly AimGesture _gesture = new();
            public bool Toggles;
            public bool Cancels => _gesture.Cancels;
            public bool Do(bool button = false, bool key = false, bool busy = false, bool panel = false) => _gesture.Read(button, key, busy, panel, Toggles);
            public void Fall() => _gesture.Clear();
        }

        [TestCase]
        public void TheButtonAndTheKeyBothAim()
        {
            var hand = new Hand();
            AssertThat(hand.Do(button: true) && hand.Do(key: true) && hand.Do(button: true, key: true) && !hand.Do()).IsTrue();
            AssertThat(hand.Do(button: true, panel: true)).IsFalse(); // el clic es del panel
            AssertThat(hand.Do(button: true)).IsFalse(); // hasta soltarlo
            hand.Do();
            AssertThat(hand.Do(button: true)).IsTrue();
        }

        [TestCase]
        public void CancellingAGadgetDoesNotStartAiming()
        {
            var hand = new Hand();
            hand.Do(busy: true);
            AssertThat(hand.Do(button: true, busy: true)).IsFalse();
            AssertThat(hand.Cancels).IsTrue();
            AssertThat(hand.Do(button: true)).IsFalse(); // ya no hay aparato, pero sigue pulsado
            hand.Do();
            AssertThat(hand.Do(button: true)).IsTrue();
            AssertThat(hand.Cancels).IsFalse();
        }

        [TestCase]
        public void TakingAGadgetWhileAimingDoesNotCancelIt()
        {
            var hand = new Hand();
            hand.Do(button: true);
            AssertThat(hand.Do(button: true, busy: true) && !hand.Cancels).IsTrue();
            AssertThat(hand.Do(button: true)).IsTrue(); // al lanzarlo se vuelve a apuntar
            hand.Do(busy: true);
            hand.Do(button: true, busy: true);
            AssertThat(hand.Cancels).IsTrue();
        }

        [TestCase]
        public void TogglingStartsAndStops()
        {
            var hand = new Hand { Toggles = true };
            AssertThat(hand.Do(button: true) && hand.Do(button: true) && hand.Do()).IsTrue();
            AssertThat(hand.Do(key: true)).IsFalse();
            AssertThat(hand.Do()).IsFalse();
            hand.Do(button: true, busy: true); // cancela algo: no cuenta
            AssertThat(hand.Do(button: true) || hand.Do()).IsFalse();
            AssertThat(hand.Do(button: true)).IsTrue();
            hand.Do();
            hand.Fall();
            AssertThat(hand.Do()).IsFalse();
        }

        // --- Lo guardado ---

        [TestCase]
        public void WhoeverChangedTheWalkKeyKeepsItToAim()
        {
            static KeyMap Read(bool mirrored, int offset, params (string Action, Key Key)[] keys)
            {
                var file = new ConfigFile();
                file.SetValue("keys", "mirrored", mirrored);
                file.SetValue("keys", "offset", offset);
                foreach (var (action, key) in keys) file.SetValue("keys", action, (long)key);
                return KeyMap.Load(file);
            }
            AssertThat(Read(false, 0)["aim"]).IsEqual(Key.Shift);
            AssertThat(Read(true, 0)["aim"]).IsEqual(Key.Semicolon);
            AssertThat(Read(false, 0, ("walk", Key.Ctrl))["aim"]).IsEqual(Key.Ctrl);
            AssertThat(Read(true, 0, ("walk", Key.Alt), ("reload", Key.P))["aim"]).IsEqual(Key.Alt);
            AssertThat(Read(false, 3, ("walk", Key.Capslock), ("reload", Key.Shift)) is var both && both["aim"] == Key.Capslock && both["reload"] == Key.Shift).IsTrue();
            AssertThat(Read(false, 0, ("walk", Key.Ctrl), ("aim", Key.Alt))["aim"]).IsEqual(Key.Alt); // manda lo nuevo
        }

        // --- La cámara ---

        [TestCase]
        public void TheCameraGoesTowardsTheCursorWithoutOvershooting()
        {
            AssertThat(AimCamera.Wanted(Vector2.Zero, Vector2.Zero, Vector2.Right, 540, 220)).IsEqual(Vector2.Zero);
            AssertThat(Near(AimCamera.Wanted(new Vector2(900, 0), Vector2.Zero, Vector2.Right * 70, 540, 220).X, 220)).IsTrue();
            // Junto al borde del mapa el personaje no está en el centro: cuenta respecto a él.
            AssertThat(Near(AimCamera.Wanted(new Vector2(-530, 0), new Vector2(-800, 0), Vector2.Right, 540, 220).X, 110)).IsTrue();
            // Va por la línea del tiro aunque en la pantalla se vea en otro ángulo.
            AssertThat(Near(AimCamera.Wanted(new Vector2(300, 200), Vector2.Zero, new Vector2(3, 4), 540, 220).AngleTo(new Vector2(3, 4)), 0)).IsTrue();
            foreach (float fps in new[] { 30f, 60f, 144f })
            {
                Vector2 at = default, speed = default, to = new(220, 0);
                float last = 0;
                for (float time = 0; time < 0.5f; time += 1 / fps)
                {
                    at = AimCamera.Approach(at, to, ref speed, 1 / fps);
                    AssertThat(at.X >= last && at.X <= to.X + 0.01f).IsTrue();
                    last = at.X;
                }
                AssertThat(at.X > to.X * 0.98f).IsTrue();
            }
        }
    }
}
