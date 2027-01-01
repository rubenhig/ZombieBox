using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class GazeTest
    {
        private readonly float _degrees = GameSettings.Current.VisionDegrees;

        // El juego usa 360; las cuentas de los lados solo se notan con menos.
        [BeforeTest]
        public void Narrow() => GameSettings.Current.VisionDegrees = 210;

        [AfterTest]
        public void Restore() => GameSettings.Current.VisionDegrees = _degrees;

        [TestCase]
        public void TheGameShowsEverythingAround()
        {
            Restore();
            AssertThat(_degrees).IsEqual(360f);
            foreach (float degrees in new[] { 0f, 90, -120, 180 })
            {
                AssertThat(At(degrees, 800)).IsEqual(1f);
                AssertThat(Gaze.Reaches(Vector2.Zero, 1, Vector2.FromAngle(1 + Mathf.DegToRad(degrees)) * 1500)).IsTrue();
            }
        }

        private static float At(float degrees, float distance, float facing = 0) =>
            Gaze.Clarity(new Vector2(50, 80), facing, new Vector2(50, 80) + Vector2.FromAngle(facing + Mathf.DegToRad(degrees)) * distance);

        [TestCase]
        public void SharpInFrontAndNothingBehind()
        {
            AssertThat(At(0, 800)).IsEqual(1f);
            AssertThat(At(60, 800)).IsEqual(1f);
            AssertThat(At(180, 800)).IsEqual(0f);
            AssertThat(At(-120, 800)).IsEqual(0f);
        }

        [TestCase]
        public void FadesAtTheSides()
        {
            float half = GameSettings.Current.VisionDegrees / 2;
            float nearer = At(half - 25, 800), farther = At(-(half - 10), 800);
            AssertThat(nearer < 1 && nearer > farther && farther > 0).IsTrue();
        }

        [TestCase]
        public void AlwaysNoticesWhoIsVeryClose() => AssertThat(At(180, 60)).IsEqual(1f);

        [TestCase]
        public void ServerSendsALittleMoreThanIsSeenButNotTheBack()
        {
            bool Reaches(float degrees, float distance) => Gaze.Reaches(Vector2.Zero, 0, Vector2.FromAngle(Mathf.DegToRad(degrees)) * distance);
            float half = GameSettings.Current.VisionDegrees / 2;
            AssertThat(Reaches(half + 10, 800)).IsTrue();
            AssertThat(Reaches(180, 800)).IsFalse();
            AssertThat(Reaches(180, 200)).IsTrue();
        }

        [TestCase]
        public void WorksWhereTheAngleWrapsAround()
        {
            AssertThat(At(10, 800, facing: Mathf.Pi - 0.05f)).IsEqual(1f);
            AssertThat(At(180, 800, facing: -Mathf.Pi + 0.05f)).IsEqual(0f);
        }
    }
}
