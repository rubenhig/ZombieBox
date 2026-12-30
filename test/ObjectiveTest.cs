using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class ObjectiveTest
    {
        [TestCase]
        public void BasesAreFarApartAndZonesAreReachable()
        {
            foreach (MapInfo map in MapInfo.Versus)
            {
                var level = GD.Load<PackedScene>(map.Path).Instantiate<Level>();
                Vector2[] bases = ObjectiveMode.Bases(level.PlayerSpawns);
                AssertThat(bases[0].DistanceTo(bases[1])).IsGreater(700f);
                // Los dos equipos necesitan sitios en su mitad.
                foreach (int i in new[] { 0, 1 }) AssertThat(level.PlayerSpawns.Count(s => s.DistanceTo(bases[i]) < s.DistanceTo(bases[1 - i]))).IsGreater(1);
                Vector2[] zones = DominationMode.SpotsOf(level.PlayerSpawns, level.Visibility);
                AssertThat(zones.Length).IsEqual(3);
                AssertThat(zones.All(z => !level.Visibility.IsInsideWall(z, 20))).IsTrue();
                AssertThat(Mathf.Abs(zones[1].DistanceTo(bases[0]) - zones[1].DistanceTo(bases[1]))).IsLess(250f);
                level.Free();
            }
        }

        [TestCase]
        public void RoomsOfferEveryTeamMode()
        {
            foreach (string mode in RoomSettings.Modes) AssertThat(GameMode.TitleOf(mode) == "Deathmatch").IsEqual(mode == GameMode.Deathmatch);
            AssertThat(RoomSettings.Modes.Count(GameMode.IsTeam)).IsEqual(4);
        }
    }
}
