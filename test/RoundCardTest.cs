using GdUnit4;
using Godot;
using System;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class RoundCardTest
    {
        [TestCase]
        public void TheFirstRoundIsNormalAndCardsDoNotRepeat()
        {
            var random = new Random(1);
            int last = 0, normal = 0;
            for (int round = 0; round < 500; round++)
            {
                int card = RoundCard.Pick(round, last, random);
                if (round == 0) AssertThat(card).IsEqual(0);
                if (card == 0) normal++;
                else AssertThat(card).IsNotEqual(last);
                last = card;
            }
            AssertThat(normal).IsBetween(200, 300);
        }

        [TestCase]
        public void EveryCardExplainsItselfAndCanBePlayed()
        {
            AssertThat(RoundCard.All.Select(c => c.Id).Distinct().Count()).IsEqual(RoundCard.All.Length);
            foreach (RoundCard card in RoundCard.All.Skip(1))
            {
                AssertThat(card.Title != "" && card.Description != "").IsTrue();
                AssertThat(card.Health > 0 && card.Length > 0 && card.GadgetUses >= 0).IsTrue();
                if (card.Loadout is { } l) AssertThat(l.First < LoadoutScreen.Catalog.Length && (l.First == Loadout.Pistol || LoadoutScreen.Catalog[l.First].Selectable)).IsTrue();
            }
        }

        [TestCase]
        public void InTheDarkOnlyWhatIsCloseIsSeen()
        {
            float Clarity(float distance) => Gaze.Clarity(Vector2.Zero, 0, new Vector2(distance, 0), range: 400);
            AssertThat(Clarity(200)).IsEqual(1f);
            AssertThat(Clarity(340)).IsBetween(0.1f, 0.9f);
            AssertThat(Clarity(410)).IsEqual(0f);
            // Lo que ya se dibuja, el servidor lo ha enviado antes; lo muy lejano, nunca.
            AssertThat(Gaze.Reaches(Vector2.Zero, 0, new Vector2(400, 0), 400)).IsTrue();
            AssertThat(Gaze.Reaches(Vector2.Zero, 0, new Vector2(700, 0), 400)).IsFalse();
        }
    }
}
