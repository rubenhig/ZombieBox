using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un bidón del mapa. Cubre de las balas, pero deja ver, y revienta si le disparan.</summary>
public class Barrel
{
    public const float Size = 48;
    public const int MaxHealth = 40;

    public int Id, Health = MaxHealth;
    /// <summary>Tick en que deja de estar. El mismo para todos, aunque el aviso llegue antes o después.</summary>
    public int GoneTick = int.MaxValue;
    /// <summary>Tick en que vuelve a estar, si lo han repuesto a media partida.</summary>
    public int BackTick;
    /// <summary>Servidor: lo han repuesto y nadie lo ha vuelto a tocar.</summary>
    public bool Renewed;
    /// <summary>Servidor: ya estaba gastado al empezar la oleada y toca reponerlo.</summary>
    public bool Due;
    /// <summary>Servidor: quién lo rompió.</summary>
    public int BrokenBy;
    public Vector2 Position;
    public StaticBody2D Body;
    /// <summary>Servidor: quién sabe cómo está. Que existe lo sabe todo el mundo: es parte del mapa.</summary>
    public readonly HashSet<int> KnownBy = new();

    public Rect2 Rect => new Rect2(Position, Vector2.Zero).Grow(Size / 2);
    public bool Broken => GoneTick != int.MaxValue;
    public bool IsUp(int tick) => tick >= BackTick && tick < GoneTick;
}

/// <summary>
/// Bidones de la partida. Salen del mapa y vuelven en cada ronda. El servidor los rompe; todos los
/// retiran en el tick anunciado, para que nadie choque con algo que otro ya no tiene.
/// </summary>
public partial class BarrelSystem : Node2D
{
    /// <summary>Lo que aguanta en pie antes de reventar. Da tiempo a que el aviso llegue antes.</summary>
    public const int FuseTicks = 15;
    /// <summary>Entre dos que revientan a la vez, para que se vea cada uno. Solo donde las explosiones se encadenan.</summary>
    private const int GapTicks = 5;
    public bool TakeTurns { get; set; }

    private Barrel[] _all = Array.Empty<Barrel>();
    private int _applied = -1;
    private Level _level;

