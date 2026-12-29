using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class VisibilityTest
    {
        // Una pared vertical de x 100 a 164, y 0 a 400.
        private static readonly VisibilityMap Map = new(new[] { new Rect2(100, 0, 64, 400) });

        [TestCase]
        public void WallsBlockSight()
        {
            AssertThat(Map.LineOfSight(new Vector2(0, 200), new Vector2(300, 200))).IsFalse();
            AssertThat(Map.LineOfSight(new Vector2(0, 200), new Vector2(90, 200))).IsTrue();
            AssertThat(Map.LineOfSight(new Vector2(0, 500), new Vector2(300, 500))).IsTrue();
        }

        [TestCase]
        public void SomeoneAboutToPeekIsSentButNotSomeoneDeepBehind()
        {
            var viewer = new Vector2(0, 430);
            // A 20 px de asomar por abajo: cuenta como visible para que no aparezca de golpe.
            AssertThat(Map.CanSee(viewer, new Vector2(200, 385), 65, 85)).IsTrue();
            AssertThat(Map.CanSee(new Vector2(0, 200), new Vector2(300, 200), 65, 85)).IsFalse();
        }

        [TestCase]
        public void VisibleAreaStopsAtTheWall()
        {
            var polygon = Map.Polygon(new Vector2(0, 200)).ToArray();
            AssertThat(Geometry2D.IsPointInPolygon(new Vector2(90, 200), polygon)).IsTrue();
            AssertThat(Geometry2D.IsPointInPolygon(new Vector2(300, 200), polygon)).IsFalse();
            AssertThat(Geometry2D.IsPointInPolygon(new Vector2(-300, 200), polygon)).IsTrue();
        }
    }
}
