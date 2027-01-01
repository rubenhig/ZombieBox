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
            for (int wave = 2; wave <= 30; wave++)
                AssertThat(WavePlan.Count(wave, 2) > WavePlan.Count(wave - 1, 2) && WavePlan.Count(wave, 4) > WavePlan.Count(wave, 2)).IsTrue();
        }

        [TestCase]
        public void EveryKindArrivesEarly() =>
            AssertThat(EnemyKind.All.Select(k => k.FromWave).ToArray()).IsEqual(new[] { 1, 2, 4, 5, 7 });

        [TestCase]
        public void AThemeBringsWhatItAnnounces()
        {
            WaveTheme Theme(string id) => WaveTheme.All.Single(t => t.Id == id);
            var random = new Random(1);
            for (int players = 1; players <= 4; players++)
                for (int wave = 5; wave <= 29; wave += 3)
                {
                    // En la 5 se estrena el demonio: uno, haya el tema que haya.
                    List<int> pack = WavePlan.Enemies(wave, players, random, Theme("pack"));
                    AssertThat(pack.Count(k => k == EnemyKind.Demon)).IsEqual(wave == 5 ? 1 : 0);
                    AssertThat(pack.All(k => k is EnemyKind.Runner or EnemyKind.Demon)).IsTrue();
                    AssertThat(pack.Count < WavePlan.Count(wave, players)).IsTrue();
                    List<int> move = WavePlan.Enemies(wave, players, random, Theme("move"));
                    int tanks = move.Count(k => k == EnemyKind.Tank);
                    AssertThat(tanks >= 1 && tanks * 7 <= move.Count).IsTrue();
                }
            List<int> fireworks = WavePlan.Enemies(8, 2, random, Theme("fireworks"));
            AssertThat(fireworks.Count(k => k == EnemyKind.Bomber) * 4).IsEqual(fireworks.Count);
            AssertThat(fireworks.Distinct().Count()).IsEqual(2);
        }

        [TestCase]
        public void ThemesComeWithoutEventsAndOnlyWithKnownKinds()
        {
            AssertThat(Enumerable.Range(1, 15).Where(WavePlan.HasTheme).ToArray()).IsEqual(new[] { 5, 8, 11, 14 });
            AssertThat(Enumerable.Range(1, 60).Any(w => WavePlan.HasTheme(w) && WavePlan.HasEvent(w))).IsFalse();
            // Desde el primero hay donde elegir, aunque no se repita el anterior.
            AssertThat(WaveTheme.All.Count(t => t.FromWave <= 5) >= 2).IsTrue();
            AssertThat(WaveTheme.All.All(t => t.FromWave <= 8)).IsTrue();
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
            map.Doors = new[] { new Rect2(4 * TextLevel.Cell, 7 * TextLevel.Cell, TextLevel.Cell, TextLevel.Cell) };
            var field = new FlowField(map, bounds);
            field.Update(new[] { At(7, 1) });
            AssertThat(float.IsFinite(field.Distance(At(1, 1)))).IsFalse();
            AssertThat(field.Direction(At(1, 1))).IsEqual(Vector2.Zero);
            map.Doors = Array.Empty<Rect2>();
            field.Update(new[] { At(7, 1) });
            AssertThat(float.IsFinite(field.Distance(At(1, 1)))).IsTrue();
        }

        private static readonly Vector2[] Beside = { new(0, 0), new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
        private static bool CanUse(FlowField field, Station s) => Beside.Any(b => float.IsFinite(field.Distance(s.Center + b * TextLevel.Cell)));

        [TestCase]
        public void TheLaboratoryOpensStepByStep()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get(MapInfo.Laboratory).Path).Instantiate<TextLevel>();
            List<Station> stations = Shop.Stations(level);
            AssertThat(stations.Count(s => s.Kind == StationKind.Door)).IsEqual(5);
            AssertThat(stations.Count(s => s.Kind == StationKind.Perk)).IsEqual(PerkInfo.All.Length);
            AssertThat(stations.Count(s => s.Kind == StationKind.Box) >= 2).IsTrue();

            level.SetDoors(0);
            var field = new FlowField(level.Visibility, level.Bounds.Value);
            field.Update(new[] { level.PlayerSpawns[0] });
            AssertThat(level.PlayerSpawns.Count >= 4 && level.PlayerSpawns.All(p => float.IsFinite(field.Distance(p)))).IsTrue();
            // Encerrados desde el principio: por algún sitio tienen que salir y algo hay que poder comprar.
            AssertThat(level.EnemySpawns.Count(p => float.IsFinite(field.Distance(p))) >= 3).IsTrue();
            AssertThat(level.EnemySpawns.Any(p => !float.IsFinite(field.Distance(p)))).IsTrue();
            AssertThat(stations.Any(s => s.Kind == StationKind.Weapon && CanUse(field, s))).IsTrue();

            // Comprando lo que esté a mano se llega a todo.
            int open = 0;
            for (int round = 0; round < 5; round++)
            {
                foreach (Station door in stations.Where(s => s.Kind == StationKind.Door && CanUse(field, s))) open |= door.Value;
                level.SetDoors(open);
                field.Update(new[] { level.PlayerSpawns[0] });
            }
            AssertThat(stations.All(s => CanUse(field, s))).IsTrue();
            AssertThat(level.EnemySpawns.All(p => float.IsFinite(field.Distance(p)))).IsTrue();
            level.Free();
        }

        [TestCase]
        public void ABoughtWeaponReplacesTheOneInHand()
        {
            AssertThat(Shop.With(new Loadout(0), 0, 2)).IsEqual(new Loadout(2, 0));
            AssertThat(Shop.With(new Loadout(2, 0), 2, 3)).IsEqual(new Loadout(3, 0));
            AssertThat(Shop.With(new Loadout(2, 0), 0, 3)).IsEqual(new Loadout(3, 2));
            Player player = PlayerRulesTest.Spawn();
            player.Weapons.Carried = new Loadout(0);
            player.Weapons.Carried = new Loadout(2, 0);
            AssertThat(player.Weapons.Index).IsEqual(2);
        }

        [TestCase]
        public void ThePerksHaveALimitAndAreLostWithTheLife()
        {
            Player player = PlayerRulesTest.Spawn();
            var station = new Station(StationKind.Perk, new Rect2(), (int)Perk.Armor, 1500);
            player.Points = 1499;
            AssertThat(Shop.For(station, player).Allowed).IsFalse();
            player.Points = 1500;
            AssertThat(Shop.For(station, player).Allowed).IsTrue();
            player.Perks = (int)Perk.Armor;
            AssertThat(player.FullHealth).IsEqual(Player.MaxHealth + PerkInfo.ArmorHealth);
            AssertThat(Shop.For(station, player).Allowed).IsFalse();
            player.Perks = (int)(Perk.Hands | Perk.Boots | Perk.Heavy);
            AssertThat(Shop.For(station, player).Allowed).IsFalse();
            AssertThat(player.Weapons.ReloadShare).IsEqual(PerkInfo.ReloadShare);
            player.Respawn(Vector2.Zero, 0);
            AssertThat(player.Perks == 0 && player.Weapons.ReloadShare == 1).IsTrue();
        }

        [TestCase]
        public void EveryWeaponOnSaleExists()
        {
            AssertThat(Shop.BoxWeapons.All(w => LoadoutScreen.Catalog[w.Weapon].DisplayName is not ("" or "Escupitajo"))).IsTrue();
            AssertThat(Shop.BoxWeapons.Any(w => LoadoutScreen.Catalog[w.Weapon].DisplayName == "Lanzacohetes")).IsTrue();
        }

        private static Player Fighter()
        {
            Player player = PlayerRulesTest.Spawn();
            player.FallSeconds = Rescue.BleedSeconds;
            player.Respawn(Vector2.Zero, 0);
            return player;
        }
        private static DamageInfo Hit(int amount) => new(amount, null, Vector2.Zero);

        [TestCase]
        public void AFallenPlayerIsRevivedForAHeart()
        {
            Player helper = Fighter(), fallen = Fighter();
            int deaths = 0;
            fallen.Died += (_, _) => deaths++;
            fallen.TakeDamage(Hit(500));
            AssertThat(fallen.Downed && fallen.IsAlive && deaths == 0).IsTrue();
            AssertThat(Rescue.Near(helper, new[] { helper, fallen })).IsEqual(fallen);
            AssertThat(Rescue.Near(fallen, new[] { helper, fallen })).IsNull();

            var rescue = new Rescue();
            int ticks = 0;
            while (!rescue.Help(helper, fallen, ++ticks)) rescue.Step(new[] { helper, fallen }, ticks);
            AssertThat(ticks).IsEqual(Rescue.ReviveTicks);
            AssertThat(fallen.Standing && fallen.Health == ZombiesMode.Heart).IsTrue();
            AssertThat(helper.Health).IsEqual(Player.MaxHealth - ZombiesMode.Heart);
        }

        [TestCase]
        public void WithTheLastHeartTheHelperFallsInstead()
        {
            Player helper = Fighter(), fallen = Fighter();
            helper.TakeDamage(Hit(70));
            fallen.TakeDamage(Hit(500));
            var rescue = new Rescue();
            for (int t = 1; !rescue.Help(helper, fallen, t); t++) { }
            AssertThat(fallen.Standing && helper.Downed).IsTrue();
        }

        [TestCase]
        public void NobodyHelpsAndTheFallenDies()
        {
            Player helper = Fighter(), fallen = Fighter();
            int deaths = 0;
            fallen.Died += (_, _) => deaths++;
            fallen.TakeDamage(Hit(500));
            fallen.TakeDamage(Hit(500));
            var rescue = new Rescue();
            // Ayudar a medias y dejarlo no cuenta para la próxima vez.
            for (int t = 1; t <= 100; t++) rescue.Help(helper, fallen, t);
            int tick = 200;
            rescue.Step(new[] { fallen }, tick);
            AssertThat(fallen.ReviveShare).IsEqual(0);
            for (int i = 0; i < Rescue.BleedSeconds * 60 - 2; i++) rescue.Step(new[] { fallen }, ++tick);
            AssertThat(fallen.IsAlive && deaths == 0).IsTrue();
            rescue.Step(new[] { fallen }, ++tick);
            AssertThat(!fallen.IsAlive && !fallen.Downed && deaths == 1).IsTrue();
        }

        [TestCase]
        public void AFallenPlayerCrawlsAndCannotShoot()
        {
            Player player = Fighter();
            player.TakeDamage(Hit(500));
            AssertThat(player.SpeedShare < 0.5f).IsTrue();
            // Y nadie lo empuja.
            player.Controller.RivalsAt = _ => new[] { (new Vector2(5, 0), 20f) };
            player.Controller.Move(new ZombieBox.Netcode.PlayerCommand { Tick = 40 });
            AssertThat(player.Position).IsEqual(Vector2.Zero);
            AssertThat(player.Controller.Simulate(new ZombieBox.Netcode.PlayerCommand { Tick = 50, Fire = true })).IsFalse();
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
