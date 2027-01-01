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
        private const Gadget Flash = Gadget.Flash, Camera = Gadget.Camera;
        private static int Back(Gadget gadget) => 1000;
        private static readonly GadgetSlots Two = GadgetSlots.Full(Gadget.Smoke, Flash);

        [TestCase]
        public void EachModeSaysWhenTheyReturn()
        {
            int effect = GadgetRules.FlightTicks + Smoke.GrowTicks + Smoke.FullTicks + Smoke.VanishTicks;
            foreach (GameMode mode in new GameMode[] { new DeathmatchMode(), new TeamDeathmatchMode(), new KillConfirmedMode(), new DominationMode(), new CaptureFlagMode() })
            {
                AssertThat(mode.Gadgets).IsEqual(GadgetInfo.All);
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
                foreach (GadgetSlots spent in new[] { start.Spend(1, 500), start.Spend(2, 500), start.Spend(1, 500).Spend(2, 600), start.Spend(1, 600).Spend(2, 500), start.Spend(1, GadgetSlots.NextTurn) })
                    foreach (GadgetSlots first in choices)
                        foreach (GadgetSlots second in choices)
                            foreach (GadgetSlots third in choices)
                            {
                                GadgetSlots after = spent.Change(first).Change(second).Change(third);
                                // Ni los huecos esperan menos ni ningún aparato gastado llega antes de lo que le tocaba.
                                AssertThat(Waits(after).Zip(Waits(spent)).All(w => w.First >= w.Second)).IsTrue();
                                foreach (int used in new[] { 1, 2 })
                                    foreach (int slot in new[] { 1, 2 })
                                        if (after[slot] == spent[used]) AssertThat(after.Back(slot) >= spent.Back(used)).IsTrue();
                                AssertThat((after.FirstBack == 0) == (after.FirstLeft == 1) && (after.SecondBack == 0) == (after.SecondLeft == 1)).IsTrue();
                            }
        }

        [TestCase]
        public void DroppingAGadgetAndTakingItAgainDoesNotSkipIt()
        {
            // Visto en una partida: el humo gastado se dejaba y volvía en el otro hueco, que no esperaba nada.
            GadgetSlots spent = GadgetSlots.Full(Flash, Gadget.Smoke).Spend(2, 2642);
            GadgetSlots back = spent.Change(GadgetSlots.Full(Flash, Camera)).Change(GadgetSlots.Full(Camera, Gadget.Smoke));
            AssertThat(back.Left(2) == 0 && back.Back(2) == 2642).IsTrue();
            // O en uno que esperaba menos.
            back = Two.Spend(1, 2634).Spend(2, 2431).Change(GadgetSlots.Full(Camera, Flash)).Change(GadgetSlots.Full(Camera, Gadget.Smoke));
            AssertThat(back.Refill(2431, 1).Left(2)).IsEqual(0);
            AssertThat(back.Refill(2634, 1)).IsEqual(GadgetSlots.Full(Camera, Gadget.Smoke));
            // Tampoco saliendo y volviendo por el camino.
            var pockets = new GadgetPockets();
            pockets.Leave("ana", spent.Change(GadgetSlots.Full(Flash, Camera)));
            AssertThat(pockets.Enter("ana", GadgetSlots.Full(Flash, Gadget.Smoke), true, Back).Back(2)).IsEqual(2642);
            // Una cámara que se rompe sin llevarla ya, también adelanta la suya.
            back = GadgetSlots.Full(Camera, Flash).Spend(1, 4800).Change(Two).EndEffect(Camera, 3000).Change(GadgetSlots.Full(Flash, Camera));
            AssertThat(back.Back(2)).IsEqual(3000);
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

        /// <summary>Quien vuelve aparece con los de siempre, y lo que ha elegido llega un momento después: por el camino no se pierde ninguna espera.</summary>
        [TestCase]
        public void ChoicesThatArriveAfterEnteringDoNotSkipIt()
        {
            var pairs = GadgetInfo.All.SelectMany(a => GadgetInfo.All.Where(b => b != a).Select(b => GadgetSlots.Full(a, b))).ToList();
            foreach (GadgetSlots had in pairs)
                foreach (GadgetSlots wants in pairs)
                {
                    var pockets = new GadgetPockets();
                    pockets.Leave("ana", had.Spend(1, 500));
                    GadgetSlots one = pockets.Enter("ana", GadgetSlots.Default, true, Back).Change(wants);
                    AssertThat(Enumerable.Range(1, 2).Count(slot => one.Back(slot) != 0 && one.Left(slot) == 0) >= 1).IsTrue();
                    if (wants.Has(had.First)) AssertThat(one.Back(wants.First == had.First ? 1 : 2)).IsEqual(500);
                    AssertThat(one.Refill(500, 1)).IsEqual(wants);

                    pockets.Leave("ana", had.Spend(1, 500).Spend(2, 600));
                    GadgetSlots both = pockets.Enter("ana", GadgetSlots.Default, true, Back).Change(wants);
                    AssertThat(both.Left(1) + both.Left(2)).IsEqual(0);
                    GadgetSlots later = both.Refill(500, 1);
                    AssertThat(later.Left(1) + later.Left(2) <= 1).IsTrue();
                }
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
