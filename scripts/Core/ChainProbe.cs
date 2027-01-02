using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

/// <summary>Pruebas de lo más alocado de Zombies. Las usa tools/chain.sh.</summary>
public partial class IntegrationProbe
{
    /// <summary>40 enemigos, la mitad explosivos, junto a los bidones: mide los ticks mientras revientan. Luego, un muñeco entre otros 40.</summary>
    private async Task ChainsAndDoll()
    {
        const int crowd = 40;
        await Until("empieza la primera oleada", () => Session != null && State == GameState.Playing && Session.GameState.Wave > 0);
        // Que nadie dispare: si un bot revienta antes a un explosivo, la cadena es suya.
        foreach (Player p in Session.Players) p.Input.Controls = new Idle();
        Vector2 middle = Session.Barrels.All.OrderBy(b => b.Position.DistanceTo(Session.Level.PlayerSpawns[2])).First().Position;
        var killers = new SortedDictionary<string, int>();
        void Crowd(Vector2 at, Func<int, int> kind)
        {
            foreach (Enemy e in Session.Enemies.All.ToList()) e.QueueFree();
            var spots = new List<Vector2>();
            for (int ring = 1; spots.Count < crowd; ring++)
                for (int i = 0; i < ring * 6 && spots.Count < crowd; i++)
                    if (at + Vector2.FromAngle(i * Mathf.Tau / (ring * 6)) * ring * 48 is var p && !Session.Level.Visibility.IsInsideWall(p, 24) && Session.Level.Visibility.LineOfSight(at, p)) spots.Add(p);
            killers.Clear();
            var before = Session.Enemies.All.ToHashSet();
            for (int i = 0; i < crowd; i++) Session.SpawnEnemy(spots[i], kind(i));
            foreach (Enemy e in Session.Enemies.All.Where(e => !before.Contains(e)))
                e.Died += (_, damage) => { string by = $"{damage.Attacker?.DisplayName ?? "nadie"} con {damage.Weapon?.Id ?? "nada"}"; killers[by] = killers.GetValueOrDefault(by) + 1; };
        }
        // El tiempo de CPU de cada tick entero, enemigos incluidos: así no cuenta lo que hagan otros programas.
        // Y por qué tarda el que tarda: lo que .NET compila o limpia en él no es trabajo del juego.
        var ticks = new List<(double Ms, double Compiling, int Cleanups, long Garbage, int Blasts)>();
        (double Ms, double Compiling, int Cleanups, long Garbage) start = default;
        int blasts = 0;
        Session.Netcode.ExplosionShown += (_, _) => blasts++;
        (double Ms, double Compiling, int Cleanups, long Garbage) Now() =>
            (CpuMs(), System.Runtime.JitInfo.GetCompilationTime(currentThread: true).TotalMilliseconds, GC.CollectionCount(0), GC.GetAllocatedBytesForCurrentThread());
        AddChild(new TickMark { Mark = () => { blasts = 0; start = Now(); }, ProcessPhysicsPriority = -10000 });
        AddChild(new TickMark { Mark = () => { var now = Now(); ticks.Add((now.Ms - start.Ms, now.Compiling - start.Compiling, now.Cleanups - start.Cleanups, now.Garbage - start.Garbage, blasts)); }, ProcessPhysicsPriority = 10000 });
        string Measured(bool limit)
        {
            if (limit) Check("ningún tick pasa de lo que dura, sin contar lo que .NET compila la primera vez", ticks.Max(t => t.Ms - t.Compiling) < 1000.0 / Engine.PhysicsTicksPerSecond);
            var sorted = ticks.OrderByDescending(t => t.Ms).ToList();
            ticks.Clear();
            return $"media {sorted.Average(t => t.Ms):0.00}, peores {string.Join(", ", sorted.Take(4).Select(t => $"{t.Ms:0.0} ms (compilar {t.Compiling:0.0}, limpiezas {t.Cleanups}, basura {t.Garbage / 1024} KB, explosiones {t.Blasts})"))}";
        }

        // Dos veces: en la primera, .NET aún está compilando lo que no se había usado: uno o dos ticks de unos 25 ms, una vez por proceso.
        for (int round = 1; round <= 2; round++)
        {
            Session.Barrels.Restore();
            foreach (Player p in Session.Players) p.Respawn(Session.Mode.SpawnPosition(p), 60 * 60);
            Crowd(middle, i => i % 2 == 0 ? EnemyKind.Bomber : EnemyKind.Tank);
            await Seconds(0.3);
            ticks.Clear();
            await Seconds(0.3);
            string quiet = Measured(false);
            int before = Me.Points;
            Session.Barrels.Damage(Session.Barrels.All.First(b => b.Position == middle), Barrel.MaxHealth, Session.Netcode.Tick, Me.PeerId);
            await Seconds(3);
            GD.Print($"CADENA x{Session.Chains.Longest}, puntos {Me.Points - before}. Ticks antes: {quiet}. Con la cadena: {Measured(round == 2)}");
            Check("la cadena es larga", Session.Chains.Longest >= 10);
            Check("da puntos a quien la empezó", Me.Points - before >= ChainReactions.Bonus(10));
        }

        foreach (Player p in Session.Players) p.Respawn(Session.Mode.SpawnPosition(p), 60 * 60);
        Vector2 at = Session.Mode.SpawnPosition(Me);
        Crowd(at, _ => EnemyKind.Walker);
        await Seconds(0.2);
        ticks.Clear();
        Doll doll = Session.Dolls.Throw(Me, Session.Level, Mathf.Pi / 2, 200, Session.Netcode.Tick, Session.Netcode.Tick);
        await Until("el muñeco está a punto de explotar", () => Session.Netcode.Tick >= doll.EndTick - 20, 15);
        int around = Session.Enemies.All.Count(e => e.Position.DistanceTo(doll.Position) < Doll.Radius), alive = Session.Enemies.All.Count();
        await Until("explota", () => Session.Dolls.All.Count == 0);
        await Seconds(0.3);
        GD.Print($"MUÑECO con {around} de {alive} alrededor, quedan {Session.Enemies.All.Count()}; los han matado {string.Join(", ", killers.Select(k => $"{k.Key} {k.Value}"))}; oleada {Session.GameState.Wave}, ticks: {Measured(true)}");
        Check("quedan zombies a los que atraer", alive >= 10);
        Check("los atrae", around * 2 >= alive);
        Check("se los lleva por delante", Session.Enemies.All.Count() < alive);

        await GrenadesAgree();
    }

