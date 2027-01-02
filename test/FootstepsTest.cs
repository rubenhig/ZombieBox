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
        public void EveryStepIsHeardAndStandingStillIsNot()
        {
            GameSettings s = GameSettings.Current;
            int run = Steps(600, _ => s.PlayerSpeed), aim = Steps(600, _ => s.PlayerSpeed * s.AimSpeedShare);
            AssertThat(run).IsGreater(40);
            AssertThat(aim).IsGreater(20); // menos, porque se dan menos pasos, pero todos suenan
            AssertThat(Steps(600, _ => 0)).IsEqual(0);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void RunningInBurstsIsStillHeard()
        {
            float run = GameSettings.Current.PlayerSpeed;
            // Se para un tick justo antes de cada paso.
            AssertThat(Steps(600, i => i % 10 == 9 ? 0 : run)).IsGreater(40);
        }
    }
}
