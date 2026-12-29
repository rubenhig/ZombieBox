using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class PlayerInputTest
    {
        private static bool IsProcessing(bool initializeFirst)
        {
            var root = ((SceneTree)Engine.GetMainLoop()).Root;
            var ticks = new TickManager();
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            player.Name = "1";
            if (initializeFirst) player.Initialize(ticks);
            root.AddChild(player);
            if (!initializeFirst) player.Initialize(ticks);
            bool processing = player.GetNode("PlayerInput").IsPhysicsProcessing();
            player.Free();
            ticks.Free();
            return processing;
        }

        [TestCase]
        [RequireGodotRuntime]
        public void ReadsInputWhenInitializedBeforeReady() => AssertThat(IsProcessing(true)).IsTrue();

        [TestCase]
        [RequireGodotRuntime]
        public void ReadsInputWhenInitializedAfterReady() => AssertThat(IsProcessing(false)).IsTrue();
    }
}