    /// <summary>Una granada que rebota y otra igual que se descubre a medio camino, como la ve quien llega tarde: acaban en el mismo sitio.</summary>
    private async Task GrenadesAgree()
    {
        foreach (Enemy e in Session.Enemies.All.ToList()) e.QueueFree();
        var bullets = Session.GetNode<ZombieBox.Netcode.ProjectileSystem>("World/Projectiles");
        WeaponData weapon = Me.Weapons.Weapons.Single(w => w.Bounces);
        bullets.Clear();
        var bursts = new List<Vector2>();
        bullets.Burst += (at, _, _) => bursts.Add(at);
        int walls = 0;
        bullets.ImpactShown += (_, _, body, _) => walls += body ? 0 : 1;
        Vector2 from = Session.Level.PlayerSpawns[0] + new Vector2(-250, 0);
        bullets.Fire(Me.PeerId, Session.Netcode.Tick, from, Mathf.Pi + 0.4f, weapon, rewind: 0);
        await Until("la granada rebota", () => walls > 0);
        var seen = bullets.Grenades.Single();
        bullets.Add(new(0, Me.PeerId, Session.Netcode.Tick, 0, seen.Position, seen.Direction.Angle(), weapon, Mathf.RoundToInt(seen.Fuse * weapon.LifetimeTicks), weapon.LifetimeTicks, 0));
        await Until("revientan las dos", () => bursts.Count >= 2);
        GD.Print($"GRANADA rebota {walls} veces y revienta en {bursts[0]} y {bursts[1]}");
        Check("revientan en el mismo sitio", bursts[0].DistanceTo(bursts[1]) < 2);
    }

    private sealed class Idle : IControlSource { public ControlState Read(Player player) => default; }

    private partial class TickMark : Node
    {
        public Action Mark { get; init; }
        public override void _PhysicsProcess(double delta) => Mark();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Timespec { public long Seconds, Nanoseconds; }
    [DllImport("libc", EntryPoint = "clock_gettime")]
    private static extern int ClockGetTime(int clock, out Timespec time);

    /// <summary>Lo que lleva gastado este hilo.</summary>
    private static double CpuMs()
    {
        const int threadCpu = 3; // CLOCK_THREAD_CPUTIME_ID, solo en Linux
        ClockGetTime(threadCpu, out Timespec t);
        return t.Seconds * 1000.0 + t.Nanoseconds / 1e6;
    }
}
