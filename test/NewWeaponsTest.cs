using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que hacen distinto la silenciada y la ametralladora pesada, y que cada principal tenga su sitio.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class NewWeaponsTest
    {
        private static int Weapon(string id) => Array.FindIndex(LoadoutScreen.Catalog, w => w.Id == id);

        private static Player With(string main)
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = Loadout.WithPistol(Weapon(main));
            player.Respawn(new Vector2(-5000, -5000), 0);
            return player;
        }

        /// <summary>Anda y dispara a ráfagas, cambiando de arma por el camino.</summary>
        private static List<PlayerCommand> Commands(Player player, int count)
        {
            var random = new Random(3);
            var commands = new List<PlayerCommand>();
            var controls = new ControlState();
            for (int tick = 1; tick <= count; tick++)
            {
                if (random.Next(15) == 0) controls.Fire = !controls.Fire;
                if (random.Next(20) == 0) controls.Move = Vector2.FromAngle(random.Next(8)) * random.Next(3) / 2;
                controls.SwitchWeapon = random.Next(60) == 0;
                bool fire = player.Weapons.WantsToFire(tick, controls);
                PlayerCommand command = new PlayerCommand { Tick = tick, Move = controls.Move, Fire = fire, Reload = player.Weapons.Reloading, Weapon = player.Weapons.Index }.Quantized();
                player.Controller.Simulate(command);
                commands.Add(command);
            }
            return commands;
        }

        [TestCase]
        public void TheHeavyGunSlowsYouWhileFiringAndAMomentAfter()
        {
            Player player = With("heavy");
            WeaponData heavy = player.Weapons.Current;
            float Speed(int tick, bool fire)
            {
                Vector2 before = player.Position;
                player.Controller.Simulate(new PlayerCommand { Tick = tick, Move = Vector2.Right, Fire = fire, Weapon = player.Weapons.Index });
                return player.Position.DistanceTo(before);
            }
            float free = Speed(100, fire: true); // el freno empieza en el tick siguiente al disparo
            float[] after = Enumerable.Range(101, heavy.SlowTicks + 1).Select(t => Speed(t, fire: false)).ToArray();
            player.Free();
            AssertThat(after.SkipLast(1).All(s => Mathf.Abs(s - free * heavy.FiringSpeedShare) < 0.01f)).IsTrue();
            AssertThat(Mathf.Abs(after[^1] - free) < 0.01f).IsTrue();
        }

        [TestCase]
        public void TheSlowdownIsTheSameOnTheServerAndWhenReplayed()
        {
            Player client = With("heavy"), server = With("heavy");
            List<PlayerCommand> commands = Commands(client, 600);
            var track = new List<Vector2>();
            foreach (PlayerCommand command in commands)
            {
                server.Controller.Simulate(command);
                track.Add(server.Position);
            }
            Vector2 end = client.Position;
            // Lo que hace la predicción al corregirse: coloca y repite solo los movimientos.
            client.Position = track[^121];
            foreach (PlayerCommand command in commands.TakeLast(120)) client.Controller.Move(command);
            Vector2 replayed = client.Position;
            int slowed = commands.Count(c => server.Weapons.SpeedShareAt(c.Tick) < 1);
            client.Free();
            server.Free();
            AssertThat(end).IsEqual(track[^1]);
            AssertThat(replayed.DistanceTo(track[^1]) < 0.01f).IsTrue();
            AssertThat(slowed > 50).IsTrue(); // y que se haya frenado de verdad
        }

        /// <summary>Lo que se cuenta de una bala a quien la ve pasar por x = 300, según de cuán lejos venga.</summary>
        private static (int Tick, int Pellet, int Age) Told(string weapon, float from)
        {
            Node players = new(), enemies = new();
            var system = new ProjectileSystem();
            Node root = ((SceneTree)Engine.GetMainLoop()).Root;
            foreach (Node node in new[] { players, enemies, system }) root.AddChild(node);
            system.Configure(players, enemies);
            (int, int, int) told = default;
            int tick = 1000;
            system.Fire(1, tick, new Vector2(from, 9000), 0, LoadoutScreen.Catalog[Weapon(weapon)], rewind: 0);
            for (bool known = false; !known && tick < 1200; tick++)
            {
                system.Reveal(2, at => at.X >= 300, (_, when, pellet, _, _, _, age, _) => (told, known) = ((when - tick, pellet, age), true));
                if (!known) system.ServerStep(tick);
            }
            foreach (Node node in new[] { players, enemies, system }) node.Free();
            return told;
        }

        [TestCase]
        public void ASilencedBulletDoesNotTellHowFarItComesFrom()
        {
            (int Tick, int Pellet, int Age) near = Told("silenced", 200), far = Told("silenced", -500), loud = Told("machine_gun", 200), loudFar = Told("machine_gun", -500);
            AssertThat(near).IsEqual(far);
            AssertThat(near.Age).IsEqual(ProjectileSystem.HiddenAge);
            AssertThat(near.Tick + near.Age).IsEqual(0); // con esa suma calcula el cliente si le da
            AssertThat(loud.Age < loudFar.Age).IsTrue();
            AssertThat(Told("silenced", 300)).IsEqual((0, 0, 0)); // a quien ve al tirador, todo
        }

        [TestCase]
        public void TheSilenceCheckCatchesEveryLeak()
        {
            WeaponData silenced = LoadoutScreen.Catalog[Weapon("silenced")], rifle = LoadoutScreen.Catalog[Weapon("rifle")];
            int Leaks(Action<SilenceCheck> does)
            {
                int leaks = 0;
                var check = new SilenceCheck();
                check.Leaked += _ => leaks++;
                does(check);
                for (int t = 90; t < 150; t++) check.Snapshot(t, new[] { 1, 2 });
                return leaks;
            }
            AssertThat(Leaks(c => c.Noise(silenced))).IsEqual(1);
            AssertThat(Leaks(c => c.Noise(rifle))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(silenced, 2, 100, 5))).IsEqual(1);
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 0))).IsEqual(1); // el 3 no estaba a la vista
            AssertThat(Leaks(c => c.Shot(silenced, 2, 100, 0))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, ProjectileSystem.HiddenAge))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(rifle, 3, 100, 5))).IsEqual(0);
        }

        /// <summary>Si al ajustar números una deja de tener su sitio, se nota aquí y no jugando. Valores: D5.</summary>
        [TestCase]
        public void EveryMainIsTheFastestSomewhereAndBeatsThePistolThere()
        {
            var walks = new HashSet<string> { "machine_gun", "silenced" }; // las que se usan andando
            Player player = PlayerRulesTest.Spawn();
            WeaponData[] all = LoadoutScreen.Catalog;
            int[] rivals = Enumerable.Range(0, all.Length).Where(i => all[i].Selectable).Append(Loadout.Pistol).ToArray();
            var report = new List<string>();
            foreach (int main in rivals.Where(i => i != Loadout.Pistol))
            {
                var measure = new TimeToKill(seed: 11);
                double Seconds(int weapon) => measure.Seconds(player.Weapons, weapon, all[main].BestDistance, walks.Contains(all[main].Id), 200);
                double own = Seconds(main);
                foreach (int other in rivals.Where(i => i != main))
                    if (Seconds(other) is var s && s <= own) report.Add($"{all[other].DisplayName} ({s:0.00} s) gana a {all[main].DisplayName} ({own:0.00} s) a {all[main].BestDistance} px");
            }
            player.Free();
            AssertThat(string.Join("; ", report)).IsEqual("");
        }
    }
}
