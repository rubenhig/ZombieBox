using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Las reglas de cada evento, sin partida ni red.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class WaveEventTest
    {
        private readonly List<Player> _players = new();
        private GameStateManager _state;
        private int _explosions, _cleared;
        private readonly List<(Player, string)> _earned = new();

        private T Begin<T>(params Vector2[] at) where T : WaveEvent
        {
            (_explosions, _cleared) = (0, 0);
            _players.Clear();
            _earned.Clear();
            _state = AutoFree(new GameStateManager());
            foreach (Vector2 position in at)
            {
                var player = AutoFree(GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>());
                player.Name = $"{_players.Count + 2}";
                ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player, true);
                player.FallSeconds = Rescue.BleedSeconds;
                player.Respawn(position, 0);
                _players.Add(player);
            }
            T e = WaveEvent.Create(new EventStage
            {
                State = _state,
                Players = () => _players,
                FreeSpot = () => new Vector2(1000, 0),
                Explode = (_, _) => { _explosions++; return 5; },
                Earn = (player, id) => _earned.Add((player, id)),
                ClearWave = _ => _cleared++,
            }).OfType<T>().Single();
            e.Start();
            return e;
        }

        private static bool Steps(WaveEvent e, int ticks)
        {
            for (int i = 0; i < ticks; i++) if (!e.Step()) return false;
            return true;
        }

        [TestCase]
        public void ThePotatoPassesThreeTimesAndExplodes()
        {
            var potato = Begin<HotPotato>(new Vector2(0, 0), new Vector2(40, 0));
            AssertThat(Steps(potato, HotPotato.WaitSeconds * 60 - 1) && _state.EventHolder == 0).IsTrue();
            potato.Bitten(_players[0]);
            AssertThat(_state.EventHolder).IsEqual(_players[0].PeerId);
            for (int pass = 1; pass <= HotPotato.MaxPasses; pass++)
            {
                AssertThat(Steps(potato, HotPotato.HoldTicks - 1)).IsTrue();
                AssertThat(_state.EventHolder).IsEqual(_players[(pass + 1) % 2].PeerId); // aún no se puede pasar
                Steps(potato, 1);
                AssertThat(_state.EventHolder).IsEqual(_players[pass % 2].PeerId);
                AssertThat(_state.EventValue).IsEqual(HotPotato.FuseSeconds); // vuelve a contar
            }
            AssertThat(Steps(potato, HotPotato.FuseSeconds * 60 - 1)).IsTrue();
            AssertThat(Steps(potato, 1)).IsFalse();
            AssertThat(_explosions).IsEqual(1);
            AssertThat(_earned.Single()).IsEqual((_players[1], "bomb")); // los dos la han tenido
            AssertThat(_players[1].Downed && _players[0].Standing).IsTrue();
        }

        [TestCase]
        public void WithoutBitesThePotatoGoesToSomeone()
        {
            var potato = Begin<HotPotato>(new Vector2(0, 0), new Vector2(400, 0));
            Steps(potato, HotPotato.WaitSeconds * 60);
            AssertThat(_players.Any(p => p.PeerId == _state.EventHolder)).IsTrue();
        }

        [TestCase]
        public void TheZoneFillsWithSomeoneInsideWhoAttractsThemAll()
        {
            var zone = Begin<SacrificeZone>(new Vector2(0, 0), new Vector2(50, 0));
            AssertThat(Steps(zone, 100) && _state.EventValue == 0 && zone.Lures == null).IsTrue();
            _players[0].Position = _state.EventSpot;
            AssertThat(zone.Lures.Single()).IsEqual(_players[0]);
            AssertThat(Steps(zone, 450)).IsTrue();
            int half = _state.EventValue;
            _players[0].Position = Vector2.Zero;
            Steps(zone, 200);
            AssertThat(half is >= 49 and <= 50 && _state.EventValue < half && _state.EventValue > 30).IsTrue();
            _players[0].Position = _state.EventSpot;
            AssertThat(Steps(zone, SacrificeZone.FillSeconds * 60)).IsFalse();
            AssertThat(_cleared).IsEqual(1);
            AssertThat(_earned.Single()).IsEqual((_players[0], "zone"));
        }

        [TestCase]
        public void TheMagnetAttractsThemAllForAWhile()
        {
            var magnet = Begin<ZombieMagnet>(new Vector2(0, 0), new Vector2(50, 0));
            AssertThat(magnet.Interact(_players[0])).IsFalse(); // lejos
            AssertThat(magnet.Lures).IsNull();
            _players[0].Position = _state.EventSpot;
            AssertThat(magnet.Interact(_players[0])).IsTrue();
            AssertThat(magnet.Lures.Single()).IsEqual(_players[0]);
            AssertThat(Steps(magnet, ZombieMagnet.Seconds * 60 - 1)).IsTrue();
            AssertThat(Steps(magnet, 1)).IsFalse();
        }

        [TestCase]
        public void TheMagnetStopsIfItsHolderFalls()
        {
            var magnet = Begin<ZombieMagnet>(new Vector2(1000, 0), new Vector2(50, 0));
            magnet.Interact(_players[0]);
            _players[0].TakeDamage(new DamageInfo(500, null, Vector2.Zero));
            AssertThat(magnet.Lures).IsNull();
            AssertThat(Steps(magnet, 1)).IsFalse();
        }

        [TestCase]
        public void WhoCarriesTheLightSeesFarAndCannotShoot()
        {
            var dark = Begin<Darkness>(new Vector2(1000, 0), new Vector2(50, 0));
            Player carrier = _players[0], other = _players[1];
            AssertThat(dark.SightOf(carrier)).IsEqual(Darkness.DarkRange);
            AssertThat(dark.Interact(other)).IsFalse();
            AssertThat(dark.Interact(carrier)).IsTrue();
            AssertThat(dark.SightOf(carrier) == Darkness.LightRange && dark.SightOf(other) == Darkness.DarkRange).IsTrue();
            AssertThat(!dark.CanFire(carrier) && dark.CanFire(other)).IsTrue();

            // Si cae, la luz se queda donde estaba y la puede coger otro.
            carrier.Position = new Vector2(300, 0);
            Steps(dark, 1);
            carrier.TakeDamage(new DamageInfo(500, null, Vector2.Zero));
            Steps(dark, 1);
            AssertThat(_state.EventHolder).IsEqual(0);
            other.Position = new Vector2(310, 0);
            AssertThat(dark.Interact(other) && _state.EventHolder == other.PeerId).IsTrue();
            AssertThat(dark.Interact(other) && _state.EventHolder == 0).IsTrue(); // la deja
        }

        [TestCase]
        public void EventsComeEveryThreeWaves() =>
            AssertThat(Enumerable.Range(1, 12).Where(WavePlan.HasEvent).ToArray()).IsEqual(new[] { 3, 6, 9, 12 });
    }
}
