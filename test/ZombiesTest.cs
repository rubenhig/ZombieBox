using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class ZombiesTest
    {
        [TestCase]
        public void WavesGrowAndPresentEachKindInItsWave()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var random = new Random(seed);
                for (int wave = 1; wave <= 30; wave++)
                {
                    List<int> enemies = WavePlan.Enemies(wave, 2, random);
                    AssertThat(enemies.Count).IsEqual(WavePlan.Count(wave, 2));
                    AssertThat(enemies.All(k => EnemyKind.All[k].FromWave <= wave)).IsTrue();
                    for (int k = 0; k < EnemyKind.All.Length; k++)
                        if (EnemyKind.All[k].FromWave == wave) AssertThat(enemies.Contains(k)).IsTrue();
                }
            }
            AssertThat(WavePlan.Count(5, 2) > WavePlan.Count(4, 2) && WavePlan.Count(5, 4) > WavePlan.Count(5, 2)).IsTrue();
        }

        /// <summary>Dos salas separadas por una pared con un hueco abajo.</summary>
        private static (VisibilityMap Map, Rect2 Bounds) TwoRooms()
        {
            const int c = TextLevel.Cell;
            return (new VisibilityMap(new[] { new Rect2(4 * c, 0, c, 7 * c) }), new Rect2(0, 0, 9 * c, 8 * c));
        }
        private static Vector2 At(int x, int y) => new Vector2(x + 0.5f, y + 0.5f) * TextLevel.Cell;

        [TestCase]
        public void EnemiesWalkAroundWalls()
        {
            var (map, bounds) = TwoRooms();
            var field = new FlowField(map, bounds);
            field.Update(new[] { At(7, 1) });
            Vector2 position = At(1, 1);
            for (int step = 0; step < 400 && position.DistanceTo(At(7, 1)) > 40; step++)
            {
                position += field.Direction(position) * 8;
                AssertThat(map.IsInsideWall(position)).IsFalse();
            }
            AssertThat(position.DistanceTo(At(7, 1)) <= 40).IsTrue();
        }

        [TestCase]
        public void AClosedRoomHasNoPathUntilItOpens()
        {
            var (map, bounds) = TwoRooms();
            map.Extra = new[] { new Rect2(4 * TextLevel.Cell, 7 * TextLevel.Cell, TextLevel.Cell, TextLevel.Cell) };
            var field = new FlowField(map, bounds);
            field.Update(new[] { At(7, 1) });
            AssertThat(float.IsFinite(field.Distance(At(1, 1)))).IsFalse();
            AssertThat(field.Direction(At(1, 1))).IsEqual(Vector2.Zero);
            map.Extra = Array.Empty<Rect2>();
            field.Update(new[] { At(7, 1) });
            AssertThat(float.IsFinite(field.Distance(At(1, 1)))).IsTrue();
        }

        [TestCase]
        public void TheLaboratoryIsPlayable()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get(MapInfo.Laboratory).Path).Instantiate<TextLevel>();
            var field = new FlowField(level.Visibility, level.Bounds.Value);
            field.Update(new[] { level.PlayerSpawns[0] });
            AssertThat(level.PlayerSpawns.Count >= 4).IsTrue();
            AssertThat(level.EnemySpawns.Count >= 8).IsTrue();
            AssertThat(level.PlayerSpawns.Concat(level.EnemySpawns).All(p => float.IsFinite(field.Distance(p)))).IsTrue();
            level.Free();
        }

        [TestCase]
        public void AnEnemyKnowsItsKindFromItsNameAndDiesOnce()
        {
            var enemy = GD.Load<PackedScene>("res://scenes/entities/enemy/enemy.tscn").Instantiate<Enemy>();
            enemy.Name = Enemy.NameFor(12, 2);
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(enemy);
            AssertThat(enemy.NetId).IsEqual(12);
            AssertThat(enemy.Kind).IsEqual(EnemyKind.All[2]);
            int deaths = 0;
            enemy.Died += (_, _) => deaths++;
            enemy.TakeDamage(new DamageInfo(enemy.Kind.Health - 1, null, Vector2.Zero));
            AssertThat(deaths).IsEqual(0);
            enemy.TakeDamage(new DamageInfo(5, null, Vector2.Zero));
            enemy.TakeDamage(new DamageInfo(5, null, Vector2.Zero));
            AssertThat(deaths).IsEqual(1);
        }
    }
}
