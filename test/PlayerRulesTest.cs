using GdUnit4;
using Godot;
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
            bool fire = player.Weapons.WantsToFire(tick, trigger, switchWeapon);
            return player.Controller.Simulate(new PlayerCommand { Tick = tick, Fire = fire, Weapon = player.Weapons.Index });
        }

        [TestCase]
        [RequireGodotRuntime]
        public void WeaponsFireAtTheirRate()
        {
            Player player = Spawn();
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
