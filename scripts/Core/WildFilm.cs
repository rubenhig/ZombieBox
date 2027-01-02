using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Imágenes de lo más alocado de Zombies en 3D: el muñeco, el lanzagranadas y una cadena de bidones. Juega sin red,
/// para poner a los zombies donde interesa. Lo usa tools/wild3d.sh.
/// </summary>
public class WildFilm
{
    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private Player Me => Session.LocalPlayer;
    private int Tick => Session.Netcode.Tick;
    private ControlState _state = new() { Aim = Vector2.Down };
    private readonly Random _random = new(5);

    public WildFilm(Node host) => _host = host;

    private sealed class Puppet : IControlSource
    {
        public WildFilm Film;
        public ControlState Read(Player player)
        {
            ControlState now = Film._state;
            Film._state.Throw = false; // una sola vez
            return now;
        }
    }

    public async Task Run()
    {
        await Until("empieza la oleada", () => Session?.LocalPlayer != null && Session.GameState.CurrentState == GameState.Playing && Session.GameState.Wave > 0, 60);
        RenderingServer.ViewportSetSize(_host.GetViewport().GetViewportRid(), 1920, 1080);
        RenderingServer.ViewportSetGlobalCanvasTransform(_host.GetViewport().GetViewportRid(), Transform2D.Identity);
        Crosshair.Fixed = new Vector2(-100, -100);
        Me.Input.Controls = new Puppet { Film = this };
        await Frames(20); // que se prepare lo que se dibuja
        Offscreen.Idle = true;

        // El muñeco: en la mano, por el aire, sonando entre zombies, a punto y el estallido.
        Vector2 home = Session.Mode.SpawnPosition(Me);
        float way = Widest(home);
        Stand(home, way);
        Crowd(home + Vector2.FromAngle(way) * 330, 26, 190, _ => EnemyKind.Walker);
        (_state.Holding, _state.Distance) = (2, 300);
        await Seconds(0.6);
        await Shot("muneco-1-apuntar");
        _state.Throw = true;
        await Until("vuela", () => Session.Dolls.Flights.Any(f => f.Progress > 0.45f));
        _state.Holding = 0;
        await Shot("muneco-2-vuelo");
        await Until("cae", () => Session.Dolls.Playing.Any(d => d.Progress > 0.1f));
        await Shot("muneco-3-empieza-la-musica");
        await Until("los atrae", () => Session.Dolls.Playing.Any(d => d.Progress > 0.55f));
        await Shot("muneco-4-los-atrae");
        Cost("el muñeco");
        await Until("a punto", () => Session.Dolls.Playing.Any(d => d.Progress > 0.93f));
        await Shot("muneco-5-a-punto");
        await Until("explota", () => Session.Dolls.All.Count == 0);
        await Ticks(3);
        await Shot("muneco-6-explota");

        // El lanzagranadas.
        Clear();
        await Seconds(1.5);
        Stand(home, way);
        Me.Weapons.Carried = new Loadout(Loadout.Pistol, 8);
        Me.Weapons.Select(8);
        await Seconds(1.5);
        await Shot("granadas-1-en-la-mano");
        // Hacia un lado, para que dé en algo y rebote.
        float Fuse() => Session.Projectiles.ShownBullets().Where(b => b.Weapon.Bounces).Select(b => b.Fuse).DefaultIfEmpty(0).Max();
        _state = new ControlState { Aim = Vector2.FromAngle(way + 0.5f), Fire = true };
        await Until("dispara", () => Fuse() > 0.08f);
        await Shot("granadas-2-sale");
        _state.Fire = false;
        await Until("bota", () => Fuse() > 0.45f);
        await Shot("granadas-3-bota");
        Cost("una granada");
        await Until("a punto", () => Fuse() > 0.88f);
        await Shot("granadas-4-a-punto");
        // Y a un grupo.
        Crowd(home + Vector2.FromAngle(way) * 380, 16, 130, i => i % 5 == 0 ? EnemyKind.Tank : EnemyKind.Walker);
        await Seconds(0.8);
        int blasts = 0;
        Session.Netcode.ExplosionShown += (_, _) => blasts++;
        _state = new ControlState { Aim = Vector2.FromAngle(way), Fire = true };
        await Until("revienta", () => blasts > 0);
        await Ticks(3);
        await Shot("granadas-5-revienta");

        // Una cadena: el primer bidón y lo que viene detrás.
        Clear();
        await Seconds(1.5);
        Vector2 center = Session.Level.Bounds?.GetCenter() ?? home;
        Barrel first = Session.Barrels.All.Where(b => Session.Barrels.All.Count(o => o.Position.DistanceTo(b.Position) < 420) >= 3).MinBy(b => b.Position.DistanceTo(center));
        List<Barrel> near = Session.Barrels.All.OrderBy(b => b.Position.DistanceTo(first.Position)).Take(3).ToList();
        foreach (Barrel b in near) Crowd(b.Position, 9, 130, i => i % 3 == 0 ? EnemyKind.Bomber : EnemyKind.Walker);
        Vector2 middle = near.Aggregate(Vector2.Zero, (sum, b) => sum + b.Position) / near.Count;
        Stand(Away(middle), 0);
        _state = new ControlState { Aim = middle - Me.Position };
        await Seconds(0.4);
        await Shot("cadena-1-antes");
        int from = Tick, last = 0;
        Session.Barrels.Damage(first, Barrel.MaxHealth, Tick, Me.PeerId);
        foreach (int after in new[] { 9, 18, 30, 44, 60, 90 })
        {
            await Until("sigue", () => Tick >= from + after);
            await Shot($"cadena-{++last + 1}");
            if (last == 2) Cost("los bidones encendidos");
        }
        GD.Print($"WILD cadena x{Session.Chains.Longest}");
        await Task.WhenAll(_saving);
        Offscreen.Idle = false;
    }

