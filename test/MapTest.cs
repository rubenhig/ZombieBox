using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Lo que debe cumplir cualquier mapa del multijugador.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MapTest
    {
        private static readonly Vector2I[] Sides = { Vector2I.Right, Vector2I.Left, Vector2I.Up, Vector2I.Down };

        private static int Reachable(HashSet<Vector2I> free, Vector2I? closed)
        {
            Vector2I start = free.First(c => c != closed);
            var seen = new HashSet<Vector2I> { start };
            var pending = new Stack<Vector2I>(seen);
            while (pending.TryPop(out Vector2I cell))
                foreach (Vector2I next in Sides.Select(s => cell + s))
                    if (next != closed && free.Contains(next) && seen.Add(next)) pending.Push(next);
            return seen.Count;
        }

        [TestCase]
        public void EveryMapCanBeFlankedAndHasRoomForItsPlayers()
        {
            WeaponData blast = Blast.Barrel;
            foreach (MapInfo map in MapInfo.Versus)
            {
                var level = GD.Load<PackedScene>(map.Path).Instantiate<TextLevel>();
                string[] rows = level.Layout.Split('\n').Select(r => r.TrimEnd()).Where(r => r.Length > 0).ToArray();
                Vector2[] spawns = level.PlayerSpawns.ToArray(), barrels = level.Barrels.ToArray();
                level.Free();

                AssertThat(rows.All(r => r.Length == rows[0].Length)).OverrideFailureMessage($"{map.Title}: filas desiguales").IsTrue();
                var free = new HashSet<Vector2I>();
                for (int y = 0; y < rows.Length; y++)
                    for (int x = 0; x < rows[y].Length; x++)
                        if (rows[y][x] != '#') free.Add(new Vector2I(x, y));
                bool closed = free.All(c => c.X > 0 && c.Y > 0 && c.X < rows[0].Length - 1 && c.Y < rows.Length - 1);
                AssertThat(closed).OverrideFailureMessage($"{map.Title}: se puede salir").IsTrue();
                AssertThat(Reachable(free, null)).OverrideFailureMessage($"{map.Title}: hay zonas aisladas").IsEqual(free.Count);
                // Si tapar una sola casilla aísla algo, a ese sitio solo se llega por ahí.
                Vector2I[] only = free.Where(c => Reachable(free, c) != free.Count - 1).ToArray();
                AssertThat(only.Length).OverrideFailureMessage($"{map.Title}: ruta única por {string.Join(" ", only)}").IsEqual(0);

                // Se cumple haya bidones o los hayan reventado. Ninguno cierra un paso ni está donde alguien aparece.
                var standing = free.Where(c => rows[c.Y][c.X] != 'X').ToHashSet();
                AssertThat(Reachable(standing, null)).OverrideFailureMessage($"{map.Title}: un bidón aísla algo").IsEqual(standing.Count);
                foreach (Vector2 barrel in barrels)
                {
                    bool roomy = Enumerable.Range(0, 9).All(i => free.Contains((Vector2I)(barrel / TextLevel.Cell).Floor() + new Vector2I(i % 3 - 1, i / 3 - 1)));
                    AssertThat(roomy).OverrideFailureMessage($"{map.Title}: el bidón de {barrel} está pegado a una pared").IsTrue();
                    AssertThat(spawns.All(s => s.DistanceTo(barrel) > blast.BlastRadius + 60)).OverrideFailureMessage($"{map.Title}: se aparece al lado del bidón de {barrel}").IsTrue();
                }

                AssertThat(spawns.Length >= map.MaxPlayers).OverrideFailureMessage($"{map.Title}: faltan apariciones").IsTrue();
                float closest = spawns.SelectMany((a, i) => spawns.Skip(i + 1).Select(b => a.DistanceTo(b))).Min();
                AssertThat(closest > 380).OverrideFailureMessage($"{map.Title}: dos apariciones a {closest} px").IsTrue();
            }
        }

        /// <summary>Por equipos, nadie ve a un rival al aparecer. Los pequeños no: ahí todo está a la vista.</summary>
        [TestCase]
        public void NoTeamSeesTheOtherWhenTheMatchStarts()
        {
            foreach (MapInfo map in MapInfo.Versus.Where(m => m.MaxPlayers == 8))
            {
                var level = GD.Load<PackedScene>(map.Path).Instantiate<TextLevel>();
                Vector2[] bases = ObjectiveMode.Bases(level.PlayerSpawns);
                var sides = level.PlayerSpawns.ToLookup(s => s.DistanceTo(bases[0]) < s.DistanceTo(bases[1]));
                string seen = string.Join(", ", from a in sides[true] from b in sides[false] where level.Visibility.CanSee(a, b, VisibilityMap.PeekMargin, 30) || level.Visibility.CanSee(b, a, VisibilityMap.PeekMargin, 30) select $"{a / TextLevel.Cell} y {b / TextLevel.Cell}");
                int spawns = sides[true].Count();
                level.Free();
                AssertThat(seen).OverrideFailureMessage($"{map.Title}: se ven al aparecer {seen}").IsEqual("");
                AssertThat(spawns).IsEqual(4);
            }
        }

        /// <summary>Un equipo entero puede salir del mismo punto: nadie encima de otro ni dentro de una pared.</summary>
        [TestCase]
        public void AWholeTeamFitsAroundEverySpawn()
        {
            foreach (MapInfo map in MapInfo.Versus.Concat(MapInfo.Coop))
            {
                var level = GD.Load<PackedScene>(map.Path).Instantiate<TextLevel>();
                foreach (Vector2 spawn in level.PlayerSpawns)
                {
                    var team = new List<Vector2>();
                    for (int i = 0; i < 4; i++) team.Add(GameMode.Beside(spawn, team, level.Visibility));
                    bool apart = team.All(a => team.Count(b => a.DistanceTo(b) < 60) == 1), free = !team.Any(p => level.Visibility.IsInsideWall(p, ProjectileSystem.PlayerRadius));
                    AssertThat(apart && free).OverrideFailureMessage($"{map.Title}: en {spawn / TextLevel.Cell} salen en {string.Join(" ", team.Select(p => p / TextLevel.Cell))}").IsTrue();
                }
                level.Free();
            }
        }

        /// <summary>Los mapas pensados para equipos: los dos lados iguales y cada sitio con su nombre.</summary>
        [TestCase]
        public void TacticalMapsAreFairAndTheirPlacesHaveNames()
        {
            foreach (string id in new[] { "street", "station" })
            {
                var level = GD.Load<PackedScene>(MapInfo.Get(id).Path).Instantiate<TextLevel>();
                string cells = string.Concat(level.Layout.Split('\n').Select(r => r.Trim()));
                AssertThat(new string(cells.Reverse().ToArray())).IsEqual(cells);

                Vector2[] bases = ObjectiveMode.Bases(level.PlayerSpawns);
                var places = level.NamedPlaces;
                AssertThat(places.Select(p => p.Name).Distinct().Count()).IsEqual(places.Count);
                AssertThat(places.Any(a => places.Any(b => a != b && a.Area.Intersects(b.Area)))).IsFalse();
                AssertThat(places.All(p => level.Bounds.Value.Encloses(p.Area))).IsTrue();
                AssertThat(bases.All(b => level.PlaceAt(b) != null)).IsTrue();

                // El decorado 3D va por casillas: si cambia el plano, hay que cambiarlo.
                string[] rows = level.Layout.Split('\n');
                var dressed = MapTheme.For(id).Blocks.SelectMany(b => from y in Enumerable.Range(b.Cells.Position.Y, b.Cells.Size.Y) from x in Enumerable.Range(b.Cells.Position.X, b.Cells.Size.X) select new Vector2I(x, y)).ToList();
                AssertThat(dressed.Where(c => rows[c.Y][c.X] != '#')).OverrideFailureMessage($"{id}: decorado sin pared debajo").IsEmpty();
                AssertThat(dressed.Distinct().Count()).IsEqual(dressed.Count);
                level.Free();
            }
        }

        /// <summary>En 3D, lo que se ve es lo que para las balas: ni sobresale de la pared ni tapa más que ella.</summary>
        [TestCase]
        public void SceneryFillsExactlyTheWallItReplaces()
        {
            foreach (string id in new[] { "street", "station" })
                foreach (var (cells, prop) in MapTheme.For(id).Blocks)
                {
                    var mesh = new SceneryMesh(_ => false);
                    new Scenery(mesh, MapTheme.For(id)).Build(prop, (from y in Enumerable.Range(cells.Position.Y, cells.Size.Y) from x in Enumerable.Range(cells.Position.X, cells.Size.X) select new Vector2I(x, y)).ToList());
                    Aabb box = mesh.Commit().GetAabb();
                    Vector3 low = box.Position * Space3D.PixelsPerUnit, high = box.End * Space3D.PixelsPerUnit;
                    Rect2 wall = new Rect2(cells.Position * TextLevel.Cell, cells.Size * TextLevel.Cell), top = new(low.X, low.Z, high.X - low.X, high.Z - low.Z);
                    bool fits = wall.Grow(2).Encloses(top), fills = top.Grow(3).Encloses(wall);
                    AssertThat(fits && fills && high.Y >= Space3D.WallHeight - 0.1f && high.Y <= Space3D.WallHeight + 8)
                        .OverrideFailureMessage($"{id}, {prop} en {cells}: de {low} a {high}").IsTrue();
                }
        }

        [TestCase]
        public void TheWarehouseAndTheMarketHaveBarrels()
        {
            foreach (string id in new[] { MapInfo.Warehouse, "market" })
            {
                var level = GD.Load<PackedScene>(MapInfo.Get(id).Path).Instantiate<TextLevel>();
                int barrels = level.Barrels.Count;
                level.Free();
                AssertThat(barrels).IsBetween(2, 4);
            }
        }
    }
}
