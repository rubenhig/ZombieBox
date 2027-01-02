using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Dónde cae lo que se lanza: por encima de las paredes, pero nunca dentro de una ni donde no se puede llegar.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class LandingTest
    {
        private static Vector2 Throw(VisibilityMap map, Vector2 from, float distance, float aim = 0) => GadgetRules.Landing(map, from, aim, distance);

        /// <summary>Un mapa de texto, como los de verdad.</summary>
        private static VisibilityMap Drawn(params string[] rows)
        {
            var level = new TextLevel { Layout = string.Join("\n", rows) };
            level.SetDoors(0);
            VisibilityMap map = level.Visibility;
            level.Free();
            return map;
        }
        private static Vector2 Cell(float x, float y) => new Vector2(x + 0.5f, y + 0.5f) * TextLevel.Cell;

        [TestCase]
        public void GoesOverWallsUpToItsReach()
        {
            var map = new VisibilityMap(new[] { new Rect2(200, -100, 64, 200) });
            AssertThat(Throw(map, Vector2.Zero, 300, Mathf.Pi)).IsEqual(new Vector2(-300, 0));
            AssertThat(Throw(map, Vector2.Zero, 9000, Mathf.Pi)).IsEqual(new Vector2(-GadgetRules.MaxReach, 0));
            AssertThat(Throw(map, Vector2.Zero, -50)).IsEqual(Vector2.Zero);
            AssertThat(Throw(map, Vector2.Zero, 100)).IsEqual(new Vector2(100, 0)); // delante
            AssertThat(Throw(map, Vector2.Zero, 400)).IsEqual(new Vector2(400, 0)); // detrás
        }

        [TestCase]
        public void OnAWallItFallsOnTheNearestSideOfTheCursor()
        {
            var map = new VisibilityMap(new[] { new Rect2(200, -100, 64, 200) });
            AssertThat(Throw(map, Vector2.Zero, 220)).IsEqual(new Vector2(176, 0));
            AssertThat(Throw(map, Vector2.Zero, 245)).IsEqual(new Vector2(288, 0));
            AssertThat(Throw(map, Vector2.Zero, 270)).IsEqual(new Vector2(288, 0)); // demasiado pegado
            // Dos seguidas son una; y si al otro lado ya no se llega, se queda en este.
            var thick = new VisibilityMap(new[] { new Rect2(200, -100, 64, 200), new Rect2(264, -100, 64, 200) });
            AssertThat(Throw(thick, Vector2.Zero, 270)).IsEqual(new Vector2(352, 0));
            AssertThat(Throw(new VisibilityMap(new[] { new Rect2(200, -100, 240, 200) }), Vector2.Zero, 450)).IsEqual(new Vector2(176, 0));
        }

        [TestCase]
        public void HuggingAWallDoesNotSpoilTheThrow()
        {
            var map = new VisibilityMap(new[] { new Rect2(-500, 20, 1000, 64) });
            AssertThat(Throw(map, Vector2.Zero, 300)).IsEqual(new Vector2(300, 0)); // a lo largo de ella
            AssertThat(Throw(map, Vector2.Zero, 200, Mathf.Pi / 2)).IsEqual(new Vector2(0, 200)); // por encima
            Vector2 inside = Throw(map, Vector2.Zero, 30, Mathf.Pi / 2);
            AssertThat(map.IsInsideWall(inside) || inside.Length() > 2).IsFalse(); // a los pies
        }

        [TestCase]
        public void NeverLandsWhereNobodyCanWalk()
        {
            // Un hueco sellado a la derecha, otra sala detrás de una puerta y el borde del mapa.
            string[] rows = { "##########", "#....#.#.#", "#....###.#", "#....1...#", "##########" };
            VisibilityMap closed = Drawn(rows), open = new(closed.Walls) { Floor = closed.Floor };
            Vector2 sealedGap = Cell(6, 1), room = Cell(8, 3), me = Cell(4, 1), low = Cell(4, 3);
            AssertThat(closed.AreConnected(me, sealedGap) || closed.AreConnected(me, room) || open.AreConnected(me, sealedGap)).IsFalse();
            AssertThat(open.AreConnected(me, room)).IsTrue();
            AssertThat(Throw(closed, low, low.DistanceTo(room)).X < 5 * TextLevel.Cell).IsTrue();
            AssertThat(Throw(open, low, low.DistanceTo(room))).IsEqual(room);
            // Sobre el hueco: con la puerta abierta, a la sala de más allá.
            AssertThat(Throw(closed, me, 128).X < 5 * TextLevel.Cell).IsTrue();
            AssertThat(open.AreConnected(me, Throw(open, me, 140))).IsTrue();
            AssertThat(Throw(closed, me, 400, -Mathf.Pi / 2).Y).IsBetween(TextLevel.Cell + GadgetRules.WallMargin - 1, me.Y);
            AssertThat(closed.AreConnected(me, new Vector2(-50, 100)) || closed.AreConnected(new Vector2(-50, 100), new Vector2(-60, 100))).IsFalse();
        }

        /// <summary>En todos los mapas, desde cualquier sitio en que quepa alguien y hacia todas partes. En Zombies, según se abren las puertas.</summary>
        [TestCase]
        public void InEveryMapItLandsOnReachableFloor()
        {
            var random = new System.Random(5);
            foreach (MapInfo info in MapInfo.Versus.Concat(MapInfo.Coop))
            {
                var level = GD.Load<PackedScene>(info.Path).Instantiate<TextLevel>();
                Rect2 bounds = level.Bounds.Value;
                int throws = 0, over = 0, moved = 0;
                string wrong = null;
                foreach (int doors in info.Id == MapInfo.Laboratory ? new[] { 0, 1, 2, 4, 8, 11, 31, 511 } : new[] { 511 })
                {
                    level.SetDoors(doors);
                    VisibilityMap map = level.Visibility;
                    // Por dónde se anda, contado aparte: de casilla en casilla sobre el dibujo del mapa.
                    HashSet<Vector2I> walkable = Walkable(level, doors);
                    foreach (Vector2I cell in walkable)
                        for (int i = 0; i < 24; i++)
                        {
                            // Una de cada tres, pegado a lo que tenga al lado, a 20 px: lo que mide.
                            Vector2 off = i % 3 == 0 ? new Vector2(random.Next(2) * 24 - 12, random.Next(2) * 24 - 12) : new Vector2(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * 24;
                            Vector2 from = Cell(cell.X, cell.Y) + off;
                            float aim = random.NextSingle() * Mathf.Tau, distance = random.Next(0, 256) * 2;
                            Vector2 at = GadgetRules.Landing(map, from, aim, distance), wanted = from + Vector2.FromAngle(aim) * Mathf.Min(distance, GadgetRules.MaxReach);
                            throws++;
                            if (!map.LineOfSight(from, at)) over++;
                            if (at.DistanceTo(wanted) > 1) moved++;
                            if (map.IsInsideWall(at) && !map.Low.Any(l => l.HasPoint(at))) wrong ??= $"{info.Title}: dentro de un muro, de {from} a {at}";
                            if (!bounds.HasPoint(at) || !walkable.Contains((Vector2I)(at / TextLevel.Cell).Floor())) wrong ??= $"{info.Title}, puertas {doors}: donde no se llega, de {from} a {at}";
                            if (at.DistanceTo(from) > GadgetRules.MaxReach + 1) wrong ??= $"{info.Title}: demasiado lejos, de {from} a {at}";
                            // Si donde señala está despejado, cae justo ahí.
                            if (walkable.Contains((Vector2I)(wanted / TextLevel.Cell).Floor()) && !map.Standing.Any(w => w.Grow(GadgetRules.WallMargin + 1).HasPoint(wanted)) && at.DistanceTo(wanted) > 1) wrong ??= $"{info.Title}: había sitio en {wanted} y cae en {at}";
                        }
                }
                level.Free();
                AssertThat(wrong).IsNull();
                AssertThat(over > throws / 20 && moved > 0).OverrideFailureMessage($"{info.Title}: casi nada pasa por encima ({over} de {throws})").IsTrue();
            }
        }

        private static HashSet<Vector2I> Walkable(TextLevel level, int doors)
        {
            string[] rows = level.Layout.Split('\n').Select(r => r.TrimEnd()).Where(r => r.Length > 0).ToArray();
            bool Open(Vector2I c) => c.Y >= 0 && c.Y < rows.Length && c.X >= 0 && c.X < rows[c.Y].Length && rows[c.Y][c.X] is var what && what != '#' && (what is < '1' or > '9' || (doors & 1 << what - '1') != 0);
            var seen = new HashSet<Vector2I>(level.PlayerSpawns.Select(s => (Vector2I)(s / TextLevel.Cell).Floor()));
            var pending = new Stack<Vector2I>(seen);
            while (pending.TryPop(out Vector2I cell))
                foreach (Vector2I side in new[] { Vector2I.Right, Vector2I.Left, Vector2I.Up, Vector2I.Down })
                    if (Open(cell + side) && seen.Add(cell + side)) pending.Push(cell + side);
            return seen;
        }

        /// <summary>Lo que enseña la guía y lo que decide el servidor, que solo recibe el comando, son el mismo sitio.</summary>
        [TestCase]
        public void TheServerLandsItWhereTheClientShowsIt()
        {
            var level = GD.Load<PackedScene>(MapInfo.Get("market").Path).Instantiate<TextLevel>();
            (VisibilityMap client, VisibilityMap server) = (level.Visibility, new VisibilityMap(level.Visibility.Walls) { Floor = level.Bounds });
            Vector2[] places = level.PlayerSpawns.ToArray();
            level.Free();
            var random = new System.Random(3);
            var read = new List<PlayerCommand>();
            for (int i = 0; i < 2000; i++)
            {
                PlayerCommand mine = new PlayerCommand { Tick = 50, ViewTick = 45, Use = Use.FirstGadget, Aim = random.NextSingle() * Mathf.Tau, Distance = random.NextSingle() * 600 }.Quantized();
                using var stream = new MemoryStream();
                PlayerCommand.WriteAll(new BinaryWriter(stream), new[] { mine });
                stream.Position = 0;
                AssertThat(PlayerCommand.TryReadAll(new BinaryReader(stream), read)).IsTrue();
                Vector2 from = places[i % places.Length];
                AssertThat(GadgetRules.Landing(server, from, read[0].Aim, read[0].Distance)).IsEqual(GadgetRules.Landing(client, from, mine.Aim, mine.Distance));
            }
        }
    }
}
