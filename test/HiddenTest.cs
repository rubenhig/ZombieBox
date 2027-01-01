using GdUnit4;
using Godot;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>De lo que se le cuenta a un jugador no se puede sacar dónde está alguien a quien no ve.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class HiddenTest
    {
        private static WeaponData Weapon(string name) => GD.Load<WeaponData>($"res://resources/weapons/{name}.tres");

        [TestCase]
        public void ABulletFromSomeoneHiddenDoesNotTellWhereItStarted()
        {
            WeaponData pistol = Weapon("pistol");
            ProjectileSystem.BulletNews News(int age) => new(99, 7, 1000 - age, 3, new Vector2(500, 0), 0, pistol, age, pistol.LifetimeTicks, 9);
            // La misma bala, vista en el mismo sitio y tick, salga de cerca o de lejos.
            var near = News(4).Anonymous();
            AssertThat(near).IsEqual(News(9).Anonymous());
            AssertThat(near.Shooter == ProjectileSystem.Nobody && near.Age == 0 && near.Pellet == 0).IsTrue();
            // Lo que usa el cliente para ponerla en su instante no cambia.
            foreach (int age in new[] { 0, 4, 30, pistol.LifetimeTicks - 1 })
            {
                var (real, sent) = (News(age), News(age).Anonymous());
                AssertThat(sent.ShotTick + sent.Age).IsEqual(real.ShotTick + real.Age);
                AssertThat(sent.Life).IsBetween(real.Life - real.Age, real.Life - real.Age + 15);
                AssertThat(sent.Id).IsEqual(real.Id);
            }
        }

        [TestCase]
        public void ABlindHitIsToldOncePerShotAndNeverEarlier()
        {
            var hits = new BlindHits();
            hits.Add(1, 100, 25); // tres perdigones del mismo disparo
            hits.Add(1, 100, 25);
            hits.Add(1, 100, 25);
            hits.Add(2, 110, 90);
            AssertThat(Enumerable.Range(100, 25).Sum(t => hits.Due(t).Count)).IsEqual(0);
            var told = hits.Due(125);
            AssertThat(told.Count == 1 && told[0] == (1, 100)).IsTrue();
            AssertThat(hits.Due(126).Count).IsEqual(0);
            AssertThat(hits.Due(200).Count).IsEqual(1);
        }

        [TestCase]
        public void AThrowFromSomeoneHiddenLooksTheSameFromAnyDistance()
        {
            Smoke From(float distance) => new() { From = new Vector2(-distance, 0), Position = new Vector2(100, 0), StartTick = 200, PopTick = 230 };
            for (int tick = 230 - Smoke.FallTicks; tick <= 230; tick++)
                AssertThat(From(50).Falling(tick)).IsEqual(From(350).Falling(tick));
            AssertThat(From(350).Falling(230)).IsEqual(new Vector2(100, 0));
        }

        [TestCase]
        public void OnlyBeingAliveIsSharedWithEveryone()
        {
            var player = new Player();
            var other = new Player();
            player.Health = 0;
            other.Life = player.Life;
            bool dead = !other.IsAlive;
            player.StartWith(50);
            other.Life = player.Life;
            bool born = other.Health == 50;
            int before = player.Life;
            player.Health = 20;
            bool same = player.Life == before;
            player.Free();
            other.Free();
            AssertThat(dead && born && same).IsTrue();
        }
    }
}
