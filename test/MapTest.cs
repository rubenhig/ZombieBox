using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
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
                    AssertThat(spawns.All(s => s.DistanceTo(barrel) > Blast.Barrel.BlastRadius + 60)).OverrideFailureMessage($"{map.Title}: se aparece al lado del bidón de {barrel}").IsTrue();
                }

                AssertThat(spawns.Length >= map.MaxPlayers).OverrideFailureMessage($"{map.Title}: faltan apariciones").IsTrue();
                float closest = spawns.SelectMany((a, i) => spawns.Skip(i + 1).Select(b => a.DistanceTo(b))).Min();
                AssertThat(closest > 380).OverrideFailureMessage($"{map.Title}: dos apariciones a {closest} px").IsTrue();
            }
        }

        /// <summary>Los mapas pensados para equipos: los dos lados iguales, y nadie ve a un rival al aparecer.</summary>
        [TestCase]
        public void TacticalMapsAreFairAndTheirPlacesHaveNames()
        {
            foreach (string id in new[] { "street", "station" })
            {
                var level = GD.Load<PackedScene>(MapInfo.Get(id).Path).Instantiate<TextLevel>();
                string cells = string.Concat(level.Layout.Split('\n').Select(r => r.Trim()));
                AssertThat(new string(cells.Reverse().ToArray())).IsEqual(cells);

                Vector2[] bases = ObjectiveMode.Bases(level.PlayerSpawns);
                var sides = level.PlayerSpawns.ToLookup(s => s.DistanceTo(bases[0]) < s.DistanceTo(bases[1]));
                AssertThat(sides[true].Count()).IsEqual(4);
                AssertThat(sides[true].Any(a => sides[false].Any(b => level.Visibility.CanSee(a, b, VisibilityMap.PeekMargin, 30)))).IsFalse();

                var places = level.NamedPlaces;
                AssertThat(places.Select(p => p.Name).Distinct().Count()).IsEqual(places.Count);
                AssertThat(places.Any(a => places.Any(b => a != b && a.Area.Intersects(b.Area)))).IsFalse();
                AssertThat(places.All(p => level.Bounds.Value.Encloses(p.Area))).IsTrue();
                AssertThat(bases.All(b => level.PlaceAt(b) != null)).IsTrue();
                level.Free();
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
