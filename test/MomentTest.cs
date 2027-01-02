using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace ZombieBox.Tests
{
    /// <summary>Qué se dice de lo que pasa en la partida, en qué orden y hacia dónde sale quien cae.</summary>
    [TestSuite]
    public class MomentTest
    {
        private static Moment Of(int weight, string title, double seconds = 1.5) => new(weight, title, "", Sign.Flag, Side.Ours, "", seconds);

        [TestCase]
        public void KillsInARowRiseAndStartAgainAfterFalling()
        {
            var run = new KillRun();
            var pitches = new List<float>();
            for (int i = 0; i < 8; i++) { run.Add(i * 10); pitches.Add(run.Pitch); }
            AssertThat(pitches[0]).IsEqual(1f);
            for (int i = 1; i < 6; i++) AssertThat(pitches[i] > pitches[i - 1]).IsTrue();
            AssertThat(pitches[7]).IsEqual(2f); // de ahí no pasa
            AssertThat((run.Streak, run.Burst, run.Title)).IsEqual((8, 1, "")); // muy separadas: no son una jugada
            run.Died();
            run.Add(100);
            AssertThat((run.Streak, run.Pitch)).IsEqual((1, 1f));
        }

        [TestCase]
        public void OnlyKillsCloseInTimeAreOnePlay()
        {
            var run = new KillRun();
            var said = new List<string>();
            foreach (double at in new[] { 0, 3, 6.9, 10, 12, 16.5 }) { run.Add(at); said.Add(run.Title); }
            AssertThat(said.ToArray()).IsEqual(new[] { "", "Doble baja", "Triple baja", "Cuádruple baja", "5 bajas seguidas", "" });
        }

        [TestCase]
        public void TheImportantComesOutAtOnceAndOldNewsDoNot()
        {
            var queue = new MomentQueue();
            AssertThat(queue.Add(Of(Moment.Small, "zona"))).IsTrue();
            AssertThat(queue.Add(Of(Moment.Small, "otra zona"))).IsFalse(); // espera
            AssertThat(queue.Add(Of(Moment.Great, "punto"))).IsTrue(); // no espera
            AssertThat(queue.Now?.Title).IsEqual("punto");
            string next = null;
            for (double t = 0; t < 1.2 && next == null; t += 0.1) next = queue.Step(0.1)?.Title;
            AssertThat(next).IsEqual("otra zona"); // en cuanto se ha podido leer lo anterior
            queue.Clear();
            // Lo que espera demasiado ya no interesa.
            queue.Add(Of(Moment.Great, "ronda", 6));
            queue.Add(Of(Moment.Small, "vieja"));
            queue.Step(0.5);
            AssertThat(queue.Now?.Title).IsEqual("ronda");
            queue = new MomentQueue();
            queue.Add(Of(Moment.Great, "a", 0.5));
            queue.Step(3);
            AssertThat(queue.Now == null).IsTrue();
        }

        [TestCase]
        public void WithTooManyTheLightestIsDropped()
        {
            var queue = new MomentQueue();
            queue.Add(Of(Moment.Great, "punto"));
            foreach (var (weight, title) in new[] { (1, "uno"), (2, "dos"), (2, "tres") }) queue.Add(Of(weight, title));
            var shown = new List<string>();
            for (int i = 0; i < 60; i++) if (queue.Step(0.1) is { } m) shown.Add(m.Title);
            AssertThat(shown.ToArray()).IsEqual(new[] { "dos", "tres" });
        }

        private static Moment[] Flags(int me, int team, Vector2I before, Vector2I now, Vector2I scoresBefore = default, Vector2I scores = default, Vector2I returnsBefore = default, Vector2I returns = default) =>
            Moments.Flags(me, team, (before, now), (scoresBefore, scores), (returnsBefore, returns), id => $"J{id}").ToArray();

        [TestCase]
        public void TheFlagIsToldFromEachSide()
        {
            // El 7, del equipo 1, coge la del equipo 2.
            Vector2I none = default, held = new(0, 7);
            AssertThat(Flags(7, 1, none, held).Single().Title).IsEqual("¡Tienes la bandera!");
            AssertThat(Flags(8, 1, none, held).Single().Title).IsEqual("J7 tiene su bandera");
            Moment stolen = Flags(9, 2, none, held).Single();
            AssertThat((stolen.Title, stolen.Detail, stolen.Side)).IsEqual(("Os roban la bandera", "La lleva J7", Side.Theirs));
            // Y la entrega.
            Moment mine = Flags(7, 1, held, none, none, new(1, 0)).Single();
            AssertThat((mine.Title, mine.Detail, mine.Weight, mine.Side)).IsEqual(("¡Bandera entregada!", "Vosotros 1, rivales 0", Moment.Great, Side.Ours));
            AssertThat(Flags(8, 1, held, none, none, new(1, 0)).Single().Side).IsEqual(Side.Ours);
            AssertThat(Flags(9, 2, held, none, none, new(1, 0)).Single().Title).IsEqual("Bandera perdida");
            // Si solo cae al suelo no se dice nada: ya lo dicen la baja y el marcador.
            AssertThat(Flags(8, 1, held, none, returns: new(0, 20)).Length).IsEqual(0);
            // Del suelo a su base.
            AssertThat(Flags(9, 2, none, none, returnsBefore: new(0, 9)).Single().Title).IsEqual("Bandera a salvo");
            AssertThat(Flags(8, 1, none, none, returnsBefore: new(0, 9)).Single().Side).IsEqual(Side.Theirs);
            AssertThat(Flags(8, 1, none, none, returnsBefore: new(0, 9), returns: new(0, 8)).Length).IsEqual(0);
            AssertThat(Flags(9, 0, none, held).Length).IsEqual(0); // quien mira sin equipo
        }

        [TestCase]
        public void AZoneIsYoursOnlyIfYouWereThere()
        {
            Moment Zone(int team, int before, int now, bool there) => Moments.Zones(team, before, now, _ => there, DominationMode.Names).Single();
            AssertThat(Zone(1, 0, 1 << 2, true).Title).IsEqual("¡Has tomado la zona B!");
            AssertThat(Zone(1, 0, 1 << 2, false).Title).IsEqual("Zona B vuestra");
            AssertThat(Zone(1, 1, 2, true).Side).IsEqual(Side.Theirs);
            AssertThat(Moments.Zones(1, 1, 0, _ => true, DominationMode.Names).Count()).IsEqual(0); // libre: aún no es noticia
        }

        [TestCase]
        public void TheEndIsToldFromEachSide()
        {
            AssertThat(MatchEnd.Teams(3, 1).Word).IsEqual("¡VICTORIA!");
            AssertThat(MatchEnd.Teams(1, 3).Word).IsEqual("DERROTA");
            AssertThat(MatchEnd.Teams(2, 2).Word).IsEqual("EMPATE");
            AssertThat(MatchEnd.Alone((9, 2), (9, 3), true, "yo").Side).IsEqual(Side.Ours);
            AssertThat(MatchEnd.Alone((9, 2), (9, 2), true, "yo").Side).IsEqual(Side.Nobody);
            AssertThat(MatchEnd.Alone((9, 2), (4, 2), false, "Lola").Winner).IsEqual("Gana Lola");
            AssertThat(MatchEnd.Alone((0, 0), null, true, "yo").Side).IsEqual(Side.Ours);
        }

        [TestCase]
        public void WhoeverFallsGoesWhereTheShotWent()
        {
            var at = new Vector2(500, 500);
            var pushes = new Pushes();
            AssertThat(pushes.For(at, 0)).IsEqual(Vector2.Zero); // sin haber visto nada, cae en el sitio
            pushes.Hit(at + Vector2.Left * 20, Vector2.Right * 900, 0);
            Vector2 one = pushes.For(at, 0.1);
            AssertThat(one.X > 20 && Mathf.Abs(one.Y) < 0.01f).IsTrue();
            AssertThat(pushes.For(at + Vector2.Right * 300, 0.1)).IsEqual(Vector2.Zero); // a otro no le ha dado
            // Varios perdigones a la vez empujan más; y una explosión, más todavía y hacia fuera.
            for (int i = 0; i < 5; i++) pushes.Hit(at, Vector2.Right, 0.2);
            Vector2 many = pushes.For(at, 0.2);
            AssertThat(many.X > one.X).IsTrue();
            pushes.Blast(at + Vector2.Down * 60, 200, 0.2);
            Vector2 blown = pushes.For(at, 0.2);
            AssertThat(blown.Y < -many.X).IsTrue();
            AssertThat(pushes.For(at, 2)).IsEqual(Vector2.Zero); // ya se ha olvidado
        }

        [TestCase]
        public void ANoticeLetsSeeWhatIsUnderIt()
        {
            var place = new Rect2(800, 100, 300, 90);
            float shown = 1;
            for (int i = 0; i < 20; i++) shown = Popping.Clear(place, new[] { new Vector2(900, 150) }, shown, 1 / 60.0);
            AssertThat(shown < 0.3f).IsTrue();
            for (int i = 0; i < 20; i++) shown = Popping.Clear(place, new[] { new Vector2(900, 400) }, shown, 1 / 60.0);
            AssertThat(shown).IsEqual(1f);
            AssertThat(Popping.Scale(0) > 1.2f && Popping.Scale(0.2) == 1).IsTrue();
        }

        [TestCase]
        public void AKillSaysWhoAndGoesAwaySoon()
        {
            var popup = new MedalPopup();
            popup._Ready(); // no hace falta que esté en pantalla
            void Run(double seconds) { for (double t = 0; t < seconds; t += 0.05) popup._Process(0.05); }
            popup.Kill("Lola", 1, "");
            Run(0.1);
            AssertThat(popup.Fallen).IsEqual("Lola");
            Run(0.9);
            AssertThat(popup.Fallen).IsEqual(""); // una suelta, menos de un segundo
            AssertThat(popup.Count).IsEqual(0); // no es una medalla
            popup.Free();
        }

        [TestCase]
        public void TheBestPlaysOfTheMatchSurviveDyingButNotTheNextMatch()
        {
            var run = new KillRun();
            foreach (double at in new[] { 1, 2, 3, 20.0 }) run.Add(at);
            run.Died();
            run.Add(30);
            AssertInt(run.BestStreak).IsEqual(4);
            AssertInt(run.BestBurst).IsEqual(3);
            run.Restart();
            AssertInt(run.BestStreak + run.BestBurst + run.Streak).IsEqual(0);
        }

        [TestCase]
        public void TheFeedKeepsOnlyTheLastKills()
        {
            var feed = AutoFree(new KillFeed());
            for (int i = 0; i < 7; i++) feed.Add("Ana", $"Rival {i}", "Rifle", false, null, null);
            var said = feed.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text).Where(t => t.StartsWith("Rival"));
            AssertArray(said.ToArray()).ContainsExactly("Rival 3", "Rival 4", "Rival 5", "Rival 6");
        }

        [TestCase]
        public void WhatCoversARivalStepsAsideAndComesBack()
        {
            var place = new Rect2(0, 0, 100, 100);
            float clear = Popping.Clear(place, new[] { new Vector2(50, 50) }, 1, 1, 0.4f);
            AssertFloat(clear).IsEqualApprox(0.4f, 0.001f);
            AssertFloat(Popping.Clear(place, new[] { new Vector2(150, 50) }, clear, 1)).IsEqualApprox(1, 0.001f);
        }
    }
}
