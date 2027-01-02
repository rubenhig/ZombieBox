using GdUnit4;
using Godot;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Zoom y movimiento de la cámara.</summary>
    [TestSuite]
    public class CameraRulesTest
    {
        [TestCase]
        public void ZoomOnlyComesCloser()
        {
            AssertThat(CameraRules.Zoomed(1, -1)).IsEqual(1f);
            float zoom = 1;
            for (int i = 0; i < 40; i++) zoom = CameraRules.Zoomed(zoom, 1);
            AssertThat(zoom).IsEqual(CameraRules.MaxZoom);
            AssertThat(CameraRules.Zoomed(zoom, 1)).IsEqual(CameraRules.MaxZoom);
            // Ir y volver deja donde se estaba, y un aviso con muchos pasos de golpe no va de punta a punta.
            AssertThat(Mathf.Abs(CameraRules.Zoomed(CameraRules.Zoomed(1.2f, 0.3f), -0.3f) - 1.2f) < 0.001f).IsTrue();
            AssertThat(CameraRules.Zoomed(1, 40)).IsLess(1.2f);
        }

        [TestCase]
        public void ZoomEasesTheSameAtAnyFrameRate()
        {
            float[] ends = new[] { 30, 60, 144 }.Select(fps =>
            {
                float zoom = 1;
                for (int i = 0; i < fps / 10; i++) zoom = CameraRules.Ease(zoom, 1.5f, 1f / fps);
                return zoom;
            }).ToArray();
            AssertThat(ends.Max() - ends.Min()).IsLess(0.02f);
            AssertThat(ends[0]).IsBetween(1.2f, 1.49f);
            float last = 1;
            for (int i = 0; i < 60; i++) last = CameraRules.Ease(last, 1.5f, 1 / 60f);
            AssertThat(last).IsEqual(1.5f); // y acaba de llegar
        }
    }
}
