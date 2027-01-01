using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>El panel de ajustes (F2). Las armas son las mismas para todo el proceso: lo que estropee uno lo sufre la partida siguiente.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class TuningTest
    {
        private static TuningSystem Open()
        {
            var system = new TuningSystem();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(system);
            return system;
        }

        [TestCase]
        public void EveryFactoryValueFitsInItsSlider()
        {
            TuningSystem system = Open();
            string[] wrong = system.Values.Where(v => v.Get() < v.Min || v.Get() > v.Max || Mathf.Abs(Mathf.Snapped(v.Get() - v.Min, v.Step) - (v.Get() - v.Min)) > 0.001f)
                .Select(v => $"{v.Key}={v.Get()}").ToArray();
            system.Free();
            AssertThat(string.Join(" ", wrong)).IsEqual("");
        }

        [TestCase]
        public void ClosingAMatchLeavesEverythingAsItWas()
        {
            TuningSystem system = Open();
            List<TuningValue> values = system.Values;
            Dictionary<string, float> before = system.Snapshot();
            // Aunque uno de fábrica no cupiera en el panel, hay que devolverlo tal cual.
            TuningValue rate = values.First(v => v.Key.EndsWith(".rate"));
            float factory = rate.Get();
            rate.Set(rate.Min / 2);
            TuningSystem next = Open();
            values.ForEach(v => v.Set(v.Max));
            next.Free();
            float restored = rate.Get();
            rate.Set(factory);
            values.ForEach(v => v.Set(v.Max));
            system.Free();
            AssertThat(restored).IsEqual(rate.Min / 2);
            AssertThat(values.All(v => v.Get() == before[v.Key])).IsTrue();
        }

        [TestCase]
        public void OnlyWhatHasBeenChangedIsSaved()
        {
            TuningSystem system = Open();
            int untouched = system.Changes().Count;
            system.Values[1].Set(system.Values[1].Get() + 1);
            string changed = string.Join(" ", system.Changes().Keys);
            string key = system.Values[1].Key;
            system.Free();
            AssertThat(untouched).IsEqual(0);
            AssertThat(changed).IsEqual(key);
        }
    }
}
