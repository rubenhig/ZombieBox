using GdUnit4;
using Godot;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class LoadoutTest
    {
        private static int Weapon(string name) => System.Array.FindIndex(LoadoutScreen.Catalog, w => w.DisplayName == name);

        [TestCase]
        public void TravelsAsANumber()
        {
            foreach (var loadout in new[] { new Loadout(0, 1), new Loadout(3, 2), new Loadout(2) })
                AssertThat(Loadout.Unpack(loadout.Pack())).IsEqual(loadout);
        }

        [TestCase]
        public void OnlyTwoDifferentWeaponsThatExist()
        {
            WeaponData[] all = LoadoutScreen.Catalog;
            AssertThat(new Loadout(0, 2).IsValid(all)).IsTrue();
            AssertThat(new Loadout(1, 1).IsValid(all)).IsFalse();
            AssertThat(new Loadout(0, 14).IsValid(all)).IsFalse();
            AssertThat(new Loadout(0).IsValid(all)).IsFalse();
            AssertThat(Loadout.Unpack(0).IsValid(all)).IsFalse();
        }

        [TestCase]
        public void CannotUseAWeaponThatIsNotCarried()
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = new Loadout(0, Weapon("Escopeta"));
            player.Respawn(Vector2.Zero, 0);
            player.Controller.Simulate(new PlayerCommand { Tick = 1, Weapon = Weapon("Rifle") });
            int cheated = player.Weapons.Index;
            player.Controller.Simulate(new PlayerCommand { Tick = 2, Weapon = Weapon("Escopeta") });
            int allowed = player.Weapons.Index;
            player.Free();
            AssertThat(cheated).IsEqual(0);
            AssertThat(allowed).IsEqual(Weapon("Escopeta"));
        }

        [TestCase]
        public void ChangingWeaponsWaitsForTheNextLife()
        {
            Player player = PlayerRulesTest.Spawn();
            player.NextLoadout = new Loadout(2, 3);
            Loadout before = player.Weapons.Carried;
            player.Respawn(Vector2.Zero, 0);
            Loadout after = player.Weapons.Carried;
            int inHand = player.Weapons.Index;
            player.Free();
            AssertThat(before).IsEqual(Loadout.Default);
            AssertThat(after).IsEqual(new Loadout(2, 3));
            AssertThat(inHand).IsEqual(2);
        }

        [TestCase]
        public void PelletsFillTheWholeConeWithoutLeavingIt()
        {
            Player player = PlayerRulesTest.Spawn();
            player.Weapons.Carried = new Loadout(Weapon("Escopeta"), Weapon("Rifle"));
            WeaponData shotgun = player.Weapons.Current;
            float[] angles = Enumerable.Range(0, shotgun.Pellets).Select(i => Mathf.RadToDeg(player.Weapons.SpreadAngle(new PlayerCommand { Tick = 77 }, 5, i))).ToArray();
            player.Free();
            AssertThat(angles.All(a => Mathf.Abs(a) <= shotgun.SpreadDegrees + 0.01f)).IsTrue();
            AssertThat(angles.SequenceEqual(angles.OrderBy(a => a))).IsTrue();
            AssertThat(angles[^1] - angles[0] > shotgun.SpreadDegrees).IsTrue();
        }
    }
}
