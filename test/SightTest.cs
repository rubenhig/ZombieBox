using GdUnit4;
using Godot;
using System;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Qué se puede saber de quien está detrás, dentro o cerca del humo.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class SightTest
    {
        private const int Popped = 100, Open = 300;
        private const float Body = 85; // lo que usa el servidor: el cuerpo y lo que puede asomar en 150 ms

        /// <summary>Una nube en el centro, sin paredes o con una muy lejos, que es lo que hace que cuente la mirada.</summary>
        private static Sight WithSmoke(bool walls = false)
        {
            var sight = new Sight();
            if (walls) sight.Walls = new VisibilityMap(new[] { new Rect2(5000, 5000, 64, 64) });
            sight.Smokes.Add(new Smoke { PopTick = Popped });
            return sight;
        }

        private static bool Knows(Sight sight, Vector2 from, Vector2 to, int tick = Open, Vector2 ahead = default) =>
            sight.Knows(tick, new Eyes(from, (to - from).Angle(), 0, ahead), to, Body);

        private static bool Either(Sight sight, Vector2 a, Vector2 b, int tick = Open)
        {
            bool one = Knows(sight, a, b, tick), other = Knows(sight, b, a, tick);
            AssertThat(one).IsEqual(other); // nadie tiene ventaja
            return one;
        }

        [TestCase]
        public void SmokeHidesWhoeverIsBehindOrInside()
        {
            Sight smoke = WithSmoke();
            AssertThat(Either(smoke, new Vector2(-300, 0), new Vector2(300, 0))).IsFalse();
            AssertThat(Either(smoke, new Vector2(-300, 0), Vector2.Zero)).IsFalse();
            AssertThat(Either(smoke, new Vector2(-60, 0), new Vector2(60, 0))).IsFalse();
            // Al mismo lado, y los dos fuera, se ven.
            AssertThat(Either(smoke, new Vector2(-300, 0), new Vector2(-300, 400))).IsTrue();
        }

        [TestCase]
        public void UnderEightyPixelsSmokeDoesNotHide()
        {
            Sight smoke = WithSmoke();
            AssertThat(Either(smoke, Vector2.Zero, new Vector2(79, 0))).IsTrue();
            AssertThat(Either(smoke, Vector2.Zero, new Vector2(81, 0))).IsFalse();
            AssertThat(Either(smoke, new Vector2(-135, 0), new Vector2(-60, 0))).IsTrue();
        }

        [TestCase]
        public void TheEdgeIsExactAndTheBodyDoesNotStickOut()
        {
            Sight smoke = WithSmoke();
            foreach (var (height, clear) in new[] { (Smoke.Radius + 1, true), (Smoke.Radius - 1, false) })
                AssertThat(Either(smoke, new Vector2(-400, height), new Vector2(400, height))).IsEqual(clear);
            // Quieto a un paso de salir: el cuerpo asoma, pero no se le envía.
            AssertThat(Either(smoke, new Vector2(400, 0), new Vector2(Smoke.Radius - 2, 0))).IsFalse();
            AssertThat(Either(smoke, new Vector2(400, 0), new Vector2(Smoke.Radius + 2, 0))).IsTrue();
        }

        [TestCase]
        public void ItHidesExactlyWhatItMeasures()
        {
            Sight smoke = WithSmoke();
            int end = Popped + Smoke.GrowTicks + Smoke.FullTicks + Smoke.VanishTicks;
            float last = 0;
            for (int tick = Popped; tick <= end; tick++)
            {
                float radius = Smoke.RadiusAfter(tick - Popped);
                if (tick <= Popped + Smoke.GrowTicks) AssertThat(radius >= last).IsTrue();
                if (radius > 2)
                {
                    AssertThat(Knows(smoke, new Vector2(-400, radius - 1), new Vector2(400, radius - 1), tick)).IsFalse();
                    AssertThat(Knows(smoke, new Vector2(-400, radius + 1), new Vector2(400, radius + 1), tick)).IsTrue();
                }
                last = radius;
            }
            foreach (int tick in new[] { Popped, end }) AssertThat(Knows(smoke, new Vector2(-400, 0), new Vector2(400, 0), tick)).IsTrue();
        }

        [TestCase]
        public void WhoeverWalksOutIsToldWhatTheirScreenWillShow()
        {
            Sight smoke = WithSmoke();
            Vector2 inside = new(Smoke.Radius - 20, 0), rival = new(500, 0);
            // Quieto o hacia dentro, nada. Saliendo, lo que verá al llegarle: su pantalla va por delante.
            AssertThat(Knows(smoke, inside, rival)).IsFalse();
            AssertThat(Knows(smoke, inside, rival, ahead: new Vector2(-40, 0))).IsFalse();
            AssertThat(Knows(smoke, inside, rival, ahead: new Vector2(40, 0))).IsTrue();
        }

        [TestCase]
        public void SomeoneStandingStillInsideIsOnlyKnownFromVeryClose()
        {
            Sight smoke = WithSmoke();
            var random = new Random(3);
            Vector2 Any(float range) => new((float)(random.NextDouble() * 2 - 1) * range, (float)(random.NextDouble() * 2 - 1) * range);
            for (int i = 0; i < 20000; i++)
            {
                Vector2 hidden = Any(90), viewer = Any(600), ahead = Any(60);
                if (!Knows(smoke, viewer, hidden, ahead: ahead)) continue;
                AssertThat(Math.Min(viewer.DistanceTo(hidden), (viewer + ahead).DistanceTo(hidden)) < SmokeField.Near).IsTrue();
            }
        }

        [TestCase]
        public void BothSeeTheSameFromAnywhere()
        {
            Sight smoke = WithSmoke();
            smoke.Smokes.Add(new Smoke { Position = new Vector2(180, 60), PopTick = Open - 10 });
            var random = new Random(5);
            Vector2 Any() => new((float)random.NextDouble() * 900 - 450, (float)random.NextDouble() * 900 - 450);
            int hidden = Enumerable.Range(0, 5000).Count(_ => !Either(smoke, Any(), Any()));
            AssertThat(hidden).IsBetween(500, 4500);
        }

        [TestCase]
        public void SmokePrevailsOverWhatIsNoticedNearby()
        {
            Sight clear = new() { Walls = new VisibilityMap(new[] { new Rect2(5000, 5000, 64, 64) }) }, smoke = WithSmoke(walls: true);
            // A menos de lo que se nota sin mirar.
            var eyes = new Eyes(new Vector2(-60, 0), Mathf.Pi);
            Vector2 behind = new(60, 0);
            AssertThat(clear.Knows(Open, eyes, behind, Body) && clear.Clarity(Open, eyes, behind, 20) > 0).IsTrue();
            AssertThat(smoke.Knows(Open, eyes, behind, Body) || smoke.Clarity(Open, eyes, behind, 20) > 0).IsFalse();
        }

        [TestCase]
        public void WhatIsDrawnHasAlwaysBeenSent()
        {
            Sight sight = WithSmoke(walls: true);
            var random = new Random(9);
            Vector2 Any() => new((float)random.NextDouble() * 1000 - 500, (float)random.NextDouble() * 1000 - 500);
            for (int i = 0; i < 5000; i++)
            {
                Vector2 to = Any();
                var eyes = new Eyes(Any(), (float)(random.NextDouble() * Math.Tau));
                if (sight.Clarity(Open, eyes, to, 20) > 0) AssertThat(sight.Knows(Open, eyes, to, Body)).IsTrue();
            }
        }

        [TestCase]
        public void WallsStillCount()
        {
            var sight = new Sight { Walls = new VisibilityMap(new[] { new Rect2(100, 0, 64, 400) }) };
            AssertThat(Knows(sight, new Vector2(0, 200), new Vector2(300, 200))).IsFalse();
            AssertThat(Knows(sight, new Vector2(0, 430), new Vector2(200, 385))).IsTrue(); // a punto de asomar
        }

        [TestCase]
        public void InFrontIsTheHalfYouLookAt()
        {
            var eyes = new Eyes(new Vector2(10, 10), Mathf.Pi / 2);
            AssertThat(eyes.IsInFront(new Vector2(500, 11)) && eyes.IsInFront(new Vector2(10, 90))).IsTrue();
            AssertThat(eyes.IsInFront(new Vector2(500, 9)) || eyes.IsInFront(new Vector2(10, -90))).IsFalse();
        }
    }
}
