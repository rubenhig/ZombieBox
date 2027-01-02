using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Efectos de lo que ocurre: fogonazos, impactos, muertes, apariciones y nombres. Solo
/// dibuja. Nada de lo que hay aquí puede delatar a quien no se ve: cada efecto comprueba la
/// línea de visión al crearse y, al dibujarse, hacia dónde se mira.
/// </summary>
public partial class EffectsSystem : Node2D
{
    private enum Kind { Muzzle, WallHit, BodyHit, Spawn, Wound, Blast }
    private record struct Effect(Kind Kind, Vector2 Position, float Angle, double Born, float Life, uint Seed);
    private record struct Corpse(Vector2 Position, float Angle, Texture2D Texture, double Born);

    private const float MuzzleDistance = 34, CorpseSeconds = 10;
    private static readonly Color Blood = new("8e1f1c"), Spark = new("ffd76a");

    private readonly List<Effect> _effects = new();
    private readonly List<Corpse> _corpses = new();
    private Node2D _ground;
    private double _now;
    private float _shake;

    public Func<IEnumerable<Player>> Players { get; set; } = Enumerable.Empty<Player>;
    public Func<Player> LocalPlayer { get; set; } = () => null;
    /// <summary>A quién sigue la cámara: uno mismo, salvo al caer.</summary>
    public Func<Player> Viewed { get; set; } = () => null;
    /// <summary>Si las paredes dejan ver un punto, a uno mismo o a un compañero.</summary>
    public Func<Vector2, bool> InSight { get; set; } = _ => true;

    /// <summary>Dónde se dibuja en este frame a quien mira.</summary>
    public Func<Vector2> Eyes { get; set; } = () => default;
    /// <summary>Con qué claridad se ve un punto, según hacia dónde se mira.</summary>
    public Func<Vector2, float> Clarity { get; set; } = _ => 1;

