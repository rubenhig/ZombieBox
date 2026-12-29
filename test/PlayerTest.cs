using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class PlayerTest
    {
        [TestCase]
        [RequireGodotRuntime]
        public void DiesOnceAndRespawnsProtectedUntilFiring()
        {
            var player = PlayerRulesTest.Spawn();
            int deaths = 0;
            player.Died += (_, _) => deaths++;
            var hit = new DamageInfo(60, null, Vector2.Zero);
            for (int i = 0; i < 3; i++) player.TakeDamage(hit);
            AssertThat(deaths).IsEqual(1);

            player.Respawn(Vector2.Zero, 120);
            player.TakeDamage(hit);
            AssertThat(player.Health).IsEqual(Player.MaxHealth);
            player.TickInvulnerability(fired: true);
            player.TakeDamage(hit);
            AssertThat(player.Health).IsEqual(40);
            player.Free();
        }
    }
}
