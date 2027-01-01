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

        [TestCase]
        public void VisibleAreaIsTheSameLookingAtAllTheWalls()
        {
            var random = new System.Random(5);
            float Next(float most) => (float)random.NextDouble() * most;
            for (int round = 0; round < 20; round++)
            {
                var map = new VisibilityMap(Enumerable.Range(0, 60).Select(_ => new Rect2(Next(2500), Next(1700), 20 + Next(300), 20 + Next(300))).ToArray());
                var eyes = new Vector2(Next(2800), Next(2000));
                foreach (Vector2 point in map.Polygon(eyes))
                {
                    Vector2 ray = (point - eyes).Normalized() * 6000;
                    if (point != eyes) AssertThat(Mathf.Abs(map.FreeDistance(eyes, ray) - eyes.DistanceTo(point)) < 1.5f || IsGrazing(map, eyes, ray)).IsTrue();
                }
            }
        }

        /// <summary>Un rayo que roza una esquina cae a un lado o al otro con el último decimal.</summary>
        private static bool IsGrazing(VisibilityMap map, Vector2 eyes, Vector2 ray) =>
            Mathf.Abs(map.FreeDistance(eyes, ray.Rotated(0.0002f)) - map.FreeDistance(eyes, ray.Rotated(-0.0002f))) > 1.5f;

        [TestCase]
        public void ClosestPointIsTheSameAsTheEngineOne()
        {
            var random = new System.Random(7);
            Vector2 Next() => new((float)random.NextDouble() * 2000, (float)random.NextDouble() * 2000);
            for (int i = 0; i < 2000; i++)
            {
                Vector2 point = Next(), a = Next(), b = i % 50 == 0 ? a : Next();
                AssertThat(Smoke.Closest(point, a, b).DistanceTo(Geometry2D.GetClosestPointToSegment(point, a, b))).IsLess(0.01f);
            }
        }

        [TestCase]
        public void ListsAreForgottenWhenSomeoneComesOrGoes()
        {
            // Lo que aprovechan SessionSystem.Players y EnemySystem.All.
            var parent = new Node();
            var child = new Node();
            int changes = 0;
            parent.ChildOrderChanged += () => changes++;
            parent.AddChild(child);
            AssertThat(changes).IsEqual(1);
            parent.RemoveChild(child);
            AssertThat(changes).IsEqual(2);
            parent.AddChild(child);
            child.Free();
            AssertThat(changes).IsEqual(4);
            parent.Free();
        }
    }
}