    public override void _Ready()
    {
        // Encima de la niebla y las paredes; lo del suelo, debajo de los personajes.
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _ground = new Node2D { Name = "Ground", ZAsRelative = false, ZIndex = 0, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        _ground.Draw += DrawGround;
        GetParent().GetNode("Level").AddSibling(_ground);
    }

    public void Clear()
    {
        _effects.Clear();
        _corpses.Clear();
    }

    // --- Lo que ocurre ---

    public void Shot(Player shooter, float angle)
    {
        if (!shooter.Visible) return;
        shooter.Visuals.Recoil();
        Add(Kind.Muzzle, shooter.Position + Vector2.FromAngle(angle) * MuzzleDistance, angle, 0.06f);
        if (shooter == LocalPlayer()) _shake = Mathf.Max(_shake, 1.5f);
    }

    public void Impact(Vector2 position, Vector2 direction, bool body) =>
        Add(body ? Kind.BodyHit : Kind.WallHit, position, direction.Angle(), body ? 0.3f : 0.22f);

    /// <summary>Una explosión. Su tamaño real se ve, para aprender hasta dónde llega.</summary>
    public void Blast(Vector2 position, float radius)
    {
        _effects.Add(new Effect(Kind.Blast, position, radius, _now, 0.55f, GD.Randi()));
        if (Viewed() is { } me) _shake = Mathf.Max(_shake, 10 * Mathf.Clamp(1.4f - me.Position.DistanceTo(position) / 700, 0, 1));
    }

    /// <summary>Un golpe de cámara hacia un lado, en píxeles. Vuelve solo en menos de dos décimas.</summary>
    public void Jolt(Vector2 push) => _jolt = push;
    private Vector2 _jolt;

    /// <summary>De dónde viene el disparo que acaba de recibir el jugador local.</summary>
    public void Wounded(float angle) => _effects.Add(new Effect(Kind.Wound, default, angle, _now, 1.2f, 0));

    /// <summary>Vigila la vida de un jugador para mostrar golpes, muertes y apariciones.</summary>
    public void Watch(Player player)
    {
        int last = player.Health;
        player.HealthChanged += health =>
        {
            bool me = player == LocalPlayer();
            if (health < last && me) _shake = Mathf.Max(_shake, 5);
            if (health <= 0 && last > 0 && player.Visuals.WasShown)
                _corpses.Add(new Corpse(player.Position, player.Rotation, CharacterSkins.Get(player.Skin, "stand"), _now));
            // De los rivales, la posición nueva llega después: su aparición se nota por el parpadeo.
            if (health > 0 && last <= 0 && me) Callable.From(() => Add(Kind.Spawn, player.Position, 0, 0.5f)).CallDeferred();
            last = health;
        };
    }

    private void Add(Kind kind, Vector2 position, float angle, float life)
    {
        if (!InSight(position)) return;
        _effects.Add(new Effect(kind, position, angle, _now, life, GD.Randi()));
    }

    // --- Dibujo ---

    public override void _Process(double delta)
    {
        _now += delta;
        _effects.RemoveAll(e => _now - e.Born > e.Life);
        _corpses.RemoveAll(c => _now - c.Born > CorpseSeconds);
        _shake = Mathf.MoveToward(_shake, 0, (float)delta * 35);
        _jolt *= Mathf.Exp(-15 * (float)delta);
        if (Viewed()?.GetNodeOrNull<Camera2D>("Camera") is { } camera)
            camera.Offset = PlayerSettings.Shake ? new Vector2(GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 2 * _shake + _jolt : Vector2.Zero;
        if (View3D.Current != null) return; // en 3D no se ve
        QueueRedraw();
        _ground.QueueRedraw();
    }

    private void DrawGround()
    {
        // Un aro bajo los compañeros, para no confundirlos en mitad de un tiroteo.
        if (Viewed() is { } me)
            foreach (Player mate in Players().Where(p => p.IsAlive && p.Visible && me.IsMate(p)))
                _ground.DrawArc(mate.GlobalPosition, 29, 0, Mathf.Tau, 32, Ui.Mate, 4, true);
        foreach (Corpse c in _corpses)
        {
            float age = (float)(_now - c.Born), alpha = Mathf.Min(1, (CorpseSeconds - age) / 2);
            float spread = Mathf.Min(1, age * 3);
            _ground.DrawCircle(c.Position, 14 + 16 * spread, new Color(Blood, 0.55f * alpha));
            _ground.DrawCircle(c.Position + Vector2.FromAngle(c.Angle) * 18, 10 * spread, new Color(Blood, 0.55f * alpha));
            _ground.DrawSetTransform(c.Position, c.Angle, new Vector2(1.1f, 1.1f));
            _ground.DrawTexture(c.Texture, -c.Texture.GetSize() / 2, new Color(0.45f, 0.4f, 0.4f, alpha));
            _ground.DrawSetTransform(Vector2.Zero);
        }
    }

    public override void _Draw()
    {
        foreach (Effect e in _effects)
        {
            float t = (float)(_now - e.Born) / e.Life, clarity = e.Kind == Kind.Wound ? 1 : Clarity(e.Position);
            if (clarity <= 0) continue;
            switch (e.Kind)
            {
                case Kind.Muzzle:
                    Vector2 forward = Vector2.FromAngle(e.Angle), side = forward.Orthogonal() * (1 + 8 * (1 - t)); // nunca plano: Godot no dibuja un polígono sin área
                    DrawColoredPolygon(new[] { e.Position + side, e.Position + forward * (30 - 14 * t), e.Position - side, e.Position - forward * 8 }, new Color(1, 0.85f, 0.4f, 0.95f * clarity));
                    DrawCircle(e.Position, 7 * (1 - t) + 1, new Color(Colors.White, clarity));
                    break;
                case Kind.WallHit:
                    Burst(e, t, 6, e.Angle + Mathf.Pi, 1.1f, 34, 3, new Color(Spark, clarity));
                    break;
                case Kind.BodyHit:
                    Burst(e, t, 9, e.Angle, 0.9f, 48, 5, new Color(new Color("c8302b"), clarity));
                    break;
                case Kind.Spawn:
                    DrawArc(e.Position, 24 + 50 * t, 0, Mathf.Tau, 40, new Color(Ui.Accent, 1 - t), 5);
                    break;
                case Kind.Blast:
                    // En Angle va el radio.
                    float wave = e.Angle * Mathf.Sqrt(t);
                    DrawCircle(e.Position, wave, new Color(1, 0.55f, 0.15f, 0.45f * (1 - t) * clarity));
                    DrawCircle(e.Position, wave * 0.6f, new Color(1, 0.88f, 0.5f, 0.8f * (1 - t) * clarity));
                    DrawArc(e.Position, wave, 0, Mathf.Tau, 48, new Color(1, 0.8f, 0.4f, (1 - t) * clarity), 6);
                    Burst(e, t, 16, 0, Mathf.Pi, e.Angle, 5, new Color(Spark, clarity));
                    break;
                case Kind.Wound:
                    if (LocalPlayer() is not { IsAlive: true }) break;
                    DrawArc(Eyes(), 62, e.Angle - 0.38f, e.Angle + 0.38f, 16, new Color(Ui.Danger, 1 - t * t), 7, true);
                    break;
            }
        }
        DrawNames();
    }

    /// <summary>Trazos que salen en abanico. La semilla hace que cada uno mantenga su rumbo.</summary>
    private void Burst(Effect e, float t, int count, float angle, float spread, float reach, float width, Color color)
    {
        var rng = new Random((int)e.Seed);
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Vector2.FromAngle(angle + (float)(rng.NextDouble() * 2 - 1) * spread);
            float distance = reach * (0.4f + 0.6f * (float)rng.NextDouble()) * Mathf.Sqrt(t);
            DrawLine(e.Position + direction * distance * 0.6f, e.Position + direction * distance, new Color(color, color.A * (1 - t)), width * (1 - t * 0.6f));
        }
    }

    private void DrawNames()
    {
        Font font = ThemeDB.FallbackFont;
        Player me = LocalPlayer();
        foreach (Player player in Players())
        {
            if (player == me || !player.Visible || !player.IsAlive) continue;
            float clarity = player.Visuals.Clarity;
            if (clarity <= 0) continue;
            Vector2 position = player.GlobalPosition + new Vector2(-100, -36);
            DrawStringOutline(font, position, player.DisplayName, HorizontalAlignment.Center, 200, 17, 6, new Color(0, 0, 0, 0.8f * clarity));
            DrawString(font, position, player.DisplayName, HorizontalAlignment.Center, 200, 17, new Color(me == null || player.Team == 0 ? Ui.Text : me.IsMate(player) ? Ui.Mate : Ui.Rival, clarity));
        }
    }
}
