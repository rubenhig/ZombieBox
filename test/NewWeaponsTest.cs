using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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

        /// <summary>Al servidor no le llega el primer disparo de una ráfaga, así que empieza a frenar más tarde.</summary>
        [TestCase]
        public async Task ALostShotCostsOneCorrectionAndNotOnePerSnapshot()
        {
            // Fuera de la física, el movimiento usaría lo que dure el frame.
            var tree = (SceneTree)Engine.GetMainLoop();
            await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            const int Delay = 10;
            Player client = With("heavy"), server = With("heavy");
            var predictor = new Predictor();
            var snapshots = new List<(int Tick, Vector2 Position, int Weapon, int Ago)>();
            int corrections = 0;
            for (int tick = 100; tick < 220; tick++)
            {
                var command = new PlayerCommand { Tick = tick, Move = Vector2.Right, Fire = tick >= 120 && tick % 8 == 0, Weapon = client.Weapons.Index };
                client.Controller.Simulate(command);
                predictor.Record(command, client.Position);
                if (tick == 120) command.Fire = false;
                server.Controller.Simulate(command);
                (int weapon, int ago) = server.Weapons.LastSlowing(tick);
                snapshots.Add((tick, server.Position, weapon, ago));
                if (snapshots.Count <= Delay) continue;
                var old = snapshots[^(Delay + 1)];
                client.Weapons.CorrectSlowing(old.Tick, old.Weapon, old.Ago);
                float error = predictor.Reconcile(old.Tick, old.Position, tick, (from, c) =>
                {
                    client.Position = from;
                    client.Controller.Move(c);
                    return client.Position;
                }, out Vector2 corrected);
                if (error == 0) continue;
                corrections++;
                client.Position = corrected;
            }
            float apart = client.Position.DistanceTo(server.Position);
            client.Free();
            server.Free();
            AssertThat(corrections).IsEqual(1);
            AssertThat(apart < 0.01f).IsTrue();
        }

        /// <summary>Todo lo que se cuenta, en el tick en que se cuenta, de una bala que se ve por primera vez tras volar unos ticks.</summary>
        private static ProjectileSystem.BulletNews Told(string weapon, int flown, bool knowsShooter = false)
        {
            WeaponData data = LoadoutScreen.Catalog[Weapon(weapon)];
            Node nobody = new();
            var server = new ProjectileSystem();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(server);
            server.Configure(nobody, nobody);
            ProjectileSystem.BulletNews? told = null;
            const int Now = 1000;
            server.Fire(7, Now - flown, new Vector2(50000, 50000), 0, data, rewind: 9);
            for (int i = 0; i < flown; i++) server.ServerStep(Now - flown + i);
            server.Reveal(1, _ => true, _ => knowsShooter, news => told = news);
            server.Free();
            nobody.Free();
            // El sitio es donde se ve pasar y el número, al azar: lo demás se compara entero, también lo que se añada.
            return told.Value with { Id = 0, Position = default };
        }

        [TestCase]
        public void ASilencedBulletSaysTheSameHoweverFarItComesFrom()
        {
            int life = LoadoutScreen.Catalog[Weapon("silenced")].LifetimeTicks;
            var first = Told("silenced", 1);
            for (int flown = 2; flown < life; flown++) AssertThat(Told("silenced", flown)).IsEqual(first);
            AssertThat(Told("rifle", 40).Life).IsEqual(Told("rifle", 1).Life - 39); // las que se oyen acaban donde acaban
            AssertThat(Told("silenced", 40, knowsShooter: true).Age).IsEqual(40); // a quien ve al tirador, todo
        }

        [TestCase]
        public void TheSilenceCheckCatchesEveryLeak()
        {
            WeaponData silenced = LoadoutScreen.Catalog[Weapon("silenced")], rifle = LoadoutScreen.Catalog[Weapon("rifle")];
            int Leaks(Action<SilenceCheck> does, bool alive = true, int mateFallsAt = 1000, int cameraBreaksAt = 1000, int iComeBackAt = 0)
            {
                int leaks = 0;
                var check = new SilenceCheck();
                check.Leaked += _ => leaks++;
                does(check);
                (int, Vector2) me = (1, default), mate = (2, default), camera = (0, new Vector2(300, 40));
                for (int t = 90; t < 150; t++)
                    check.Snapshot(t, new[] { 1, 2 }, new[] { me, mate, camera }.Where(e => (e != mate || t < mateFallsAt) && (e != camera || t < cameraBreaksAt) && (e != me || t >= iComeBackAt)), _ => alive);
                return leaks;
            }
            AssertThat(Leaks(c => c.Noise(silenced))).IsEqual(1);
            AssertThat(Leaks(c => c.Noise(rifle))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50))).IsEqual(1); // el 3 no estaba a la vista
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), alive: false)).IsEqual(0); // asomó y cayó en el mismo tick
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), mateFallsAt: 100)).IsEqual(0); // cae el compañero que lo veía
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), mateFallsAt: 99)).IsEqual(1);
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), cameraBreaksAt: 100)).IsEqual(0); // se rompe la cámara que lo enseñaba
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), cameraBreaksAt: 99)).IsEqual(1);
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), iComeBackAt: 100)).IsEqual(0); // lo veía desde donde caí, y reaparezco
            AssertThat(Leaks(c => c.Shot(silenced, 3, 100, 50), iComeBackAt: 99)).IsEqual(1);
            AssertThat(Leaks(c => { c.CameraEnded(100); c.Shot(silenced, 3, 100, 50); })).IsEqual(0); // se enciende y se rompe en el mismo tick
            AssertThat(Leaks(c => { c.CameraEnded(99); c.Shot(silenced, 3, 100, 50); })).IsEqual(1);
            AssertThat(Leaks(c => c.Shot(silenced, 2, 100, 50))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(silenced, ProjectileSystem.Nobody, 100, silenced.LifetimeTicks))).IsEqual(0);
            AssertThat(Leaks(c => c.Shot(silenced, ProjectileSystem.Nobody, 100, 50))).IsEqual(1);
            AssertThat(Leaks(c => c.Shot(rifle, 3, 100, 50))).IsEqual(0);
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
