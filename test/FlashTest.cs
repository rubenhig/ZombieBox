using GdUnit4;
using Godot;
using System;
using System.IO;
using System.Linq;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>A quién ciega una cegadora y qué puede saber quien está cegado.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class FlashTest
    {
        private const int Pop = 100;
        private const float Near = 170, Away = Mathf.Pi;

        private static Sight Open(params Rect2[] walls) => new() { Walls = new VisibilityMap(walls.Append(new Rect2(5000, 5000, 64, 64)).ToArray()) };
        private static Flash At(float x, float y = 0) => new() { Position = new Vector2(x, y), PopTick = Pop, StartTick = Pop - Flash.TotalTicks };

        /// <summary>Alguien quieto en el centro que mira a un lado u otro según el tick.</summary>
        private static EyesTrail Looking(Func<int, float> facing, int last = Pop)
        {
            var trail = new EyesTrail();
            for (int tick = last - 30; tick <= last; tick++) trail.Record(tick, Vector2.Zero, facing(tick));
            return trail;
        }

        [TestCase]
        public void OnlyBlindsWhoeverHadItInFront()
        {
            AssertThat(At(200).Blinds(Open(), Looking(_ => 0))).IsTrue();
            AssertThat(At(200).Blinds(Open(), Looking(_ => Away))).IsFalse();
            // La mitad de delante, justa.
            AssertThat(At(200).Blinds(Open(), Looking(_ => Mathf.DegToRad(89)))).IsTrue();
            AssertThat(At(200).Blinds(Open(), Looking(_ => Mathf.DegToRad(91)))).IsFalse();
        }

        [TestCase]
        public void SparesTheMatesOfWhoeverThrewIt()
        {
            // Solo cuenta lo que se apuntó al lanzarla: quien la lanzó puede haberse ido.
            var flash = new Flash { Owner = 1, Team = 2 };
            AssertThat(flash.Spares(3, 2)).IsTrue();
            AssertThat(flash.Spares(3, 1) || flash.Spares(1, 2)).IsFalse(); // ni a un rival ni a uno mismo
            AssertThat(new Flash { Owner = 1 }.Spares(3, 0)).IsFalse(); // sin equipos
        }

        [TestCase]
        public void TurningAtTheLastMomentDoesNotHelp()
        {
            // De espaldas desde un tick: cuenta haberla mirado hace 200 ms, y nada más atrás.
            bool TurnedAt(int tick) => At(200).Blinds(Open(), Looking(t => t < tick ? 0 : Away));
            AssertThat(TurnedAt(Pop)).IsTrue();
            AssertThat(TurnedAt(Pop - Flash.LookBackTicks + 1)).IsTrue();
            AssertThat(TurnedAt(Pop - Flash.LookBackTicks)).IsFalse();
            // Mirarla justo al estallar, también.
            AssertThat(At(200).Blinds(Open(), Looking(t => t < Pop ? Away : 0))).IsTrue();
        }

        [TestCase]
        public void ReachesExactlyItsRadius()
        {
            AssertThat(At(Flash.Radius).Blinds(Open(), Looking(_ => 0))).IsTrue();
            AssertThat(At(Flash.Radius + 1).Blinds(Open(), Looking(_ => 0))).IsFalse();
            AssertThat(At(200).Blinds(Open(), null)).IsFalse(); // no estaba
        }

        [TestCase]
        public void WallsAndSmokeCoverIt()
        {
            AssertThat(At(200).Blinds(Open(new Rect2(90, -60, 20, 120)), Looking(_ => 0))).IsFalse();
            Sight smoke = Open();
            smoke.Smokes.Add(new Smoke { Position = new Vector2(100, 190), PopTick = Pop - 60 });
            AssertThat(At(200).Blinds(smoke, Looking(_ => 0))).IsTrue(); // al lado, no tapa
            smoke.Smokes.Add(new Smoke { Position = new Vector2(150, 150), PopTick = Pop - 60 });
            AssertThat(At(300, 0).Blinds(smoke, Looking(_ => 0))).IsTrue();
            smoke.Smokes.Add(new Smoke { Position = new Vector2(150, 100), PopTick = Pop - 60 });
            AssertThat(At(300, 0).Blinds(smoke, Looking(_ => 0))).IsFalse();
        }

        [TestCase]
        public void InsideSmokeItClearsItAndBlindsNobody()
        {
            Sight sight = Open();
            var smoke = new Smoke { Position = new Vector2(200, 0), PopTick = Pop - 60 };
            var other = new Smoke { Position = new Vector2(600, 0), PopTick = Pop - 60 };
            sight.Smokes.Add(smoke);
            sight.Smokes.Add(other);
            Flash flash = At(150);
            AssertThat(flash.Drowning(sight.Smokes).Single()).IsEqual(smoke);
            AssertThat(flash.Blinds(sight, Looking(_ => 0))).IsFalse();
            smoke.ClearedTick = Pop;
            AssertThat(smoke.RadiusAt(Pop - 1)).IsEqual(Smoke.Radius);
            AssertThat(smoke.RadiusAt(Pop + Smoke.VanishTicks / 2) < Smoke.Radius).IsTrue();
            AssertThat(smoke.RadiusAt(Pop + Smoke.VanishTicks)).IsEqual(0f);
            AssertThat(smoke.IsOver(Pop + Smoke.VanishTicks) && !other.IsOver(Pop + Smoke.VanishTicks)).IsTrue();
            // Y haberlo apuntado no cambia la cuenta: sigue sin cegar.
            AssertThat(flash.Blinds(sight, Looking(_ => 0))).IsFalse();
        }

        /// <summary>Quien descubre un humo que ya se deshace lo tiene, desde el primer mensaje, igual que el servidor.</summary>
        [TestCase]
        public void WhoFindsAVanishingSmokeKnowsItIsVanishing()
        {
            var server = new Smoke { Id = 7, Owner = 3, Position = new Vector2(200, 0), PopTick = Pop - 60, ClearedTick = Pop };
            using var stream = new MemoryStream();
            server.Write(new BinaryWriter(stream), to: 5, server.Position, server.PopTick);
            stream.Position = 0;
            Smoke client = Smoke.Read(new BinaryReader(stream), me: 5);
            AssertThat(stream.Position).IsEqual(stream.Length);
            AssertThat(client.Owner).IsEqual(0);
            for (int tick = Pop - 60; tick <= Pop + Smoke.VanishTicks; tick++) AssertThat(client.RadiusAt(tick)).IsEqual(server.RadiusAt(tick));

            // Pasa por el borde de la nube: entera lo taparía, y el servidor ya lo enseña.
            (Sight here, Sight there) = (Open(), Open());
            here.Smokes.Add(client);
            there.Smokes.Add(server);
            var eyes = new Eyes(new Vector2(0, 100), 0);
            bool Shown(Sight sight, int tick) => sight.Knows(tick, eyes, new Vector2(400, 100), 85);
            AssertThat(Shown(there, Pop - 1) || Shown(here, Pop - 1)).IsFalse();
            AssertThat(Shown(there, Pop + 30) && Shown(here, Pop + 30)).IsTrue();
        }

        [TestCase]
        public void TheBlindOnlyKnowWhatIsNextToThem()
        {
            Sight sight = Open();
            var eyes = new Eyes(Vector2.Zero, 0, Blind: true);
            foreach (Vector2 way in new[] { Vector2.Right, Vector2.Left, Vector2.Down })
            {
                // Exacto: ni el cuerpo ni lo que pueda moverse lo alargan.
                AssertThat(sight.Knows(Pop, eyes, way * (Near - 1), 85)).IsTrue();
                AssertThat(sight.Knows(Pop, eyes, way * (Near + 1), 85)).IsFalse();
                AssertThat(sight.Clarity(Pop, eyes, way * (Near - 20), 20) > 0.9f).IsTrue();
                AssertThat(sight.Clarity(Pop, eyes, way * Near, 20)).IsEqual(0f);
                AssertThat(sight.IsOpen(Pop, eyes, way * (Near + 1), 20)).IsFalse();
            }
            AssertThat(sight.Knows(Pop, eyes with { Blind = false }, new Vector2(900, 0), 85)).IsTrue();
            // Lo que lleve andado en su pantalla no lo alarga: depende en parte de lo que diga su programa.
            AssertThat(sight.Knows(Pop, eyes with { Ahead = new Vector2(48, 0) }, new Vector2(Near + 1, 0), 85)).IsFalse();
            // Y las paredes siguen tapando.
            AssertThat(Open(new Rect2(60, -200, 20, 400)).Knows(Pop, eyes, new Vector2(150, 0), 20)).IsFalse();
        }

        [TestCase]
        public void BlindnessLastsExactlyItsTicks()
        {
            var blind = new BlindField();
            blind.Set(1, Pop, Pop + Flash.BlindTicks);
            AssertThat(Flash.BlindTicks).IsEqual(72);
            foreach (var (tick, expected) in new[] { (Pop - 1, false), (Pop, true), (Pop + 71, true), (Pop + 72, false) }) AssertThat(blind.IsBlind(1, tick)).IsEqual(expected);
            AssertThat(blind.IsBlind(2, Pop)).IsFalse();
            AssertThat(blind.Left(1, Pop + 70)).IsEqual(2);
            // La pantalla se aclara poco a poco después, sin saltos.
            AssertThat(blind.Strength(1, Pop + 40)).IsEqual(1f);
            for (int tick = Pop + 72; tick < Pop + 110; tick++) AssertThat(blind.Strength(1, tick) - blind.Strength(1, tick + 1)).IsBetween(0f, 0.1f);
            AssertThat(blind.Strength(1, Pop + 110)).IsEqual(0f);
            // Otra a mitad lo alarga.
            blind.Set(1, Pop + 50, Pop + 50 + Flash.BlindTicks);
            AssertThat(blind.IsBlind(1, Pop) && blind.IsBlind(1, Pop + 100) && !blind.IsBlind(1, Pop + 122)).IsTrue();
        }

        [TestCase]
        public void WhatTheClientForesawYieldsToTheServer()
        {
            // Previsto en la vista 6 ticks antes, hasta que se confirma.
            var blind = new BlindField();
            blind.Set(1, Pop - 6, Pop + Flash.BlindTicks);
            blind.Deny(1, Pop - 1); // ese estado es de antes del estallido
            AssertThat(blind.IsBlind(1, Pop - 3)).IsTrue();
            blind.Deny(1, Pop);
            AssertThat(blind.IsBlind(1, Pop)).IsFalse();
        }

        [TestCase]
        public void ExplodesHalfASecondAfterLanding()
        {
            Flash flash = At(200);
            AssertThat(flash.PopTick - flash.LandTick).IsEqual(30);
            AssertThat(flash.LandTick - flash.StartTick).IsEqual(GadgetRules.FlightTicks);
            AssertThat(flash.InFlight(flash.LandTick)).IsEqual(flash.Position);
            AssertThat(DeathCauseInfo.Text(DeathCause.Flash)).IsEqual("Estabas cegado");
        }
    }
}
