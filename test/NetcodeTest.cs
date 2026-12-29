using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.IO;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class NetcodeTest
    {
        private static PlayerCommand Right(int tick) => new() { Tick = tick, Move = Vector2.Right, Fire = true, SwitchWeapon = true };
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
            foreach (int tick in new[] { 12, 11, 12, 11 }) queue.Add(Right(tick), serverTick: 10);
            AssertThat(queue.Take(11, out bool first).Tick).IsEqual(11);
            AssertThat(queue.Take(12, out bool second).Tick).IsEqual(12);
            AssertThat(first && second).IsTrue();
            queue.Add(Right(12), serverTick: 12); // llega tarde otra copia
            queue.Take(13, out bool third);
            AssertThat(third).IsFalse();
        }

        [TestCase]
        public void MissingCommandKeepsMovingButDoesNotAct()
        {
            var queue = new CommandQueue();
            queue.Add(Right(11), 10);
            queue.Take(11, out _);
            PlayerCommand repeated = queue.Take(12, out bool received);
            AssertThat(received).IsFalse();
            AssertThat(repeated.Move == Vector2.Right).IsTrue();
            AssertThat(repeated.SwitchWeapon).IsFalse();
        }

        [TestCase]
        public void CommandsFromTheFarFutureAreDropped()
        {
            var queue = new CommandQueue();
            queue.Add(Right(10 + CommandQueue.MaxTicksAhead), 10);
            AssertThat(queue.NewestTick).IsEqual(-1);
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
        public void RespawnIsNotDrawnAsARun()
        {
            var history = new RemoteHistory();
            history.Record(10, Vector2.Zero, 0);
            history.Record(12, new Vector2(900, 0), 0);
            history.Sample(11, out Vector2 position, out _);
            AssertThat(position.X).IsEqual(900f);
        }
    }
}
