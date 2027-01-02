using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>
    /// Todas las balas. No son nodos: se simulan y se dibujan aquí. El servidor decide los
    /// impactos comparando con la posición de los rivales que veía quien disparó. Los
    /// clientes simulan las mismas balas solo para mostrarlas.
    /// </summary>
    public partial class ProjectileSystem : Node2D
    {
        public const int MaxRewindTicks = 21;
        /// <summary>
        /// Lo más atrás que se mira para chocar. Más que con las balas: aquí mirar atrás no hace daño a nadie,
        /// y quedarse corto con una conexión lenta separa al servidor de lo que predice el cliente.
        /// </summary>
        public const int MaxTouchRewindTicks = 45;
        public const float PlayerRadius = 20;

        /// <summary>Las balas de un enemigo llevan su número por debajo de este; así no se confunden con las de nadie.</summary>
        private const int FirstEnemyShooter = -1000;
        public static int ShooterId(Enemy enemy) => FirstEnemyShooter - enemy.NetId;
        public static bool IsEnemy(int shooter) => shooter <= FirstEnemyShooter;
        public bool MatesBlock { get; set; }
        /// <summary>De qué color son las balas de cada uno.</summary>
        public Func<int, Trail> TrailOf { get; set; } = _ => Trail.All[0];
        /// <summary>Una bala explosiva ha llegado a algo o al final de su alcance.</summary>
        public event Action<Vector2, WeaponData, int> Burst;
        private const uint WorldLayer = 1;
        /// <summary>Lo que se separa de la pared al rebotar, para no empezar dentro de ella.</summary>
        private const float BounceGap = 1;
        private const int StatsSettleTicks = 150;

        /// <summary>Lo que se le cuenta a alguien de una bala que entra en su vista.</summary>
        /// <param name="Id">Al azar: sirve para reconocerla después y no dice nada más.</param>
        /// <param name="Life">Ticks que dura en total.</param>
        public readonly record struct BulletNews(int Id, int Shooter, int ShotTick, int Pellet, Vector2 Position, float Angle, WeaponData Weapon, int Age, int Life, int Rewind)
        {
            /// <summary>El retraso con el que veía quien dispara se redondea a esto: exacto, diría quién es. A la carrera son 4 px de error.</summary>
            private const int RewindStep = 3;

            /// <summary>
            /// Para quien no sabe dónde está el que dispara: como si saliera ahora de donde se ve, y de nadie.
            /// Lo que le queda va exacto, para que en pantalla no llegue más lejos que de verdad. De ahí se
            /// puede sacar de dónde salió, pero también del rato que pasa entre oír el disparo y ver la bala.
            /// Una silenciada no se oye: se dice siempre su vuelo entero, aunque en pantalla llegue más lejos.
            /// </summary>
            public BulletNews Anonymous() => this with
            {
                Shooter = Nobody, ShotTick = ShotTick + Age, Pellet = 0, Age = 0, Life = Weapon.Silent ? Weapon.LifetimeTicks : Life - Age, Rewind = (Rewind + RewindStep / 2) / RewindStep * RewindStep,
            };
        }
        public const int Nobody = 0;

        private struct Bullet
        {
            public int Id, Shooter, ShotTick, Pellet, Age, Life, Rewind;
            public WeaponData Weapon;
            /// <summary>De dónde salió, el principio del último paso y dónde está.</summary>
            public Vector2 Origin, From, Position, Direction;
            /// <summary>Servidor: quién sabe ya que existe esta bala.</summary>
            public HashSet<int> KnownBy;
            /// <summary>Cliente: lo que ha recorrido en este tick, para dibujar la estela.</summary>
            public float Streak;
            /// <summary>Cliente: viene hacia mí, así que se dibuja en mi mismo instante.</summary>
            public bool Toward;
            /// <summary>Cliente: tick en que me ha alcanzado. Ya no se dibuja; falta que lo confirme el servidor.</summary>
            public int StoppedAt;
        }

        /// <summary>Servidor: una bala ha dado a alguien. Origin es desde dónde se disparó y SeenAt, dónde lo veía quien disparó.</summary>
        public event Action<HitEvent> Hit;
        public readonly record struct HitEvent(int Id, int Shooter, int ShotTick, int Pellet, Vector2 Position, Node2D Target, WeaponData Weapon, IReadOnlyCollection<int> KnownBy, Vector2 Origin, Vector2 From, Vector2 SeenAt, int Rewind)
        {
            /// <summary>Si al dar, en la pantalla de quien disparó, el humo tapaba a la víctima desde donde disparó. Haberse movido después no cuenta.</summary>
            public bool ThroughSmoke(SmokeField smokes, int tick) => !smokes.IsClear(tick - Rewind, Origin, SeenAt);
        }
        /// <summary>Cualquiera: una bala ha llegado a algo en esta pantalla. Para efectos. Lo último, si es mía y da por sí misma: lo que explota avisa al explotar.</summary>
        public event Action<Vector2, Vector2, bool, bool> ImpactShown;
        /// <summary>Servidor: una bala ha chocado con una pared o un bidón.</summary>
        public event Action<GodotObject, WeaponData, int> WallHit;
        /// <summary>Cliente: alguien dispara: quién, ángulo, arma y si se ha visto salir la bala. No se avisa de las que ya venían volando.</summary>
        public event Action<int, float, WeaponData, bool> ShotShown;
        /// <summary>Una bala que se descubre más tarde que esto salió de alguien que no se veía.</summary>
        private const int FreshShotTicks = 8;

        /// <summary>Servidor: el trozo que acaba de recorrer una bala, y de quién es. Para lo que se rompe sin pararla.</summary>
        public event Action<int, Vector2, Vector2> Flew;

        /// <summary>Lo fija el modo de juego: si una bala de alguien puede dar a otro.</summary>
        public Func<int, Player, bool> CanHit { get; set; } = (_, _) => true;

        private readonly int _maxRewind = LaunchOptions.MaxRewind ?? MaxRewindTicks;
        private readonly List<Bullet> _bullets = new();
        private readonly Dictionary<int, RemoteHistory> _playerHistory = new();
        private readonly EnemyTracks _enemyTracks = new();
        // Cliente: disparos propios por tick, si se vio el impacto y si el servidor lo confirmó.
        private readonly Dictionary<(int Tick, int Pellet), (bool Seen, bool Confirmed)> _ownShots = new();
        // Cliente: balas ajenas que pueden darme, si han tocado mi personaje en pantalla y si me han dado.
        private readonly Dictionary<int, (int Tick, bool Touched, bool Hit)> _incoming = new();
        private readonly Random _ids = new();
        private Node _players, _enemies;

        public void Configure(Node players, Node enemies) => (_players, _enemies) = (players, enemies);

        public int Count => _bullets.Count;
        public void Clear()
        {
            _bullets.Clear();
            _playerHistory.Clear();
            _enemyTracks.Clear();
            QueueRedraw();
        }

        public void Fire(int shooter, int tick, Vector2 position, float angle, WeaponData weapon, int rewind, bool own = false, int pellet = 0)
        {
            Add(new BulletNews(_ids.Next(), shooter, tick, pellet, position, angle, weapon, 0, weapon.LifetimeTicks, rewind));
            if (own) _ownShots[(tick, pellet)] = (false, false);
        }

        public void Add(BulletNews b)
        {
            _bullets.Add(new Bullet
            {
                Id = b.Id, Shooter = b.Shooter, ShotTick = b.ShotTick, Pellet = b.Pellet, Age = b.Age, Life = b.Life, KnownBy = new HashSet<int> { b.Shooter }, Weapon = b.Weapon, Rewind = Math.Clamp(b.Rewind, 0, _maxRewind),
                Origin = b.Position, From = b.Position, Position = b.Position, Direction = Vector2.FromAngle(b.Angle),
            });
            if (b.Shooter != Nobody && b.Age <= FreshShotTicks && b.Pellet == 0) ShotShown?.Invoke(b.Shooter, b.Angle, b.Weapon, b.Age == 0);
        }

        // ------------------------------------------------------------ Servidor

        /// <summary>Guarda dónde está cada uno al final del tick, para poder rebobinar.</summary>
        public void RecordHistory(int tick)
        {
            foreach (Player p in _players.GetChildren().OfType<Player>())
                if (p.IsAlive) Get(_playerHistory, p.PeerId).Record(tick, p.Position, 0);
            // Solo lo que se envía y tal como se envía: así aquí y en las pantallas salen las mismas posiciones.
            if (tick % NetcodeSystem.EnemySendInterval != 0) return;
            foreach (Enemy e in _enemies.GetChildren().OfType<Enemy>())
                if (!e.IsQueuedForDeletion()) _enemyTracks.Record(e.NetId, tick, NetcodeSystem.Rounded(e.Position), 0, e.Radius);
            _enemyTracks.Forget(tick);
        }

        /// <summary>Servidor: dónde estaban los demás en un tick reciente. Los compañeros se atraviesan, salvo que el modo diga lo contrario.</summary>
        /// <param name="knew">Si a este jugador se le envió ese rival en ese tick: con quien no ve tampoco choca en su pantalla.</param>
        public IEnumerable<(Vector2 Position, float Radius)> RivalsAt(int peer, int viewTick, int now, Func<int, int, bool> knew)
        {
            Player me = _players.GetNodeOrNull<Player>(peer.ToString());
            int tick = Math.Clamp(viewTick, now - MaxTouchRewindTicks, now - 1);
            foreach (Player p in _players.GetChildren().OfType<Player>().OrderBy(p => p.PeerId))
                if (p.PeerId != peer && p.Standing && (MatesBlock || me?.IsMate(p) != true) && !p.IsQueuedForDeletion() && knew(p.PeerId, tick) && Get(_playerHistory, p.PeerId).SampleExact(tick, out Vector2 position))
                    yield return (position, PlayerRadius);
            foreach (var enemy in _enemyTracks.At(tick - NetcodeSystem.EnemyExtraDelay)) yield return enemy;
        }

        /// <summary>Servidor: rivales y enemigos donde se les veía en un tick reciente, contando a los caídos.</summary>
        /// <param name="knew">Si a este jugador se le envió ese rival en ese tick.</param>
        public IEnumerable<(Vector2 Position, float Radius)> BodiesAt(int peer, int tick, Func<int, bool> knew)
        {
            Player me = _players.GetNodeOrNull<Player>(peer.ToString());
            foreach (Player p in _players.GetChildren().OfType<Player>())
                if (p.PeerId != peer && p.IsAlive && me?.IsMate(p) != true && !p.IsQueuedForDeletion() && knew(p.PeerId) && Get(_playerHistory, p.PeerId).SampleExact(tick, out Vector2 position))
                    yield return (position, PlayerRadius);
            foreach (var enemy in _enemyTracks.At(tick - NetcodeSystem.EnemyExtraDelay)) yield return enemy;
        }

        public void ForgetPlayer(int id) => _playerHistory.Remove(id);

        private static RemoteHistory Get(Dictionary<int, RemoteHistory> all, int id)
        {
            if (!all.TryGetValue(id, out var history)) all[id] = history = new RemoteHistory();
            return history;
        }

        public void ServerStep(int tick)
        {
            Advance(null, bullet =>
            {
                Flew?.Invoke(bullet.Shooter, bullet.From, bullet.Position);
                Node2D best = null;
                Vector2 seenAt = default;
                float bestDistance = float.MaxValue;
                void Consider(Node2D body, Vector2 position, float radius)
                {
                    if (!Touches(bullet, position, radius, out float distance) || distance >= bestDistance) return;
                    (best, bestDistance, seenAt) = (body, distance, position);
                }

                foreach (Player p in _players.GetChildren().OfType<Player>())
                    if (p.IsAlive && !p.IsQueuedForDeletion() && p.PeerId != bullet.Shooter && CanHit(bullet.Shooter, p))
                        if (Get(_playerHistory, p.PeerId).SampleExact(tick - bullet.Rewind, out Vector2 at)) Consider(p, at, PlayerRadius);
                foreach (Enemy e in _enemies.GetChildren().OfType<Enemy>())
                {
                    if (IsEnemy(bullet.Shooter) || e.IsQueuedForDeletion()) continue;
                    // Los enemigos se dibujan más atrás que los jugadores.
                    Vector2 at = e.Position;
                    if (bullet.Rewind == 0 || _enemyTracks.Sample(e.NetId, tick - bullet.Rewind - NetcodeSystem.EnemyExtraDelay, out at, out _)) Consider(e, at, e.Radius);
                }

                if (best == null) return false;
                Hit?.Invoke(new HitEvent(bullet.Id, bullet.Shooter, bullet.ShotTick, bullet.Pellet, bullet.Position, best, bullet.Weapon, bullet.KnownBy, bullet.Origin, bullet.From, seenAt, bullet.Rewind));
                return true;
            });
        }

        /// <summary>
        /// Avisa de cada bala a un jugador cuando la tiene a la vista, no antes: su origen
        /// delataría a quien dispara escondido.
        /// </summary>
        /// <param name="knows">Si sabe dónde está quien dispara. A un enemigo no hace falta esconderlo.</param>
        public void Reveal(int peer, Func<Vector2, bool> sees, Func<int, bool> knows, Action<BulletNews> send)
        {
            foreach (Bullet b in _bullets)
            {
                if (b.KnownBy.Contains(peer) || !sees(b.Position)) continue;
                b.KnownBy.Add(peer);
                var news = new BulletNews(b.Id, b.Shooter, b.ShotTick, b.Pellet, b.Position, b.Direction.Angle(), b.Weapon, b.Age, b.Life, b.Rewind);
                send(IsEnemy(b.Shooter) || knows(b.Shooter) ? news : news.Anonymous());
            }
        }

        /// <summary>Balas recién disparadas que este jugador no ve. Tras llamar a Reveal.</summary>
        public IEnumerable<(Vector2 Position, WeaponData Weapon)> UnseenShots(int peer) =>
            _bullets.Where(b => b.Age == 0 && b.Pellet == 0 && !b.KnownBy.Contains(peer)).Select(b => (b.Position, b.Weapon));

        // ------------------------------------------------------------ Cliente

        /// <summary>Cliente: con qué claridad se ve un punto, contando paredes. Las balas que no se ven no se dibujan.</summary>
        public Func<Vector2, float> Clarity { get; set; } = _ => 1;

        /// <summary>
        /// Las balas propias desaparecen al tocar a un rival en pantalla. Las que me alcanzan, al hacer la
        /// misma cuenta que el servidor con mis posiciones; el daño lo sigue diciendo él. Las demás, cuando
        /// avisa de que han dado.
        /// </summary>
        /// <param name="myPositionAt">Dónde estaba yo en un tick, o null si no se sabe.</param>
        public void ClientStep(int me, int tick, Func<int, Vector2?> myPositionAt)
        {
            Player mine = _players.GetNodeOrNull<Player>(me.ToString());
            if (mine is not { IsAlive: true }) mine = null;
            _bullets.RemoveAll(b => b.StoppedAt > 0 && tick - b.StoppedAt > ConfirmTicks);

            int Steps(ref Bullet b)
            {
                if (b.StoppedAt > 0) return 0; // ya dibujada en mí; espera
                if (b.Shooter == me || mine == null) return 1;
                b.Toward |= CanHit(b.Shooter, mine) && ComesTo(b, mine.Position);
                return b.Toward ? CatchUpSteps(tick, b.ShotTick, b.Rewind, b.Age) : 1;
            }

            bool Reaches(ref Bullet b)
            {
                if (b.Shooter == me || mine == null || !CanHit(b.Shooter, mine)) return false;
                if (Touches(b, mine.Position, PlayerRadius, out _)) Incoming(b.Id, tick, touched: true);
                // El tick en que el servidor mueve esta bala hasta aquí, menos lo que rebobina.
                if (myPositionAt(b.ShotTick + b.Age - 1 - b.Rewind) is not { } at || !Touches(b, at, PlayerRadius, out _)) return false;
                // De cerca, el servidor ya lo había decidido al llegar el disparo y yo he seguido andando: el último trazo acaba en mí.
                b.Position = mine.Position - b.Direction * PlayerRadius;
                b.StoppedAt = tick;
                Incoming(b.Id, tick, touched: true);
                return true;
            }

            Advance(Steps, bullet =>
            {
                if (bullet.Shooter != me) return false;
                bool hit =
                    _players.GetChildren().OfType<Player>().Any(p => p.PeerId != me && p.Visible && CanHit(me, p) && Touches(bullet, p.Position, PlayerRadius, out _)) ||
                    _enemies.GetChildren().OfType<Enemy>().Any(e => e.Visible && Touches(bullet, e.Position, e.Radius, out _));
                if (!hit) return false;
                if (_ownShots.TryGetValue((bullet.ShotTick, bullet.Pellet), out var shot)) _ownShots[(bullet.ShotTick, bullet.Pellet)] = (true, shot.Confirmed);
                ImpactShown?.Invoke(bullet.Position, bullet.Direction, true, bullet.Weapon.BlastRadius == 0);
                return true;
            }, Reaches);
        }

        /// <summary>Lo que se espera a que el servidor confirme una bala que me ha alcanzado.</summary>
        private const int ConfirmTicks = 90;
        /// <summary>Cuántos pasos de más da por tick una bala que va retrasada: se ve como un trazo rápido al salir.</summary>
        private const int CatchUp = 3;
        /// <summary>A qué distancia de mí tiene que pasar una bala para que importe. Más de lo que se anda mientras llega.</summary>
        private const float ComesNear = 200;

        /// <summary>
        /// Pasos que da en este tick una bala ajena para ponerse en mi instante. Llega tarde por la red, y el
        /// servidor la compara con donde yo estaba "rewind" ticks antes: dibujada tal como llega, cruza por
        /// donde para él yo aún no estaba.
        /// </summary>
        public static int CatchUpSteps(int tick, int shotTick, int rewind, int age) => Math.Clamp(tick - shotTick + 1 + rewind - age, 0, 1 + CatchUp);

        private static bool ComesTo(Bullet b, Vector2 me)
        {
            Vector2 to = me - b.Position;
            return to.Dot(b.Direction) > 0 && Math.Abs(to.Cross(b.Direction)) < ComesNear;
        }

        /// <summary>El servidor dice que una bala mía ha dado a alguien a quien veo.</summary>
        public void ConfirmOwnHit(int shotTick, int pellet, Vector2 position, int me)
        {
            if (_ownShots.TryGetValue((shotTick, pellet), out var shot)) _ownShots[(shotTick, pellet)] = (shot.Seen, true);
            int bullet = _bullets.FindIndex(b => b.Shooter == me && b.ShotTick == shotTick && b.Pellet == pellet);
            if (bullet < 0) return; // ya se vio dar
            (Vector2 direction, bool explodes) = (_bullets[bullet].Direction, _bullets[bullet].Weapon.BlastRadius > 0);
            _bullets.RemoveAt(bullet);
            ImpactShown?.Invoke(position, direction, true, !explodes);
        }

        /// <summary>Quien juega en el propio servidor: una bala ha dado a alguien a la vista.</summary>
        public void ShowHit(in HitEvent hit, bool mine) => ImpactShown?.Invoke(hit.Position, (hit.Position - hit.From).Normalized(), true, mine && hit.Weapon.BlastRadius == 0);

        /// <param name="wounded">Me ha dado a mí: el golpe se enseña donde estoy, no donde estaba.</param>
        public void ConfirmHit(int id, Vector2 position, int me, bool wounded)
        {
            Vector2 direction = _bullets.Find(b => b.Id == id).Direction;
            int removed = _bullets.RemoveAll(b => b.Id == id);
            if (wounded && removed > 0 && _players.GetNodeOrNull<Player>(me.ToString()) is { } mine) position = mine.Position - direction * PlayerRadius;
            ImpactShown?.Invoke(position, direction, true, false);
        }

        /// <summary>
        /// El servidor dice, ya pasado el vuelo, que un disparo mío dio a alguien a quien no veo. True si hay
        /// que decírselo a quien juega: de los que ya se vieron dar, no.
        /// </summary>
        public bool ConfirmBlindHit(int shotTick)
        {
            bool seen = false, any = false;
            foreach (var (key, shot) in _ownShots.Where(s => s.Key.Tick == shotTick).ToList())
            {
                (seen, any) = (seen || shot.Seen, true);
                // Con varios perdigones no se dice cuáles: cuentan los que se vieron dar o, si no, uno.
                if (shot.Seen || key.Pellet == 0) _ownShots[key] = (shot.Seen, true);
            }
            return any && !seen;
        }

        public void ResetStats()
        {
            _ownShots.Clear();
            _incoming.Clear();
        }

        /// <summary>Cliente: apunta que una bala ajena me ha tocado en pantalla o que el servidor dice que me ha dado.</summary>
        public void Incoming(int id, int tick, bool touched = false, bool hit = false)
        {
            if (!_incoming.TryGetValue(id, out var before)) before = (tick, false, false);
            _incoming[id] = (before.Tick, before.Touched || touched, before.Hit || hit);
        }

        /// <summary>Balas ajenas: las que me han dado, las que me cruzan en pantalla sin dar y las que dan sin tocarme en pantalla.</summary>
        public (int Hits, int Crossed, int Untouched) IncomingStats(int currentTick)
        {
            var old = _incoming.Values.Where(s => s.Tick < currentTick - StatsSettleTicks).ToList();
            return (old.Count(s => s.Hit), old.Count(s => s.Touched && !s.Hit), old.Count(s => s.Hit && !s.Touched));
        }

        /// <summary>Impactos vistos, cuántos confirmó el servidor y cuántos dio sin verse en pantalla.</summary>
        public (int Shots, int Seen, int Confirmed, int Unseen) HitStats(int currentTick)
        {
            var old = _ownShots.Where(s => s.Key.Tick < currentTick - StatsSettleTicks).Select(s => s.Value).ToList();
            return (old.Count, old.Count(s => s.Seen), old.Count(s => s.Seen && s.Confirmed), old.Count(s => !s.Seen && s.Confirmed));
        }

        /// <summary>Cliente: de los disparos propios hechos en esos ticks, cuántos ha confirmado el servidor.</summary>
        public int ConfirmedAmong(IEnumerable<int> shotTicks) => shotTicks.Count(t => _ownShots.TryGetValue((t, 0), out var shot) && shot.Confirmed);

        // ------------------------------------------------------------ Común

        private delegate int StepsOf(ref Bullet bullet);
        private delegate bool Stops(ref Bullet bullet);

        /// <param name="steps">Cuántos pasos da cada bala en este tick. Uno si es null.</param>
        /// <param name="stops">Si se queda quieta a la espera del servidor.</param>
        private void Advance(StepsOf steps, Func<Bullet, bool> hitsSomeone, Stops stops = null)
        {
            var space = GetWorld2D().DirectSpaceState;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                Bullet b = _bullets[i];
                int count = steps?.Invoke(ref b) ?? 1;
                b.Streak = 0;
                _bullets[i] = b;
                while (count-- > 0 && StepOne(i, space, hitsSomeone, stops)) { }
            }
            if (View3D.Current == null) QueueRedraw(); // en 3D no se ve
        }

        /// <summary>Un paso de una bala. False si ya no sigue.</summary>
        private bool StepOne(int i, PhysicsDirectSpaceState2D space, Func<Bullet, bool> hitsSomeone, Stops stops)
        {
            Bullet b = _bullets[i];
            b.From = b.Position;
            b.Position += b.Direction * b.Weapon.StepAt(b.Age);
            b.Age++;

            // Se sueltan al momento: si se acumulan, el motor puede fallar al cerrarse.
            using var ray = PhysicsRayQueryParameters2D.Create(b.From, b.Position, WorldLayer);
            using var wall = space.IntersectRay(ray);
            if (wall.Count > 0) b.Position = (Vector2)wall["position"]; // nadie recibe una bala a través de la pared

            b.Streak += b.From.DistanceTo(b.Position);

            if (stops?.Invoke(ref b) == true)
            {
                _bullets[i] = b;
                return false;
            }
            bool ends = hitsSomeone(b) || b.Age >= b.Life;
            if (wall.Count > 0 && !ends && b.Weapon.Bounces)
            {
                Vector2 normal = (Vector2)wall["normal"];
                b.Direction = normal == Vector2.Zero ? -b.Direction : b.Direction.Bounce(normal);
                b.Position += normal * BounceGap;
                _bullets[i] = b;
                ImpactShown?.Invoke(b.Position, b.Direction, false, false);
                return true;
            }
            // Un paso atrás, para que no estalle dentro de la pared.
            if (b.Weapon.BlastRadius > 0 && (ends || wall.Count > 0)) Burst?.Invoke(b.Position - b.Direction * 8, b.Weapon, b.Shooter);
            if (!ends && wall.Count == 0)
            {
                _bullets[i] = b;
                return true;
            }
            _bullets.RemoveAt(i);
            if (ends) return false;
            ImpactShown?.Invoke(b.Position, b.Direction, false, false);
            WallHit?.Invoke((GodotObject)wall["collider"], b.Weapon, b.Shooter);
            return false;
        }

        private static bool Touches(Bullet b, Vector2 target, float radius, out float distance)
        {
            distance = b.From.DistanceTo(target);
            return Geometry2D.GetClosestPointToSegment(target, b.From, b.Position).DistanceTo(target) <= radius;
        }

        /// <summary>Una bala tal como se enseña en este tick.</summary>
        /// <param name="Step">Lo que ha avanzado en él.</param>
        /// <param name="Fuse">De 0 a 1, lo que lleva de su tiempo: la mecha de una granada.</param>
        public readonly record struct ShownBullet(Vector2 Tail, Vector2 Head, Vector2 Step, Color Color, float Clarity, WeaponData Weapon, float Fuse);

        /// <summary>Las balas que se ven. Las que no, no salen de aquí.</summary>
        public IEnumerable<ShownBullet> ShownBullets()
        {
            foreach (Bullet b in _bullets)
            {
                if (b.StoppedAt > 0 && b.Streak == 0) continue;
                float clarity = Clarity(b.Position);
                if (clarity <= 0) continue;
                Vector2 tail = b.Position - b.Direction * Math.Max(b.Streak, Math.Min(28, b.Weapon.BulletSpeed / 60 * b.Age));
                yield return new ShownBullet(tail, b.Position, b.Direction * b.Streak, TrailOf(b.Shooter).For(b.Weapon, b.ShotTick * 0.083f), clarity, b.Weapon, 1 - (b.Life - b.Age) / (float)b.Weapon.LifetimeTicks);
            }
        }

        public override void _Draw()
        {
            foreach (ShownBullet b in ShownBullets())
            {
                if (b.Weapon.Bounces)
                {
                    // Una granada: parpadea más deprisa según se acaba la mecha.
                    DrawCircle(b.Head, 9, new Color(0.15f, 0.1f, 0.05f, b.Clarity));
                    DrawCircle(b.Head, 7, new Color(b.Fuse * (4 + 8 * b.Fuse) % 1 < 0.5f ? b.Weapon.BulletColor : Ui.Danger, b.Clarity));
                    continue;
                }
                DrawLine(b.Tail, b.Head, new Color(0.15f, 0.1f, 0.05f, b.Clarity), 7);
                DrawLine(b.Tail, b.Head, new Color(b.Color, b.Clarity), 4);
            }
        }
    }
}
