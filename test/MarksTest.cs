using GdUnit4;
using Godot;
using System;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Qué se marca, quién puede, cuántas y el gesto de la tecla.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MarksTest
    {
        private static readonly (Vector2, float)[] NoRivals = Array.Empty<(Vector2, float)>();
        private static readonly MarkSpot Zone = new(new Vector2(100, 0), 120, MarkKind.Goal, "zona A");

        [TestCase]
        public void ATapTellsWhatIsThere()
        {
            var rival = (new Vector2(110, 0), 20f);
            AssertThat(MarkRules.Pointed(new Vector2(500, 0), NoRivals, new[] { Zone })).IsEqual((MarkKind.Here, new Vector2(500, 0), ""));
            AssertThat(MarkRules.Pointed(new Vector2(90, 5), NoRivals, new[] { Zone })).IsEqual((MarkKind.Goal, Zone.Position, "zona A"));
            // Un rival a la vista manda, y la marca se queda donde estaba.
            AssertThat(MarkRules.Pointed(new Vector2(90, 5), new[] { rival }, new[] { Zone })).IsEqual((MarkKind.Enemy, new Vector2(110, 0), ""));
            // Un compañero caído dentro de una zona, antes que la zona aunque su centro esté más cerca.
            var fallen = new MarkSpot(new Vector2(130, 0), 50, MarkKind.Fallen, "Ada");
            AssertThat(MarkRules.Pointed(new Vector2(105, 0), NoRivals, new[] { Zone, fallen }).What).IsEqual("Ada");
        }

        [TestCase]
        public void AClientCannotSayWhatItSees()
        {
            MarkKind[] allowed = Enum.GetValues<MarkKind>().Where(MarkRules.CanAsk).ToArray();
            AssertThat(allowed).IsEqual(new[] { MarkKind.Here, MarkKind.Danger, MarkKind.Help, MarkKind.Attack, MarkKind.Coming });
            AssertThat(MarkRules.CanAsk((MarkKind)200)).IsFalse();
        }

        [TestCase]
        public void OnlyInsideTheMap()
        {
            var map = new Rect2(0, 0, 1000, 800);
            AssertThat(MarkRules.IsInside(new Vector2(10, 10), map)).IsTrue();
            foreach (Vector2 bad in new[] { new Vector2(-1, 10), new Vector2(10, 801), new Vector2(float.NaN, 0), new Vector2(0, float.PositiveInfinity) })
                AssertThat(MarkRules.IsInside(bad, map)).IsFalse();
            AssertThat(MarkRules.IsInside(new Vector2(float.NaN, 0), null)).IsFalse();
        }

        [TestCase]
        public void TheBlindOnlyPointAtWhatIsBesideThem()
        {
            var sight = new Sight { Walls = new VisibilityMap(new[] { new Rect2(300, -500, 40, 1000) }) };
            Eyes mate = new(new Vector2(500, 0), 0), camera = SpyCamera.EyesAt(new Vector2(600, 400));
            bool Points(bool blind, Vector2 rival, Eyes[] mates, Eyes[] cameras) => MarkRules.Sees(sight, 100, MarkRules.EyesFor(new Eyes(default, 0, Blind: blind), mates, cameras), rival, 20);
            Eyes[] none = Array.Empty<Eyes>();
            Vector2 near = new(150, 0), far = new(250, 0), behind = new(600, 300);
            AssertThat(Points(false, near, none, none) && Points(false, far, none, none)).IsTrue();
            AssertThat(Points(false, behind, none, none)).IsFalse();
            // Por los ojos de un compañero o por una cámara del equipo, sí.
            AssertThat(Points(false, behind, new[] { mate }, none) && Points(false, behind, none, new[] { camera })).IsTrue();
            AssertThat(Points(false, new Vector2(600, 800), none, new[] { camera })).IsFalse(); // no llega
            AssertThat(Points(true, near, none, none)).IsTrue();
            AssertThat(Points(true, far, new[] { mate }, new[] { camera }) || Points(true, behind, new[] { mate }, new[] { camera })).IsFalse();
        }

        [TestCase]
        public void ThreeEveryFiveSeconds()
        {
            var limit = new MarkLimit();
            AssertThat(Enumerable.Range(0, 10).Count(i => limit.Take(100 + i))).IsEqual(3);
            AssertThat(limit.Take(399)).IsFalse();
            AssertThat(limit.Take(400)).IsTrue(); // ha caducado la primera, y las rechazadas no cuentan
            AssertThat(limit.Take(400)).IsFalse();
            // En cualquier ventana de cinco segundos, se pida como se pida.
            var random = new Random(3);
            limit = new MarkLimit();
            int[] taken = Enumerable.Range(0, 5000).Where(t => random.Next(20) == 0 && limit.Take(t)).ToArray();
            AssertThat(taken.Zip(taken.Skip(MarkLimit.Most)).All(p => p.Second - p.First >= MarkLimit.Ticks)).IsTrue();
        }

        [TestCase]
        public void AMarkLastsFiveSeconds()
        {
            var mark = new TeamMark(1, MarkKind.Here, default, 1000);
            AssertThat(mark.LifeAt(990)).IsEqual(1f); // en un cliente, los demás se ven un poco en el pasado
            AssertThat(mark.LifeAt(1150)).IsEqual(0.5f);
            AssertThat(mark.IsOver(1299)).IsFalse();
            AssertThat(mark.IsOver(1300)).IsTrue();
        }

        /// <summary>Pulsa los ticks que se digan, con el ratón ya movido, y suelta.</summary>
        private static (MarkKind Kind, Vector2 Place, int SeenTick)? Press(MarkGesture gesture, int ticks, Vector2 moved, ulong from = 100, bool cancel = false)
        {
            gesture.Read(from, true, false, new Vector2(500, 500), new Vector2(7, 7), 1000);
            for (int i = 1; i < ticks; i++) gesture.Read(from + (ulong)i, true, cancel, new Vector2(500, 500) + moved, new Vector2(900, 900), 1000 + i);
            return gesture.Read(from + (ulong)ticks, false, false, new Vector2(500, 500) + moved, new Vector2(900, 900), 1000 + ticks);
        }

        [TestCase]
        public void TappingPointsAndHoldingOpensTheWheel()
        {
            var gesture = new MarkGesture();
            AssertThat(Press(gesture, 3, Vector2.Zero)).IsEqual((MarkKind.Here, new Vector2(7, 7), 1000));
            AssertThat(Press(gesture, MarkGesture.HoldTicks - 1, Vector2.Zero)).IsEqual((MarkKind.Here, new Vector2(7, 7), 1000)); // y lo que se veía entonces
            foreach (var (way, kind) in new[] { (Vector2.Up, MarkKind.Danger), (Vector2.Right, MarkKind.Coming), (Vector2.Down, MarkKind.Help), (Vector2.Left, MarkKind.Attack) })
                AssertThat(Press(gesture, 20, way * 80)).IsEqual((kind, new Vector2(7, 7), 1000)); // donde se pulsó, no donde acaba el ratón
            AssertThat(Press(gesture, 20, Vector2.Zero)).IsNull();
            AssertThat(Press(gesture, 20, Vector2.Up * 80, cancel: true)).IsNull();
            AssertThat(gesture.Wheel).IsNull();
        }

        [TestCase]
        public void ASlowTapOnARunnerStillPointsAtHim()
        {
            // Pulsa sobre él y suelta casi al abrirse la rueda; con el retraso de la red, el servidor va aún más adelante.
            const int press = 1000, now = press + ProjectileSystem.MaxRewindTicks + MarkGesture.HoldTicks - 1;
            (Vector2, float)[] At(int tick) => new[] { (new Vector2(tick * 5, 0), 20f) };
            var (kind, place, _) = MarkRules.Pointed(new Vector2(press * 5, 0), At(MarkRules.Rewound(press, now)), Array.Empty<MarkSpot>());
            AssertThat((kind, place)).IsEqual((MarkKind.Enemy, new Vector2(press * 5, 0)));
            // Pero no se retrocede lo que diga el cliente, ni se adelanta.
            AssertThat(MarkRules.Rewound(0, now)).IsEqual(now - MarkRules.MaxRewindTicks);
            AssertThat(MarkRules.Rewound(now + 50, now)).IsEqual(now);
        }

        /// <summary>Un bot sin nadie delante al que un compañero llama desde (400, 0).</summary>
        private static ControlState Answer(ControlState state, MarkKind kind, int now, int matchStart, out bool goes)
        {
            Player player = PlayerRulesTest.Spawn();
            player.Name = "1"; // sin número, parecería que lleva una bandera
            var match = new GameStateManager { RoundStart = matchStart };
            var bot = new BotControls(peaceful: false, plansGadgets: true);
            bot.Called(new TeamMark(5, kind, new Vector2(400, 0), 1000));
            goes = bot.AnswerCall(player, now, match, ref state);
            player.Free();
            match.Free();
            return state;
        }

        [TestCase]
        public void ABotDoesNotTurnWhatItHasDecidedToShootOrThrow()
        {
            foreach (MarkKind kind in new[] { MarkKind.Here, MarkKind.Danger })
            {
                AssertThat(Answer(new ControlState { Aim = Vector2.Up }, kind, 1010, 0, out bool goes).Aim).IsEqual(new Vector2(400, 0));
                AssertThat(goes).IsEqual(kind != MarkKind.Danger); // un peligro solo lo vigila
                AssertThat(Answer(new ControlState { Aim = Vector2.Up, Fire = true }, kind, 1010, 0, out _).Aim).IsEqual(Vector2.Up);
                AssertThat(Answer(new ControlState { Aim = Vector2.Up, Throw = true, Holding = 1 }, kind, 1010, 0, out _).Aim).IsEqual(Vector2.Up);
            }
        }

        [TestCase]
        public void ACallEndsWithTheMarkOrTheMatch()
        {
            var state = new ControlState { Aim = Vector2.Up };
            Answer(state, MarkKind.Help, 1000 + TeamMark.LifeTicks - 1, 0, out bool inTime);
            Answer(state, MarkKind.Help, 1000 + TeamMark.LifeTicks, 0, out bool late);
            Answer(state, MarkKind.Help, 1010, 1005, out bool nextMatch);
            AssertThat((inTime, late, nextMatch)).IsEqual((true, false, false));
        }

        [TestCase]
        public void ArrowsKeepAwayFromWhatIsWritten()
        {
            Vector2 screen = new(1920, 1080), half = new(70, 70);
            var clock = new Rect2(900, 28, 120, 60);
            var gadgets = new Rect2(1640, 840, 250, 212);
            Vector2 Place(Vector2 target) => ScreenEdge.Place(screen, target, half, new[] { clock, gadgets });
            AssertThat(Place(new Vector2(-900, 540))).IsEqual(new Vector2(70, 540)); // donde no hay nada, en el borde
            foreach (Vector2 target in new[] { new Vector2(960, -500), new Vector2(990, -500), new Vector2(2600, 1500), new Vector2(2600, 1300), new Vector2(1800, 1400) })
            {
                Vector2 at = Place(target);
                var box = new Rect2(at - half, half * 2);
                AssertThat(box.Intersects(clock) || box.Intersects(gadgets)).IsFalse();
                AssertThat(new Rect2(Vector2.Zero, screen).Encloses(box)).IsTrue();
                AssertThat((at - screen / 2).Normalized().Dot((target - screen / 2).Normalized()) > 0.999f).IsTrue(); // y en su dirección
            }
        }

        [TestCase]
        public void OneMarkEachAndAlarmsDoNotPileUp()
        {
            var sounds = new System.Collections.Generic.List<string>();
            var marks = new MarkSystem { Sound = sounds.Add, ViewTick = () => 1000 };
            marks.Add(new TeamMark(1, MarkKind.Enemy, default, 1000));
            marks.Add(new TeamMark(1, MarkKind.Here, Vector2.One, 1010));
            marks.Add(new TeamMark(2, MarkKind.Help, default, 1000 + MarkSystem.AlarmGapTicks - 1));
            marks.Add(new TeamMark(3, MarkKind.Help, default, 1000 + MarkSystem.AlarmGapTicks));
            AssertThat(marks.All.Select(m => (m.AuthorId, m.Kind)).ToArray()).IsEqual(new[] { (1, MarkKind.Here), (2, MarkKind.Help), (3, MarkKind.Help) });
            AssertThat(sounds.ToArray()).IsEqual(new[] { "mark_alert", "mark", "mark", "mark_alert" });
            // De quien se silencia, ni la que hay ni las que vengan, también en la partida siguiente.
            marks.Mute(2, true);
            marks.Clear();
            marks.Add(new TeamMark(2, MarkKind.Help, default, 2000));
            AssertThat(marks.All.Any() || sounds.Count != 4).IsFalse();
            marks.Mute(2, false);
            marks.Add(new TeamMark(2, MarkKind.Help, default, 2000));
            AssertThat(marks.All.Count()).IsEqual(1);
            marks.Free();
        }

        [TestCase]
        public void DyingWithTheKeyHeldForgetsIt()
        {
            var gesture = new MarkGesture();
            for (ulong i = 0; i < 20; i++) gesture.Read(100 + i, true, false, default, default, 0);
            AssertThat(gesture.Wheel != null).IsTrue();
            AssertThat(gesture.Read(400, false, false, Vector2.Up * 80, default, 0)).IsNull();
            AssertThat(gesture.Wheel).IsNull();
        }

        [TestCase]
        public void TheDeadAndTheLonelyDoNotMark()
        {
            Player New(int team, int health) => new() { Team = team, Health = health };
            Player alive = New(1, 50), dead = New(1, 0), alone = New(0, 50);
            AssertThat(MarkRules.CanMark(alive)).IsTrue();
            AssertThat(MarkRules.CanMark(dead) || MarkRules.CanMark(alone) || MarkRules.CanMark(null)).IsFalse();
            foreach (Player p in new[] { alive, dead, alone }) p.Free();
        }
    }
}