    /// <summary>Lo que cuesta dibujarlo en cada frame, sin la gráfica: el tiempo y la basura, que debe ser casi nada (ver «Rendimiento» en la guía visual).</summary>
    private static void Cost(string what)
    {
        const int times = 400;
        Wild3D wild = View3D.Current.GetNode<Wild3D>("Wild");
        for (int i = 0; i < 50; i++) wild._Process(0); // que esté compilado
        long garbage = GC.GetAllocatedBytesForCurrentThread();
        ulong start = Time.GetTicksUsec();
        for (int i = 0; i < times; i++) wild._Process(0);
        GD.Print($"WILD con {what}: {(Time.GetTicksUsec() - start) / 1000.0 / times:0.000} ms y {(GC.GetAllocatedBytesForCurrentThread() - garbage) / times} bytes de basura por frame");
    }

    private void Stand(Vector2 at, float way)
    {
        Me.Respawn(at, 60 * 60);
        _state = new ControlState { Aim = Vector2.FromAngle(way) };
    }

    private void Clear()
    {
        foreach (Enemy e in Session.Enemies.All.ToList()) e.QueueFree();
    }

    private void Crowd(Vector2 at, int count, float reach, Func<int, int> kind)
    {
        for (int i = 0, tries = 0; i < count && tries < 400; tries++)
        {
            Vector2 spot = at + Vector2.FromAngle((float)_random.NextDouble() * Mathf.Tau) * reach * Mathf.Sqrt((float)_random.NextDouble());
            if (Session.Level.Visibility.IsInsideWall(spot, 24) || spot.DistanceTo(Me.Position) < 110 || !Session.Level.Visibility.LineOfSight(at, spot) || Session.Barrels.All.Any(b => b.Position.DistanceTo(spot) < 50)) continue;
            Session.SpawnEnemy(spot, kind(i++));
        }
    }

    private float Widest(Vector2 from) => Enumerable.Range(0, 24).Select(i => i * Mathf.Tau / 24).MaxBy(a => Mathf.Min(700, Session.Level.Visibility.FreeDistance(from, Vector2.FromAngle(a) * 1000)));

    /// <summary>Un sitio libre desde el que se ve eso, fuera de su alcance.</summary>
    private Vector2 Away(Vector2 from) => Enumerable.Range(0, 24).Select(i => from + Vector2.FromAngle(i * Mathf.Tau / 24) * 300)
        .Where(p => !Session.Level.Visibility.IsInsideWall(p, 30)).OrderByDescending(p => Session.Level.Visibility.LineOfSight(from, p)).ThenByDescending(p => p.Y).First();

    private async Task Frames(int count) { for (int i = 0; i < count; i++) await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Ticks(int count) { for (int until = Tick + count; Tick < until;) await Frames(1); }
    private async Task Seconds(double time) => await Ticks((int)(time * 60));

    private async Task Until(string what, Func<bool> done, double limit = 15)
    {
        for (double end = Time.GetTicksMsec() / 1000.0 + limit; !done(); await Frames(1))
            if (Time.GetTicksMsec() / 1000.0 > end) throw new Exception($"no se cumple: {what}");
    }

    private readonly List<Task> _saving = new();
    private async Task Shot(string name)
    {
        // Casi parado: dibujar con el procesador tarda más que lo que se quiere fotografiar.
        Engine.TimeScale = 0.01;
        Offscreen.Idle = false;
        await Frames(3);
        Image image = _host.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        Offscreen.Idle = true;
        Engine.TimeScale = 1;
        _saving.Add(Task.Run(() => image.SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"))));
    }
}
