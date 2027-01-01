using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>La espera es del hueco: nada de lo que haga un jugador la acorta.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class GadgetRechargeTest
    {
        private const Gadget Flash = (Gadget)6, Camera = (Gadget)7;
        private static int Back(Gadget gadget) => 1000;
        private static readonly GadgetSlots Two = GadgetSlots.Full(Gadget.Smoke, Flash);

        [TestCase]
        public void EachModeSaysWhenTheyReturn()
        {
            int effect = GadgetRules.FlightTicks + Smoke.GrowTicks + Smoke.FullTicks + Smoke.VanishTicks;
            foreach (GameMode mode in new GameMode[] { new DeathmatchMode(), new TeamDeathmatchMode(), new KillConfirmedMode(), new DominationMode(), new CaptureFlagMode() })
            {
                AssertThat(mode.Gadgets.Contains(Gadget.Smoke)).IsTrue();
                AssertThat(mode.BackAt(Gadget.Smoke, 100)).IsEqual(100 + effect + 30 * 60);
            }
            AssertThat(new LastStandingMode().BackAt(Gadget.Smoke, 100)).IsEqual(GadgetSlots.NextTurn);
            AssertThat(new ZombiesMode().BackAt(Gadget.Smoke, 100)).IsEqual(GadgetSlots.NextTurn);
            // El humo que dura hasta entonces es el mismo que cuenta el servidor.
            AssertThat(new Smoke { PopTick = 100 + GadgetRules.FlightTicks }.IsOver(100 + effect) && !new Smoke { PopTick = 100 + GadgetRules.FlightTicks }.IsOver(99 + effect)).IsTrue();
        }

        [TestCase]
        public void ASlotReturnsInItsTickAndNotBefore()
        {
            GadgetSlots spent = Two.Spend(1, 500);
            AssertThat(spent.Refill(499, 1)).IsEqual(spent);
            AssertThat(spent.Refill(500, 1)).IsEqual(Two);
            AssertThat(Two.Spend(2, GadgetSlots.NextTurn).Refill(9999999, 1).Left(2)).IsEqual(0);
            AssertThat(spent.WaitText(1, 500 - 18 * 60, "próxima ronda")).IsEqual("18 s");
            AssertThat(spent.WaitText(2, 0, "próxima ronda")).IsEqual("");
            AssertThat(Two.Spend(1, GadgetSlots.NextTurn).WaitText(1, 0, "próxima ronda")).IsEqual("próxima ronda");
        }

        [TestCase]
        public void DyingDoesNotRefillIt()
        {
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player);
            player.Gadgets = Two.Spend(1, 500);
            player.TakeDamage(new DamageInfo(Player.MaxHealth, null, Vector2.Zero));
            bool died = !player.IsAlive;
            player.Respawn(Vector2.Zero, 60);
            player.Gadgets = player.Gadgets.Change(Two); // lo que hace el modo al reaparecer
            GadgetSlots after = player.Gadgets;
            player.Free();
            AssertThat(died).IsTrue();
            AssertThat(after).IsEqual(Two.Spend(1, 500));
        }

        [TestCase]
        public void ChangingGadgetsDoesNotSkipIt()
        {
            GadgetSlots spent = Two.Spend(1, 500);
            GadgetSlots other = spent.Change(GadgetSlots.Full(Camera, Flash));
            AssertThat(other.Left(1) == 0 && other.Back(1) == 500 && other.Left(2) == 1).IsTrue();
            AssertThat(other.Refill(500, 1)).IsEqual(GadgetSlots.Full(Camera, Flash));
            // Cruzarlos tampoco: el gastado se lleva su espera.
            GadgetSlots crossed = spent.Change(GadgetSlots.Full(Flash, Gadget.Smoke));
            AssertThat(crossed.Left(1) == 1 && crossed.Left(2) == 0 && crossed.Back(2) == 500).IsTrue();
            AssertThat(crossed.Change(Two)).IsEqual(spent);
            GadgetSlots moved = GadgetSlots.Default.Spend(1, 500).Change(GadgetSlots.Full(Gadget.None, Gadget.Smoke));
            AssertThat(moved.Left(2) == 0 && moved.Back(2) == 500).IsTrue();
        }

        [TestCase]
        public void NoOrderOfChoicesGivesOneBack()
        {
            // Lo que elige cada uno llega cuando quiere y cuantas veces quiera, también la primera vez, después de lanzar.
            Gadget[] all = { Gadget.Smoke, Flash, Camera };
            GadgetSlots[] choices = (from a in all from b in all where a != b select GadgetSlots.Full(a, b)).ToArray();
            static int[] Waits(GadgetSlots s) => new[] { s.FirstBack, s.SecondBack }.OrderBy(b => b).ToArray();
            foreach (GadgetSlots start in choices)
                foreach (GadgetSlots spent in new[] { start.Spend(1, 500), start.Spend(2, 500), start.Spend(1, 500).Spend(2, 600), start.Spend(1, GadgetSlots.NextTurn) })
                    foreach (GadgetSlots first in choices)
                        foreach (GadgetSlots second in choices)
                        {
                            GadgetSlots after = spent.Change(first).Change(second);
                            AssertThat(Waits(after).SequenceEqual(Waits(spent)) && after.FirstLeft + after.SecondLeft == spent.FirstLeft + spent.SecondLeft).IsTrue();
                            AssertThat((after.FirstBack == 0) == (after.FirstLeft == 1) && (after.SecondBack == 0) == (after.SecondLeft == 1)).IsTrue();
                        }
        }

        [TestCase]
        public void LeavingAndComingBackDoesNotSkipIt()
        {
            var pockets = new GadgetPockets();
            GadgetSlots spent = Two.Spend(1, 500);
            pockets.Leave("ana", spent);
            AssertThat(pockets.Enter("bea", Two, true, Back)).IsEqual(Two); // con cuenta y primera vez
            AssertThat(pockets.Enter("ana", Two, true, Back)).IsEqual(spent);
            // Sin cuenta puede ser cualquiera: espera.
            GadgetSlots guest = pockets.Enter(null, Two, true, Back);
            AssertThat(guest.Left(1) + guest.Left(2)).IsEqual(0);
            AssertThat(guest.Refill(1000, 1)).IsEqual(Two);
            AssertThat(pockets.Enter(null, Two, false, Back)).IsEqual(Two);
        }

        [TestCase]
        public void AnotherMatchStartsWithEverything()
        {
            var pockets = new GadgetPockets();
            pockets.Leave("ana", Two.Spend(1, 500).Spend(2, 600));
            pockets.Clear();
            AssertThat(pockets.Enter("ana", Two, false, Back)).IsEqual(Two);
        }

        [TestCase]
        public void AnEffectThatEndsEarlyBringsItForward()
        {
            GadgetSlots spent = Two.Spend(1, 500).Spend(2, 900);
            AssertThat(spent.EndEffect(Flash, 700).Back(2)).IsEqual(700);
            AssertThat(spent.EndEffect(Flash, 950)).IsEqual(spent);
            AssertThat(Two.Spend(1, GadgetSlots.NextTurn).EndEffect(Gadget.Smoke, 10).Back(1)).IsEqual(GadgetSlots.NextTurn);
        }

        [TestCase]
        public void WhoeverKeepsTheFlagTooLongIsSeenRoughly()
        {
            int[] seen = Enumerable.Range(0, 45 * 60).Where(CaptureFlagMode.IsSeenAt).ToArray();
            AssertThat(seen.Select(t => t / 60)).ContainsExactly(30, 35, 40);
            AssertThat(CaptureFlagMode.CellOf(new Vector2(10, 300))).IsEqual(new Vector2(128, 384));
            AssertThat(CaptureFlagMode.CellOf(new Vector2(250, 500))).IsEqual(new Vector2(128, 384));
        }
    }
}
