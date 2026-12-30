using GdUnit4;
using System;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class RaffleTest
    {
        [TestCase]
        public void NeverRepeatsTheLastCombination()
        {
            var random = new Random(1);
            for (int players = 2; players <= 8; players++)
            {
                MatchSetup last = default;
                for (int i = 0; i < 200; i++)
                {
                    MatchSetup next = Raffle.Pick(players, last, random);
                    AssertThat(next).IsNotEqual(last);
                    AssertThat(Raffle.Options(players).Contains(next)).IsTrue();
                    last = next;
                }
            }
        }

        [TestCase]
        public void SmallMapsForFewPlayersAndTheBigOneForMany()
        {
            AssertThat(Raffle.Options(2).All(o => MapInfo.Get(o.Map).MaxPlayers == 4)).IsTrue();
            AssertThat(Raffle.Options(8).All(o => MapInfo.Get(o.Map).MaxPlayers == 8)).IsTrue();
        }

        [TestCase]
        public void TeamsNeedTwoAgainstTwoAndEvenSides()
        {
            for (int players = 2; players <= 8; players++)
                AssertThat(Raffle.Options(players).Any(o => o.Mode == GameMode.Teams)).IsEqual(players is 4 or 6 or 8);
        }

        [TestCase]
        public void AFixedMapOnlyRafflesTheMode()
        {
            var options = Raffle.Options(8, "patio");
            AssertThat(options.Count).IsEqual(Raffle.Modes.Length);
            AssertThat(options.All(o => o.Map == "patio")).IsTrue();
        }
    }
}
