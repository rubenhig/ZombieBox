using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>El impulso: cuánto salta, cada cuánto, qué no se puede hacer mientras y qué no puede falsear un cliente.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class DashTest
    {
        private static float Run => GameSettings.Current.PlayerSpeed / 60;
        private static PlayerCommand Ask(int tick, Vector2? move = null, bool dash = true) => new PlayerCommand { Tick = tick, Move = move ?? Vector2.Right, Dash = dash }.Quantized();

        /// <summary>Un suelo vacío o con una pared, y alguien en el origen.</summary>
        private static async Task<(Player Player, Node Stage)> Stage(Rect2? wall = null)
        {
            var stage = new Node();
            var tree = (SceneTree)Engine.GetMainLoop();
            tree.Root.AddChild(stage);
            if (wall is { } w)
            {
                var body = new StaticBody2D { Position = w.GetCenter(), CollisionLayer = 1 };
                body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = w.Size } });
                stage.AddChild(body);
            }
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            stage.AddChild(player);
            // Dentro de un tick de física, como en el juego: fuera, MoveAndSlide avanza según lo que dure el frame.
            for (int i = 0; i < 3; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            AssertThat(Engine.IsInPhysicsFrame()).IsTrue();
            return (player, stage);
        }

        [TestCase]
        public async Task ItJumpsItsDistanceAndThenBrakes()
        {
            var (player, stage) = await Stage();
            for (int t = 1; t <= Dash.Ticks; t++) player.Controller.Move(Ask(t, dash: t == 1));
            float jumped = player.Position.X;
            for (int t = 0; t < Dash.LandingTicks; t++) player.Controller.Move(Ask(Dash.Ticks + 1 + t, dash: false));
            float braked = player.Position.X - jumped;
            player.Controller.Move(Ask(Dash.Ticks + Dash.LandingTicks + 1, dash: false));
            float after = player.Position.X - jumped - braked;
            stage.Free();
            AssertThat(Mathf.Abs(jumped - GameSettings.Current.DashDistance) < 1).OverrideFailureMessage($"{jumped}").IsTrue();
            AssertThat(Mathf.Abs(braked - Run * Dash.LandingTicks * GameSettings.Current.DashLandingShare) < 1).IsTrue();
            AssertThat(Mathf.Abs(after - Run) < 0.1f).IsTrue();
        }

        [TestCase]
        public void AskingAllTheTimeOnlyWorksWhenItIsReady()
        {
            // Un cliente modificado lo pide en todos los ticks.
            var dash = new Dash();
            var starts = new List<int>();
            for (int t = 1; t <= 1200; t++)
            {
                dash.Velocity(Ask(t), true, Vector2.Zero);
                if (dash.Ago(t) == 0) starts.Add(t);
            }
            AssertThat(starts.Count).IsEqual(1200 / Dash.CooldownTicks);
            AssertThat(starts.Zip(starts.Skip(1)).All(p => p.Second - p.First == Dash.CooldownTicks)).IsTrue();
        }

        [TestCase]
        public void RepeatedOrEarlyCommandsDoNotSkipTheWait()
        {
            // Por la cola del servidor: cada tick llega tres veces, desordenado y dos segundos antes. Cuenta el tick del servidor.
            var queue = new CommandQueue();
            var dash = new Dash();
            int starts = 0;
            for (int t = 1; t <= 1200; t++)
            {
                for (int ahead = 110; ahead > 0; ahead -= 50) queue.Receive(new[] { Ask(t + ahead), Ask(t + ahead - 1), Ask(t + ahead) }, t);
                queue.Receive(new[] { Ask(t + 5000), Ask(t - 300) }, t);
                dash.Velocity(queue.Take(t), true, Vector2.Zero);
                if (dash.Ago(t) == 0) starts++;
            }
            AssertThat(starts).IsEqual(1200 / Dash.CooldownTicks);
        }

        [TestCase]
        public void ALostCommandDoesNotStartOneByItself()
        {
            var queue = new CommandQueue();
            queue.Receive(new[] { Ask(5) }, 4);
            AssertThat(queue.Take(5).Dash).IsTrue();
            AssertThat(queue.Take(6).Dash).IsFalse();
        }

        [TestCase]
        public async Task ItDoesNotGoThroughWalls()
        {
            // De frente, en diagonal y con una pared más fina de lo que avanza en un tick.
            foreach (float thick in new[] { 64f, 6 })
                foreach (Vector2 way in new[] { Vector2.Right, new Vector2(1, 1).Normalized() })
                {
                    var (player, stage) = await Stage(new Rect2(60, -2000, thick, 4000));
                    for (int t = 1; t <= 60; t++) player.Controller.Move(Ask(t, way));
                    float x = player.Position.X;
                    stage.Free();
                    AssertThat(x <= 60 - ProjectileSystem.PlayerRadius + 0.5f).OverrideFailureMessage($"{thick} {way}: {x}").IsTrue();
                }
        }

        [TestCase]
        public async Task ItRoundsACornerButStopsAgainstAWall()
        {
            // La pared pilla el cuerpo por un lado o por el otro, a estos px del centro: negativos, el centro también da.
            foreach (int sign in new[] { 1, -1 })
                foreach (float beside in new[] { 18f, 12, 6, 1, -2, -30 })
                {
                    Rect2 wall = new(50, sign > 0 ? beside : -beside - 300, 64, 300);
                    var (player, stage) = await Stage(wall);
                    float fastest = 0;
                    bool inside = false;
                    Vector2 before = Vector2.Zero;
                    for (int t = 1; t <= Dash.Ticks; t++, before = player.Position)
                    {
                        player.Controller.Move(Ask(t, dash: t == 1));
                        fastest = Mathf.Max(fastest, before.DistanceTo(player.Position));
                        inside |= player.Position.DistanceTo(player.Position.Clamp(wall.Position, wall.End)) < ProjectileSystem.PlayerRadius - 0.5f;
                    }
                    float x = player.Position.X;
                    stage.Free();
                    string what = $"{sign} {beside}: llega a {x}, {fastest} px en un tick, dentro={inside}";
                    AssertThat(!inside && fastest <= Dash.Step + 0.1f).OverrideFailureMessage(what).IsTrue();
                    AssertThat(beside < -10 ? x < 31 : x > 95).OverrideFailureMessage(what).IsTrue();
                }
        }

        [TestCase]
        public async Task ItDoesNotSqueezeThroughAGapThatIsTooNarrow()
        {
            // Una pared con el borde del mapa a 30 px: por ahí no cabe, aunque la esquina esté cerca.
            var (player, stage) = await Stage(new Rect2(50, -300, 64, 302));
            var floor = new StaticBody2D { Position = new Vector2(0, 82), CollisionLayer = 1 };
            floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(1000, 100) } });
            stage.AddChild(floor);
            var tree = (SceneTree)Engine.GetMainLoop();
            for (int i = 0; i < 2; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            for (int t = 1; t <= Dash.Ticks; t++) player.Controller.Move(Ask(t, dash: t == 1));
            float x = player.Position.X;
            stage.Free();
            AssertThat(x < 32).OverrideFailureMessage($"{x}").IsTrue();
        }

        [TestCase]
        public async Task ItDoesNotGoThroughPeople()
        {
            foreach (float beside in new[] { 0f, 6, 15 })
            {
                var (player, stage) = await Stage();
                Vector2 rival = new(90, beside);
                player.Controller.RivalsAt = _ => new[] { (rival, ProjectileSystem.PlayerRadius) };
                float nearest = 999;
                for (int t = 1; t <= Dash.Ticks; t++)
                {
                    player.Controller.Move(Ask(t));
                    nearest = Mathf.Min(nearest, player.Position.DistanceTo(rival));
                }
                float x = player.Position.X;
                stage.Free();
                // De refilón lo rodea, pero nunca se le mete dentro.
                AssertThat(nearest > 39 && (beside > 10 || x < 90)).OverrideFailureMessage($"a {beside} px: se acerca a {nearest} y acaba en {x}").IsTrue();
            }
        }

        [TestCase]
        public void StandingStillOrFallenItIsNotSpent()
        {
            var dash = new Dash();
            dash.Velocity(Ask(1, Vector2.Zero), true, Vector2.Zero);
            dash.Velocity(Ask(2), false, Vector2.Zero);
            AssertThat(dash.Ago(2)).IsEqual(Dash.Never);
            dash.Velocity(Ask(3), true, Vector2.Zero);
            AssertThat(dash.IsActive(3) && !dash.IsReady(4)).IsTrue();
        }

        [TestCase]
        public async Task ItCutsAimingUntilItLands()
        {
            // Apunta todo el rato, y el comando lo dice siempre: da igual lo que diga un cliente modificado.
            var (player, stage) = await Stage();
            Steadiness aim = player.Weapons.Aim;
            void Tick(int t, bool dash)
            {
                PlayerCommand command = Ask(t, dash: dash) with { Aiming = true, Weapon = player.Weapons.Index };
                player.Controller.Track(command);
                player.Controller.Simulate(command);
            }
            for (int t = 1; t <= 20; t++) Tick(t, false);
            bool before = aim.Precision(20) == 1;
            var cut = new List<bool>();
            for (int t = 21; t < 21 + Dash.Ticks; t++)
            {
                Tick(t, true);
                cut.Add(aim.Precision(t) == 0 && !aim.IsOn(t));
            }
            var back = new List<float>();
            for (int t = 21 + Dash.Ticks; t < 21 + Dash.Ticks + Steadiness.Ticks; t++)
            {
                Tick(t, false);
                back.Add(aim.Precision(t));
            }
            stage.Free();
            AssertThat(before && cut.All(c => c)).OverrideFailureMessage(string.Join(" ", cut)).IsTrue();
            AssertThat(back[0] < 0.2f && back[^1] == 1 && back.Zip(back.Skip(1)).All(p => p.Second > p.First)).OverrideFailureMessage(string.Join(" ", back)).IsTrue();
        }

        [TestCase]
        public async Task NobodyShootsInTheAir()
        {
            var (player, stage) = await Stage();
            bool Shoots(int t) => player.Controller.Simulate(Ask(t) with { Fire = true, Weapon = player.Weapons.Index });
            var shots = Enumerable.Range(1, Dash.Ticks + 1).Where(Shoots).ToList();
            stage.Free();
            AssertThat(shots.Count == 1 && shots[0] == Dash.Ticks + 1).OverrideFailureMessage(string.Join(" ", shots)).IsTrue();
        }

        private sealed class Keys : IControlSource
        {
            public ControlState State;
            public ControlState Read(Player player) => State;
        }

        [TestCase]
        public async Task AClickInTheAirShootsOnLandingAndAnEarlyKeyCounts()
        {
            var (player, stage) = await Stage();
            var keys = new Keys();
            player.Input.Controls = keys;
            var shots = new List<int>();
            int began = 0;
            for (int t = 1; t <= 30; t++)
            {
                // Pulsa Espacio parado, echa a andar cinco ticks después y hace un clic corto en pleno salto.
                keys.State = new ControlState { Dash = t == 1, Move = t >= 6 ? Vector2.Right : Vector2.Zero, Aim = Vector2.Right, Fire = t == 10 };
                if (player.Controller.Simulate(player.Input.Read(t, t))) shots.Add(t);
                if (player.Dash.Ago(t) == 0) began = t;
            }
            stage.Free();
            AssertThat(began).IsEqual(6);
            AssertThat(shots.Count == 1 && shots[0] == 6 + Dash.Ticks).OverrideFailureMessage(string.Join(" ", shots)).IsTrue();
        }

        [TestCase]
        public async Task DashingAllTheTimeIsHardlyFaster()
        {
            var (player, stage) = await Stage();
            for (int t = 1; t <= 3600; t++) player.Controller.Move(Ask(t));
            float gain = player.Position.X / (3600 * Run) - 1;
            stage.Free();
            GD.Print($"IMPULSO sin parar: {100 * gain:0.0} % más deprisa que correr");
            AssertThat(gain is > 0 and < 0.06f).OverrideFailureMessage($"{gain}").IsTrue();
        }

        [TestCase]
        public void ReplayingGivesTheSamePath()
        {
            // El cliente predice; el servidor dice otra cosa en un tick anterior, en medio o después del salto.
            foreach (int wrong in new[] { 5, 12, 25, 60 })
            {
                var dash = new Dash();
                var predictor = new Predictor();
                Vector2 at = Vector2.Zero;
                Vector2 Move(Vector2 from, PlayerCommand c) => from + dash.Velocity(c, true, c.Move * 240) / 60;
                for (int t = 1; t <= 80; t++) predictor.Record(Ask(t, dash: t == 10), at = Move(at, Ask(t, dash: t == 10)));
                Vector2 there = predictor.PositionAt(wrong).Value + Vector2.Down * 20;
                float error = predictor.Reconcile(wrong, there, 80, Move, out Vector2 corrected);
                AssertThat(error > 19 && corrected.DistanceTo(at + Vector2.Down * 20) < 0.01f).OverrideFailureMessage($"{wrong}: {corrected} en vez de {at}").IsTrue();
                AssertThat(dash.Ago(80)).IsEqual(70);
            }
        }

        [TestCase]
        public void TheServerCorrectsOneThatDidNotHappen()
        {
            var dash = new Dash();
            for (int t = 1; t <= 20; t++) dash.Velocity(Ask(t, dash: t == 10), true, Vector2.Zero);
            dash.Correct(15, Dash.Never, Vector2.Zero);
            AssertThat(dash.Ago(20)).IsEqual(Dash.Never);
            // Allí empezó tres ticks más tarde y hacia otro lado.
            dash.Correct(15, 2, Vector2.Up);
            AssertThat(dash.Ago(20) == 7 && dash.MoveAt(20) == Vector2.Up).IsTrue();
            // Lo que se ha predicho después de ese tick sigue.
            dash.Clear();
            dash.Velocity(Ask(18), true, Vector2.Zero);
            dash.Correct(15, Dash.Never, Vector2.Zero);
            AssertThat(dash.Ago(20)).IsEqual(2);
        }

        [TestCase]
        public void ItTravelsWithTheCommand()
        {
            foreach (bool dashes in new[] { true, false })
                foreach (int delay in new[] { 0, 21, 45, 63 })
                {
                    PlayerCommand sent = Ask(500, dash: dashes) with { Aiming = delay % 2 == 1, ViewTick = 500 - delay };
                    var stream = new MemoryStream();
                    PlayerCommand.WriteAll(new BinaryWriter(stream), new[] { sent });
                    var got = new List<PlayerCommand>();
                    AssertThat(PlayerCommand.TryReadAll(new BinaryReader(new MemoryStream(stream.ToArray())), got)).IsTrue();
                    AssertThat(got[0].Equals(sent)).IsTrue();
                }
        }

        [TestCase]
        public void WhatIsKnownAheadIsOnlyWhereItWillLand()
        {
            var open = new VisibilityMap(new[] { new Rect2(5000, 5000, 64, 64) });
            var dash = new Dash();
            Vector2 at = Vector2.Zero;
            var ahead = new List<Vector2I>();
            for (int t = 1; t <= Dash.Ticks; t++)
            {
                at += dash.Velocity(Ask(t), true, Vector2.Zero) / 60;
                Vector2I more = dash.Ahead(t, LookAhead.MaxTicks, at, open);
                AssertThat(at.X + more.X <= GameSettings.Current.DashDistance + 1).IsTrue();
                ahead.Add(more);
            }
            AssertThat(ahead[0].X > 110 && ahead[^1] == Vector2I.Zero).IsTrue();
            // Con una pared delante no se adelanta al otro lado, y con poco retraso, solo esos ticks.
            var walled = new VisibilityMap(new[] { new Rect2(60, -200, 20, 400) });
            dash.Clear();
            at = dash.Velocity(Ask(1), true, Vector2.Zero) / 60;
            AssertThat(at.X + dash.Ahead(1, 12, at, walled).X <= 41).IsTrue();
            AssertThat(Mathf.Abs(dash.Ahead(1, 3, at, open).X - 3 * Dash.Step) <= 1).IsTrue();
        }

        [TestCase]
        public void NobodyIsKnownThroughSmokeFromWhereYouWillNotLand()
        {
            // En el humo, a 100 px de salir, con alguien fuera: del salto cuenta dónde acaba, no que siga igual de deprisa.
            var sight = new Sight();
            sight.Smokes.Add(new Smoke { PopTick = 100 });
            var dash = new Dash();
            Vector2 at = new(-Smoke.Radius + 20, 0), rival = new(600, 0);
            for (int t = 300; t < 340; t++)
            {
                at += dash.Velocity(Ask(t), true, Vector2.Zero) / 60;
                var ahead = dash.IsActive(t) ? dash.Ahead(t, LookAhead.MaxTicks, at, sight.Walls) : Vector2I.Zero;
                AssertThat(at.X + ahead.X < Smoke.Radius).IsTrue();
                AssertThat(sight.Knows(t, new Eyes(at, 0, 0, ahead), rival, 85)).IsFalse();
            }
        }
    }
}
