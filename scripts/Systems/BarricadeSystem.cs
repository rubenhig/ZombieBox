using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una barricada o un bidón. Existe para todos entre los mismos dos ticks, aunque el aviso llegue antes o después.</summary>
public class Barricade
{
    public int Id, ReadyTick, GoneTick = int.MaxValue, Health;
    public Item Kind = Item.Barricade;
    /// <summary>Servidor: quién la rompió.</summary>
    public int BrokenBy;
    public int MaxHealth => MaxHealthOf(Kind);
    public static int MaxHealthOf(Item kind) => kind == Item.Barrel ? 40 : 150;
    public Rect2 Rect;
    public StaticBody2D Body;
    /// <summary>Servidor: quién sabe que existe.</summary>
    public readonly HashSet<int> KnownBy = new();

    public bool Broken => GoneTick != int.MaxValue;
    public bool IsUp(int tick) => tick >= ReadyTick && tick < GoneTick;

    /// <summary>Puntos por los que se la puede ver, justo por fuera.</summary>
    public IEnumerable<Vector2> Outline()
    {
        Rect2 r = Rect.Grow(3);
        Vector2 c = r.GetCenter();
        foreach (float x in new[] { r.Position.X, c.X, r.End.X })
            foreach (float y in new[] { r.Position.Y, c.Y, r.End.Y })
                if (x != c.X || y != c.Y) yield return new Vector2(x, y);
    }
}

/// <summary>
/// Barricadas de la partida. El servidor las crea y rompe; todos las levantan y retiran en el
/// tick anunciado, para que nadie choque con algo que otro aún no tiene.
/// </summary>
public partial class BarricadeSystem : Node2D
{
    /// <summary>Lo que se tarda en montarla. Da tiempo a que el aviso llegue antes de que sea sólida.</summary>
    public const int BuildTicks = 42;
    /// <summary>Lo que aguanta en pie al romperse, por el mismo motivo.</summary>
    public const int CrumbleTicks = 15;
    private const int MaxAtOnce = 32;
    private static readonly Color Wood = new("8a5a2b"), Plank = new("b98246"), Nail = new("3b2a1a");

    private readonly Dictionary<int, Barricade> _all = new();
    private string _applied = "";
    private int _nextId;
    private Level _level;

    public IEnumerable<Barricade> All => _all.Values;
    public int Placed { get; private set; }
    public int Barrels { get; private set; }
    public int Destroyed { get; private set; }
    /// <summary>Cliente: tick que se está viendo y silueta de la que se va a colocar.</summary>
    public Func<int> CurrentTick { get; set; } = () => 0;
    public Func<(Rect2 Rect, bool Fits)?> Preview { get; set; } = () => null;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 1;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public void Configure(Level level)
    {
        Clear();
        _level = level;
    }

    public void Clear() => Remove(_ => true);

    private void Remove(Func<Barricade, bool> which)
    {
        foreach (Barricade b in _all.Values.Where(which).ToList())
        {
            b.Body.QueueFree();
            b.Body.CollisionLayer = 0;
            _all.Remove(b.Id);
        }
        if (_all.Count == 0 && _level != null) _level.Visibility.Extra = _level.Visibility.Low = Array.Empty<Rect2>();
        _applied = "";
    }

    /// <summary>Deja en pie solo las que lo están en ese tick, para moverse y para ver.</summary>
    public void SetTick(int tick)
    {
        if (_all.Count == 0) return;
        string up = string.Join(",", _all.Values.Where(b => b.IsUp(tick)).Select(b => b.Id));
        if (up == _applied) return;
        _applied = up;
        foreach (Barricade b in _all.Values) b.Body.CollisionLayer = b.IsUp(tick) ? 1u : 0;
        Rect2[] Up(Item kind) => _all.Values.Where(b => b.Kind == kind && b.IsUp(tick)).Select(b => b.Rect).ToArray();
        _level.Visibility.Extra = Up(Item.Barricade);
        _level.Visibility.Low = Up(Item.Barrel);
    }

    /// <summary>Dónde quedaría la que coloque este jugador y si cabe, contando las que se están montando.</summary>
    public (Rect2 Rect, bool Fits) Plan(Player player, IEnumerable<Player> others, Item item)
    {
        Rect2 rect = BarricadeRules.Place(player.Position, player.Rotation, item);
        if (_level?.Bounds is not { } bounds || _all.Count >= MaxAtOnce) return (rect, false);
        List<Rect2> obstacles = _level.Visibility.Walls.Concat(_all.Values.Where(b => !b.Broken).Select(b => b.Rect)).ToList();
        List<Vector2> bodies = others.Where(p => p.IsAlive).Select(p => p.Position).ToList();
        rect = BarricadeRules.Slide(rect, bounds, obstacles, bodies);
        return (rect, BarricadeRules.Fits(rect, bounds, obstacles, bodies));
    }

    /// <summary>Añade una nueva o actualiza una conocida. Devuelve la que queda.</summary>
    public Barricade Set(int id, Rect2 rect, int readyTick, int goneTick, int health, Item kind = Item.Barricade)
    {
        if (!_all.TryGetValue(id, out Barricade b))
        {
            var body = new StaticBody2D { CollisionLayer = 0, CollisionMask = 0, Position = rect.GetCenter() };
            body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
            AddChild(body);
            _all[id] = b = new Barricade { Id = id, Rect = rect, Body = body, Kind = kind };
        }
        (b.ReadyTick, b.GoneTick, b.Health) = (readyTick, goneTick, health);
        _applied = "";
        return b;
    }

