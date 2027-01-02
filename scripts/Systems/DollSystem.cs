using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un muñeco con música, desde que se lanza hasta que explota.</summary>
public class Doll
{
    /// <summary>Lo que dura la música.</summary>
    public const int SongTicks = 300;
    /// <summary>Hasta dónde revienta. El mismo que en doll.tres.</summary>
    public const float Radius = 160;
    /// <summary>A cuántas casillas de camino lo siguen: lo que hay tras una pared no lo oye.</summary>
    public const float LureCells = 9;

    public int Id, Owner, StartTick, LandTick;
    public Vector2 From, Position;
    public int EndTick => LandTick + SongTicks;
    /// <summary>Servidor: el camino hasta él.</summary>
    public FlowField Field;
    /// <summary>Cliente: ya ha sonado al caer.</summary>
    public bool HasLanded;
}

/// <summary>Un muñeco en el suelo, para dibujarlo.</summary>
/// <param name="Progress">De 0, al caer, a 1, al explotar.</param>
public readonly record struct DollView(Vector2 Position, float Progress, int Id);

/// <summary>
/// Muñecos de Zombies. El servidor los crea y los explota; todos los jugadores son del mismo bando, así que
/// se cuentan a todos al lanzarlos.
/// </summary>
public partial class DollSystem : Node2D
{
    public Func<float> ViewTick { get; set; } = () => 0;
    /// <summary>En esta pantalla sale uno por el aire, o cae y empieza la música.</summary>
    public event Action<Doll> Launched, Landed;

    public int Thrown { get; private set; }
    private readonly List<Doll> _all = new(), _foreseen = new();
    private int _nextId;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer - 1;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public IReadOnlyList<Doll> All => _all;

    /// <summary>Lo que hay que dibujar en este instante: los que vuelan y los que suenan. Cada lista vale hasta volver a pedirla.</summary>
    public List<FlightView> Flights
    {
        get
        {
            _flights.Clear();
            float tick = ViewTick();
            foreach (List<Doll> some in _both)
                foreach (Doll d in some)
                {
                    if (tick < d.StartTick || tick >= d.LandTick) continue;
                    float t = (tick - d.StartTick) / Math.Max(1, d.LandTick - d.StartTick);
                    _flights.Add(new FlightView(d.From, d.Position, d.From.Lerp(d.Position, t), t));
                }
            return _flights;
        }
    }
    public List<DollView> Playing
    {
        get
        {
            _playing.Clear();
            float tick = ViewTick();
            foreach (Doll d in _all) if (tick >= d.LandTick && tick < d.EndTick) _playing.Add(new DollView(d.Position, (tick - d.LandTick) / Doll.SongTicks, d.Id));
            return _playing;
        }
    }
    private readonly List<FlightView> _flights = new();
    private readonly List<DollView> _playing = new();
    private readonly List<Doll>[] _both;
    public DollSystem() => _both = new[] { _all, _foreseen };

    public void Clear()
    {
        _all.Clear();
        _foreseen.Clear();
    }

    // --- Servidor ---

    public Doll Throw(Player player, Level level, float aim, float distance, int tick, int viewTick)
    {
        Thrown++;
        var doll = new Doll
        {
            Id = ++_nextId & 0xffff, Owner = player.PeerId, From = player.Position.Round(), StartTick = Math.Clamp(viewTick, tick - ZombieBox.Netcode.ProjectileSystem.MaxRewindTicks, tick),
            Position = GadgetRules.Landing(level.Visibility, player.Position, aim, distance), LandTick = tick + GadgetRules.FlightTicks,
            Field = level.Bounds is { } bounds ? PathTo(level.Visibility, bounds, GadgetRules.Landing(level.Visibility, player.Position, aim, distance)) : null,
        };
        _all.Add(doll);
        Launched?.Invoke(doll);
        return doll;
    }

    private static FlowField PathTo(VisibilityMap map, Rect2 bounds, Vector2 at)
    {
        var field = new FlowField(map, bounds);
        field.Update(new[] { at });
        // Ha caído sobre un bidón: vale llegar a su lado.
        if (!float.IsFinite(field.Distance(at))) field.Update(new[] { Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down }.Select(side => at + side * TextLevel.Cell));
        return field;
    }

    /// <summary>El muñeco que oye alguien desde ahí y por dónde se va, o null.</summary>
    public (Vector2 At, Vector2 Way)? Lure(Vector2 from, int tick)
    {
        Doll best = null;
        float least = Doll.LureCells;
        foreach (Doll d in _all)
        {
            if (tick < d.LandTick) continue;
            float cells = d.Field?.Distance(from) ?? from.DistanceTo(d.Position) / TextLevel.Cell;
            if (cells <= least) (best, least) = (d, cells);
        }
        return best == null ? null : (best.Position, best.Field?.Direction(from) ?? (best.Position - from).Normalized());
    }

    /// <summary>Los que acaban de terminar su canción. Ya no están.</summary>
    public List<Doll> TakeEnded(int tick)
    {
        List<Doll> ended = _all.Where(d => tick >= d.EndTick).ToList();
        _all.RemoveAll(ended.Contains);
        return ended;
    }

    // --- Cliente ---

    public void Add(Doll doll, bool mine)
    {
        int known = mine ? _foreseen.RemoveAll(d => d.LandTick == doll.LandTick) : 0;
        _all.Add(doll);
        if (known == 0 && ViewTick() < doll.LandTick) Launched?.Invoke(doll);
    }

    /// <summary>Enseña ya el que acaba de lanzar, sin esperar al servidor.</summary>
    public void Foresee(Vector2 from, Vector2 to, int tick, int viewTick)
    {
        var doll = new Doll { From = from, StartTick = viewTick, Position = to, LandTick = tick + GadgetRules.FlightTicks };
        _foreseen.Add(doll);
        Launched?.Invoke(doll);
    }

    public override void _Process(double delta)
    {
        if (View3D.Current == null) QueueRedraw(); // en 3D no se ve
        if (_all.Count + _foreseen.Count > 0) Pass(ViewTick());
    }

    private void Pass(float tick)
    {
        _foreseen.RemoveAll(d => tick >= d.LandTick);
        if (!NetworkUtils.IsServer()) _all.RemoveAll(d => tick >= d.EndTick);
        foreach (Doll d in _all)
        {
            if (d.HasLanded || tick < d.LandTick) continue;
            d.HasLanded = true;
            Landed?.Invoke(d);
        }
    }

    public override void _Draw()
    {
        foreach (FlightView f in Flights) Body(f.Position - new Vector2(0, 30 * f.Height), f.Progress * 12);
        foreach (DollView d in Playing)
        {
            // El círculo se cierra con la canción: dice cuánto queda y hasta dónde revienta.
            DrawArc(d.Position, Doll.Radius, 0, Mathf.Tau, 64, new Color(Ui.Danger, 0.35f), 2);
            DrawArc(d.Position, Doll.Radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * (1 - d.Progress), 64, new Color(Ui.Danger, 0.9f), 4);
            Body(d.Position, 0.35f * Mathf.Sin(d.Progress * Doll.SongTicks / 5));
        }
    }

    private void Body(Vector2 at, float turn)
    {
        DrawSetTransform(at, turn);
        DrawRect(new Rect2(-9, -2, 18, 18), new Color("b8862f"));
        DrawCircle(new Vector2(0, -9), 10, new Color("f0c27a"));
        DrawCircle(new Vector2(-4, -10), 2, Colors.Black);
        DrawCircle(new Vector2(4, -10), 2, Colors.Black);
        DrawSetTransform(Vector2.Zero);
    }
}
