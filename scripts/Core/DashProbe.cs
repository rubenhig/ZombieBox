using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Cuántas balas te dan al volver a cubierto: uno asoma, aguanta hasta que le dan, reacciona y vuelve tras la pared, con el
/// impulso o, con --no-dash, corriendo. El otro le dispara siempre que lo ve, con puntería perfecta: es el peor caso. Se
/// cuentan aparte las balas que le llegan cuando en su pantalla ya está cubierto. Lo usa tools/peek-measure.sh.
/// </summary>
public class DashProbe
{
    /// <summary>Lo que se aparta de la esquina, lo que tarda en reaccionar y lo más que espera a que le den.</summary>
    private const float Reach = 130;
    private const int ReactionTicks = 15, LongestPeek = 50, RestTicks = 75, AfterTicks = 60;

    private readonly Node _host;
    private SessionSystem Session => _host.GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    public DashProbe(Node host) => _host = host;

    /// <summary>Desde Out lo ve el tirador; desde In, a un salto, no.</summary>
    private readonly record struct Spot(Vector2 Shooter, Vector2 Out, Vector2 In);

    /// <summary>El mismo en todos los procesos: sale solo del mapa.</summary>
    private static Spot Find(Level level)
    {
        VisibilityMap map = level.Visibility;
        Rect2 inside = level.Bounds.Value.Grow(-60);
        bool Clear(Vector2 a, Vector2 b) { for (float t = 0; t <= 1; t += 0.05f) if (!inside.HasPoint(a.Lerp(b, t)) || map.IsInsideWall(a.Lerp(b, t), 24)) return false; return true; }
        for (float y = inside.Position.Y; y < inside.End.Y; y += 32)
            for (float x = inside.Position.X; x < inside.End.X; x += 32)
                for (int way = 0; way < 4; way++)
                    for (int from = 0; from < 16; from++)
                    {
                        Vector2 at = new(x, y), step = Vector2.FromAngle(way * Mathf.Pi / 2), shooter = at + Vector2.FromAngle(from * Mathf.Tau / 16) * 380;
                        if (!Clear(at, at + step * (Reach + 20)) || !Clear(shooter, at)) continue;
                        // A mitad de camino ya no se le ve nada, y antes sí.
                        if (map.CanSee(shooter, at + step * 85, 0, 20) || !map.CanSee(shooter, at + step * 45, 0, 20)) continue;
                        if (!map.CanSee(shooter, at + step * Reach, 0, 20)) return new Spot(shooter, at, at + step * Reach);
                    }
        throw new Exception("no hay una esquina que valga en este mapa");
    }

