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
        public void ABulletFromSomeoneHiddenDoesNotSayWhose()
        {
            WeaponData pistol = Weapon("pistol");
            ProjectileSystem.BulletNews News(int age, int rewind = 9) => new(99, 7, 1000 - age, 3, new Vector2(500, 0), 0, pistol, age, pistol.LifetimeTicks, rewind);
            var near = News(4).Anonymous();
            AssertThat(near.Shooter == ProjectileSystem.Nobody && near.Age == 0 && near.Pellet == 0).IsTrue();
            // El retraso exacto de cada uno diría quién es.
            AssertThat(News(4, 8).Anonymous()).IsEqual(News(4, 10).Anonymous());
            for (int rewind = 0; rewind <= ProjectileSystem.MaxRewindTicks; rewind++)
                AssertThat(News(4, rewind).Anonymous().Rewind).IsBetween(System.Math.Max(0, rewind - 1), System.Math.Min(ProjectileSystem.MaxRewindTicks, rewind + 1));
            // Lo que usa el cliente para ponerla en su instante no cambia.
            foreach (int age in new[] { 0, 4, 30, pistol.LifetimeTicks - 1 })
            {
                var (real, sent) = (News(age), News(age).Anonymous());
                AssertThat(sent.ShotTick + sent.Age).IsEqual(real.ShotTick + real.Age);
                AssertThat(sent.Life - sent.Age).IsEqual(real.Life - real.Age); // ni más lejos ni menos que de verdad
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
        public void ABlindHitNeverWaitsForTheNextMatch()
        {
            var hits = new BlindHits();
            hits.Add(1, 100, 90); // gana la partida con un disparo a ciegas
            hits.Add(2, 110, 90);
            AssertThat(hits.Due(120).Count).IsEqual(0);
            AssertThat(hits.Rest().Count).IsEqual(2); // al acabar se avisa ya
            AssertThat(hits.Due(5000).Count).IsEqual(0);
            hits.Add(1, 6000, 90);
            hits.Clear(); // empieza otra ronda
            AssertThat(hits.Due(7000).Count).IsEqual(0);
        }

        [TestCase]
        public void ABulletEndsOnScreenWhenItReallyEnds()
        {
            WeaponData shotgun = Weapon("shotgun");
            var (server, client, nobody) = (new ProjectileSystem(), new ProjectileSystem(), new Node());
            var root = ((SceneTree)Engine.GetMainLoop()).Root;
            foreach (var system in new[] { server, client })
            {
                root.AddChild(system);
                system.Configure(nobody, nobody);
            }
            int tick = 1000, together = 0, apart = 0;
            server.Fire(7, tick, new Vector2(50000, 50000), 0, shotgun, rewind: 0);
            for (int age = 0; age < shotgun.LifetimeTicks + 20; age++, tick++)
            {
                if (age == 8) server.Reveal(1, _ => true, _ => false, client.Add);
                server.ServerStep(tick);
                client.ClientStep(1, tick, _ => null);
                if (age < 8) continue;
                if (server.Count == client.Count) together++;
                else apart++;
            }
            int left = client.Count;
            server.Free();
            client.Free();
            nobody.Free();
            AssertThat(together > 0 && left == 0).IsTrue();
            AssertThat(apart).IsEqual(0);
        }

        [TestCase]
        public void ThroughSmokeIsJudgedFromWhereTheShotWasFired()
        {
            var (system, players, nobody) = (new ProjectileSystem(), new Node(), new Node());
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(system);
            Player victim = new() { Name = "2", Position = new Vector2(50600, 50000) }, shooter = new() { Name = "1", Position = new Vector2(50000, 50000) };
            players.AddChild(victim);
            players.AddChild(shooter);
            system.Configure(players, nobody);
            ProjectileSystem.HitEvent? hit = null;
            system.Hit += h => hit = h;
            system.Fire(1, 1000, shooter.Position, 0, Weapon("pistol"), rewind: 0);
            int tick = 1000;
            for (; hit == null && tick < 1090; tick++)
            {
                system.RecordHistory(tick);
                shooter.Position += new Vector2(0, 4); // tras disparar, corre
                system.ServerStep(tick);
            }
            Vector2 now = shooter.Position, fired = new(50000, 50000);
            system.Free();
            players.Free();
            nobody.Free();
            AssertThat(hit != null).IsTrue();
            AssertThat(hit.Value.Origin).IsEqual(fired);
            SmokeField Cloud(Vector2 at)
            {
                var field = new SmokeField();
                field.Add(new Smoke { Position = at, PopTick = tick - 100 });
                return field;
            }
            // Se ha metido en una nube después: le dio a la vista.
            SmokeField after = Cloud(now + new Vector2(0, 40));
            AssertThat(after.IsClear(tick, now, hit.Value.SeenAt)).IsFalse();
            AssertThat(hit.Value.ThroughSmoke(after, tick)).IsFalse();
            // Y al revés: disparó desde una nube y ya ha salido.
            AssertThat(hit.Value.ThroughSmoke(Cloud(fired + new Vector2(-60, -80)), tick)).IsTrue();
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
