using GdUnit4;
using System;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Cuándo salen los de una oleada, sin partida: solo ticks y la tensión que se le diga.</summary>
    [TestSuite]
    public class WaveDirectorTest
    {
        private const int Second = 60;

        /// <summary>Suelta una oleada entera. Devuelve en qué tick sale cada grupo y de cuántos es.</summary>
        /// <param name="tension">La que hay en cada tick.</param>
        /// <param name="lifeTicks">Lo que dura vivo cada grupo.</param>
        private static List<(int Tick, int Size)> Play(int seed, int wave, int total, Func<int, float> tension, int lifeTicks)
        {
            var director = new WaveDirector(new Random(seed));
            var groups = new List<(int Tick, int Size)>();
            director.Start(wave, 2, 0);
            int waiting = total;
            for (int tick = 0; waiting > 0; tick++)
            {
                AssertThat(tick < 30 * 60 * Second).IsTrue(); // se ha atascado
                int alive = groups.Where(g => tick - g.Tick < lifeTicks).Sum(g => g.Size);
                int size = director.Step(tick, waiting, alive, tension(tick));
                if (size == 0) continue;
                AssertThat(size <= waiting && alive + size <= WavePlan.MaxAlive).IsTrue();
                waiting -= size;
                groups.Add((tick, size));
            }
            return groups;
        }

        [TestCase]
        public void TheWholeWaveComesOutWhateverHappens()
        {
            var moods = new Func<int, float>[] { _ => 0, _ => 1, _ => 0.5f, t => t / 300 % 2, t => t % 2 };
            for (int seed = 0; seed < 20; seed++)
                foreach (Func<int, float> mood in moods)
                    foreach (int wave in new[] { 1, 5, 12, 30 })
                    {
                        int total = WavePlan.Count(wave, 2);
                        var groups = Play(seed, wave, total, mood, lifeTicks: 20 * Second);
                        AssertThat(groups.Sum(g => g.Size)).IsEqual(total);
                        AssertThat(groups[0].Tick).IsEqual(0);
                        // El último puede llevarse a los dos que sobraban.
                        AssertThat(groups.SkipLast(1).All(g => g.Size is >= WaveDirector.Smallest and <= WaveDirector.Largest)).IsTrue();
                        AssertThat(groups.Last().Size is >= WaveDirector.Smallest / 2 and < WaveDirector.Largest + WaveDirector.Smallest / 2).IsTrue();
                        // Ni con todos en las últimas se espera más que esto.
                        for (int i = 1; i < groups.Count; i++)
                            AssertThat(groups[i].Tick - groups[i - 1].Tick < WaveDirector.MostHold + WaveDirector.MostCalm + 30 * Second).IsTrue();
                    }
        }

        [TestCase]
        public void AfterAPeakThereIsARest()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                // Apurados del segundo 5 al 9.
                var groups = Play(seed, 20, 60, t => t is >= 5 * Second and < 9 * Second ? 1 : 0, lifeTicks: 60 * Second);
                int before = groups.Last(g => g.Tick < 5 * Second).Tick, after = groups.First(g => g.Tick > before).Tick;
                AssertThat(after - 9 * Second is >= WaveDirector.LeastCalm and <= WaveDirector.MostCalm + 2).IsTrue();
            }
        }

        [TestCase]
        public void WithoutTroubleTheNextGroupDoesNotWait()
        {
            // Los eliminan en tres segundos: nada de quedarse mirando.
            var groups = Play(1, 3, 40, _ => 0, lifeTicks: 3 * Second);
            for (int i = 1; i < groups.Count; i++) AssertThat(groups[i].Tick - groups[i - 1].Tick).IsEqual(3 * Second);
        }

        [TestCase]
        public void TheSameSeedGivesTheSameWave() =>
            AssertThat(Play(7, 15, 62, t => t / 500 % 2, 600).SequenceEqual(Play(7, 15, 62, t => t / 500 % 2, 600))).IsTrue();

        [TestCase]
        public void TensionRisesWithTroubleAndFadesInPeace()
        {
            var tension = new Tension();
            tension.Step(100, false, true);
            AssertThat(tension.Value).IsEqual(0f); // la vida con la que empieza no cuenta
            tension.Step(100 - ZombiesMode.Heart, false, true);
            float one = tension.Value;
            AssertThat(one > 0 && one < WaveDirector.Peak).IsTrue();
            tension.Step(100 - 2 * ZombiesMode.Heart, false, true);
            AssertThat(tension.Value >= WaveDirector.Peak).IsTrue();
            float two = tension.Value;
            for (int i = 0; i < 600; i++) tension.Step(32, false, true);
            AssertThat(tension.Value).IsEqual(two); // con enemigos cerca no baja
            for (int i = 0; i < 600; i++) tension.Step(32, false, false);
            AssertThat(tension.Value).IsEqual(0f);
            for (int i = 0; i < 4; i++) tension.KilledClose();
            AssertThat(tension.Value > 0.2f && tension.Value < WaveDirector.Peak).IsTrue();
            tension.Step(1, true, false);
            AssertThat(tension.Value).IsEqual(1f); // ha caído
            tension.Step(1, true, false);
            tension.Step(ZombiesMode.Heart, false, false);
            AssertThat(tension.Value < 1).IsTrue(); // que lo levanten no es otro susto
        }
    }
}