    // --- Servidor ---

    public Barricade Build(Rect2 rect, int tick, Item kind)
    {
        Placed++;
        if (kind == Item.Barrel) Barrels++;
        return Set(++_nextId, rect, tick + BuildTicks, int.MaxValue, Barricade.MaxHealthOf(kind), kind);
    }

    /// <summary>Devuelve la barricada dañada, o null si eso no era una o ya estaba rota.</summary>
    public Barricade Damage(GodotObject collider, int amount, int tick, int attacker) =>
        Damage(_all.Values.FirstOrDefault(x => x.Body == collider), amount, tick, attacker);

    public Barricade Damage(Barricade b, int amount, int tick, int attacker)
    {
        if (b == null || b.Broken) return null;
        b.Health = Math.Max(0, b.Health - amount);
        if (b.Health == 0)
        {
            b.GoneTick = tick + CrumbleTicks;
            b.BrokenBy = attacker;
            Destroyed++;
        }
        return b;
    }

    /// <summary>Olvida las que ya no están ni para el cliente más retrasado.</summary>
    public void Forget(int tick) => Prune(b => b.Broken && tick > b.GoneTick + 120);
    /// <summary>Cliente: olvida las de rondas anteriores.</summary>
    public void ForgetBefore(int tick) => Prune(b => b.ReadyTick - BuildTicks < tick);

    private void Prune(Func<Barricade, bool> which)
    {
        if (_all.Values.Any(which)) Remove(which);
    }

    // --- Dibujo ---

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        int tick = CurrentTick();
        foreach (Barricade b in _all.Values.Where(b => tick < b.GoneTick))
        {
            float built = Mathf.Clamp(1 - (b.ReadyTick - tick) / (float)BuildTicks, 0, 1);
            float alpha = b.Broken ? Mathf.Clamp((b.GoneTick - tick) / (float)CrumbleTicks, 0, 1) : tick < b.ReadyTick ? 0.45f : 1;
            float damage = 1 - b.Health / (float)b.MaxHealth;
            if (b.Kind == Item.Barrel) Drum(b.Rect.GetCenter(), built, damage, b.Broken ? 1 : alpha, b.Broken && tick / 3 % 2 == 0);
            else Planks(b.Rect, built, damage, alpha);
        }
        if (Preview() is { } preview)
        {
            Color color = preview.Fits ? Ui.Good : Ui.Danger;
            DrawRect(preview.Rect, new Color(color, 0.35f));
            DrawRect(preview.Rect, color, false, 3);
        }
    }

    /// <summary>Bidón visto desde arriba. Parpadea justo antes de explotar.</summary>
    private void Drum(Vector2 center, float built, float damage, float alpha, bool flash)
    {
        float radius = BarricadeRules.BarrelSize / 2 * (0.6f + 0.4f * built);
        Color red = flash ? Colors.White : new Color("c4392f").Darkened(damage * 0.4f);
        DrawCircle(center + new Vector2(2, 4), radius, new Color(0, 0, 0, 0.3f * alpha));
        DrawCircle(center, radius, new Color(red.Darkened(0.35f), alpha));
        DrawCircle(center, radius - 4, new Color(red, alpha));
        DrawArc(center, radius - 9, 0, Mathf.Tau, 28, new Color(red.Darkened(0.3f), alpha), 2.5f);
        // Un triángulo de aviso.
        Vector2 Corner(float turn, float size) => center + Vector2.Up.Rotated(turn * Mathf.Tau) * size;
        DrawColoredPolygon(new[] { Corner(0, 10), Corner(1 / 3f, 10), Corner(2 / 3f, 10) }, new Color(Ui.Accent, alpha));
    }

    /// <summary>Tablones que aparecen de un extremo al otro y se oscurecen y agrietan al recibir tiros.</summary>
    private void Planks(Rect2 rect, float built, float damage, float alpha)
    {
        bool vertical = rect.Size.Y > rect.Size.X;
        Vector2 along = vertical ? Vector2.Down : Vector2.Right, across = vertical ? Vector2.Right : Vector2.Down;
        const int count = 4;
        float size = BarricadeRules.Length / count;
        for (int i = 0; i < Mathf.CeilToInt(count * built); i++)
        {
            Vector2 at = rect.Position + along * size * i;
            Vector2 extent = along * (size - 2) + across * BarricadeRules.Thickness;
            DrawRect(new Rect2(at, extent), new Color(Wood.Darkened(damage * 0.5f), alpha));
            DrawRect(new Rect2(at + across * 4 + along * 2, extent - across * 8 - along * 4), new Color(Plank.Darkened(damage * 0.55f), alpha));
            DrawCircle(at + along * (size / 2 - 1) + across * BarricadeRules.Thickness / 2, 2.5f, new Color(Nail, alpha));
            // Una grieta por tablón, según cuánto daño lleva.
            if (damage > (i * 3 % count) / (float)count)
                DrawLine(at + along * size * 0.25f, at + along * size * 0.7f + across * BarricadeRules.Thickness, new Color(Nail, alpha), 2.5f);
        }
    }
}
