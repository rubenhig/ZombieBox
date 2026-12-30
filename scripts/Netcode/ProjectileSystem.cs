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
        private const int StatsSettleTicks = 150;

        private struct Bullet
        {
            public int Shooter, ShotTick, Pellet, Age, Rewind;
            public WeaponData Weapon;
            public Vector2 From, Position, Direction;
            /// <summary>Servidor: quién sabe ya que existe esta bala.</summary>
            public HashSet<int> KnownBy;
        }

        /// <summary>Servidor: una bala ha dado a alguien. SeenAt es dónde lo veía quien disparó.</summary>
        public event Action<HitEvent> Hit;
        public readonly record struct HitEvent(int Shooter, int ShotTick, int Pellet, Vector2 Position, Node2D Target, WeaponData Weapon, IReadOnlyCollection<int> KnownBy, Vector2 From, Vector2 SeenAt);
        /// <summary>Cualquiera: una bala ha llegado a algo en esta pantalla. Para efectos.</summary>
        public event Action<Vector2, Vector2, bool, bool> ImpactShown;
        /// <summary>Servidor: una bala ha chocado con una pared o barricada.</summary>
        public event Action<GodotObject, WeaponData, int> WallHit;
        /// <summary>Cliente: alguien dispara: quién, ángulo, arma y si se ha visto salir la bala. No se avisa de las que ya venían volando.</summary>
        public event Action<int, float, WeaponData, bool> ShotShown;
        /// <summary>Una bala que se descubre más tarde que esto salió de alguien que no se veía.</summary>
        private const int FreshShotTicks = 8;

        /// <summary>Lo fija el modo de juego: si una bala de alguien puede dar a otro.</summary>
        public Func<int, Player, bool> CanHit { get; set; } = (_, _) => true;

        private readonly int _maxRewind = LaunchOptions.MaxRewind ?? MaxRewindTicks;
        private readonly List<Bullet> _bullets = new();
        private readonly Dictionary<int, RemoteHistory> _playerHistory = new();
        private readonly EnemyTracks _enemyTracks = new();
        // Cliente: disparos propios por tick, si se vio el impacto y si el servidor lo confirmó.
        private readonly Dictionary<(int Tick, int Pellet), (bool Seen, bool Confirmed)> _ownShots = new();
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

        public void Fire(int shooter, int tick, Vector2 position, float angle, WeaponData weapon, int rewind, bool own = false, int age = 0, int pellet = 0)
        {
            _bullets.Add(new Bullet
            {
                Shooter = shooter, ShotTick = tick, Pellet = pellet, Age = age, KnownBy = new HashSet<int> { shooter }, Weapon = weapon, Rewind = Math.Clamp(rewind, 0, _maxRewind),
                From = position, Position = position, Direction = Vector2.FromAngle(angle),
            });
            if (own) _ownShots[(tick, pellet)] = (false, false);
            if (age <= FreshShotTicks && pellet == 0) ShotShown?.Invoke(shooter, angle, weapon, age == 0);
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
        public IEnumerable<(Vector2 Position, float Radius)> RivalsAt(int peer, int viewTick, int now)
        {
            Player me = _players.GetNodeOrNull<Player>(peer.ToString());
            int tick = Math.Clamp(viewTick, now - MaxTouchRewindTicks, now - 1);
            foreach (Player p in _players.GetChildren().OfType<Player>().OrderBy(p => p.PeerId))
                if (p.PeerId != peer && p.Standing && (MatesBlock || me?.IsMate(p) != true) && !p.IsQueuedForDeletion() && Get(_playerHistory, p.PeerId).SampleExact(tick, out Vector2 position))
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
            Advance(bullet =>
            {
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
                Hit?.Invoke(new HitEvent(bullet.Shooter, bullet.ShotTick, bullet.Pellet, bullet.Position, best, bullet.Weapon, bullet.KnownBy, bullet.From, seenAt));
                return true;
            });
        }

        /// <summary>
        /// Avisa de cada bala a un jugador cuando la tiene a la vista, no antes: su origen
        /// delataría a quien dispara escondido.
        /// </summary>
        public void Reveal(int peer, Func<Vector2, bool> sees, Action<int, int, int, Vector2, float, WeaponData, int> send)
        {
            foreach (Bullet b in _bullets)
            {
                if (b.KnownBy.Contains(peer) || !sees(b.Position)) continue;
                b.KnownBy.Add(peer);
                send(b.Shooter, b.ShotTick, b.Pellet, b.Position, b.Direction.Angle(), b.Weapon, b.Age);
            }
        }

        /// <summary>Balas recién disparadas que este jugador no ve. Tras llamar a Reveal.</summary>
        public IEnumerable<(Vector2 Position, WeaponData Weapon)> UnseenShots(int peer) =>
            _bullets.Where(b => b.Age == 0 && b.Pellet == 0 && !b.KnownBy.Contains(peer)).Select(b => (b.Position, b.Weapon));

        // ------------------------------------------------------------ Cliente

        /// <summary>Cliente: con qué claridad se ve un punto, contando paredes. Las balas que no se ven no se dibujan.</summary>
        public Func<Vector2, float> Clarity { get; set; } = _ => 1;

        /// <summary>
        /// Las balas propias desaparecen al tocar a un rival en pantalla. Las ajenas, cuando
        /// el servidor dice que han dado: no se adivina si una bala te alcanza.
        /// </summary>
        public void ClientStep(int me)
        {
            Advance(bullet =>
            {
                if (bullet.Shooter != me) return false;
                bool hit =
                    _players.GetChildren().OfType<Player>().Any(p => p.PeerId != me && p.Visible && CanHit(me, p) && Touches(bullet, p.Position, PlayerRadius, out _)) ||
                    _enemies.GetChildren().OfType<Enemy>().Any(e => e.Visible && Touches(bullet, e.Position, e.Radius, out _));
                if (!hit) return false;
                if (_ownShots.TryGetValue((bullet.ShotTick, bullet.Pellet), out var shot)) _ownShots[(bullet.ShotTick, bullet.Pellet)] = (true, shot.Confirmed);
                ImpactShown?.Invoke(bullet.Position, bullet.Direction, true, true);
                return true;
            });
        }

        public void ConfirmHit(int shooter, int shotTick, int pellet, Vector2 position, int me)
        {
            if (shooter == me && _ownShots.TryGetValue((shotTick, pellet), out var shot)) _ownShots[(shotTick, pellet)] = (shot.Seen, true);
            Vector2 direction = _bullets.Find(b => b.Shooter == shooter && b.ShotTick == shotTick && b.Pellet == pellet).Direction;
            int removed = _bullets.RemoveAll(b => b.Shooter == shooter && b.ShotTick == shotTick && b.Pellet == pellet);
            if (shooter != me || removed > 0) ImpactShown?.Invoke(position, direction, true, shooter == me);
        }

        public void ResetStats() => _ownShots.Clear();

        /// <summary>Impactos vistos, cuántos confirmó el servidor y cuántos dio sin verse en pantalla.</summary>
        public (int Shots, int Seen, int Confirmed, int Unseen) HitStats(int currentTick)
        {
            var old = _ownShots.Where(s => s.Key.Tick < currentTick - StatsSettleTicks).Select(s => s.Value).ToList();
            return (old.Count, old.Count(s => s.Seen), old.Count(s => s.Seen && s.Confirmed), old.Count(s => !s.Seen && s.Confirmed));
        }

        // ------------------------------------------------------------ Común

        private void Advance(Func<Bullet, bool> hitsSomeone)
        {
            var space = GetWorld2D().DirectSpaceState;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                Bullet b = _bullets[i];
                b.From = b.Position;
                b.Position += b.Direction * b.Weapon.BulletSpeed / Engine.PhysicsTicksPerSecond;
                b.Age++;

                var wall = space.IntersectRay(PhysicsRayQueryParameters2D.Create(b.From, b.Position, WorldLayer));
                if (wall.Count > 0) b.Position = (Vector2)wall["position"]; // nadie recibe una bala a través de la pared

                bool ends = hitsSomeone(b) || b.Age >= b.Weapon.LifetimeTicks;
                // Un paso atrás, para que no estalle dentro de la pared.
                if (b.Weapon.BlastRadius > 0 && (ends || wall.Count > 0)) Burst?.Invoke(b.Position - b.Direction * 8, b.Weapon, b.Shooter);
                if (ends) _bullets.RemoveAt(i);
                else if (wall.Count > 0)
                {
                    _bullets.RemoveAt(i);
                    ImpactShown?.Invoke(b.Position, b.Direction, false, false);
                    WallHit?.Invoke((GodotObject)wall["collider"], b.Weapon, b.Shooter);
                }
                else _bullets[i] = b;
            }
            QueueRedraw();
        }

        private static bool Touches(Bullet b, Vector2 target, float radius, out float distance)
        {
            distance = b.From.DistanceTo(target);
            return Geometry2D.GetClosestPointToSegment(target, b.From, b.Position).DistanceTo(target) <= radius;
        }

        public override void _Draw()
        {
            foreach (Bullet b in _bullets)
            {
                float clarity = Clarity(b.Position);
                if (clarity <= 0) continue;
                Vector2 tail = b.Position - b.Direction * Math.Min(28, b.Weapon.BulletSpeed / 60 * b.Age);
                DrawLine(tail, b.Position, new Color(0.15f, 0.1f, 0.05f, clarity), 7);
                DrawLine(tail, b.Position, new Color(TrailOf(b.Shooter).For(b.Weapon, b.ShotTick * 0.083f), clarity), 4);
            }
        }
    }
}
