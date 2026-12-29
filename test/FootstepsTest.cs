using GdUnit4;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class FootstepsTest
    {
        private static int Steps(int ticks, System.Func<int, float> speed)
        {
            float walked = 0;
            int steps = 0;
            for (int i = 0; i < ticks; i++) if (Footsteps.Advance(ref walked, speed(i), 60)) steps++;
            return steps;
        }

        [TestCase]
        [RequireGodotRuntime]
        public void RunningIsHeardAndWalkingIsNot()
        {
            float run = GameSettings.Current.PlayerSpeed;
            AssertThat(Steps(600, _ => run)).IsGreater(40);
            AssertThat(Steps(600, _ => run * Footsteps.WalkShare)).IsEqual(0);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void RunningInBurstsIsStillHeard()
        {
            float run = GameSettings.Current.PlayerSpeed;
            // Se para o camina un tick justo antes de cada paso.
            AssertThat(Steps(600, i => i % 10 == 9 ? 0 : run)).IsGreater(40);
            AssertThat(Steps(600, i => i % 10 == 9 ? run * Footsteps.WalkShare : run)).IsGreater(40);
        }
    }
}
