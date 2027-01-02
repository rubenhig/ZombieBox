using Godot;
using GdUnit4;
using System.Threading.Tasks;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class ControlsTest
    {
        [TestCase]
        [RequireGodotRuntime]
        public void PlayerFacesAimEvenWhenStandingStill()
        {
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player);
            player.Controller.Move(new PlayerCommand { Aim = Vector2.Up.Angle() });
            float rotation = player.Rotation;
            player.Free();
            AssertThat(Mathf.IsEqualApprox(rotation, Vector2.Up.Angle())).IsTrue();
        }

        [TestCase]
        [RequireGodotRuntime]
        public void MouseAimPointsAtCursor()
        {
            KeyMap.Default.Apply();
            var root = ((SceneTree)Engine.GetMainLoop()).Root;
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            root.AddChild(player);
            Vector2 cursor = player.GetGlobalMousePosition();
            player.GlobalPosition = cursor + new Vector2(0, 200); // el cursor queda justo encima
            Vector2 aim = new KeyboardMouseControls().Read(player).Aim;
            player.Free();
            AssertThat(aim.DistanceTo(Vector2.Up) < 0.01f).IsTrue();
        }

        /// <summary>Al ajustar el reloj hay ticks que no se leen y otros que se leen dos veces: un toque lanza siempre, y una vez.</summary>
        [TestCase]
        [RequireGodotRuntime]
        public async Task ATapThrowsOnceWhateverTheClockDoes()
        {
            KeyMap.Default.Apply();
            var tree = (SceneTree)Engine.GetMainLoop();
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            tree.Root.AddChild(player);
            player.Gadgets = GadgetSlots.Full(Gadget.Smoke, Gadget.Flash, 5);
            var hand = new KeyboardMouseControls();
            async Task Ticks(int count) { for (int i = 0; i < count; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame); }

            // Se pulsa en un tick que no se lee.
            hand.Read(player);
            Input.ActionPress("gadget_1");
            await Ticks(3);
            int late = hand.Read(player).Holding;
            Input.ActionRelease("gadget_1");
            bool thrown = hand.Read(player).Throw, again = hand.Read(player).Throw;

            // Pulsada y soltada antes de leerse, en un tick que se lee dos veces.
            await Ticks(3);
            hand.Read(player);
            Input.ActionPress("gadget_2");
            Input.ActionRelease("gadget_2");
            await Ticks(1);
            int throws = (hand.Read(player).Throw ? 1 : 0) + (hand.Read(player).Throw ? 1 : 0);

            // Con las demás teclas, igual.
            await Ticks(3);
            hand.Read(player);
            Input.ActionPress("weapon_2");
            await Ticks(3);
            (int weapon, int repeated) = (hand.Read(player).Weapon, hand.Read(player).Weapon);
            Input.ActionRelease("weapon_2");

            // Pulsada mientras no se jugaba: no cuenta al volver.
            await Ticks(3);
            hand.Read(player);
            Input.ActionPress("gadget_1");
            hand.Cancel();
            int held = hand.Read(player).Holding;
            Input.ActionRelease("gadget_1");
            player.Free();
            AssertThat(late).IsEqual(1);
            AssertThat(thrown && !again).IsTrue();
            AssertThat(throws).IsEqual(1);
            AssertThat((weapon, repeated)).IsEqual((2, 0));
            AssertThat(held).IsEqual(0);
        }
    }
}
