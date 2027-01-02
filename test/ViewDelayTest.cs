using GdUnit4;
using System;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>El retraso con el que se rebobina no lo elige el programa de quien dispara (#204).</summary>
    [TestSuite]
    public class ViewDelayTest
    {
        private const double Trip = 100; // 6 ticks
        private const int Spare = 2, Honest = 14, Lie = 63;

        /// <summary>Una conexión ya asentada: viaje de 100 ms, órdenes con 2 ticks de sobra y 14 de retraso.</summary>
        private static ViewDelay Settled(int honest = Honest, int spare = Spare, double trip = Trip)
        {
            var delay = new ViewDelay();
            for (int i = 0; i < 600; i++) delay.Update(honest, spare, trip);
            return delay;
        }

        [TestCase]
        public void TheBoundsComeFromWhatTheServerMeasures()
        {
            AssertThat(ViewDelay.Bounds(0, 0, 0)).IsEqual((ViewDelay.Nearest, ViewDelay.Widest));
            AssertThat(ViewDelay.Bounds(100, 100, 2)).IsEqual((6 + 2 + ViewDelay.Nearest, 6 + 2 + ViewDelay.Widest));
            // Con el viaje bailando, el suelo sale del más corto y el techo, del más largo.
            AssertThat(ViewDelay.Bounds(95, 110, 1)).IsEqual((5 + 1 + ViewDelay.Nearest, 7 + 1 + ViewDelay.Widest));
            ViewDelay delay = Settled();
            AssertThat((delay.Low, delay.High)).IsEqual(ViewDelay.Bounds(Trip, Trip, Spare));
        }

        [TestCase]
        public void ACleanClientIsBelieved()
        {
            var delay = new ViewDelay();
            // Desde la primera orden, y también lo que mide el juego con 0, 50, 100 y 150 ms: de 3 a 10 sobre el suelo.
            for (int i = 0; i < 600; i++) AssertThat(delay.Update(Honest, Spare, Trip)).IsEqual(Honest);
            foreach (double trip in new[] { 10.0, 60, 110, 160 })
                foreach (int over in new[] { 3, 10 })
                {
                    int honest = ViewDelay.Bounds(trip, trip, 1).Low - ViewDelay.Nearest + over;
                    AssertThat(Settled(honest, 1, trip).Update(honest, 1, trip)).IsEqual(honest);
                }
        }

        [TestCase]
        public void DeclaringTheLongestOrTheShortestStaysInsideTheBounds()
        {
            var (low, high) = ViewDelay.Bounds(Trip, Trip, Spare);
            var liar = new ViewDelay();
            for (int i = 0; i < 600; i++) AssertThat(liar.Update(Lie, Spare, Trip)).IsLessEqual(high);
            AssertThat(liar.Accepted).IsEqual(high);
            for (int i = 0; i < 600; i++) AssertThat(liar.Update(0, Spare, Trip)).IsGreaterEqual(low);
            AssertThat(liar.Accepted).IsEqual(low);
        }

        [TestCase]
        public void ADifferentDelayEachShotBarelyMoves()
        {
            // Una ametralladora: un disparo cada 7 ticks, cada uno con un retraso al azar y el de verdad entre medias.
            var random = new Random(3);
            ViewDelay delay = Settled();
            int moved = 0, farthest = 0;
            for (int i = 0; i < 600; i++)
            {
                int before = delay.Accepted;
                delay.Update(i % 7 == 0 ? random.Next(22) : Honest, Spare, Trip);
                moved += Math.Abs(delay.Accepted - before);
                farthest = Math.Max(farthest, Math.Abs(delay.Accepted - Honest));
            }
            AssertThat(farthest).IsLessEqual(2);
            AssertThat(moved).IsLessEqual(2 + 600 / 15);
            // Manteniendo cada mentira hasta el disparo siguiente solo salta si lleva HoldTicks casi sin moverse.
            delay = Settled();
            var lies = Enumerable.Repeat(Honest, ViewDelay.HoldTicks + 1).ToList();
            for (int i = 0; i < 3000; i++)
            {
                lies.Add(i % 7 == 0 ? random.Next(22) : lies[^1]);
                int before = delay.Accepted;
                delay.Update(lies[^1], Spare, Trip);
                if (Math.Abs(delay.Accepted - before) > 2)
                    AssertThat(lies.TakeLast(ViewDelay.HoldTicks + 1).All(l => Math.Abs(Math.Clamp(l, delay.Low, delay.High) - delay.Accepted) <= 2)).IsTrue();
            }
        }

        [TestCase]
        public void TheTwoCushionsOfACleanClientAreFollowedAtOnce()
        {
            // Lo más rápido que cambia un cliente limpio: sus dos colchones recortan a la vez, cada 31 ticks.
            ViewDelay delay = Settled(20);
            int honest = 20;
            for (int i = 0; i < 31 * 5; i++)
            {
                if (i % 31 == 0) honest -= 2;
                AssertThat(delay.Update(honest, Spare, Trip)).IsEqual(honest);
            }
        }

        [TestCase]
        public void AJumpCountsOnceItHasStayedPut()
        {
            // El reloj de un cliente limpio salta tras un tirón: el retraso cambia de golpe y se queda ahí.
            ViewDelay delay = Settled(18);
            AssertThat(delay.Update(12, Spare, Trip)).IsEqual(16);
            for (int i = 1; i < ViewDelay.HoldTicks; i++) AssertThat(delay.Update(12, Spare, Trip)).IsGreater(12);
            AssertThat(delay.Update(12, Spare, Trip)).IsEqual(12);
            // Ir y venir entre dos retrasos sin dejar ninguno quieto no salta nunca.
            delay = Settled(18);
            for (int i = 0; i < 600; i++) AssertThat(delay.Update(i / 10 % 2 == 0 ? 10 : 18, Spare, Trip)).IsGreaterEqual(14);
        }

        [TestCase]
        public void AnInflatedTripAtTheStartDoesNotPushACleanClientUp()
        {
            // ENet mide de más al arrancar (el tirón de cargar) y tarda segundos en bajar.
            var delay = new ViewDelay();
            for (int i = 0; i < 1200; i++)
                AssertThat(delay.Update(Honest, Spare, Math.Max(Trip + 10, 400 - i / 60 * 60))).IsEqual(Honest);
            AssertThat(delay.Low).IsEqual(ViewDelay.Bounds(Trip + 10, Trip + 10, Spare).Low);
        }

        [TestCase]
        public void SendingEarlyMovesTheBoundsOnlyIfItIsAlways()
        {
            // Una orden suelta que llega antes no cambia nada; llegar siempre antes es ver de verdad más tarde.
            ViewDelay delay = Settled();
            int high = delay.High;
            delay.Update(Honest, Spare + 10, Trip);
            AssertThat(delay.High).IsEqual(high);
            for (int i = 0; i < 60; i++) delay.Update(Honest, Spare + 10, Trip);
            AssertThat(delay.High).IsEqual(high + 10);
        }

        [TestCase]
        public void TheQueueMeasuresHowEarlyEachCommandWasDecided()
        {
            static PlayerCommand Command(int tick, bool fire = false) => new() { Tick = tick, Fire = fire };
            var queue = new CommandQueue();
            // Llega con 3 ticks de sobra; las copias repetidas no cuentan.
            queue.Receive(new[] { Command(14) }, serverTick: 10);
            queue.Receive(new[] { Command(14) }, serverTick: 12);
            foreach (int tick in Enumerable.Range(11, 3)) queue.Take(tick);
            queue.Take(14);
            AssertThat(queue.Spare).IsEqual(3);
            // Quien la manda pronto y la cambia al final la ha decidido al final.
            queue.Receive(new[] { Command(20) }, serverTick: 14);
            queue.Receive(new[] { Command(20, fire: true) }, serverTick: 19);
            foreach (int tick in Enumerable.Range(15, 5)) queue.Take(tick);
            AssertThat(queue.Take(20).Fire).IsTrue();
            AssertThat(queue.Spare).IsEqual(0);
        }
    }
}
