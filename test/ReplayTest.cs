using GdUnit4;
using Godot;
using System.IO;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    [RequireGodotRuntime]
    public class ReplayTest
    {
        [TestCase]
        public void ShowsTheVictimAsTheKillerSawThem()
        {
            var recorder = new ReplayRecorder();
            for (int tick = 0; tick <= 300; tick++)
            {
                recorder.Record(tick, 1, new Vector2(tick, 0), 0);
                recorder.Record(tick, 2, new Vector2(0, tick), 1);
                recorder.Record(tick, 3, new Vector2(9, 9), 0);
            }
            recorder.RecordShot(240, 2, Vector2.Zero, 1, 0, 0);
            recorder.RecordShot(290, 3, Vector2.Zero, 1, 0, 0);
            recorder.RecordShot(295, 1, Vector2.Zero, 1, 2, viewDelay: 12);
            Replay replay = recorder.Build(300, killer: 1, victim: 2);

            AssertThat(replay.Delay).IsEqual(12); // el humo se retrasa lo mismo
            AssertThat(replay.Killer[^1].Value.Position).IsEqual(new Vector2(300, 0));
            AssertThat(replay.Victim[^1].Value.Position).IsEqual(new Vector2(0, 288));
            // Los disparos de la víctima llevan el mismo retraso; los de otros no aparecen.
            AssertThat(replay.Shots.Select(s => (s.Tick, s.ByKiller)).ToArray()).ContainsExactly((102, false), (145, true));
        }

        [TestCase]
        public void SurvivesTheTripAndPlayersWhoJustArrived()
        {
            var replay = new Replay { KillerId = -3, VictimId = 77, BlastAt = new Vector2(5, 6), BlastRadius = 170 };
            replay.Killer[^2] = (new Vector2(10, 0), 0);
            replay.Killer[^1] = (new Vector2(20, 0), 1);
            replay.Shots.Add(new ReplayShot(150, true, new Vector2(1, 2), 3, 3));
            replay.Barrels.Add(new ReplayBarrel(new Vector2(1, 2), 255));
            replay.Smokes.Add(new ReplaySmoke(new Vector2(-30, 40), -400, 70));
            using var stream = new MemoryStream();
            replay.Write(new BinaryWriter(stream));
            stream.Position = 0;
            Replay read = Replay.Read(new BinaryReader(stream));

            AssertThat(read.KillerId).IsEqual(-3);
            AssertThat(read.Shots[0].ByKiller && read.Shots[0].Weapon == 3 && read.Shots[0].Tick == 150).IsTrue();
            AssertThat(read.Barrels[0]).IsEqual(replay.Barrels[0]);
            AssertThat(read.Smokes[0]).IsEqual(replay.Smokes[0]);
            AssertThat(read.BlastRadius).IsEqual(170f);
            AssertThat(Replay.At(read.Killer, 0) == null).IsTrue();
            AssertThat(Replay.At(read.Killer, Replay.Ticks - 1.5f).Value.Position).IsEqual(new Vector2(15, 0));
        }
    }
}
