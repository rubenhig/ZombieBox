using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>La dispersión sale de lo que se ha movido uno en los últimos 200 ms.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class RecentMovementTest
    {
        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;

        /// <summary>Corre, o no, hasta el tick 99 y luego hace lo que diga "then". Devuelve la media tras cada tick.</summary>
        private static List<float> After(bool running, params float[] then)
        {
            var movement = new RecentMovement();
            for (int t = 50; t < 100; t++) movement.Add(t, running ? 1 : 0);
            return then.Select((amount, i) => { movement.Add(100 + i, amount); return movement.Average; }).ToList();
        }

        [TestCase]
        public void StoppingTakesAsLongAsStarting()
        {
            List<float> stopping = After(true, new float[RecentMovement.Ticks]);
            List<float> starting = After(false, Enumerable.Repeat(1f, RecentMovement.Ticks).ToArray());
            AssertThat(stopping[^2] > 0 && Near(stopping[^1], 0)).IsTrue();
            AssertThat(starting[^2] < 1 && Near(starting[^1], 1)).IsTrue();
            AssertThat(stopping.Zip(starting).All(p => Near(p.First + p.Second, 1))).IsTrue();
        }

        [TestCase]
        public void ReleasingTheKeyForATickBarelyHelps() => AssertThat(After(true, 0)[0] > 0.9f).IsTrue();

        [TestCase]
        public void ServerAndClientAgreeWithLostCommands()
        {
            const int ahead = 3;
            var random = new Random(5);
            var queue = new CommandQueue();
            RecentMovement client = new(), server = new();
            var sent = new List<PlayerCommand>();
            var onClient = new Dictionary<int, float>();
            float move = 0;
            int invented = 0, lastInvented = 0, different = 0;
            for (int tick = 1; tick <= 6000; tick++)
            {
                // Se para y arranca a menudo, y pierde uno de cada tres paquetes.
                if (random.Next(5) == 0) move = random.Next(3) / 2f;
                sent.Insert(0, new PlayerCommand { Tick = tick, Move = Vector2.Right * move }.Quantized());
                if (sent.Count > 8) sent.RemoveAt(8);
                client.Add(tick, sent[0].Move.Length());
                onClient[tick] = client.Average;

                int now = tick - ahead;
                if (now <= 0) continue;
                if (random.Next(3) > 0) queue.Receive(sent, now - 1);
                int missing = queue.Missing;
                server.Add(now, queue.Take(now).Move.Length());
                if (queue.Missing > missing) (invented, lastInvented) = (invented + 1, now);
                if (Near(server.Average, onClient[now])) continue;
                different++;
                // Solo mientras cuente un comando que el servidor se tuvo que inventar.
                AssertThat(now - lastInvented < RecentMovement.Ticks).IsTrue();
            }
            AssertThat(invented > 20).IsTrue();
            AssertThat(different > 0).IsTrue();
        }

        [TestCase]
        public void SkippedTicksCountAsTheServerFillsThem()
        {
            RecentMovement client = new(), server = new();
            for (int t = 1; t <= 20; t++) { client.Add(t, 1); server.Add(t, 1); }
            for (int t = 21; t <= 25; t++) server.Add(t, 1); // repite el último
            client.Add(26, 0);
            server.Add(26, 0);
            AssertThat(client.Average).IsEqual(server.Average);
        }

        [TestCase]
        public void ALongPauseLeavesNothing()
        {
            var movement = new RecentMovement();
            for (int t = 1; t <= 20; t++) movement.Add(t, 1);
            movement.Add(500, 0);
            AssertThat(movement.Average).IsEqual(0f);
        }

        [TestCase]
        public void RespawningElsewhereDoesNotChangeTheSpread()
        {
            Player player = PlayerRulesTest.Spawn();
            WeaponData weapon = player.Weapons.Current;
            float still = player.Weapons.Spread;
            for (int t = 1; t <= 12; t++) player.Weapons.Track(new PlayerCommand { Tick = t, Move = Vector2.Right });
            float running = player.Weapons.Spread;
            player.Respawn(new Vector2(3000, 0), 0);
            for (int t = 13; t <= 24; t++) player.Weapons.Track(new PlayerCommand { Tick = t });
            float after = player.Weapons.Spread;
            player.Free();
            AssertThat(still).IsEqual(weapon.SpreadDegrees);
            AssertThat(Near(running, weapon.SpreadDegrees + weapon.MovingSpreadDegrees)).IsTrue();
            AssertThat(after).IsEqual(weapon.SpreadDegrees);
        }
    }
}
