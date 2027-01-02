using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Apuntar a quien se ve: a la cabeza, al pecho o a los pies se le da igual, sin ayudar a quien apunta fuera.</summary>
    [TestSuite]
    public class SilhouetteTest
    {
        private static readonly Vector2 Target = new(1000, 1000);
        private static readonly float[] Heights = { 5, 45, 85 }; // pies, pecho y cabeza

        /// <summary>Cuánto se corre el rayo por cada píxel que sube: la cámara mira desde el sur, a 60 grados, y abre hacia los lados y hacia el fondo.</summary>
        private static readonly Vector2[] Slopes = { new(0, 0.577f), new(0.3f, 0.5f), new(-0.3f, 0.5f), new(0.2f, 0.75f), new(-0.2f, 0.4f) };

        private static Silhouette Person(Vector2 at, float size = 1, float clarity = 1) => new(at, size, clarity);

        /// <summary>A dónde se apunta con el ratón sobre ese punto del aire.</summary>
        private static Vector2 Aim(Vector2 at, float height, Vector2 slope, params Silhouette[] people)
        {
            Vector2 floor = at - slope * height;
            return Silhouette.Aim(floor, floor + slope * Space3D.GunHeight, people.OrderBy(p => p.Place.Y).ToList());
        }

        /// <summary>Lo que se sabía antes de quién hay debajo: nada.</summary>
        private static Vector2 Before(Vector2 at, float height, Vector2 slope) => Aim(at, height, slope);

        /// <summary>De las balas que puede dar el arma quieta, repartidas por toda su dispersión, las que aciertan.</summary>
        private static float Hits(WeaponData gun, Vector2 shooter, Vector2 aim)
        {
            const int shots = 41;
            int hits = 0;
            for (int i = 0; i < shots; i++)
            {
                float off = Mathf.DegToRad(gun.SpreadDegrees) * (i / (shots - 1f) * 2 - 1);
                Vector2 way = (aim - shooter).Normalized().Rotated(off);
                if (Geometry2D.GetClosestPointToSegment(Target, shooter, shooter + way * 2000).DistanceTo(Target) <= ProjectileSystem.PlayerRadius) hits++;
            }
            return hits / (float)shots;
        }

        [TestCase]
        [RequireGodotRuntime]
        public void HeadChestAndFeetHitFromEveryDirection()
        {
            WeaponData rifle = LoadoutScreen.Catalog.First(w => w.Id == "rifle");
            foreach (float distance in new[] { 120f, 300f, 600f, 900f })
                foreach (float height in Heights)
                {
                    float before = 0, after = 0, worst = 1;
                    for (int way = 0; way < 16; way++)
                        foreach (Vector2 slope in Slopes)
                        {
                            Vector2 shooter = Target + Vector2.FromAngle(way * Mathf.Tau / 16) * distance;
                            before += Hits(rifle, shooter, Before(Target, height, slope));
                            float now = Hits(rifle, shooter, Aim(Target, height, slope, Person(Target)));
                            after += now;
                            worst = Mathf.Min(worst, now);
                        }
                    float all = 16 * Slopes.Length, straight = Hits(rifle, Target + Vector2.Right * distance, Target);
                    GD.Print($"SILUETA rifle a {distance}, ratón a {height} de alto: {before / all:P0} antes, {after / all:P0} ahora, {worst:P0} en la peor dirección");
                    AssertThat(worst).IsGreaterEqual(straight - 0.03f);
                }
        }

        [TestCase]
        public void OutsideTheSilhouetteNothingChanges()
        {
            foreach (Vector2 slope in Slopes)
            {
                Vector2 aside = slope.Orthogonal().Normalized();
                foreach (float side in new[] { -60f, -30, -Silhouette.Side, Silhouette.Side, 30, 60 })
                    foreach (float height in Heights)
                        AssertThat(Aim(Target + aside * side, height, slope, Person(Target))).IsEqual(Before(Target + aside * side, height, slope));
                foreach (float height in new[] { -60f, Silhouette.Bottom - 1, Silhouette.Top + 1, 130 })
                    AssertThat(Aim(Target, height, slope, Person(Target))).IsEqual(Before(Target, height, slope));
            }
        }

        [TestCase]
        public void MissingToOneSideStaysMissed()
        {
            foreach (Vector2 slope in Slopes)
                foreach (float side in new[] { -15f, -8, 8, 15 })
                    foreach (float height in Heights)
                    {
                        Vector2 aside = slope.Orthogonal().Normalized(), aim = Aim(Target + aside * side, height, slope, Person(Target));
                        AssertThat(Mathf.Abs((aim - Target).Dot(aside) - side) < 0.01f).IsTrue();
                    }
        }

        [TestCase]
        public void WhoIsNotSeenWellIsNotGivenAway()
        {
            foreach (float clarity in new[] { 0f, 0.3f, 0.6f, 0.8f })
                foreach (float height in Heights)
                    AssertThat(Aim(Target, height, Slopes[0], Person(Target, 1, clarity))).IsEqual(Before(Target, height, Slopes[0]));
        }

        [TestCase]
        public void TheOneInFrontCountsAndABigOneIsBiggerToo()
        {
            // La cabeza de quien está delante tapa los pies de quien está detrás.
            Vector2 slope = Slopes[0], behind = Target + Vector2.Up * 40;
            AssertThat(Aim(Target, 70, slope, Person(Target), Person(behind)).DistanceTo(Target) < 0.01f).IsTrue();
            AssertThat(Aim(Target, 140, slope, Person(Target, 1.8f)).DistanceTo(Target) < 0.01f).IsTrue();
            AssertThat(Aim(Target, 140, slope, Person(Target))).IsEqual(Before(Target, 140, slope));
        }

        /// <summary>Pasar el ratón despacio por encima de uno, de dos que se tapan y de un zombi grande: el punto avanza sin dar saltos.</summary>
        [TestCase]
        public void CrossingTheEdgesDoesNotJump()
        {
            Silhouette[][] scenes =
            {
                new[] { Person(Target) },
                new[] { Person(Target), Person(Target + new Vector2(14, -30)) },
                new[] { Person(Target, 1.8f), Person(Target + new Vector2(-20, 25)) },
            };
            const float step = 0.25f;
            float worst = 0;
            foreach (Silhouette[] people in scenes)
                foreach (Vector2 slope in Slopes)
                    for (int line = -40; line <= 40; line += 4)
                        foreach (Vector2 way in new[] { Vector2.Right, Vector2.Down, new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f) })
                        {
                            Vector2? last = null;
                            for (float t = -160; t <= 160; t += step)
                            {
                                Vector2 floor = Target + way.Orthogonal() * line + way * t + Vector2.Up * 20;
                                Vector2 aim = Silhouette.Aim(floor, floor + slope * Space3D.GunHeight, people.OrderBy(p => p.Place.Y).ToList());
                                if (last is { } from) worst = Mathf.Max(worst, aim.DistanceTo(from) / step);
                                last = aim;
                            }
                        }
            GD.Print($"SILUETA al cruzar un borde, el punto corre como mucho {worst:0.0} veces lo que el ratón");
            AssertThat(worst).IsLess(9);
        }
    }
}
