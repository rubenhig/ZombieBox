using GdUnit4;
using Godot;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que el servidor no permite. Necesita el motor, por eso va aparte de NetcodeTest.</summary>
    [TestSuite]
    public class PlayerRulesTest
    {
        public static Player Spawn()
        {
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player);
            return player;
        }

        /// <summary>Lo que hacen los controles y el arma juntos, como en el juego.</summary>
        private static bool Step(Player player, int tick, bool trigger, bool switchWeapon = false)
        {
            bool fire = player.Weapons.WantsToFire(tick, new ControlState { Fire = trigger, SwitchWeapon = switchWeapon });
            return player.Controller.Simulate(new PlayerCommand { Tick = tick, Fire = fire, Reload = player.Weapons.Reloading, Weapon = player.Weapons.Index });
        }

        [TestCase]
        [RequireGodotRuntime]
        public void WeaponsFireAtTheirRate()
        {
            Player player = Spawn();
            player.Weapons.Carried = new Loadout(Loadout.Pistol, 1);
            int clicking = 0, holding = 0, machineGun = 0;
            for (int t = 0; t < 60; t++) if (Step(player, t, trigger: t % 2 == 0)) clicking++;
            for (int t = 200; t < 260; t++) if (Step(player, t, trigger: t > 200)) holding++;
            Step(player, 300, false, switchWeapon: true);
            for (int t = 301; t < 361; t++) if (Step(player, t, trigger: true)) machineGun++;
            player.Free();
            AssertThat(clicking).IsEqual(4);
            AssertThat(holding).IsEqual(1); // semiautomática: una por pulsación
            AssertThat(machineGun).IsEqual(9);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void WithASlowConnectionYouTouchWhatYouSee()
        {
            Player other = Spawn();
            var players = new Node();
            other.GetParent().RemoveChild(other);
            players.AddChild(other);
            var enemies = new Node();
            var system = new ProjectileSystem();
            system.Configure(players, enemies);
            for (int t = 0; t <= 100; t++)
            {
                other.Position = new Vector2(t, 0);
                system.RecordHistory(t);
            }
            float At(int view) => system.RivalsAt(-1, view, 101, (_, _) => true).Single().Position.X;
            AssertThat(At(66)).IsEqual(66f); // 35 ticks: más de lo que se permite a una bala
            AssertThat(At(0)).IsEqual(101f - ProjectileSystem.MaxTouchRewindTicks); // pero no cualquier cosa
            // Con quien no se le ha enviado no choca: en su pantalla no hay nadie.
            AssertThat(system.RivalsAt(-1, 66, 101, (_, tick) => tick != 66).Any()).IsFalse();
            system.Free();
            players.Free();
            enemies.Free();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void ServerRejectsShotsFasterThanTheWeapon()
        {
            Player player = Spawn();
            int accepted = 0;
            // Un cliente tramposo pide disparar en cada tick y cambia de arma sin parar.
            for (int t = 0; t < 60; t++)
                if (player.Controller.Simulate(new PlayerCommand { Tick = t, Fire = true, Weapon = t % 2 })) accepted++;
            bool unknownWeapon = player.Controller.Simulate(new PlayerCommand { Tick = 200, Weapon = 99 });
            int index = player.Weapons.Index;
            player.Free();
            AssertThat(accepted <= 9).IsTrue();
            AssertThat(unknownWeapon).IsFalse();
            AssertThat(index < 2).IsTrue();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void PlayersCannotWalkThroughARival()
        {
            Player player = Spawn();
            Vector2 start = player.Position, rival = start + new Vector2(100, 0);
            int asked = -1;
            player.Controller.RivalsAt = view => { asked = view; return new[] { (rival, 20f) }; };
            float closest = 999;
            for (int tick = 0; tick < 120; tick++)
            {
                player.Controller.Move(new PlayerCommand { Tick = tick, ViewTick = tick - 10, Move = Vector2.Right });
                closest = Mathf.Min(closest, player.Position.DistanceTo(rival));
            }
            Vector2 end = player.Position;
            player.Free();
            AssertThat(asked).IsEqual(109); // choca con lo que veía, no con el presente
            AssertThat(closest > 35).IsTrue();
            AssertThat(end.X < rival.X).IsTrue();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void EverySkinHasAllItsPoses()
        {
            AssertThat(CharacterSkins.Count).IsEqual(8);
            for (int skin = 0; skin < CharacterSkins.Count; skin++)
                foreach (string pose in new[] { "gun", "machine", "reload", "stand" })
                    AssertThat(CharacterSkins.Get(skin, pose)).IsNotNull();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void EmptyMagazineForcesAReload()
        {
            Player player = Spawn(); // con la metralleta en la mano
            int magazine = player.Weapons.Current.MagazineSize, shots = 0, tick = 1;
            while (!player.Weapons.Reloading) if (Step(player, tick++, true)) shots++;
            int reloadStart = tick;
            while (!Step(player, tick, true)) tick++;
            int reloadTicks = player.Weapons.Current.ReloadTicks;
            player.Free();
            AssertThat(shots).IsEqual(magazine);
            AssertThat(Mathf.Abs(tick - reloadStart - reloadTicks) <= 1).IsTrue();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void LosingPacketsDoesNotDesyncTheMagazine()
        {
            Player client = Spawn(), server = Spawn();
            var rng = new System.Random(1);
            int fired = 0, rejected = 0, lost = 0;
            for (int t = 0; t < 3600; t++)
            {
                bool fire = client.Weapons.WantsToFire(t, new ControlState { Fire = t % 200 < 150, SwitchWeapon = t % 700 == 0 });
                var command = new PlayerCommand { Tick = t, Fire = fire, Reload = client.Weapons.Reloading, Weapon = client.Weapons.Index };
                client.Controller.Simulate(command);
                if (rng.NextDouble() < 0.05) { lost++; continue; } // no llega al servidor
                bool accepted = server.Controller.Simulate(command);
                if (fire) fired++;
                if (fire && !accepted) rejected++;
            }
            client.Free();
            server.Free();
            AssertThat(lost > 100 && fired > 100).IsTrue();
            AssertThat(rejected).IsEqual(0);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void DeadPlayersDoNotMoveOrShoot()
        {
            Player player = Spawn();
            player.Health = 0;
            bool fired = player.Controller.Simulate(new PlayerCommand { Tick = 10, Move = Vector2.Right, Fire = true });
            Vector2 position = player.Position;
            player.Free();
            AssertThat(fired).IsFalse();
            AssertThat(position == Vector2.Zero).IsTrue();
        }
    }
}
