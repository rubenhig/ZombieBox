using GdUnit4;
using Godot;
using System;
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

        private static readonly Vector2 Half = ViewFrame.Size / 2;
        private static Vector2 Follow(Vector2 cursor, float zoom) => CameraRules.Follow(Half + cursor, Half, zoom);
        private static bool Near(Vector2 a, Vector2 b, float room = 0.5f) => a.DistanceTo(b) < room;

        [TestCase]
        public void CloseFightsDoNotMoveTheCamera()
        {
            for (int i = 0; i < 64; i++)
                foreach (float far in new[] { 0, 40, 120, CameraRules.Calm - 1 })
                    AssertThat(Follow(Vector2.FromAngle(i * Mathf.Tau / 64) * far, 1)).IsEqual(Vector2.Zero);
            // Al salir de la calma empieza desde cero, sin un salto.
            AssertThat(Follow(Vector2.Up * (CameraRules.Calm + 2), 1).Length()).IsLess(0.3f);
        }

        [TestCase]
        public void TheCameraLeadsWhereYouAim()
        {
            for (int i = 0; i < 64; i++)
            {
                Vector2 way = Vector2.FromAngle(i * Mathf.Tau / 64), most = CameraRules.MaxLead(1);
                float last = 0;
                for (float far = CameraRules.Calm + 10; far < 1200; far += 10)
                {
                    Vector2 lead = Follow(way * far, 1);
                    AssertThat(Mathf.Abs(lead.AngleTo(way))).IsLess(0.001f); // no desvía el tiro
                    AssertThat(lead.Length()).IsGreaterEqual(last - 0.01f);
                    AssertThat(lead.Length() - last).IsLess(14); // por cada 10 px de ratón: nunca se dispara
                    AssertThat(Mathf.Abs(lead.X) <= most.X + 0.01f && Mathf.Abs(lead.Y) <= most.Y + 0.01f).IsTrue();
                    last = lead.Length();
                }
            }
            AssertThat(Near(Follow(new Vector2(960, 0), 1), new Vector2(432, 0))).IsTrue();
            AssertThat(Near(Follow(new Vector2(0, -540), 1), new Vector2(0, -243))).IsTrue();
            // Con el personaje más arriba del centro, también se llega del todo por los dos lados.
            foreach (float y in new[] { 1f, 1079 })
                AssertThat(Mathf.Abs(Mathf.Abs(CameraRules.Follow(new Vector2(960, y), new Vector2(960, 440), 1).Y) - 243)).IsLess(2f);
            AssertThat(Near(Follow(new Vector2(-960, 540), 1.5f), new Vector2(-288, 162))).IsTrue();
        }

        [TestCase]
        public void AimingReachesTheSameFromAnyCamera()
        {
            for (int i = 0; i < 64; i++)
                foreach (float reach in new[] { 120f, 220, 320 })
                    foreach (float zoom in new[] { 1f, 1.6f })
                    {
                        Vector2 way = Vector2.FromAngle(i * Mathf.Tau / 64), most = CameraRules.Most(reach, zoom);
                        foreach (float far in new[] { 250f, 500, 900 })
                        {
                            Vector2 Aimed(Vector2 lead) => CameraRules.Aimed(way * far / zoom, lead, reach, zoom);
                            Vector2 still = Aimed(Vector2.Zero), follow = Follow(way * far, zoom), added = Aimed(follow);
                            AssertThat(Near(still, way * Mathf.Min(1, far / 540) * reach / zoom, 0.01f)).IsTrue(); // fija: lo del arma, entero
                            // La que sigue al ratón llega al menos igual de lejos y da un salto menor.
                            AssertThat(Mathf.Abs((follow + added).Length() - Mathf.Max(still.Length(), follow.Length())) < 0.1f).IsTrue();
                            AssertThat(added.Length()).IsLessEqual(still.Length() + 0.01f);
                            foreach (Vector2 lead in new[] { follow, CameraRules.MaxLead(zoom), CameraRules.MaxLead(zoom) * new Vector2(-1, 0) })
                            {
                                Vector2 more = Aimed(lead), sum = lead + more;
                                AssertThat(Mathf.Abs(sum.X) < most.X + 0.01f && Mathf.Abs(sum.Y) < most.Y + 0.01f).IsTrue();
                                AssertThat(more.Length() < 0.1f || Mathf.Abs(more.AngleTo(way)) < 0.01f).IsTrue(); // no se tuerce
                            }
                        }
                    }
        }

        /// <summary>El mapa de prueba, y cuánto se aparta la vista del personaje al pedirle ese adelanto.</summary>
        private static Func<Vector2, Vector2> Shift(Vector2 eyes, float zoom = 1) => lead => ViewFrame.Within(eyes + lead, new Rect2(0, 0, 3200, 2400), ViewFrame.Size / zoom) - eyes;

        [TestCase]
        public void ManualStaysAndStopsAtItsLimit()
        {
            foreach (float zoom in new[] { 1, 1.6f })
            {
                Func<Vector2, Vector2> shift = Shift(new Vector2(1600, 1200), zoom);
                Vector2 lead = Vector2.Zero;
                for (int i = 0; i < 200; i++) lead = CameraRules.Push(lead, new Vector2(15, -15), zoom, shift);
                AssertThat(Near(lead, CameraRules.MaxLead(zoom) * new Vector2(1, -1))).IsTrue();
                lead = CameraRules.Push(lead, new Vector2(-15, 0), zoom, shift);
                AssertThat(Near(lead, CameraRules.MaxLead(zoom) * new Vector2(1, -1) + Vector2.Left * 15)).IsTrue();
            }
        }

        [TestCase]
        public void PushingAgainstTheMapDoesNotPileUp()
        {
            // Pegado a la pared de la izquierda: la vista ya está apartada 860 px y empujar hacia fuera no hace nada.
            Vector2 lead = Vector2.Zero;
            for (int i = 0; i < 100; i++) lead = CameraRules.Push(lead, new Vector2(-15, 0), 1, Shift(new Vector2(100, 1200)));
            AssertThat(lead).IsEqual(Vector2.Zero);
            // A 300 px de donde empieza a moverse, empujar hacia dentro responde desde el primer instante.
            Func<Vector2, Vector2> shift = Shift(new Vector2(660, 1200));
            Vector2 next = CameraRules.Push(Vector2.Zero, new Vector2(15, 0), 1, shift);
            AssertThat(shift(next).X - shift(Vector2.Zero).X).IsEqual(15f);
            // Y hacia fuera se para al llegar al borde, sin acumular de más.
            for (int i = 0; i < 100; i++) next = CameraRules.Push(next, new Vector2(-15, 0), 1, shift);
            AssertThat(next.X).IsBetween(285f, 300f);
        }

        [TestCase]
        public void AMapThatFitsDoesNotMove()
        {
            Func<Vector2, Vector2> shift = lead => ViewFrame.Within(new Vector2(500, 300) + lead, new Rect2(0, 0, 1900, 1000), ViewFrame.Size) - new Vector2(500, 300);
            AssertThat(CameraRules.Push(Vector2.Zero, new Vector2(15, 15), 1, shift)).IsEqual(Vector2.Zero);
        }

        [TestCase]
        public void OnlyTheEdgePushes()
        {
            Vector2 screen = ViewFrame.Size;
            AssertThat(CameraRules.Edge(new Vector2(20, 500), screen)).IsEqual(Vector2.Zero);
            AssertThat(CameraRules.Edge(new Vector2(0, 500), screen)).IsEqual(Vector2.Left);
            AssertThat(CameraRules.Edge(new Vector2(1919, 1079), screen)).IsEqual(Vector2.One);
            // En una pantalla de 16:10, el borde de verdad está más allá de la imagen, en la franja negra.
            AssertThat(CameraRules.Edge(new Vector2(500, -60), screen)).IsEqual(Vector2.Up);
        }

        /// <summary>Corre en zigzag con el ratón quieto en la pantalla: lo que se adelanta la cámara no cambia ni una décima.</summary>
        [TestCase]
        public void AStillMouseNeverFeedsBack()
        {
            Vector2 mouse = new(1500, 250), lead = Vector2.Zero, speed = Vector2.Zero, eyes = new(1500, 1200), settled = Vector2.Zero;
            for (int i = 0; i < 600; i++)
            {
                eyes += new Vector2(i / 20 % 2 == 0 ? 4 : -4, 2 * Mathf.Sin(i / 9f));
                Vector2 home = eyes - Shift(eyes)(Vector2.Zero) - eyes + Half; // donde se dibuja sin adelantarse
                lead = CameraRules.Approach(lead, CameraRules.Follow(mouse, home, 1), ref speed, 0.2f, 1 / 60f);
                if (i == 120) settled = lead;
                if (i > 120) AssertThat(lead.DistanceTo(settled)).IsLess(0.1f);
            }
            AssertThat(settled.Length()).IsGreater(100);
        }

        [TestCase]
        public void TheCameraNeverOvershoots()
        {
            foreach (float delta in new[] { 1 / 30f, 1 / 60f, 1 / 144f })
            {
                Vector2 lead = Vector2.Zero, speed = Vector2.Zero;
                float last = 0;
                for (float t = 0; t < 1.5f; t += delta)
                {
                    lead = CameraRules.Approach(lead, Vector2.Right * 432, ref speed, 0.2f, delta);
                    AssertThat(lead.X >= last && lead.X <= 432.01f).IsTrue();
                    last = lead.X;
                }
                AssertThat(last).IsGreater(431f);
            }
        }
    }
}
