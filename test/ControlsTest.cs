using Godot;
using GdUnit4;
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
    }
}
