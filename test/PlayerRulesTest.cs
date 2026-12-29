using GdUnit4;
using Godot;
using System.Collections.Generic;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que el servidor no permite. Necesita el motor, por eso va aparte de NetcodeTest.</summary>
    [TestSuite]
    public class PlayerRulesTest
    {
        private static (Player, List<int>) SpawnShooter()
        {
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player);
            var shots = new List<int>();
            player.WeaponFired += (_, _, _) => shots.Add(1);
            return (player, shots);
        }

        private static void Hold(Player player, int fromTick, int ticks, bool click = false)
        {
            for (int t = fromTick; t < fromTick + ticks; t++)
                player.Controller.Simulate(new PlayerCommand { Tick = t, Fire = !click || t % 2 == 0 }, true);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void FireRateIsEnforcedForEveryWeapon()
        {
            var (player, shots) = SpawnShooter();
            Hold(player, 0, 60, click: true); // pulsando 30 veces en un segundo
            int pistol = shots.Count;
            shots.Clear();
            player.CurrentWeapon = WeaponType.MachineGun;
            Hold(player, 100, 60);
            int machineGun = shots.Count;
            player.Free();
            AssertThat(pistol).IsEqual(4);
            AssertThat(machineGun).IsEqual(5);
        }

        [TestCase]
        [RequireGodotRuntime]
        public void DeadPlayersDoNotMoveOrShoot()
        {
            var (player, shots) = SpawnShooter();
            player.Health = 0;
            Vector2 before = player.Position;
            player.Controller.Simulate(new PlayerCommand { Tick = 10, Move = Vector2.Right, Fire = true }, true);
            Vector2 after = player.Position;
            player.Free();
            AssertThat(shots.Count).IsEqual(0);
            AssertThat(before == after).IsTrue();
        }
    }
}
