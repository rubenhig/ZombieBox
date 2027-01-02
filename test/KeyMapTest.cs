using GdUnit4;
using Godot;
using System;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Mover el bloque de teclas, cambiar una y guardarlo.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class KeyMapTest
    {
        private bool _wasEuropean;
        [Before] public void Remember() => _wasEuropean = Keyboard.IsEuropean;
        [After] public void Restore() => Keyboard.IsEuropean = _wasEuropean;

        private static string Keys(KeyMap map, params string[] actions) => string.Join(" ", actions.Select(a => map[a]));
        private static string Moving(KeyMap map) => Keys(map, "move_up", "move_left", "move_down", "move_right");
        private static bool AreDifferent(KeyMap map) => KeyMap.All.Select(k => map[k.Action]).Distinct().Count() == KeyMap.All.Length;
        private static bool Same(KeyMap a, KeyMap b) => a.Offset == b.Offset && a.IsMirrored == b.IsMirrored && KeyMap.All.All(k => a[k.Action] == b[k.Action]);

        private static KeyMap SaveAndLoad(KeyMap map, out ConfigFile file)
        {
            file = new ConfigFile();
            map.Save(file);
            var read = new ConfigFile();
            read.Parse(file.EncodeToText());
            return KeyMap.Load(read);
        }

        [TestCase]
        public void TheBlockMovesByColumnsAndComesBack()
        {
            KeyMap moved = KeyMap.Default.Moved(6);
            AssertThat(Moving(moved)).IsEqual("I J K L");
            AssertThat(Keys(moved, "gadget_1", "interact", "reload", "gadget_2", "weapon_1", "weapon_2")).IsEqual("U O P Semicolon Key7 Key8");
            AssertThat(Same(moved.Moved(-6), KeyMap.Default)).IsTrue();
        }

        [TestCase]
        public void NoKeyFallsOffTheKeyboard()
        {
            foreach (bool european in new[] { true, false })
            {
                Keyboard.IsEuropean = european;
                AssertThat(Same(KeyMap.Default.Moved(-1), KeyMap.Default)).IsTrue();
                // Manda la F. La de marcar no pone límite.
                AssertThat(KeyMap.Default.Moved(99).Offset).IsEqual(european ? 8 : 7);
                AssertThat(KeyMap.LeftHanded.Moved(99).Offset).IsEqual(european ? 3 : 2);
                AssertThat(KeyMap.LeftHanded.Moved(-99).Offset).IsEqual(-5);
            }
        }

        [TestCase]
        public void OnlyTheMarkKeyGivesWayAtTheEdge()
        {
            Keyboard.IsEuropean = true;
            // Como lo guardó quien tenía el bloque en el extremo antes de que se pudiera marcar.
            var old = new ConfigFile();
            old.SetValue("keys", "mirrored", false);
            old.SetValue("keys", "offset", 8);
            KeyMap map = KeyMap.Load(old);
            AssertThat(Keys(map, "move_up", "move_left", "move_down", "move_right", "gadget_1", "interact", "reload", "gadget_2")).IsEqual("P L Semicolon Apostrophe O Bracketleft Bracketright Backslash");
            AssertThat(Keys(map, "mark")).IsEqual("I");
            // Al apartarse del borde vuelve a su sitio, de una vez o paso a paso.
            AssertThat(Same(map.Moved(-8), KeyMap.Default)).IsTrue();
            AssertThat(Same(map.Moved(-1).Moved(-4), KeyMap.Default.Moved(3))).IsTrue();
            AssertThat(Keys(KeyMap.LeftHanded.Moved(-5), "reload", "mark")).IsEqual("Q T");
            AssertThat(Same(KeyMap.LeftHanded.Moved(-5).Moved(5), KeyMap.LeftHanded)).IsTrue();
        }

        [TestCase]
        public void TheCenterKeyGoesWithTheBlockWithoutHoldingItBack()
        {
            foreach (bool european in new[] { true, false })
            {
                Keyboard.IsEuropean = european;
                AssertThat(Keys(KeyMap.Default, KeyMap.Center) + Keys(KeyMap.LeftHanded, KeyMap.Center)).IsEqual("CM");
                AssertThat(Keys(KeyMap.Default.Moved(2), KeyMap.Center)).IsEqual("B");
                foreach (KeyMap map in new[] { KeyMap.Default, KeyMap.LeftHanded })
                    for (int to = -9; to <= 9; to++)
                    {
                        KeyMap moved = map.Moved(to);
                        AssertThat(AreDifferent(moved)).IsTrue();
                        AssertThat(Same(moved.Moved(-moved.Offset), map)).IsTrue(); // vuelve a su sitio aunque se apartara
                    }
            }
            // La que elige el jugador se mueve desde donde la puso, y fuera de las letras no se mueve.
            AssertThat(Keys(KeyMap.Default.With(KeyMap.Center, Key.X, out _).Moved(1), KeyMap.Center)).IsEqual("C");
            AssertThat(Keys(KeyMap.Default.With(KeyMap.Center, Key.Ctrl, out _).Moved(3), KeyMap.Center)).IsEqual("Ctrl");
        }

        [TestCase]
        public void LeftHandedIsAMirror()
        {
            KeyMap map = KeyMap.LeftHanded;
            AssertThat(Moving(map)).IsEqual("I J K L");
            AssertThat(Keys(map, "gadget_1", "interact", "reload", "gadget_2", "weapon_1", "weapon_2", "mark")).IsEqual("O U Y H Key9 Key8 T");
            AssertThat(Keys(map, "aim", "scoreboard")).IsEqual("Semicolon Backspace");
            AssertThat(map.ActionOf(Key.G)).IsNull();
            // El impulso, con cualquiera de los dos pulgares: no se refleja ni se mueve.
            foreach (KeyMap any in new[] { map, KeyMap.Default, KeyMap.Default.Moved(8), map.Moved(-5) }) AssertThat(any.ActionOf(Key.Space)?.Action).IsEqual("dash");
        }

        [TestCase]
        public void TheEdgeKeysFollowTheHand()
        {
            AssertThat(Keys(KeyMap.Default.Moved(3), "aim", "scoreboard")).IsEqual("Shift Tab");
            AssertThat(Keys(KeyMap.Default.Moved(4), "aim", "scoreboard")).IsEqual("Semicolon Backspace");
            // Con el bloque encima de la Ñ, la siguiente libre.
            AssertThat(Keys(KeyMap.Default.Moved(6), "aim")).IsEqual("Apostrophe");
            AssertThat(Keys(KeyMap.Default.Moved(7), "aim")).IsEqual("Slash");
            // Si la ha elegido el jugador, ni se busca otra ni se pierde.
            AssertThat(KeyMap.Default.With("aim", Key.Ctrl, out _).Moved(6)["aim"]).IsEqual(Key.Ctrl);
        }

        [TestCase]
        public void ATakenKeyIsSwapped()
        {
            KeyMap map = KeyMap.Default.With("reload", Key.E, out GameKey other);
            AssertThat(other.Action).IsEqual("interact");
            AssertThat(Keys(map, "reload", "interact")).IsEqual("E R");
            AssertThat(Same(map.With("reload", Key.E, out other), map) && other == null).IsTrue();
            foreach (Key reserved in new[] { Key.Escape, Key.F1, Key.F12, Key.Meta, Key.None })
                AssertThat(Same(map.With("reload", reserved, out _), map)).IsTrue();
        }

        [TestCase]
        public void AChangedKeyKeepsItsPlaceInTheShape()
        {
            KeyMap map = KeyMap.Default.With("reload", Key.C, out _).With("gadget_1", Key.Up, out _).Moved(2);
            AssertThat(Keys(map, "reload", "gadget_1")).IsEqual("B Up"); // la que no está en las letras no se mueve
            AssertThat(Same(map.Moved(-2), KeyMap.Default.With("reload", Key.C, out _).With("gadget_1", Key.Up, out _))).IsTrue();
        }

        [TestCase]
        public void AnythingYouDoLeavesOneKeyForEachActionAndIsSaved()
        {
            var random = new Random(7);
            Key[] any = Keyboard.Rows.SelectMany(r => r).Concat(new[] { Key.Shift, Key.Tab, Key.Space, Key.Backspace, Key.Enter, Key.Ctrl, Key.Up }).ToArray();
            foreach (bool european in new[] { true, false })
            {
                Keyboard.IsEuropean = european;
                KeyMap map = KeyMap.Default;
                for (int i = 0; i < 3000; i++)
                {
                    map = random.Next(20) == 0 ? (random.Next(2) == 0 ? KeyMap.Default : KeyMap.LeftHanded)
                        : random.Next(2) == 0 ? map.Moved(random.Next(-4, 5)) : map.With(KeyMap.All[random.Next(KeyMap.All.Length)].Action, any[random.Next(any.Length)], out _);
                    if (!AreDifferent(map) || !Same(SaveAndLoad(map, out _), map)) AssertThat($"{i}: {Keys(map, KeyMap.All.Select(k => k.Action).ToArray())}").IsEqual("");
                }
            }
        }

        [TestCase]
        public void OnlyWhatIsChangedIsSaved()
        {
            // Así, quien no ha tocado nada recibe las teclas normales de otra versión.
            SaveAndLoad(KeyMap.LeftHanded.Moved(1), out ConfigFile file);
            AssertThat(file.GetSectionKeys("keys").Length).IsEqual(2);
            SaveAndLoad(KeyMap.Default.With("reload", Key.V, out _), out file);
            AssertThat(file.GetSectionKeys("keys").Length).IsEqual(3);
        }

        [TestCase]
        public void GodotGetsTheNewKeysAndForgetsTheOld()
        {
            static bool Is(Key key, string action) => InputMap.EventIsAction(new InputEventKey { PhysicalKeycode = key, Pressed = true }, action);
            KeyMap.LeftHanded.Apply();
            bool moved = Is(Key.I, "move_up") && !Is(Key.W, "move_up") && Is(Key.Y, "reload") && !Is(Key.Space, KeyMap.Shoot);
            KeyMap.Default.Apply();
            AssertThat(moved && Is(Key.W, "move_up") && !Is(Key.I, "move_up")).IsTrue();
        }
    }
}
