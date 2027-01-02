using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class NetcodeTest
    {
        private static PlayerCommand Right(int tick) => new() { Tick = tick, Move = Vector2.Right, Fire = true, Weapon = 1 };
        // Movimiento de mentira: 5 px por tick, con una pared en x = 100.
        private static Vector2 Move(Vector2 from, PlayerCommand c) => new(Mathf.Min(100, from.X + c.Move.X * 5), from.Y);

        private static Predictor PredictUntil(int lastTick, out Vector2 position)
        {
            var predictor = new Predictor();
            position = Vector2.Zero;
            for (int t = 1; t <= lastTick; t++)
            {
                position = Move(position, Right(t));
                predictor.Record(Right(t), position);
            }
            return predictor;
        }

        // --- Colchones ---

        /// <summary>Red estable con un tirón cada "every" ticks. Devuelve el colchón final y cuántas veces faltó.</summary>
        private static (int Size, int Short) RunCushion(int start, int hiccup, int every, int ticks = 3000)
        {
            var cushion = new Cushion(0, 1);
            int size = start, missing = 0;
            for (int t = 1; t <= ticks; t++)
            {
                int left = size - (every > 0 && t % every == 0 ? hiccup : 0);
                if (left < 0 && t > ticks / 2) missing++;
                size += cushion.Update(left);
            }
            return (size, missing);
        }

        [TestCase]
        public void CushionShrinksOnAGoodNetwork() => AssertThat(RunCushion(start: 6, hiccup: 0, every: 0)).IsEqual((1, 0));

        [TestCase]
        public void CushionGrowsToCoverTheHiccups()
        {
            // Aunque solo pase una vez por segundo: cuenta el peor momento, no la media.
            var (size, missing) = RunCushion(start: 1, hiccup: 4, every: 60);
            AssertThat(size).IsBetween(4, 5);
            AssertThat(missing).IsEqual(0);
        }

        [TestCase]
        public void CushionShrinksQuicklyWhenThereIsPlentyToSpare()
        {
            // Tras un tirón sobran muchos ticks: se recortan seguidos, no uno cada tres segundos y medio.
            AssertThat(RunCushion(start: 13, hiccup: 0, every: 0, ticks: 600)).IsEqual((1, 0));
        }

        // --- Mensajes ---

        private static List<PlayerCommand> RoundTrip(byte[] data, out bool ok)
        {
            var result = new List<PlayerCommand>();
            ok = PlayerCommand.TryReadAll(new BinaryReader(new MemoryStream(data)), result);
            return result;
        }

        private static byte[] Pack(params PlayerCommand[] commands)
        {
            var stream = new MemoryStream();
            PlayerCommand.WriteAll(new BinaryWriter(stream), commands);
            return stream.ToArray();
        }

        [TestCase]
        public void CommandsSurviveTheTrip()
        {
            var sent = new PlayerCommand { Tick = 50, Move = new Vector2(0.7f, -0.3f), Aim = 1.5f, Fire = true, ViewTick = 38 }.Quantized();
            var received = RoundTrip(Pack(sent, Right(49)), out bool ok);
            AssertThat(ok).IsTrue();
            AssertThat(received.Count).IsEqual(2);
            // Idéntico, no parecido: si no, el servidor movería distinto que el cliente.
            AssertThat(received[0].Equals(sent)).IsTrue();
            AssertThat(received[1].Tick).IsEqual(49);
        }

        [TestCase]
        public void WhatIsThrownSaysFromWhichSlotAndHowFar()
        {
            var sent = new PlayerCommand { Tick = 50, Use = Use.SecondGadget, Distance = 333.3f, Weapon = 3 }.Quantized();
            PlayerCommand got = RoundTrip(Pack(sent, Right(49)), out bool ok)[0];
            AssertThat(ok && got.Equals(sent) && got.Slot == 2 && got.Weapon == 3).IsTrue();
            AssertThat(Mathf.Abs(got.Distance - 333.3f) <= 1).IsTrue();
            // Más lejos de lo que cabe no da la vuelta.
            AssertThat(new PlayerCommand { Use = Use.FirstGadget, Distance = 99999 }.Quantized().Distance).IsEqual(510f);
            // El uso y el arma comparten byte: caben las cuatro cosas que se usan y 16 armas sin pisarse.
            foreach (Use use in System.Enum.GetValues<Use>())
                for (int weapon = 0; weapon < 16; weapon++)
                {
                    PlayerCommand both = RoundTrip(Pack(new PlayerCommand { Tick = 5, Use = use, Weapon = weapon, Fire = true }), out _)[0];
                    AssertThat(both.Use == use && both.Weapon == weapon && both.Fire && !both.Reload).IsTrue();
                }
        }

        [TestCase]
        public void BrokenPacketsAreRejected()
        {
            byte[] good = Pack(Right(5));
            RoundTrip(good[..^2], out bool truncated);
            RoundTrip(System.Array.Empty<byte>(), out bool empty);
            RoundTrip(Pack(new PlayerCommand { Tick = 5, Aim = float.NaN }), out bool nan);
            AssertThat(truncated || empty || nan).IsFalse();
        }

        // --- Cola del servidor ---

        [TestCase]
        public void AppliesEachTickOnceEvenIfUnorderedOrRepeated()
        {
            var queue = new CommandQueue();
            foreach (int tick in new[] { 12, 11, 12, 11 }) queue.Receive(new[] { Right(tick) }, serverTick: 10);
            AssertThat(queue.Take(11).Tick).IsEqual(11);
            AssertThat(queue.Take(12).Tick).IsEqual(12);
            queue.Receive(new[] { Right(12) }, serverTick: 12); // llega tarde otra copia
            queue.Take(13);
            AssertThat(queue.Applied).IsEqual(2);
            AssertThat(queue.Missing).IsEqual(1);
        }

        [TestCase]
        public void MissingCommandKeepsMovingButDoesNotFire()
        {
            var queue = new CommandQueue();
            PlayerCommand throws = Right(11);
            throws.Use = Use.FirstGadget;
            queue.Receive(new[] { throws }, 10);
            queue.Take(11);
            PlayerCommand repeated = queue.Take(12);
            AssertThat(repeated.Move == Vector2.Right).IsTrue();
            AssertThat(repeated.Fire || repeated.Slot > 0).IsFalse();
        }

        /// <summary>Un cliente y el servidor con 6 ticks de viaje. Uno de los dos se queda parado un rato.</summary>
        [TestCase(200, true)]
        [TestCase(1000, true)]
        [TestCase(200, false)]
        [TestCase(1000, false)]
        public void TheClockRecoversFromALongFreeze(int frozenTicks, bool serverFreezes)
        {
            const int trip = 6, freezeAt = 600;
            var queue = new CommandQueue();
            var clock = new ClientClock();
            var toServer = new Queue<(int At, int Tick)>();
            var toClient = new Queue<(int At, int Margin)>();
            int server = 0, margin = 0, appliedBefore = 0, end = freezeAt + frozenTicks + 1200;
            for (int now = 0; now < end; now++)
            {
                bool frozen = now >= freezeAt && now < freezeAt + frozenTicks;
                if (!(frozen && serverFreezes))
                {
                    while (toServer.Count > 0 && toServer.Peek().At <= now) queue.Receive(new[] { Right(toServer.Dequeue().Tick) }, server);
                    queue.Take(++server);
                    toClient.Enqueue((now + trip, queue.NewestTick - server));
                }
                if (!(frozen && !serverFreezes))
                {
                    while (toClient.Count > 0 && toClient.Peek().At <= now) margin = toClient.Dequeue().Margin;
                    int steps = clock.Steps(margin); // puede saltar
                    clock.Tick += steps;
                    toServer.Enqueue((now + trip, clock.Tick));
                }
                if (now == end - 300) appliedBefore = queue.Applied;
            }
            AssertThat(queue.NewestTick - server).IsBetween(0, 10);
            AssertThat(queue.Applied - appliedBefore).IsGreaterEqual(290);
        }

        [TestCase]
        public void CommandsFromTheFarFutureAreDropped()
        {
            var queue = new CommandQueue();
            queue.Receive(new[] { Right(10 + CommandQueue.MaxTicksAhead) }, 10);
            AssertThat(queue.Take(10 + CommandQueue.MaxTicksAhead).Fire).IsFalse();
        }

        // --- Reconciliación ---

        [TestCase]
        public void CorrectPredictionIsLeftAlone()
        {
            Predictor predictor = PredictUntil(10, out _);
            float error = predictor.Reconcile(6, new Vector2(30, 0), 10, Move, out _);
            AssertThat(error).IsEqual(0f);
        }

        [TestCase]
        public void WrongPredictionReplaysLaterCommands()
        {
            Predictor predictor = PredictUntil(10, out _);
            // El servidor dice que en el tick 6 estaba en 20, no en 30: quedan 4 ticks por repetir.
            float error = predictor.Reconcile(6, new Vector2(20, 0), 10, Move, out Vector2 corrected);
            AssertThat(error).IsEqual(10f);
            AssertThat(corrected.X).IsEqual(40f);
            // El historial queda corregido: el siguiente snapshot ya no da error.
            AssertThat(predictor.Reconcile(7, new Vector2(25, 0), 10, Move, out _)).IsEqual(0f);
        }

        [TestCase]
        public void ReplayRespectsCollisions()
        {
            Predictor predictor = PredictUntil(10, out _);
            predictor.Reconcile(6, new Vector2(95, 0), 10, Move, out Vector2 corrected);
            AssertThat(corrected.X).IsEqual(100f);
        }

        // --- Interpolación ---

        [TestCase]
        public void InterpolatesLostStates()
        {
            var history = new RemoteHistory();
            history.Record(10, new Vector2(0, 0), 3.1f);
            history.Record(14, new Vector2(20, 0), -3.1f);
            AssertThat(history.Sample(11, out Vector2 position, out float rotation)).IsTrue();
            AssertThat(position.X).IsEqual(5f);
            // Gira por el lado corto, sin dar la vuelta entera.
            AssertThat(Mathf.Abs(Mathf.AngleDifference(rotation, Mathf.Pi)) < 0.05f).IsTrue();
        }

        [TestCase]
        public void AKilledEnemyStillBlocksInTheTicksItWasThere()
        {
            var tracks = new EnemyTracks();
            for (int t = 0; t <= 30; t += 3) tracks.Record(7, t, new Vector2(t, 0), 0, 20);
            AssertThat(tracks.At(28).Single()).IsEqual((new Vector2(28, 0), 20f));
            AssertThat(tracks.At(31).Any()).IsFalse(); // murió después del 30
            tracks.Forget(200);
            AssertThat(tracks.At(28).Any()).IsFalse();
        }

        [TestCase]
        public void RespawnIsNotDrawnAsARun()
        {
            var history = new RemoteHistory();
            history.Record(10, Vector2.Zero, 0);
            history.Record(12, new Vector2(900, 0), 0);
            history.Sample(11, out Vector2 position, out _);
            AssertThat(position.X).IsEqual(900f);
        }

        // --- Balas que vienen hacia mí ---

        [TestCase(0)] // un bot del servidor
        [TestCase(12)] // alguien con retraso
        public void AnIncomingBulletReachesMyInstantAndKeepsPace(int rewind)
        {
            const int shot = 100, lead = 7;
            int age = 0, tick = shot + lead, ticks = 0;
            while (age != tick - shot + 1 + rewind)
            {
                int steps = ProjectileSystem.CatchUpSteps(tick, shot, rewind, age);
                AssertThat(steps).IsBetween(1, 4);
                age += steps;
                if (age != tick - shot + 1 + rewind) tick++;
                AssertThat(++ticks).IsLess(10);
            }
            AssertThat(ProjectileSystem.CatchUpSteps(tick + 1, shot, rewind, age)).IsEqual(1);
            AssertThat(ProjectileSystem.CatchUpSteps(tick, shot, rewind, age)).IsEqual(0); // el reloj se ha parado un tick
        }

        [TestCase]
        public void RemembersWhereIWas()
        {
            Predictor predictor = PredictUntil(10, out Vector2 last);
            AssertThat(predictor.PositionAt(10)).IsEqual(last);
            AssertThat(predictor.PositionAt(4)).IsEqual(new Vector2(20, 0));
            AssertThat(predictor.PositionAt(11) == null && predictor.PositionAt(-1) == null).IsTrue();
        }
    }
}
