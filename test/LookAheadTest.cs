using GdUnit4;
using Godot;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que se adelanta a quien mira por encima del humo no puede elegirlo su programa.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class LookAheadTest
    {
        private const float Step = 4; // lo que se anda en un tick
        private const int Open = 300, Lie = 255;

        /// <summary>Anda según una función del tick y da lo adelantado en cada uno.</summary>
        private static Vector2I[] Walk(System.Func<int, Vector2> move, int delay, Vector2 from, out Vector2[] places)
        {
            var ahead = new LookAhead();
            var result = new Vector2I[60];
            places = new Vector2[60];
            for (int i = 0; i < 60; i++)
            {
                from += move(i) * Step;
                places[i] = from;
                result[i] = ahead.Advance(Open + i, from, move(i) * Step * 60, delay);
            }
            return result;
        }

        [TestCase]
        public void WigglingAndLyingAboutTheDelayGivesNothing()
        {
            // Una nube con un rival quieto en el centro y quien hace trampas moviéndose en el sitio, dentro o fuera.
            var sight = new Sight();
            sight.Smokes.Add(new Smoke { PopTick = Open - 100 });
            foreach (double ping in new[] { 20.0, 2000 })
                foreach (float distance in new[] { 90f, 130, 164 })
                {
                    Vector2I[] ahead = Walk(i => i % 2 == 0 ? Vector2.Left : Vector2.Right, LookAhead.Delay(ping, Lie), new Vector2(distance, 0), out Vector2[] places);
                    for (int i = 0; i < ahead.Length; i++)
                    {
                        AssertThat(((Vector2)ahead[i]).Length() <= Step).IsTrue();
                        var eyes = new Eyes(places[i], 0, 0, ahead[i]);
                        AssertThat(sight.Knows(Open + i, eyes, Vector2.Zero, 85)).OverrideFailureMessage($"a {places[i].X} px lo ve").IsEqual(places[i].X + ahead[i].X < SmokeField.Near);
                        // Escondido cerca del borde tampoco ve lo de fuera.
                        if (distance == 90) AssertThat(sight.Knows(Open + i, eyes, new Vector2(500, 0), 85)).IsFalse();
                    }
                }
        }

        [TestCase]
        public void TheServerMeasuresTheDelay()
        {
            AssertThat(LookAhead.Delay(0, Lie)).IsEqual(6);
            AssertThat(LookAhead.Delay(50, Lie)).IsEqual(9);
            AssertThat(LookAhead.Delay(5000, Lie)).IsEqual(LookAhead.MaxTicks);
            AssertThat(LookAhead.Delay(100, 2)).IsEqual(2);
            AssertThat(LookAhead.Delay(100, -5)).IsEqual(0);
        }

        [TestCase]
        public void WalkingStraightGivesWhatIsAlreadyWalked()
        {
            Vector2I[] ahead = Walk(_ => Vector2.Right, 10, Vector2.Zero, out _);
            AssertThat(ahead[59]).IsEqual(new Vector2I(40, 0));
            AssertThat(ahead[5]).IsEqual(Vector2I.Zero); // aún no se sabe
            // Contra una pared quiere andar, pero no avanza.
            var stuck = new LookAhead();
            for (int i = 0; i < 30; i++) AssertThat(stuck.Advance(i, Vector2.Zero, Vector2.Right * 240, 10)).IsEqual(Vector2I.Zero);
        }

        [TestCase]
        public void TurningBackCountsOnlyWhatIsReallyGained()
        {
            Vector2I[] ahead = Walk(i => i < 30 ? Vector2.Right : Vector2.Left, 10, Vector2.Zero, out _);
            AssertThat(ahead[32]).IsEqual(Vector2I.Zero);
            AssertThat(ahead[59]).IsEqual(new Vector2I(-40, 0));
        }
    }
}
