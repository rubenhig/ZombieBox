using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    /// <summary>Cada medalla, cuando pasa y cuando casi pasa.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MedalTest
    {
        private const int Second = 60;
        private int _tick;
        private readonly List<string> _won = new();
        private readonly Dictionary<(Player, int), Vector2> _track = new();
        private Sight _sight;
        private MedalJudge _judge;
        /// <summary>Dos equipos: a y b contra x e y. Lejos unos de otros, pero a la vista.</summary>
        private Player _a, _b, _x, _y;
        private static readonly WeaponData Gun = new() { Damage = 34 }, Bomb = new() { Damage = 100, BlastRadius = 200 };

        [BeforeTest]
        public void SetUp()
        {
            (_a, _b, _x, _y) = (Spawn(1, 0), Spawn(1, 200), Spawn(2, 400), Spawn(2, 600));
            _tick = 1000;
            _won.Clear();
            _track.Clear();
            _sight = new Sight();
            _judge = new MedalJudge
            {
                Tick = () => _tick, Sight = _sight, Won = (_, medals) => _won.AddRange(medals.Select(i => Medal.All[i].Id)),
                // Sin nada apuntado, siempre han estado donde están.
                Track = (p, t) => (_track.TryGetValue((p, t), out Vector2 at) ? at : p.Position, 0),
            };
            _judge.MatchStarted();
            // La primera baja de la partida ya es de otro, hace rato.
            Kill(_y, _a);
            Pass(20);
            _won.Clear();
        }

        [AfterTest]
        public void TearDown()
        {
            foreach (Player p in new[] { _a, _b, _x, _y }) p.Free();
        }

        private static Player Spawn(int team, float x)
        {
            Player p = PlayerRulesTest.Spawn();
            (p.Team, p.Position) = (team, new Vector2(x, 0));
            return p;
        }

        private void Pass(double seconds) => _tick += (int)(seconds * Second);

        private void Hurt(Player by, Player victim, int amount = 34, WeaponData weapon = null) =>
            _judge.Hurt(victim, new DamageInfo(amount, by, victim.Position, weapon ?? Gun));

        /// <summary>Lo mata y lo que eso da. La víctima vuelve enseguida.</summary>
        private string[] Kill(Player by, Player victim, WeaponData weapon = null)
        {
            _won.Clear();
            var damage = new DamageInfo(34, by, victim.Position, weapon ?? Gun);
            _judge.Hurt(victim, damage);
            victim.Health = 0;
            _judge.Killed(victim, damage);
            victim.Health = Player.MaxHealth;
            return _won.ToArray();
        }

        private void Won(string id, string[] medals) => AssertThat(medals.Contains(id)).OverrideFailureMessage($"falta {id}: {string.Join(", ", medals)}").IsTrue();
        private void NotWon(string id, string[] medals) => AssertThat(medals.Contains(id)).OverrideFailureMessage($"sobra {id}").IsFalse();

        [TestCase]
        public void EachMedalIsExplained()
        {
            AssertThat(Medal.All.Select(m => m.Id).Distinct().Count()).IsEqual(Medal.All.Length);
            AssertThat(Medal.All.All(m => m.Title != "" && m.Description.Length is > 10 and < 80)).IsTrue();
            AssertThat(Medal.All.Where(m => m.Won == null).Select(m => m.Id).ToArray()).IsEqual(new[] { Medal.Flag, Medal.Lookout });
            // Una baja normal no da nada.
            AssertThat(Kill(_a, _x).Length).IsEqual(0);
        }

        [TestCase]
        public void OnlyTheFirstKillIsFirst()
        {
            _judge.MatchStarted();
            Won("first", Kill(_a, _x));
            NotWon("first", Kill(_b, _x));
        }

        [TestCase]
        public void NeitherMatesNorAccidentsCount()
        {
            _judge.MatchStarted();
            AssertThat(Kill(_a, _b).Length).IsEqual(0);
            AssertThat(Kill(_a, _a).Length).IsEqual(0);
            AssertThat(Kill(null, _a).Length).IsEqual(0);
            Won("first", Kill(_a, _x));
        }

        [TestCase]
        public void StreaksNeedToStayAlive()
        {
            Kill(_a, _x);
            NotWon("streak3", Kill(_a, _x));
            Won("streak3", Kill(_a, _x));
            NotWon("streak5", Kill(_a, _x));
            Won("streak5", Kill(_a, _x));
            Kill(_x, _a);
            Kill(_a, _x);
            NotWon("streak3", Kill(_a, _x));
        }

        [TestCase]
        public void SpoilingNeedsAStreakOfThree()
        {
            for (int i = 0; i < 2; i++) Kill(_x, _a);
            NotWon("spoiler", Kill(_b, _x));
            for (int i = 0; i < 3; i++) Kill(_x, _a);
            Won("spoiler", Kill(_b, _x));
        }

        [TestCase]
        public void RevengeIsForAMateAndSoon()
        {
            Kill(_x, _b);
            Pass(4.9);
            Won("revenge", Kill(_a, _x));
            Kill(_x, _b);
            Pass(5.1);
            NotWon("revenge", Kill(_a, _x));
            Pass(10);
            Kill(_x, _a); // por uno mismo no vale
            NotWon("revenge", Kill(_a, _x));
            Pass(10);
            Kill(_y, _b); // ni por otro
            NotWon("revenge", Kill(_a, _x));
        }

        [TestCase]
        public void SavingNeedsAMateStillAlive()
        {
            Hurt(_x, _b);
            Pass(1.9);
            Won("saviour", Kill(_a, _x));
            Hurt(_x, _b);
            Pass(2.1);
            NotWon("saviour", Kill(_a, _x));
            Pass(10);
            Hurt(_x, _a);
            NotWon("saviour", Kill(_a, _x));
            Pass(10);
            Hurt(_x, _b);
            Kill(_x, _b);
            NotWon("saviour", Kill(_a, _x));
        }

        [TestCase]
        public void FinishingNeedsAMatesRealWork()
        {
            Hurt(_b, _x, 70);
            Won("relay", Kill(_a, _x));
            NotWon("relay", Kill(_a, _x)); // lo de la vida anterior no cuenta
            Hurt(_b, _x, 69);
            NotWon("relay", Kill(_a, _x));
            Hurt(_a, _x, 90);
            NotWon("relay", Kill(_a, _x));
            Hurt(_b, _x, 90);
            Pass(5.1);
            NotWon("relay", Kill(_a, _x));
        }

        [TestCase]
        public void TwoAttackersMustComeTogether()
        {
            Hurt(_x, _a);
            Hurt(_y, _a);
            NotWon("outnumbered", Kill(_a, _x));
            Pass(2);
            Won("outnumbered", Kill(_a, _y));
            Pass(10);
            Hurt(_x, _a);
            Kill(_a, _x);
            Pass(0.5);
            Hurt(_y, _a); // uno detrás de otro
            NotWon("outnumbered", Kill(_a, _y));
            Pass(10);
            Hurt(_x, _a);
            Kill(_a, _x);
            NotWon("outnumbered", Kill(_a, _y)); // el otro no le había hecho nada
        }

        [TestCase]
        public void TheLastBreathIsUnderFifteen()
        {
            _a.Health = 15;
            NotWon("last_breath", Kill(_a, _x));
            _a.Health = 14;
            Won("last_breath", Kill(_a, _x));
            _a.Health = 0; // su bala llegó después de caer
            NotWon("last_breath", Kill(_a, _x));
        }

        [TestCase]
        public void ASteadyHandIsFarAndStill()
        {
            _x.Position = new Vector2(500, 0);
            Won("steady", Kill(_a, _x));
            NotWon("steady", Kill(_a, _x, Bomb));
            _track[(_a, _tick - 15)] = new Vector2(0, 9);
            NotWon("steady", Kill(_a, _x));
            _track.Clear();
            _x.Position = new Vector2(490, 0);
            NotWon("steady", Kill(_a, _x));
            // Sin verlo no se dice lo lejos que estaba.
            _x.Position = new Vector2(500, 0);
            _sight.Smokes.Add(new Smoke { Owner = 99, Position = new Vector2(250, 0), PopTick = _tick - 100 });
            NotWon("steady", Kill(_a, _x));
        }

        /// <summary>Hay un muro entre los dos, y hace tantos ticks que se asoma por encima.</summary>
        private void Peek(int ticks, int hitAgo = 0)
        {
            _sight.Walls = new VisibilityMap(new[] { new Rect2(180, -50, 40, 400) });
            _track.Clear();
            (_a.Position, _x.Position) = (new Vector2(0, -100), new Vector2(400, -100));
            for (int t = _tick - 250; t < _tick - hitAgo - ticks; t++) _track[(_a, t)] = new Vector2(0, 250);
        }

        [TestCase]
        public void ASurpriseIsBarelySeen()
        {
            Peek(9);
            Won("surprise", Kill(_a, _x));
            NotWon("surprise", Kill(_a, _x, Bomb));
            Peek(36);
            NotWon("surprise", Kill(_a, _x));
            // Lo que cuenta es el primer impacto: luego ya se ven.
            Pass(10);
            Peek(9, hitAgo: 90);
            _tick -= 90;
            Hurt(_a, _x);
            _tick += 90;
            Won("surprise", Kill(_a, _x));
        }

        [TestCase]
        public void JustAppearingIsNotASurprise()
        {
            Peek(9);
            _judge.Track = (p, t) => t < _tick - 40 ? null : (_track.TryGetValue((p, t), out Vector2 at) ? at : p.Position, 0);
            NotWon("surprise", Kill(_a, _x));
        }

        [TestCase]
        public void TheSmokeMustBeYoursAndInTheWay()
        {
            var smoke = new Smoke { Owner = _a.PeerId, Position = new Vector2(200, 0), PopTick = _tick - 100 };
            _sight.Smokes.Add(smoke);
            string[] won = Kill(_a, _x);
            Won("smoke", won);
            NotWon("surprise", won); // ninguno veía al otro: eso ya lo dice el humo
            NotWon("smoke", Kill(_a, _x, Bomb));
            smoke.Owner = 99;
            NotWon("smoke", Kill(_a, _x));
            smoke.Owner = _a.PeerId;
            smoke.Position = new Vector2(200, 140);
            NotWon("smoke", Kill(_a, _x));
            smoke.Position = new Vector2(200, 0);
            _x.Position = new Vector2(79, 0); // tan cerca se ven
            NotWon("smoke", Kill(_a, _x));
        }

        [TestCase]
        public void TheLookoutIsWhoeverPutTheCamera()
        {
            var given = new List<(Player, string)>();
            _judge.Won = (p, medals) => given.AddRange(medals.Select(i => (p, Medal.All[i].Id)));
            void Spied(Player owner, bool wins)
            {
                given.Clear();
                _judge.LookoutFor = (killer, victim) => killer == _a && victim == _x ? owner : null;
                Kill(_a, _x);
                AssertThat(given.Count(g => g.Item2 == Medal.Lookout)).IsEqual(wins ? 1 : 0);
                if (wins) AssertThat(given.Contains((_b, Medal.Lookout))).IsTrue();
            }
            Spied(_b, true);
            Spied(_a, false); // la suya: ya tiene la baja
            Spied(null, false); // o se ha ido
            Spied(_y, false);
        }

        [TestCase]
        public void ABlindVictimIsSurprised()
        {
            (_a.Name, _x.Name) = ("1", "3"); // la ceguera va por número
            NotWon("surprise", Kill(_a, _x));
            _sight.Blind.Set(_x.PeerId, _tick - 200, _tick + 1);
            Won("surprise", Kill(_a, _x));
            // Y quien dispara cegado a lo lejos no la ha visto: no tiene mérito de puntería.
            _sight.Blind.Clear();
            _x.Position = new Vector2(500, 0);
            Won("steady", Kill(_a, _x));
            _sight.Blind.Set(_a.PeerId, _tick - 10, _tick + 10);
            NotWon("steady", Kill(_a, _x));
        }

        [TestCase]
        public void TheGuardIsToldByTheMode()
        {
            NotWon("guard", Kill(_a, _x));
            _judge.GuardsAlone = (guard, rival) => guard == _a && rival == _x;
            Won("guard", Kill(_a, _x));
            NotWon("guard", Kill(_a, _y));
        }

        [TestCase]
        public void TheFlagIsGivenByTheModeAndAllAreCounted()
        {
            _judge.Give(_a, Medal.Flag);
            _judge.Give(_a, Medal.Flag);
            AssertThat(_won.ToArray()).IsEqual(new[] { Medal.Flag, Medal.Flag });
            AssertThat(_judge.Of(_a)[Medal.IndexOf(Medal.Flag)]).IsEqual(2);
            AssertThat(_judge.Of(_b).Sum()).IsEqual(0);
            _judge.MatchStarted();
            AssertThat(_judge.Of(_a).Sum()).IsEqual(0);
        }
    }
}
