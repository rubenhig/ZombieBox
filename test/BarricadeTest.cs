using GdUnit4;
using Godot;
using System;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class BarricadeTest
    {
        private static readonly Rect2 Bounds = new(0, 0, 1280, 640);
        private static readonly Vector2[] Nobody = Array.Empty<Vector2>();
        /// <summary>Dos paredes con un pasillo entre ellas, desde y = 256, del ancho indicado.</summary>
        private static Rect2[] Corridor(float width) => new[] { new Rect2(320, 0, 640, 256), new Rect2(320, 256 + width, 640, 640) };

        [TestCase]
        public void SnapsToTheGridInFrontOfThePlayer()
        {
            Rect2 right = BarricadeRules.Place(new Vector2(203, 311), 0.2f), up = BarricadeRules.Place(new Vector2(203, 311), -Mathf.Pi / 2);
            AssertThat(right.Size).IsEqual(new Vector2(24, 128));
            AssertThat(right.GetCenter()).IsEqual(new Vector2(288, 320));
            AssertThat(up.Size).IsEqual(new Vector2(128, 24));
            AssertThat(up.GetCenter()).IsEqual(new Vector2(192, 224));
        }

        [TestCase]
        public void NarrowsACorridorButNeverClosesIt()
        {
            var wall = new Rect2(640 - 12, 256, 24, 128);
            AssertThat(BarricadeRules.Fits(wall, Bounds, Corridor(192), Nobody)).IsTrue();
            AssertThat(BarricadeRules.Fits(wall, Bounds, Corridor(128), Nobody)).IsFalse();
            // Con otra enfrente ya no queda hueco.
            Rect2[] withAnother = Corridor(192).Append(new Rect2(640 - 12, 320 + 64, 24, 64)).ToArray();
            AssertThat(BarricadeRules.Fits(new Rect2(640 - 12, 256, 24, 128), Bounds, withAnother, Nobody)).IsFalse();
        }

        [TestCase]
        public void ChecksAWholeMapQuickly()
        {
            // El servidor lo hace dentro de un tick de 16 ms.
            var bounds = new Rect2(0, 0, 2560, 1536);
            Rect2[] walls = Enumerable.Range(0, 30).Select(i => new Rect2(128 + i % 6 * 400, 128 + i / 6 * 256, 192, 64)).ToArray();
            var rect = new Rect2(1088, 224, 24, 128);
            BarricadeRules.Fits(rect, bounds, walls, Nobody);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) BarricadeRules.Fits(rect, bounds, walls, Nobody);
            double each = watch.Elapsed.TotalMilliseconds / 20;
            GD.Print($"BarricadeRules.Fits: {each:F2} ms");
            AssertThat(each < 8).IsTrue();
        }

        [TestCase]
        public void SlidesAlongUntilItFits()
        {
            var wall = new[] { new Rect2(0, 0, 64, 640) };
            Rect2 rect = BarricadeRules.Place(new Vector2(100, 400), -Mathf.Pi / 2); // de x 32 a 160: pisa la pared
            Rect2 moved = BarricadeRules.Slide(rect, Bounds, wall, Nobody);
            AssertThat(rect.Position.X).IsEqual(32f);
            AssertThat(moved.Position.X).IsEqual(64f);
            AssertThat(BarricadeRules.Fits(moved, Bounds, wall, Nobody)).IsTrue();
        }

        [TestCase]
        public void DoesNotFitOnPeopleOrWalls()
        {
            var rect = new Rect2(100, 300, 128, 24);
            AssertThat(BarricadeRules.Fits(rect, Bounds, Array.Empty<Rect2>(), Nobody)).IsTrue();
            AssertThat(BarricadeRules.Fits(rect, Bounds, Array.Empty<Rect2>(), new[] { new Vector2(150, 335) })).IsFalse();
            AssertThat(BarricadeRules.Fits(rect, Bounds, new[] { new Rect2(200, 280, 64, 64) }, Nobody)).IsFalse();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void BlocksMovementAndSightOnlyBetweenItsTicks()
        {
            Player player = PlayerRulesTest.Spawn();
            var level = new TextLevel { Layout = "####################\n#..................#\n#..................#\n####################" };
            Node root = ((SceneTree)Engine.GetMainLoop()).Root;
            var barricades = new BarricadeSystem();
            root.AddChild(level);
            root.AddChild(barricades);
            barricades.Configure(level);
            Barricade b = barricades.Set(1, new Rect2(300, 64, 24, 128), readyTick: 100, goneTick: 200, health: 150);

            float WalkTo(int tick)
            {
                barricades.SetTick(tick);
                player.Position = new Vector2(200, 128);
                for (int i = 0; i < 240; i++) player.Controller.Move(new PlayerCommand { Tick = tick, Move = Vector2.Right });
                return player.Position.X;
            }
            bool Sees() => level.Visibility.LineOfSight(new Vector2(200, 128), new Vector2(500, 128));

            (float before, bool seesBefore) = (WalkTo(99), Sees());
            (float during, bool seesDuring) = (WalkTo(100), Sees());
            (float after, bool seesAfter) = (WalkTo(200), Sees());
            foreach (Node node in new Node[] { player, barricades, level }) node.Free();
            AssertThat(before > 400 && after > 400).IsTrue();
            AssertThat(during < 281).IsTrue();
            AssertThat(seesBefore && !seesDuring && seesAfter).IsTrue();
        }
    }
}
