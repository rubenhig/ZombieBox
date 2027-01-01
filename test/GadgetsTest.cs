using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que se lleva, dónde cae y los bidones del mapa.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class GadgetsTest
    {
        [TestCase]
        public void SlotsAreSpentAndTravelInOneNumber()
        {
            GadgetSlots slots = GadgetSlots.Full(Gadget.Smoke, Gadget.None, 2);
            AssertThat(slots[1]).IsEqual(Gadget.Smoke);
            AssertThat(slots.Spend(1).Left(1)).IsEqual(1);
            AssertThat(slots[2] == Gadget.None && slots.Left(2) == 0 && slots.Left(0) == 0).IsTrue();
            AssertThat(GadgetSlots.Unpack(slots.Spend(1).Pack())).IsEqual(slots.Spend(1));
        }

        [TestCase]
        public void WhatWasSavedBeforeIsNotAGadget()
        {
            // Barricada y señuelo eran 1 y 2, bidón y alarma 3 y 4: ninguno vale ya y se vuelve a lo normal.
            for (int first = 1; first <= 4; first++)
                for (int second = 0; second <= 5; second++)
                    AssertThat(GadgetSlots.Full((Gadget)first, (Gadget)second).IsValid).IsFalse();
            AssertThat(GadgetSlots.Default.IsValid).IsTrue();
            AssertThat(GadgetSlots.Full(Gadget.Smoke, Gadget.Smoke).IsValid).IsFalse();
        }

        [TestCase]
        public void EachModeHasItsOwnGadgets()
        {
            const Gadget a = (Gadget)8, b = (Gadget)9;
            Gadget[] none = System.Array.Empty<Gadget>(), smoke = { Gadget.Smoke }, others = { a, b };
            AssertThat(GadgetSlots.Default.Fit(none, 1)).IsEqual(default(GadgetSlots));
            AssertThat(GadgetSlots.Default.Fit(smoke, 2)).IsEqual(GadgetSlots.Full(Gadget.Smoke, Gadget.None, 2));
            AssertThat(GadgetSlots.Default.Fit(others, 1)).IsEqual(GadgetSlots.Full(a, b)); // el humo allí no existe
            AssertThat(GadgetSlots.Full(b, a).Fit(others, 1)).IsEqual(GadgetSlots.Full(b, a));
            AssertThat(GadgetSlots.Full(Gadget.Smoke, a).Fit(others, 1)).IsEqual(GadgetSlots.Full(b, a)); // sin repetir
            AssertThat(GadgetSlots.Full(Gadget.Smoke, Gadget.None).Fit(smoke, 0).Left(1)).IsEqual(0);
            AssertThat(new DeathmatchMode().Gadgets.Length + new ZombiesMode().Gadgets.Length).IsEqual(0);
            AssertThat(new LastStandingMode().Gadgets).IsEqual(new[] { Gadget.Smoke, Gadget.Flash });
            AssertThat(GadgetSlots.Default.Fit(new LastStandingMode().Gadgets, 1)).IsEqual(GadgetSlots.Full(Gadget.Smoke, Gadget.Flash));
        }

        [TestCase]
        public void ThrowingStopsAtItsReachAndAtTheFirstWall()
        {
            var map = new VisibilityMap(new[] { new Rect2(200, -100, 64, 200) });
            AssertThat(GadgetRules.Landing(map, Vector2.Zero, Mathf.Pi, 300)).IsEqual(new Vector2(-300, 0));
            AssertThat(GadgetRules.Landing(map, Vector2.Zero, Mathf.Pi, 9000)).IsEqual(new Vector2(-GadgetRules.MaxReach, 0));
            Vector2 atWall = GadgetRules.Landing(map, Vector2.Zero, 0, 400);
            AssertThat(atWall.X).IsBetween(150f, 199f);
            AssertThat(GadgetRules.Landing(map, new Vector2(198, 0), 0, 400)).IsEqual(new Vector2(198, 0)); // pegado a ella, a los pies
            AssertThat(GadgetRules.Landing(map, Vector2.Zero, 0, -50)).IsEqual(Vector2.Zero);
        }

        [TestCase]
        public void ABarrelHoldsUntilItsFuseEndsAndComesBack()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get(MapInfo.Warehouse).Path).Instantiate<TextLevel>();
            var barrels = new BarrelSystem();
            barrels.Configure(level);
            Barrel first = barrels.All[0];
            bool Blocks(int tick)
            {
                barrels.SetTick(tick);
                bool solid = first.Body.CollisionLayer != 0;
                AssertThat(level.Visibility.Low.Contains(first.Rect)).IsEqual(solid);
                return solid;
            }

            barrels.Damage(first.Body, Barrel.MaxHealth - 1, 100, 7);
            bool hurt = Blocks(200) && !first.Broken && first.Health == 1;
            barrels.Damage(first.Body, 50, 300, 7);
            barrels.Damage(first.Body, 50, 301, 8); // ya está roto: cuenta quien lo rompió
            bool waits = first.Broken && first.BrokenBy == 7 && Blocks(300 + BarrelSystem.FuseTicks - 1), gone = !Blocks(300 + BarrelSystem.FuseTicks);
            // Al repetir un comando de antes, todavía está.
            bool before = Blocks(290);
            barrels.Restore();
            bool back = Blocks(400) && first.Health == Barrel.MaxHealth;
            barrels.Free();
            level.Free();
            AssertThat(hurt).IsTrue();
            AssertThat(waits && gone && before).IsTrue();
            AssertThat(back).IsTrue();
        }

        [TestCase]
        public void BlastHurtsLessTowardsTheEdge()
        {
            WeaponData barrel = Blast.Barrel;
            AssertThat(Blast.Damage(barrel, 0)).IsEqual(barrel.Damage);
            AssertThat(Blast.Damage(barrel, barrel.BlastRadius + 1)).IsEqual(0);
            AssertThat(Blast.Damage(barrel, 120) < Blast.Damage(barrel, 90) && Blast.Damage(barrel, 169) > 0).IsTrue();
        }
    }
}
