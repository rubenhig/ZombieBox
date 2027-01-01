using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>La cámara: qué ve, para quién, y cuándo deja de verlo.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class CameraTest
    {
        private const int Thrown = 100, On = Thrown + GadgetRules.FlightTicks, Ana = 1, Blas = 2, Carla = 3;
        private const float Body = 20, Reach = 85; // el cuerpo, y lo que puede asomar en 150 ms

        private static Sight Walled(params Rect2[] walls) => new() { Walls = new VisibilityMap(walls.Append(new Rect2(5000, 5000, 64, 64))) };
        /// <summary>Ana y Blas van juntos; Carla, contra ellos.</summary>
        private static CameraField Field() => new() { TeamOf = id => id == Carla ? 2 : 1 };
        private static SpyCamera Put(CameraField field, int owner, Vector2 at = default, int tick = Thrown) => field.Throw(owner, at, at, tick, tick);
        private static bool Sees(Sight sight, Vector2 target, int tick = On) => sight.Clarity(tick, SpyCamera.EyesAt(Vector2.Zero), target, Body) > 0;
        private static bool Knows(Sight sight, Vector2 target, int tick = On) => sight.Knows(tick, SpyCamera.EyesAt(Vector2.Zero), target, Reach);

        [TestCase]
        public void ItSeesAllAroundUpToItsRange()
        {
            Sight sight = Walled();
            for (int i = 0; i < 16; i++)
            {
                Vector2 way = Vector2.FromAngle(Mathf.Tau * i / 16);
                AssertThat(Sees(sight, way * (SpyCamera.Range - 1)) && Knows(sight, way * SpyCamera.Range)).IsTrue();
                AssertThat(Sees(sight, way * (SpyCamera.Range + 1))).IsFalse();
                // El servidor se adelanta un poco, pero no más.
                AssertThat(Knows(sight, way * (SpyCamera.Range + VisibilityMap.PeekMargin + 1))).IsFalse();
            }
            // Ni siquiera en un mapa sin paredes ve más lejos.
            AssertThat(Knows(new Sight(), new Vector2(600, 0))).IsFalse();
        }

        [TestCase]
        public void WallsStopIt()
        {
            Sight sight = Walled(new Rect2(100, -300, 40, 600));
            AssertThat(Sees(sight, new Vector2(200, 0)) || Knows(sight, new Vector2(200, 0))).IsFalse();
            AssertThat(Sees(sight, new Vector2(-200, 0)) && Knows(sight, new Vector2(-200, 0))).IsTrue();
        }

        [TestCase]
        public void SmokeCoversIt()
        {
            Sight sight = Walled();
            sight.Smokes.Add(new Smoke { Position = new Vector2(170, 0), PopTick = On - 60 });
            AssertThat(Sees(sight, new Vector2(310, 0)) || Knows(sight, new Vector2(310, 0))).IsFalse();
            AssertThat(Sees(sight, new Vector2(0, 250)) && Knows(sight, new Vector2(0, 250))).IsTrue();
            // Con ella dentro, solo lo que tiene pegado. Y al deshacerse vuelve a ver.
            sight.Smokes.Add(new Smoke { PopTick = On - 60 });
            AssertThat(Sees(sight, new Vector2(0, 250)) || Knows(sight, new Vector2(0, 250))).IsFalse();
            AssertThat(Knows(sight, new Vector2(0, SmokeField.Near - 1))).IsTrue();
            AssertThat(Knows(sight, new Vector2(0, 250), On + 1000)).IsTrue();
        }

        [TestCase]
        public void WhoseItIsIsAskedOncePerTick()
        {
            int asked = 0, blas = 1;
            var field = new CameraField { TeamOf = id => { asked++; return id == Blas ? blas : 1; } };
            SpyCamera camera = Put(field, Ana);
            for (int i = 0; i < 50; i++) AssertThat(field.Of(Blas, On).Any() && field.IsSide(Carla, camera, On)).IsTrue();
            AssertThat(asked).IsEqual(3);
            // Cambiar de equipo cuenta desde el tick siguiente; poner o quitar una, al momento.
            blas = 2;
            AssertThat(field.Of(Blas, On + 1).Any()).IsFalse();
            Put(field, Blas, default, On + 1);
            AssertThat(field.Of(Blas, On + 1 + GadgetRules.FlightTicks).Count()).IsEqual(1);
            field.Remove(c => c.Owner == Blas);
            AssertThat(field.Of(Blas, On + 1 + GadgetRules.FlightTicks).Any()).IsFalse();
        }

        [TestCase]
        public void TheWholeTeamSeesThroughItAndNobodyElse()
        {
            CameraField field = Field();
            SpyCamera camera = Put(field, Ana);
            AssertThat(field.Of(Ana, On).Single()).IsSame(camera);
            AssertThat(field.Of(Blas, On).Single()).IsSame(camera);
            AssertThat(field.Of(Carla, On).Any()).IsFalse();
            // A un rival no se le dice de quién es ni cuándo se acaba.
            CameraNews rival = CameraNews.ForRival(camera, On), side = CameraNews.ForSide(camera);
            AssertThat(rival.Owner == 0 && rival.EndTick == int.MaxValue).IsTrue();
            // Ni su número dice cuántas se han puesto: no van seguidos.
            CameraField many = Field();
            int[] ids = Enumerable.Range(0, 20).Select(i => Put(many, Ana, default, Thrown + i).Id).ToArray();
            AssertThat(ids.Distinct().Count()).IsEqual(20);
            AssertThat(ids.Zip(ids.Skip(1), (a, b) => b - a).All(d => d == 1)).IsFalse();
            AssertThat(side.Owner == Ana && side.EndTick == camera.EndTick).IsTrue();
        }

        [TestCase]
        public void ItWorksFromLandingUntilItExpires()
        {
            CameraField field = Field();
            Put(field, Ana);
            AssertThat(field.Of(Ana, On - 1).Any()).IsFalse();
            AssertThat(field.Of(Ana, On).Any() && field.Of(Ana, On + SpyCamera.LifeTicks - 1).Any()).IsTrue();
            AssertThat(field.Of(Ana, On + SpyCamera.LifeTicks).Any()).IsFalse();
            AssertThat(SpyCamera.LifeTicks).IsEqual(40 * 60);
        }

        [TestCase]
        public void ANewOneReplacesTheOldOne()
        {
            CameraField field = Field();
            SpyCamera old = Put(field, Ana), mate = Put(field, Blas), next = Put(field, Ana, new Vector2(500, 0), 400);
            AssertThat(old.IsOver(400) && !old.Broken).IsTrue();
            AssertThat(field.Of(Ana, 400 + GadgetRules.FlightTicks).SequenceEqual(new[] { mate, next })).IsTrue();
            field.EndOf(Ana, 500); // cae su dueño
            AssertThat(field.Of(Ana, 500).Single()).IsSame(mate);
        }

        [TestCase]
        public void OneRivalShotBreaksIt()
        {
            CameraField field = Field();
            SpyCamera camera = Put(field, Ana);
            (Vector2 from, Vector2 to) = (new Vector2(-30, 10), new Vector2(30, 10));
            AssertThat(field.Shoot(Carla, from, to, On - 1).Count).IsEqual(0); // aún vuela
            AssertThat(field.Shoot(Blas, from, to, On).Count + field.Shoot(Ana, from, to, On).Count).IsEqual(0);
            AssertThat(field.Shoot(Carla, from + new Vector2(0, 20), to + new Vector2(0, 20), On).Count).IsEqual(0); // pasa de largo
            AssertThat(field.Shoot(Carla, from, to, On).Single()).IsSame(camera);
            AssertThat(camera.Broken && !camera.IsOn(On)).IsTrue();
            AssertThat(field.Shoot(Carla, from, to, On + 1).Count).IsEqual(0);
        }

        [TestCase]
        public void AFlashSwitchesItOffForFiveSeconds()
        {
            CameraField field = Field();
            SpyCamera camera = Put(field, Ana);
            Sight map = Walled(new Rect2(100, -300, 40, 600));
            AssertThat(field.Blind(new Vector2(200, 0), 350, map, On + 10)).IsEqual(0); // tras la pared
            AssertThat(field.Blind(new Vector2(-200, 0), 150, map, On + 10)).IsEqual(0); // lejos
            AssertThat(field.Blind(new Vector2(-200, 0), 350, map, On + 10)).IsEqual(1);
            AssertThat(camera.IsOn(On + 10) || camera.IsOn(On + 309)).IsFalse();
            AssertThat(camera.IsOn(On + 310) && !camera.Broken).IsTrue();
        }

        [TestCase]
        public void BotsPutItWhereTheyCannotSee()
        {
            // Aquí, al otro lado del hueco de la pared.
            var map = new VisibilityMap(new[] { new Rect2(200, -1000, 40, 950), new Rect2(200, 50, 40, 950) });
            Vector2 spot = BotCameras.BestSpot(map, Vector2.Zero, null).Value;
            AssertThat(spot.X).IsGreater(200f);
        }
    }
}