    public IReadOnlyList<Barrel> All => _all;
    /// <summary>Cliente: tick que se está viendo.</summary>
    public Func<int> CurrentTick { get; set; } = () => 0;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer - 1; // debajo de la niebla y sobre el humo: se sabe siempre dónde están
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public void Configure(Level level)
    {
        foreach (Barrel b in _all) b.Body.QueueFree();
        _level = level;
        _all = level.Barrels.Select((at, i) => new Barrel { Id = i, Position = at, Body = new StaticBody2D { CollisionMask = 0, Position = at } }).ToArray();
        foreach (Barrel b in _all)
        {
            b.Body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = b.Rect.Size } });
            AddChild(b.Body);
        }
        _applied = -1;
        SetTick(0);
    }

    /// <summary>Todos enteros y en su sitio, para empezar otra ronda o partida.</summary>
    public void Restore()
    {
        foreach (Barrel b in _all) (b.Health, b.GoneTick, b.BackTick, b.Renewed, b.Due) = (Barrel.MaxHealth, int.MaxValue, 0, false, false);
    }

    /// <summary>Deja en pie solo los que lo están en ese tick, para moverse.</summary>
    public void SetTick(int tick)
    {
        int up = 0;
        foreach (Barrel b in _all) if (b.IsUp(tick)) up |= 1 << b.Id;
        if (up == _applied || _level == null) return;
        _applied = up;
        foreach (Barrel b in _all) b.Body.CollisionLayer = (up & 1 << b.Id) != 0 ? 1u : 0;
        _level.Visibility.Low = _all.Where(b => (up & 1 << b.Id) != 0).Select(b => b.Rect).ToArray();
    }

    /// <summary>Cliente: cómo está uno según el servidor.</summary>
    public void Set(int id, int health, int goneTick, int backTick)
    {
        if (id < _all.Length) (_all[id].Health, _all[id].GoneTick, _all[id].BackTick) = (health, goneTick, backTick);
    }

    // Se guarda: cargarlo en cada uso puede tirar el juego cuando el recolector lo libera.
    private readonly WeaponData _blast = Blast.Barrel;
    /// <summary>A menos de esto no conviene romper uno: su alcance y lo que se anda mientras revienta.</summary>
    public float SafeDistance => _blast.BlastRadius + 60;

    /// <summary>Si un disparo desde ahí daría en un bidón que alcanzaría a quien dispara.</summary>
    public bool WouldBackfire(Vector2 from, Vector2 aim)
    {
        Vector2 to = from + aim.Normalized() * SafeDistance;
        return _all.Any(b => !b.Broken && b.Position.DistanceTo(from) < SafeDistance && Geometry2D.GetClosestPointToSegment(b.Position, from, to).DistanceTo(b.Position) < Barrel.Size * 0.75f);
    }

    // --- Servidor ---

    /// <summary>Daño a lo que haya parado una bala, si era un bidón.</summary>
    public void Damage(GodotObject collider, int amount, int tick, int attacker) => Damage(Array.Find(_all, b => b.Body == collider), amount, tick, attacker);

    public void Damage(Barrel b, int amount, int tick, int attacker)
    {
        if (b == null || b.Broken) return;
        b.Health = Math.Max(0, b.Health - amount);
        b.KnownBy.Clear();
        b.Renewed = false;
        if (b.Health > 0) return;
        b.Due = false;
        b.GoneTick = tick + FuseTicks;
        while (TakeTurns && Array.Exists(_all, o => o != b && o.Broken && Math.Abs(o.GoneTick - b.GoneTick) < GapTicks)) b.GoneTick += GapTicks;
        b.BrokenBy = attacker;
    }

    /// <summary>
    /// Apunta los que hay que reponer: los gastados ahora. Los que revienten después esperan a la siguiente vez; si
    /// no, una cadena los encontraría otra vez enteros a su paso y no acabaría nunca.
    /// </summary>
    public void RenewSpent()
    {
        foreach (Barrel b in _all) b.Due = b.Health < Barrel.MaxHealth;
    }

    /// <summary>Repone los apuntados cuyo sitio esté libre, avisando antes de que estorben. Los demás, cuando se pueda.</summary>
    public void Renew(int tick, Func<Vector2, bool> isFree)
    {
        foreach (Barrel b in _all)
        {
            if (!b.Due || tick <= b.GoneTick && b.Broken || !isFree(b.Position)) continue;
            b.Due = false;
            // Uno solo dañado no llega a quitarse.
            (b.BackTick, b.Health, b.GoneTick, b.Renewed) = (b.Broken ? tick + 2 * FuseTicks : b.BackTick, Barrel.MaxHealth, int.MaxValue, true);
            b.KnownBy.Clear();
        }
    }

    // --- Dibujo ---

    public override void _Process(double delta) { if (View3D.Current == null) QueueRedraw(); } // en 3D no se ve

    public override void _Draw()
    {
        int tick = CurrentTick();
        foreach (Barrel b in _all.Where(b => b.IsUp(tick))) Drum(b.Position, 1 - b.Health / (float)Barrel.MaxHealth, b.Broken && tick / 3 % 2 == 0);
    }

    /// <summary>Visto desde arriba. Parpadea justo antes de explotar.</summary>
    private void Drum(Vector2 center, float damage, bool flash)
    {
        const float radius = Barrel.Size / 2;
        Color red = flash ? Colors.White : new Color("c4392f").Darkened(damage * 0.4f);
        DrawCircle(center + new Vector2(2, 4), radius, new Color(0, 0, 0, 0.3f));
        DrawCircle(center, radius, red.Darkened(0.35f));
        DrawCircle(center, radius - 4, red);
        DrawArc(center, radius - 9, 0, Mathf.Tau, 28, red.Darkened(0.3f), 2.5f);
        // Un triángulo de aviso.
        Vector2 Corner(float turn, float size) => center + Vector2.Up.Rotated(turn * Mathf.Tau) * size;
        DrawColoredPolygon(new[] { Corner(0, 10), Corner(1 / 3f, 10), Corner(2 / 3f, 10) }, Ui.Accent);
    }
}
