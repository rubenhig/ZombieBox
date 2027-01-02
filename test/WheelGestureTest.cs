using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>
    /// La rueda con secuencias como las de Godot 4.5.1: en un Mac, scrollWheel manda un aviso por cada evento del
    /// sistema, con 0,3 por línea o 0,009 por punto si es una rueda y 0,03 por punto si es un dedo, sin decir
    /// cuáles son de la inercia.
    /// </summary>
    [TestSuite]
    public class WheelGestureTest
    {
        private const WheelGesture.Use Weapon = WheelGesture.Use.Weapon, Zoom = WheelGesture.Use.Zoom, Nothing = WheelGesture.Use.Nothing;

        private static int Switches(WheelGesture wheel, IEnumerable<(double Time, float Amount)> events, bool finger = false, WheelGesture.Use use = Weapon) =>
            events.Count(e => wheel.Read(e.Time, e.Amount, use, finger));

        /// <summary>El dedo empuja, acelera, suelta y sigue por inercia, cada vez más despacio y al final con huecos.</summary>
        private static List<(double, float)> Glide(double from, float way, float scale, int push = 12, double every = 1 / 120.0)
        {
            var events = new List<(double, float)>();
            double at = from;
            for (int i = 0; i < push; i++, at += every) events.Add((at, way * scale * (2 + i * 2)));
            for (float speed = push * 2; speed > 0.15f; speed *= 0.96f)
            {
                // Por debajo de un punto por aviso, el sistema solo avisa cuando junta uno.
                at += speed >= 1 ? every : every / speed;
                events.Add((at, way * scale * Mathf.Max(1, speed)));
            }
            return events;
        }

        [TestCase]
        public void OneMacGestureSwitchesOnce()
        {
            foreach (float scale in new[] { 0.009f, 0.03f })
                foreach (int push in new[] { 1, 3, 12, 60 })
                    foreach (double every in new[] { 1 / 120.0, 1 / 60.0 })
                    {
                        List<(double Time, float)> events = Glide(5, 1, scale, push, every);
                        AssertThat(Switches(new WheelGesture(), events)).IsEqual(1);
                        if (scale > 0.01f && push > 1) AssertThat(Switches(new WheelGesture(), events, finger: true)).IsEqual(1);
                    }
            AssertThat(Glide(5, 1, 0.03f).Count > 90).IsTrue(); // antes, otros tantos cambios de arma
        }

        [TestCase]
        public void AWheelWithStepsAnswersAtOnceAndTwiceIfAsked()
        {
            foreach (float step in new[] { 1, 0.3f, 0.03f })
            {
                var wheel = new WheelGesture();
                AssertThat(wheel.Read(1, step, Weapon)).IsTrue();
                AssertThat(wheel.Read(1.25, step, Weapon)).IsTrue();
                AssertThat(wheel.Read(1.5, step, Weapon)).IsTrue();
                // Varios pasos de un tirón son un gesto.
                AssertThat(Switches(wheel, new[] { (2.0, step), (2.05, step), (2.12, step), (2.2, step) })).IsEqual(1);
            }
        }

        [TestCase]
        public void TurningBackSwitchesAgain()
        {
            var wheel = new WheelGesture();
            AssertThat(wheel.Read(1, 1, Weapon)).IsTrue();
            AssertThat(wheel.Read(1.05, -1, Weapon)).IsTrue();
            AssertThat(wheel.Read(1.1, -1, Weapon)).IsFalse();
            AssertThat(wheel.Read(1.15, 1, Weapon)).IsTrue();
            // En un Mac, a mitad de la inercia.
            wheel = new WheelGesture();
            AssertThat(Switches(wheel, Glide(5, 1, 0.03f).Take(40), true)).IsEqual(1);
            AssertThat(Switches(wheel, Glide(5.4, -1, 0.03f), true)).IsEqual(1);
        }

        [TestCase]
        public void ATremorIsNotATurn()
        {
            var wheel = new WheelGesture();
            AssertThat(Switches(wheel, new[] { (1.0, 0.09f), (1.01, 0.05f), (1.02, -0.009f), (1.03, 0.02f), (1.04, -0.018f), (1.05, -0.03f) })).IsEqual(1);
            // Ni posar el dedo es un gesto.
            AssertThat(Switches(new WheelGesture(), new[] { (1.0, 0.03f), (1.01, 0.03f), (1.02, -0.03f) }, finger: true)).IsEqual(0);
        }

        [TestCase]
        public void ATapIsNeitherLostNorRepeatedWhenTheClockAdjusts()
        {
            var requests = new Requests();
            requests.Ask("weapon_2", 1);
            // El tick siguiente no se lee; el otro, dos veces.
            AssertThat(requests.Take("weapon_2", 1.033)).IsTrue();
            AssertThat(requests.Take("weapon_2", 1.033)).IsFalse();
            AssertThat(requests.Take("weapon_1", 1.033)).IsFalse();
            // Caído o en pausa nadie lo recoge: al volver ya no cuenta.
            requests.Ask("reload", 2);
            AssertThat(requests.Take("reload", 2.5)).IsFalse();
        }

        [TestCase]
        public void ZoomingNeverSwitches()
        {
            var wheel = new WheelGesture();
            List<(double Time, float Amount)> glide = Glide(5, 1, 0.03f);
            AssertThat(Switches(wheel, glide.Take(20), use: Zoom)).IsEqual(0);
            AssertThat(wheel.Now).IsEqual(Zoom);
            // Suelta Ctrl y la inercia sigue, y hasta vuelve atrás.
            AssertThat(Switches(wheel, glide.Skip(20))).IsEqual(0);
            double end = glide[^1].Time;
            AssertThat(Switches(wheel, new[] { (end + 0.05, -1f), (end + 0.1, -1f) })).IsEqual(0);
            AssertThat(wheel.Read(end + 0.4, 1, Weapon)).IsTrue();
            // Pulsarlo a medio gesto sí empieza a hacer zoom.
            AssertThat(wheel.Read(end + 0.45, 1, Zoom)).IsFalse();
            AssertThat(wheel.Now).IsEqual(Zoom);
        }

        [TestCase]
        public void ScrollingAPanelDoesNotSwitchOnLeavingIt()
        {
            var wheel = new WheelGesture();
            AssertThat(Switches(wheel, new[] { (1.0, 1f), (1.1, 1f) }, use: Nothing)).IsEqual(0);
            AssertThat(wheel.Read(1.2, 1, Weapon)).IsFalse();
            AssertThat(wheel.Read(1.5, 1, Weapon)).IsTrue();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void EverySystemSaysItItsOwnWay()
        {
            static InputEventMouseButton Wheel(MouseButton button, float factor, bool shift = false) => new() { ButtonIndex = button, Pressed = true, Factor = factor, ShiftPressed = shift };
            AssertThat(PlayerCamera.Turned(Wheel(MouseButton.WheelUp, 0.3f)).Amount == 0.3f).IsTrue();
            AssertThat(PlayerCamera.Turned(Wheel(MouseButton.WheelDown, 1)).Amount == -1f).IsTrue();
            // Con Shift, un Mac la hace horizontal: hacia arriba llega como izquierda.
            AssertThat(PlayerCamera.Turned(Wheel(MouseButton.WheelLeft, 0.3f, shift: true)).Amount == 0.3f).IsTrue();
            AssertThat(PlayerCamera.Turned(Wheel(MouseButton.WheelLeft, 0.3f)).Amount == null).IsTrue();
            AssertThat(PlayerCamera.Turned(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = false }).Amount == null).IsTrue();
            AssertThat(PlayerCamera.Turned(new InputEventPanGesture { Delta = new Vector2(0.1f, -0.6f) }) == ((float?)0.6f, true)).IsTrue();
            AssertThat(PlayerCamera.Turned(new InputEventPanGesture { Delta = new Vector2(0.6f, 0.1f) }).Amount == null).IsTrue();
        }
    }
}
