using GdUnit4;
using Godot;
using System;
using System.IO;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Avisar de que se ha dado: qué viaja, cómo suena y cuándo se ve cada cosa.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class HitNoticeTest
    {
        private static readonly HitKind[] Kinds = Enum.GetValues<HitKind>();

        /// <summary>Solo con qué y a cuántos: ni quién ni dónde.</summary>
        [TestCase]
        public void OnlyWithWhatAndHowManyTravels()
        {
            foreach (HitKind kind in Kinds)
                foreach (int count in new[] { 1, 7, 999 })
                {
                    using var stream = new MemoryStream();
                    NetcodeSystem.WriteStruck(new BinaryWriter(stream), kind, count);
                    AssertThat(stream.ToArray()).IsEqual(new[] { (byte)kind, (byte)Math.Min(count, 255) });
                }
        }

        [TestCase]
        public void EachOneHasItsOwnSound()
        {
            AssertThat(Kinds.Select(HitKindInfo.Sound).Distinct().Count()).IsEqual(Kinds.Length);
            var heard = Kinds.Select(k => Godot.FileAccess.GetFileAsBytes($"res://assets/sounds/{HitKindInfo.Sound(k)}.wav")).ToList();
            foreach (byte[] sound in heard) AssertThat(sound.Length > 1000).IsTrue();
            for (int i = 0; i < heard.Count; i++) for (int j = 0; j < i; j++) AssertThat(heard[i].SequenceEqual(heard[j])).IsFalse();
        }

        [TestCase]
        public void EachOneShowsAndFadesOnItsOwn()
        {
            var marks = new HitMarks();
            AssertThat(Kinds.Any(marks.IsShowing)).IsFalse();
            marks.Show(HitKind.Bullet, 1);
            marks.Show(HitKind.Blind, 3);
            marks._Process(0.1);
            AssertThat(Kinds.Where(marks.IsShowing).ToArray()).IsEqual(new[] { HitKind.Bullet, HitKind.Blind });
            marks._Process(0.5);
            AssertThat(Kinds.Where(marks.IsShowing).ToArray()).IsEqual(new[] { HitKind.Blind }); // hay que leer a cuántos
            marks.Clear();
            AssertThat(Kinds.Any(marks.IsShowing)).IsFalse();
            marks.Free();
        }

        /// <summary>De quién es un humo solo se dice a los suyos; a un rival, nada.</summary>
        [TestCase]
        public void ARivalIsNotToldWhoseSmokeItIs()
        {
            Smoke Told(int to, bool mates)
            {
                using var stream = new MemoryStream();
                new Smoke { Id = 7, Owner = 3, PopTick = 60 }.Write(new BinaryWriter(stream), to, Vector2.Zero, 48, mates);
                stream.Position = 0;
                return Smoke.Read(new BinaryReader(stream), to);
            }
            Smoke mine = Told(3, true), mates = Told(4, true), rival = Told(5, false);
            AssertThat(mine.Owner == 3 && !mine.IsMates).IsTrue();
            AssertThat(mates.Owner == 0 && mates.IsMates).IsTrue();
            AssertThat(rival.Owner == 0 && !rival.IsMates).IsTrue();
        }
    }
}
