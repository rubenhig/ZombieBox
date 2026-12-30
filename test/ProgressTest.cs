using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class ProgressTest
    {
        private readonly List<string> _earned = new();
        private Feats New()
        {
            _earned.Clear();
            var feats = new Feats { Earned = (_, id) => _earned.Add(id) };
            feats.MatchStarted();
            return feats;
        }
        private static DamageInfo By(Player killer) => new(100, killer, Vector2.Zero);

        [TestCase]
        public void EachRewardExists()
        {
            AssertThat(Achievement.All.Select(a => a.Id).Distinct().Count()).IsEqual(Achievement.All.Length);
            AssertThat(Trail.All.All(t => t.Unlock == null || Achievement.IndexOf(t.Unlock) >= 0)).IsTrue();
            AssertThat(Trail.All[0].Unlock).IsNull();
            AssertThat(Trail.Get(99)).IsEqual(Trail.All[0]);
        }

        [TestCase]
        public void KillsEarnTheirFeats()
        {
            Feats feats = New();
            Player killer = PlayerRulesTest.Spawn(), victim = PlayerRulesTest.Spawn();
            feats.Killed(victim, By(victim)); // uno mismo no cuenta
            feats.Killed(victim, By(null));
            AssertThat(_earned.Count).IsEqual(0);
            for (int i = 0; i < 5; i++) feats.Killed(victim, By(killer));
            AssertThat(_earned.ToArray()).IsEqual(new[] { "first_blood", "streak" });
            victim.Position = new Vector2(900, 0);
            killer.Health = 30;
            feats.Killed(victim, By(killer));
            AssertThat(_earned.Contains("far") && _earned.Contains("last_heart")).IsTrue();
        }

        [TestCase]
        public void DyingBreaksTheStreak()
        {
            Feats feats = New();
            Player killer = PlayerRulesTest.Spawn(), victim = PlayerRulesTest.Spawn();
            for (int i = 0; i < 4; i++) feats.Killed(victim, By(killer));
            feats.Killed(killer, By(victim));
            feats.Killed(victim, By(killer));
            AssertThat(_earned.Contains("streak")).IsFalse();
        }

        [TestCase]
        public void ARoundIsWonInSeveralWays()
        {
            Feats feats = New();
            Player winner = PlayerRulesTest.Spawn(), other = PlayerRulesTest.Spawn();
            feats.RoundWon(winner, Player.MaxHealth);
            AssertThat(_earned.ToArray()).IsEqual(new[] { "round", "clean_hands", "untouched" });
            _earned.Clear();
            feats.RoundStarted();
            feats.Killed(other, By(winner));
            winner.Health = 60;
            _earned.Clear();
            feats.RoundWon(winner, Player.MaxHealth);
            AssertThat(_earned.ToArray()).IsEqual(new[] { "round" });
        }
    }
}
