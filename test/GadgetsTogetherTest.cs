using GdUnit4;
using Godot;
using System;
using System.Linq;
using System.Reflection;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Humo, cegadora y cámara a la vez, cómo se eligen y qué hacen los bots con ellos.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class GadgetsTogetherTest
    {
        private const int Now = 1000, Ana = 1;

        private static Sight Walled(params Rect2[] walls) => new() { Walls = new VisibilityMap(walls.Append(new Rect2(5000, 5000, 64, 64)).ToArray()) };
        private static SpyCamera Put(CameraField field, Vector2 at) => field.Throw(Ana, at, at, Now - 100, Now - 100);

        [TestCase]
        public void TheBlindDoNotSeeThroughTheirCameras()
        {
            Sight sight = Walled();
            var cameras = new CameraSystem { Sight = sight };
            var ana = new Player { Name = Ana.ToString(), Position = new Vector2(-2000, 0) };
            Put(cameras.Field, Vector2.Zero);
            bool before = cameras.Sees(ana, Now, new Vector2(200, 0), 0);
            sight.Blind.Set(ana.PeerId, Now, Now + Flash.BlindTicks);
            bool blind = cameras.Sees(ana, Now, new Vector2(200, 0), 0), after = cameras.Sees(ana, Now + Flash.BlindTicks, new Vector2(200, 0), 0);
            cameras.Free();
            ana.Free();
            AssertThat(new[] { before, blind, after }).ContainsExactly(true, false, true);
        }

        [TestCase]
        public void AFlashOnlySwitchesOffCamerasItReaches()
        {
            Sight sight = Walled();
            var field = new CameraField();
            SpyCamera camera = Put(field, Vector2.Zero);
            // Una nube en medio la protege, como a las personas.
            sight.Smokes.Add(new Smoke { Position = new Vector2(150, 0), PopTick = Now - 60 });
            AssertThat(field.Blind(new Vector2(300, 0), Flash.Radius, sight, Now)).IsEqual(0);
            AssertThat(field.Blind(new Vector2(-300, 0), Flash.Radius, sight, Now)).IsEqual(1);
            AssertThat(camera.IsOn(Now) || camera.IsOn(Now + 299) || camera.BeepsAt(Now + 50)).IsFalse();
            AssertThat(camera.IsOn(Now + 300) && !camera.Broken).IsTrue();
        }

        [TestCase]
        public void ACameraComesBackFortySecondsAfterItEndsOrBreaks()
        {
            var mode = new DeathmatchMode();
            int over = Now + GadgetRules.FlightTicks + SpyCamera.LifeTicks;
            AssertThat(mode.BackAt(Gadget.Camera, Now)).IsEqual(over + 40 * 60);
            AssertThat(mode.BackAt(Gadget.Flash, Now)).IsEqual(Now + Flash.TotalTicks + Flash.BlindTicks + 30 * 60);
            GadgetSlots slots = GadgetSlots.Full(Gadget.Smoke, Gadget.Camera).Spend(2, mode.BackAt(Gadget.Camera, Now));
            AssertThat(slots.EndEffect(Gadget.Camera, mode.BackIfEnds(Gadget.Camera, Now + 300)).Back(2)).IsEqual(Now + 300 + 40 * 60);
            // Por rondas, ni rota vuelve antes.
            var rounds = new LastStandingMode();
            slots = GadgetSlots.Full(Gadget.Smoke, Gadget.Camera).Spend(2, rounds.BackAt(Gadget.Camera, Now));
            AssertThat(slots.EndEffect(Gadget.Camera, rounds.BackIfEnds(Gadget.Camera, Now + 300)).Back(2)).IsEqual(GadgetSlots.NextTurn);
        }

        [TestCase]
        public void YouChooseTwoOfThree()
        {
            GadgetSlots picked = GadgetSlots.Default;
            AssertThat(picked).IsEqual(GadgetSlots.Full(Gadget.Smoke, Gadget.Flash));
            AssertThat(picked = picked.Pick(Gadget.Camera)).IsEqual(GadgetSlots.Full(Gadget.Flash, Gadget.Camera)); // sale el que más lleva
            AssertThat(picked.Pick(Gadget.Flash)).IsEqual(GadgetSlots.Full(Gadget.Camera, Gadget.Flash)); // ya lo lleva: cambia la tecla
            foreach (Gadget a in GadgetInfo.All)
                foreach (Gadget b in GadgetInfo.All.Append(Gadget.None))
                    AssertThat(GadgetSlots.Full(a, b).IsValid).IsEqual(a != b && b != Gadget.None);
            // Los usos que diga el cliente no cuentan: los pone el modo.
            AssertThat(new DeathmatchMode().Equip(GadgetSlots.Full(Gadget.Flash, Gadget.Camera, 15))).IsEqual(GadgetSlots.Full(Gadget.Flash, Gadget.Camera));
        }

        [TestCase]
        public void NoTwoMessagesNorNoisesShareANumber()
        {
            Type net = typeof(NetcodeSystem), messages = net.GetNestedType("Message", BindingFlags.NonPublic);
            byte[] numbers = Enum.GetValues(messages).Cast<object>().Select(Convert.ToByte).ToArray();
            AssertThat(numbers.Distinct().Count()).IsEqual(Enum.GetNames(messages).Length);
            foreach (string end in new[] { "Noise", "Flag" })
            {
                byte[] values = net.GetFields(BindingFlags.NonPublic | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(byte) && f.Name.EndsWith(end)).Select(f => (byte)f.GetRawConstantValue()).ToArray();
                AssertThat(values.Length).IsGreater(3);
                AssertThat(values.Distinct().Count()).IsEqual(values.Length);
            }
        }

        // --- Bots ---

        [TestCase]
        public void BotsOnlyFlashWhereItCanWork()
        {
            VisibilityMap open = Walled().Walls;
            AssertThat(BotFlashes.Landing(open, Vector2.Zero, new Vector2(400, 0))).IsEqual(new Vector2(400, 0));
            AssertThat(BotFlashes.Landing(open, Vector2.Zero, new Vector2(150, 0)) == null).IsTrue(); // se cegaría él
            AssertThat(BotFlashes.Landing(open, Vector2.Zero, new Vector2(900, 0)) == null).IsTrue(); // no llega
            // Hasta donde alcanza, si desde allí aún lo ciega.
            AssertThat(BotFlashes.Landing(open, Vector2.Zero, new Vector2(680, 0))).IsEqual(new Vector2(GadgetRules.MaxReach, 0));
            // Con una pared en medio, por encima. Y pegado a ella por el otro lado, cae justo detrás.
            AssertThat(BotFlashes.Landing(Walled(new Rect2(250, -300, 40, 600)).Walls, Vector2.Zero, new Vector2(400, 0))).IsEqual(new Vector2(400, 0));
            AssertThat(BotFlashes.Landing(Walled(new Rect2(250, -300, 40, 600)).Walls, Vector2.Zero, new Vector2(312, 0))).IsEqual(new Vector2(314, 0));
            // Si donde cae lo tapa otra pared, no sirve.
            AssertThat(BotFlashes.Landing(Walled(new Rect2(480, -300, 40, 600)).Walls, Vector2.Zero, new Vector2(600, 0)) == null).IsTrue();
        }

        [TestCase]
        public void BotsTurnAwayFromAFlashWithHumanReflexes()
        {
            VisibilityMap open = Walled().Walls;
            Vector2 me = new(200, 0);
            static Flash Thrown(float x = 0) => new() { Position = new Vector2(x, 0), StartTick = Now, PopTick = Now + Flash.TotalTicks };
            var reacted = new System.Collections.Generic.HashSet<int>();
            for (int seed = 0; seed < 200; seed++)
            {
                var bot = new BotFlashes(new Random(seed));
                Flash flash = Thrown();
                int first = Enumerable.Range(0, Flash.TotalTicks + 1).First(t => bot.Dodging(Now + t, new[] { flash }, me, open) != null);
                reacted.Add(first);
                // Y no se vuelve hasta que estalla.
                AssertThat(Enumerable.Range(first, Flash.TotalTicks - first + 1).All(t => bot.Dodging(Now + t, new[] { flash }, me, open) == flash)).IsTrue();
                AssertThat(bot.Dodging(Now + Flash.TotalTicks + 1, new[] { flash }, me, open) == null).IsTrue();
            }
            AssertThat(reacted.Min()).IsEqual(BotFlashes.FastestTicks); // 0,3 s
            AssertThat(reacted.Max()).IsEqual(BotFlashes.SlowestTicks); // 0,6 s
            // Si la descubre al final, a veces no le da tiempo.
            int late = Enumerable.Range(0, 200).Count(seed =>
            {
                var bot = new BotFlashes(new Random(seed));
                Flash flash = Thrown();
                int found = flash.LandTick - GadgetRules.FallTicks, safe = flash.PopTick - Flash.LookBackTicks;
                return !Enumerable.Range(found, safe - found).Any(t => bot.Dodging(t, new[] { flash }, me, open) != null);
            });
            AssertThat(late).IsBetween(20, 120);
            // Lejos o detrás de una pared, ni caso.
            Flash far = Thrown(-400), covered = Thrown();
            var calm = new BotFlashes(new Random(1));
            AssertThat(Enumerable.Range(Now, Flash.TotalTicks).Any(t => calm.Dodging(t, new[] { far }, me, open) != null)).IsFalse();
            AssertThat(Enumerable.Range(Now, Flash.TotalTicks).Any(t => calm.Dodging(t, new[] { covered }, me, Walled(new Rect2(90, -300, 20, 600)).Walls) != null)).IsFalse();
        }
    }
}
