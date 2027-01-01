using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Explosiones en cadena, el muñeco y la granada que rebota.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class ChainsTest
    {
        [TestCase]
        public void AChainGoesOneByOneAndPaysOnce()
        {
            var chains = new ChainReactions();
            var weapon = new WeaponData();
            var ticks = new List<int>();
            int ended = 0;
            chains.Ended = c => ended = c.Links;
            // La primera alcanza a cinco a la vez.
            chains.Link(new Chain(null), 100, () => { for (int i = 0; i < 5; i++) chains.Add(Vector2.Zero, weapon, 100); });
            int now = 100;
            for (int tick = 101; tick < 250; tick++)
            {
                now = tick;
                chains.Step(tick, (_, _, chain) => chains.Link(chain, tick, () => ticks.Add(tick)));
            }
            AssertThat(ticks.Count).IsEqual(5);
            AssertThat(ticks[0]).IsEqual(100 + ChainReactions.LinkTicks);
            AssertThat(ticks.Zip(ticks.Skip(1), (a, b) => b - a).All(gap => gap >= ChainReactions.GapTicks)).IsTrue();
            AssertThat(ended).IsEqual(6);
            AssertThat(chains.Current == null && chains.Longest == 6).IsTrue();
            AssertThat(ChainReactions.Bonus(2)).IsEqual(0);
            AssertThat(ChainReactions.Bonus(5)).IsEqual(5 * ChainReactions.PointsPerLink);
        }

        [TestCase]
        public void AChainNeverTakesMoreThanTwoHearts()
        {
            var player = new Player();
            var chain = new Chain(null);
            AssertThat(chain.Take(player, 40)).IsEqual((40, true));
            AssertThat(chain.Take(player, 40)).IsEqual((Chain.MaxPlayerDamage - 40, false));
            AssertThat(chain.Take(player, 40)).IsEqual((0, false));
            AssertThat(Chain.MaxPlayerDamage <= 2 * ZombiesMode.Heart).IsTrue();
            player.Free();
        }

        [TestCase]
        public void BarrelsBrokenTogetherBurstInTurnsAndComeBackLater()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get(MapInfo.Laboratory).Path).Instantiate<TextLevel>();
            var barrels = new BarrelSystem();
            barrels.Configure(level);
            foreach (Barrel b in barrels.All.Take(3)) barrels.Damage(b, 500, 100, 1);
            int[] gone = barrels.All.Take(3).Select(b => b.GoneTick).ToArray();
            Barrel first = barrels.All[0], second = barrels.All[1];
            barrels.Renew(gone[0], _ => true);
            bool notYet = first.Broken;
            barrels.Renew(300, at => at != second.Position);
            bool waits = !first.Broken && !first.IsUp(301) && second.Broken, back = first.IsUp(300 + 2 * BarrelSystem.FuseTicks);
            int count = barrels.All.Count;
            level.Free();
            barrels.Free();
            AssertThat(gone.Distinct().Count()).IsEqual(3);
            AssertThat(notYet).IsTrue();
            AssertThat(waits).IsTrue();
            AssertThat(back).IsTrue();
            AssertThat(count).IsBetween(10, 31); // caben en un número de 32 bits
        }

        [TestCase]
        public void BarrelsInTheLaboratoryDoNotCloseAnyPath()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get(MapInfo.Laboratory).Path).Instantiate<TextLevel>();
            var map = new VisibilityMap(level.WallRects()) { Low = level.Barrels.Select(b => new Rect2(b, Vector2.Zero).Grow(Barrel.Size / 2)).ToArray() };
            var field = new FlowField(map, level.Bounds.Value);
            field.Update(new[] { level.PlayerSpawns[0] });
            bool all = level.EnemySpawns.Concat(level.Marks('B')).All(h => float.IsFinite(field.Distance(h)));
            bool clear = level.PlayerSpawns.All(s => level.Barrels.All(b => b.DistanceTo(s) > Blast.Barrel.BlastRadius + 50));
            level.Free();
            AssertThat(all).IsTrue();
            AssertThat(clear).IsTrue();
        }

        [TestCase]
        public void OnlyThoseNearTheDollByFootHearIt()
        {
            const int c = TextLevel.Cell;
            // Una pared de lado a lado en x = 4 casillas.
            var level = AutoFree(new TextLevel { Layout = "#########\n#...#...#\n#...#...#\n#########" });
            var dolls = AutoFree(new DollSystem());
            var player = AutoFree(new Player { Name = "1", Position = new Vector2(1.5f * c, 1.5f * c) });
            Doll doll = dolls.Throw(player, level, 0, 60, 100, 95);
            AssertThat(dolls.Lure(new Vector2(3.5f * c, 2.5f * c), doll.LandTick - 1) == null).IsTrue(); // aún vuela
            AssertThat(dolls.Lure(new Vector2(3.5f * c, 2.5f * c), doll.LandTick)?.At).IsEqual(doll.Position);
            AssertThat(dolls.Lure(new Vector2(6.5f * c, 1.5f * c), doll.LandTick) == null).IsTrue();
            AssertThat(dolls.TakeEnded(doll.EndTick - 1).Count).IsEqual(0);
            AssertThat(dolls.TakeEnded(doll.EndTick).Single()).IsEqual(doll);
            AssertThat(dolls.All.Count).IsEqual(0);
            AssertThat(GD.Load<WeaponData>("res://resources/weapons/doll.tres").BlastRadius).IsEqual(Doll.Radius);
        }

        [TestCase]
        public void TheGrenadeSlowsDownByItsAgeAlone()
        {
            var grenade = GD.Load<WeaponData>("res://resources/weapons/grenade_launcher.tres");
            AssertThat(grenade.Bounces && !grenade.Selectable && grenade.HurtsMates && grenade.MaxPlayerDamage <= 2 * ZombiesMode.Heart).IsTrue();
            AssertThat(Enumerable.Range(0, grenade.LifetimeTicks).Select(grenade.StepAt).Zip(Enumerable.Range(1, grenade.LifetimeTicks).Select(grenade.StepAt), (a, b) => b < a).All(slower => slower)).IsTrue();
            float path = Enumerable.Range(0, grenade.LifetimeTicks).Sum(grenade.StepAt);
            AssertThat(Mathf.Abs(path - grenade.Range)).IsLess(10f);
            // Las balas de siempre no cambian.
            var rifle = GD.Load<WeaponData>("res://resources/weapons/rifle.tres");
            AssertThat(rifle.StepAt(0)).IsEqual(rifle.StepAt(40));
            AssertThat(Shop.BoxWeapons.Any(w => w.Weapon == 6)).IsTrue();
        }

        [TestCase]
        public void AnEnemySeesTheBarrelInItsWay()
        {
            var map = new VisibilityMap(new[] { new Rect2(-500, -500, 10, 10) }) { Low = new[] { new Rect2(100, -24, 48, 48) } };
            AssertThat(map.LowBetween(Vector2.Zero, new Vector2(300, 0), 20)).IsTrue();
            AssertThat(map.LowBetween(Vector2.Zero, new Vector2(300, 200), 20)).IsFalse();
            AssertThat(map.LowBetween(new Vector2(170, 0), new Vector2(300, 0), 28)).IsFalse(); // se aparta
        }
    }
}
