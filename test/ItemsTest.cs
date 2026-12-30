using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.IO;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class ItemsTest
    {
        [TestCase]
        public void PocketsTravelAsANumberAndRunOut()
        {
            Pockets p = Pockets.Full(Item.Alarm, Item.Barricade, 2);
            AssertThat(Pockets.Unpack(p.Pack())).IsEqual(p);
            AssertThat(p.Spend(Item.Barricade).Left(Item.Barricade)).IsEqual(3);
            AssertThat(p.Left(Item.Decoy)).IsEqual(0);
            AssertThat(default(Pockets).Left(Item.None)).IsEqual(0);
        }

        [TestCase]
        public void OnlyTwoDifferentItemsThatExist()
        {
            AssertThat(Pockets.Full(Item.Barrel, Item.Alarm).IsValid).IsTrue();
            AssertThat(Pockets.Full(Item.Barrel, Item.Barrel).IsValid).IsFalse();
            AssertThat(Pockets.Full(Item.Barrel, Item.None).IsValid).IsFalse();
            AssertThat(Pockets.Unpack(0x9119).IsValid).IsFalse();
        }

        [TestCase]
        public void EveryItemAndWeaponFitsInACommand()
        {
            foreach (Item item in ItemInfo.All)
            {
                using var stream = new MemoryStream();
                PlayerCommand.WriteAll(new BinaryWriter(stream), new[] { new PlayerCommand { Tick = 5, Use = item, Weapon = 7, Fire = true } });
                stream.Position = 0;
                var read = new List<PlayerCommand>();
                AssertThat(PlayerCommand.TryReadAll(new BinaryReader(stream), read)).IsTrue();
                AssertThat(read[0].Use).IsEqual(item);
                AssertThat(read[0].Weapon).IsEqual(7);
                AssertThat(read[0].Fire).IsTrue();
            }
        }

        [TestCase]
        public void BlastHurtsLessTowardsTheEdge()
        {
            WeaponData barrel = Blast.Barrel;
            AssertThat(Blast.Damage(barrel, 0)).IsEqual(barrel.Damage);
            AssertThat(Blast.Damage(barrel, barrel.BlastRadius + 1)).IsEqual(0);
            AssertThat(Blast.Damage(barrel, 120) < Blast.Damage(barrel, 90) && Blast.Damage(barrel, 169) > 0).IsTrue();
        }

        [TestCase]
        public void AlarmRingsOnceForARivalInSightButNotForItsOwner()
        {
            Player owner = PlayerRulesTest.Spawn(), rival = PlayerRulesTest.Spawn();
            (owner.Name, rival.Name) = ("11", "22");
            var alarms = new AlarmSystem { Visibility = new VisibilityMap(new[] { new Rect2(50, -500, 20, 1000) }) };
            alarms.Place(11, Vector2.Zero, 0);
            Player[] all = { owner, rival };
            int Step(int tick) => alarms.Step(tick, all, (_, _) => true).Count;
            (owner.Position, rival.Position) = (new Vector2(10, 0), new Vector2(100, 0));
            int behindWall = Step(100);
            rival.Position = new Vector2(-80, 0);
            int early = Step(20), near = Step(101), again = Step(102);
            foreach (Node n in new Node[] { owner, rival, alarms }) n.Free();
            AssertThat(behindWall).IsEqual(0);
            AssertThat(early).IsEqual(0);
            AssertThat(near).IsEqual(1);
            AssertThat(again).IsEqual(0);
        }
    }
}