    private async Task Ready()
    {
        while (Session?.Level == null || Session.GameState.CurrentState != GameState.Playing || Session.Players.Count() < 2) await Frame();
        GameSettings.Current.DashCooldown = 1.5f; // más veces en el mismo rato
    }

    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);

    public async Task Serve()
    {
        await Ready();
        Spot spot = Find(Session.Level);
        Player[] two = Session.Players.OrderBy(p => p.PeerId).ToArray();
        (two[0].Position, two[1].Position) = (spot.In, spot.Shooter);
        GD.Print($"ASOMARSE en {spot}");
        for (int i = 0; i < (LaunchOptions.Seconds + 3) * 60; i++) await Frame();
        GD.Print($"RESULT server {Session.Netcode.Stats}");
    }

    /// <summary>
    /// Sin red, con los mapas de verdad: al salir de una esquina corriendo o de un salto, cuánto tarda en dibujarse alguien
    /// que en la propia pantalla ya debería verse, porque el servidor aún no lo había contado. Y qué parte de los
    /// escondidos sabría un programa tramposo según el margen.
    /// </summary>
    public void CountPops(int delay)
    {
        var random = new Random(11);
        foreach (string id in new[] { "warehouse", "offices", "street", "station" })
        {
            Level level = GD.Load<PackedScene>(MapInfo.Get(id).Path).Instantiate<Level>();
            _host.AddChild(level);
            VisibilityMap map = level.Visibility;
            var sight = new Sight { Walls = map };
            Rect2 inside = level.Bounds.Value.Grow(-40);
            Vector2 Any(Rect2 area) { while (true) { Vector2 at = area.Position + area.Size * new Vector2((float)random.NextDouble(), (float)random.NextDouble()); if (inside.HasPoint(at) && !map.IsInsideWall(at, 21)) return at; } }

            int hidden = 0, known = 0, knownWide = 0;
            string[] kinds = { "corriendo", "impulso", "impulso con margen de 130" };
            var late = new System.Collections.Generic.List<int>[3];
            for (int k = 0; k < 3; k++) late[k] = new();
            for (int n = 0; n < 6000; n++)
            {
                Vector2 from = Any(inside), rival = Any(new Rect2(from - new Vector2(900, 500), new Vector2(1800, 1000)));
                if (sight.IsOpen(0, from, rival, 20)) continue;
                hidden++;
                if (sight.Knows(0, new Eyes(from, 0), rival, 85)) known++;
                if (sight.Knows(0, new Eyes(from, 0), rival, 85, 130)) knownWide++;
                Vector2 way = Vector2.FromAngle((float)random.NextDouble() * Mathf.Tau);
                for (int k = 0; k < 3; k++)
                {
                    // Quieto hasta el tick 0; lo que sigue se para en las paredes.
                    var path = new Vector2[50];
                    var eyes = new Eyes[50];
                    Vector2 at = from;
                    var dash = new Dash();
                    for (int t = 0; t < 50; t++)
                    {
                        var command = new ZombieBox.Netcode.PlayerCommand { Tick = t, Move = way, Dash = k > 0 && t == 0 };
                        Vector2 next = at + dash.Velocity(command, true, way * GameSettings.Current.PlayerSpeed) / 60;
                        if (!map.IsInsideWall(next, 20)) at = next;
                        path[t] = at;
                        eyes[t] = new Eyes(at, 0);
                    }
                    int due = Array.FindIndex(path, p => sight.IsOpen(0, p, rival, 0)); // medio cuerpo fuera
                    if (due < 0 || due > 22) continue;
                    int shown = due;
                    while (shown < 49 && !sight.Knows(0, shown < delay ? new Eyes(from, 0) : eyes[shown - delay], rival, 85, k == 2 ? 130 : VisibilityMap.PeekMargin)) shown++;
                    late[k].Add(shown - due);
                }
            }
            GD.Print($"MEDIDA {id}: de los escondidos en pantalla, el servidor cuenta el {100f * known / hidden:0.0} % con 65 px y contaría el {100f * knownWide / hidden:0.0} % con 130");
            for (int k = 0; k < 3; k++)
                GD.Print($"MEDIDA   {kinds[k]}: asoman {late[k].Count}, tarde el {100f * late[k].Count(l => l > 0) / late[k].Count:0.0} %, y esos, {late[k].Where(l => l > 0).DefaultIfEmpty().Average() * 1000 / 60:0} ms de media y {late[k].Max() * 1000 / 60} como mucho");
            level.Free();
        }
    }

    /// <summary>
    /// Sin red, con los mapas de verdad: de los saltos que con las teclas llevan a donde el rival no te ve, y que
    /// por el centro del cuerpo pasan limpios, cuántos se quedan cortos porque el cuerpo roza algo. Antes y después de rodear esquinas.
    /// </summary>
    public async Task CountCaught()
    {
        float corner = GameSettings.Current.DashCorner, whole = GameSettings.Current.DashDistance;
        foreach (string id in new[] { "warehouse", "offices", "street", "station" })
        {
            // En un mundo aparte: la partida tiene sus propias paredes.
            var world = new SubViewport { World2D = new World2D() };
            _host.AddChild(world);
            Level level = GD.Load<PackedScene>(MapInfo.Get(id).Path).Instantiate<Level>();
            world.AddChild(level);
            var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
            world.AddChild(player);
            for (int i = 0; i < 5; i++) await Frame();

            VisibilityMap map = level.Visibility;
            Rect2 inside = level.Bounds.Value.Grow(-40);
            var random = new Random(7);
            Vector2 Any(Rect2 area) { while (true) { Vector2 at = area.Position + area.Size * new Vector2((float)random.NextDouble(), (float)random.NextDouble()); if (inside.HasPoint(at) && !map.IsInsideWall(at, 21)) return at; } }
            int all = 0, grazes = 0, tick = 0;
            var shortBy = new int[2];
            var stuck = new int[2];
            var seen = new int[2];
            var reached = new double[2];
            float fastest = 0;
            bool entered = false;
            while (all < 2000)
            {
                Vector2 from = Any(inside), rival = Any(new Rect2(from - new Vector2(700, 450), new Vector2(1400, 900)));
                Vector2 way = Vector2.FromAngle(random.Next(8) * Mathf.Pi / 4), to = from + way * whole;
                if (!map.CanSee(rival, from, 0, 20) || map.CanSee(rival, to, 0, 20) || map.FreeDistance(from, way * whole) < whole || !inside.HasPoint(to)) continue;
                if (!map.IsInsideWall(from, 45)) continue; // pegado a algo, que es de donde se salta a cubrirse
                all++;
                for (float t = 0; t <= whole; t += 4) if (map.IsInsideWall(from + way * t, 19)) { grazes++; break; }
                for (int k = 0; k < 2; k++)
                {
                    GameSettings.Current.DashCorner = k == 0 ? 0 : corner;
                    player.Position = from;
                    player.Dash.Clear();
                    tick += 1000;
                    for (int t = 0; t < Dash.Ticks; t++)
                    {
                        Vector2 before = player.Position;
                        player.Controller.Move(new ZombieBox.Netcode.PlayerCommand { Tick = tick + t, Move = way, Dash = t == 0 }.Quantized());
                        fastest = Mathf.Max(fastest, before.DistanceTo(player.Position));
                        entered |= map.IsInsideWall(player.Position, 0);
                    }
                    float went = (player.Position - from).Dot(way);
                    reached[k] += went;
                    if (went < whole * 0.8f) shortBy[k]++;
                    if (went < whole * 0.5f) stuck[k]++;
                    if (map.CanSee(rival, player.Position, 0, 20)) seen[k]++;
                }
                if (all % 20 == 0) await Frame();
            }
            GameSettings.Current.DashCorner = corner;
            for (int k = 0; k < 2; k++)
                GD.Print($"MEDIDA {id} {(k == 0 ? "antes  " : "después")}: de {all} saltos a cubierto saliendo junto a una pared, {grazes} rozan algo; cortos (menos del 80 %) el {100f * shortBy[k] / all:0.0} %, o sea el {100f * shortBy[k] / grazes:0} % de los que rozan; a menos de la mitad, el {100f * stuck[k] / all:0.0} % de todos; acaban a la vista el {100f * seen[k] / all:0.0} %; {reached[k] / all:0} px de media");
            GD.Print($"MEDIDA   lo más que avanza en un tick, {fastest:0.0} px de {Dash.Step:0.0}; dentro de una pared: {(entered ? "SÍ" : "nunca")}");
            world.Free();
        }
    }

    private sealed class Puppet : IControlSource
    {
        public Func<Player, ControlState> Does;
        public ControlState Read(Player player) => Does(player);
    }

    public async Task Play()
    {
        await Ready();
        while (Session.LocalPlayer == null) await Frame();
        Player me = Session.LocalPlayer, rival = Session.Players.First(p => p != me);
        Spot spot = Find(Session.Level);
        bool shoots = me.PeerId > rival.PeerId;
        int tick = 0, began = 0, wounds = 0, before = 0, after = 0, times = 0, covered = -1;
        var late = new System.Collections.Generic.List<int>();
        string phase = "espera";
        Session.Netcode.Wounded += _ =>
        {
            wounds++;
            if (phase != "vuelve") return;
            if (covered < 0) before++;
            else
            {
                after++;
                late.Add(tick - covered);
            }
        };
        void Go(string next) => (phase, began, wounds) = (next, tick, 0);
        ControlState Towards(Player p, Vector2 to, bool dash) => new() { Aim = spot.Shooter - p.Position, Move = p.Position.DistanceTo(to) > 5 ? (to - p.Position).Normalized() : Vector2.Zero, Dash = dash };

        me.Input.Controls = new Puppet
        {
            Does = p =>
            {
                tick++;
                if (!GodotObject.IsInstanceValid(rival)) return default; // ya se ha ido
                if (shoots) return new ControlState { Aim = rival.Position - p.Position + rival.Velocity * p.Position.DistanceTo(rival.Position) / p.Weapons.Current.BulletSpeed, Fire = rival.Visible, Reload = !rival.Visible && p.Weapons.Ammo < 15 };
                int since = tick - began;
                switch (phase)
                {
                    case "espera":
                        if (since > RestTicks + times % 7) Go("asoma");
                        return Towards(p, spot.In, false);
                    case "asoma":
                        if (wounds > 0 || since > LongestPeek) Go("reacciona");
                        return Towards(p, spot.Out, false);
                    case "reacciona":
                        if (since < ReactionTicks) return Towards(p, spot.Out, false);
                        Go("vuelve");
                        covered = -1;
                        times++;
                        return Towards(p, spot.In, !LaunchOptions.NoDash);
                    default:
                        if (covered < 0 && !Session.Level.Visibility.CanSee(spot.Shooter, p.Position, 0, 20)) covered = tick;
                        if (since > AfterTicks) Go("espera");
                        return Towards(p, spot.In, false);
                }
            },
        };
        for (int i = 0; i < LaunchOptions.Seconds * 60; i++) await Frame();
        if (!shoots) GD.Print($"ASOMARSE {(LaunchOptions.NoDash ? "corriendo" : "impulso")} {times} {before} {after} {string.Join(" ", late)}");
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
    }
}
