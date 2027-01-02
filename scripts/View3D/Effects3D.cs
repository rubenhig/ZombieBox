using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Balas, fogonazos, chispas, sangre y explosiones en 3D. Sigue las mismas normas que
/// EffectsSystem: cada efecto comprueba al crearse que su sitio se ve y, al dibujarse, con qué claridad.
/// </summary>
public partial class Effects3D : Node3D
{
    private const float MuzzleDistance = 34, StainSeconds = 10; // como los cuerpos en 2D
    private const int MaxBits = 500, MaxStains = 90, MaxFlashes = 6;
    private static readonly Color Fire = new("ffb347"), Hot = new("fff0c0"), Blood = new("c4262a"), Dust = new("8f8a86"), Brass = new("e0b050"), Scorch = new("15110f");

    private enum Shape { Spark, Chunk, Puff }
    /// <summary>Un suceso: todos sus trozos se ven o no según dónde ocurrió.</summary>
    private class Source { public Vector2 At; public float Clarity; public bool Hidden; }
    /// <summary>Un trozo que vuela. En píxeles, con Y hacia arriba.</summary>
    private struct Bit
    {
        public Shape Shape;
        public Vector3 At, Speed;
        public float Age, Life, Size, Gravity, Spin;
        public Color Color;
        public Source From;
    }
    private record struct Flare(Vector3 At, float Angle, float Size, float Age, float Life, Source From, bool Ring, Color Color);
    private record struct Stain(Vector2 At, float Angle, float Size, float Age, float Seed, Color Color);
    private class Flash { public OmniLight3D Light; public float Left, Life, Energy; public Source From; }

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private readonly List<Bit> _bits = new();
    private readonly List<Flare> _flares = new();
    private readonly List<Stain> _stains = new();
    private readonly List<Flash> _flashes = new();
    private readonly HashSet<Source> _sources = new();
    private readonly Random _random = new();
    private Batch3D[] _batches;
    private Batch3D _streaks, _dots, _rings, _chunks, _puffs, _splats;

    public override void _Ready()
    {
        ProcessPriority = 12; // los fogonazos salen de donde ya están las armas
        Batch3D Batch(Mesh mesh, string shader, int shape, int capacity)
        {
            ShaderMaterial material = View.Material(shader);
            if (shape >= 0) material.SetShaderParameter("shape", shape);
            if (shader is "glow" or "puff") material.RenderPriority = 2; // por encima del humo: si no se debe ver, ya no se dibuja
            var batch = new Batch3D(mesh, material, capacity);
            AddChild(batch);
            return batch;
        }
        var sheet = new PlaneMesh { Size = Vector2.One };
        _splats = Batch(sheet, "stain", 0, MaxStains);
        _chunks = Batch(new BoxMesh { Size = Vector3.One }, "prop", -1, MaxBits);
        _puffs = Batch(sheet, "puff", -1, MaxBits);
        _streaks = Batch(sheet, "glow", 0, MaxBits);
        _dots = Batch(sheet, "glow", 1, MaxBits);
        _rings = Batch(sheet, "glow", 2, 16);
        _batches = new[] { _streaks, _dots, _rings, _chunks, _puffs, _splats };
        for (int i = 0; i < MaxFlashes; i++)
        {
            var light = new OmniLight3D { Visible = false, ShadowEnabled = false, OmniAttenuation = 1.4f };
            AddChild(light);
            _flashes.Add(new Flash { Light = light });
        }

        Session.Projectiles.ShotShown += (id, angle, weapon, _) => { if (Session.FindPlayer(id) is { } p) Shot(p, angle, weapon); };
        Session.Projectiles.ImpactShown += (at, way, body, _) => Impact(at, way.Angle(), body);
        Session.Netcode.ExplosionShown += Blast;
        Session.GameState.StateChanged += state => { if ((GameState)state == GameState.Playing) Clear(); };
        Session.GameState.RoundStarted += Clear;
    }

    private void Clear()
    {
        _bits.Clear();
        _flares.Clear();
        _stains.Clear();
    }

    private float Chance(float from, float to) => from + (float)_random.NextDouble() * (to - from);

    private float ClarityAt(Vector2 at) => Session.Effects.Clarity(at) * View.InFrame(at);

    // --- Lo que ocurre ---

    private Source Happens(Vector2 at)
    {
        var source = new Source { At = at, Clarity = ClarityAt(at) };
        _sources.Add(source);
        return source;
    }

    private void Shot(Player shooter, float angle, WeaponData weapon)
    {
        if (!shooter.Visible) return;
        Vector2 at = shooter.Position + Vector2.FromAngle(angle) * MuzzleDistance;
        if (!Session.Effects.InSight(at)) return;
        Source from = Happens(at);
        Vector3 muzzle = View.Actors.MuzzleOf(shooter) is { } m ? m * Space3D.PixelsPerUnit : new Vector3(at.X, Space3D.GunHeight, at.Y);
        Vector3 way = Space3D.Direction(angle), side = Space3D.Direction(angle + Mathf.Pi / 2);
        Fly(Shape.Chunk, muzzle - way * 18, side * Chance(50, 100) + Vector3.Up * Chance(110, 170) - way * 20, 3.2f, 0.8f, 620, Brass, from);
        for (int i = 0; i < 2; i++) Fly(Shape.Puff, muzzle, way * Chance(20, 70) + Vector3.Up * Chance(10, 30), Chance(9, 16), Chance(0.25f, 0.5f), -20, new Color(Dust, 0.3f), from);
        if (weapon.Silent)
        {
            // Solo humo y un destello mínimo, sin luz en el suelo.
            _flares.Add(new Flare(muzzle, angle, 20, 0, 0.05f, from, false, weapon.BulletColor));
            return;
        }
        if (weapon.Bounces)
        {
            // Un taponazo: mucho humo y poco fuego.
            for (int i = 0; i < 7; i++) Fly(Shape.Puff, muzzle, (way + side * Chance(-0.5f, 0.5f)) * Chance(30, 150) + Vector3.Up * Chance(5, 40), Chance(10, 20), Chance(0.3f, 0.65f), -20, new Color(Dust, 0.45f), from);
            _flares.Add(new Flare(muzzle, angle, 40, 0, 0.06f, from, false, weapon.BulletColor));
            Light(muzzle, Fire, 2.5f, 130, 0.07f, from);
            return;
        }
        float size = weapon.Pellets > 1 || weapon.Damage >= 70 || weapon.FiringSpeedShare < 1 ? 1.5f : 1; // la pesada, también
        _flares.Add(new Flare(muzzle, angle, 58 * size, 0, 0.07f, from, false, Fire));
        Light(muzzle, Fire, 5.5f * size, 230 * size, 0.08f, from);
        for (int i = 0; i < 4 * size; i++)
            Fly(Shape.Spark, muzzle, (way + side * Chance(-0.35f, 0.35f) + Vector3.Up * Chance(-0.1f, 0.4f)) * Chance(200, 520), 3, Chance(0.06f, 0.16f), 200, Fire, from);
    }

    /// <summary>Uno de cada, bajo el suelo: no se ven, pero así ya están listos (ver Warmup).</summary>
    public void Warm(Vector2 at, bool lit)
    {
        var from = new Source { At = at, Clarity = 1, Hidden = true };
        var place = new Vector3(at.X, -40, at.Y);
        foreach (Shape shape in new[] { Shape.Spark, Shape.Chunk, Shape.Puff }) Fly(shape, place, Vector3.Right, 4, 0.05f, 0, Fire, from);
        _flares.Add(new Flare(place, 0, 20, 0, 0.05f, from, false, Fire));
        _flares.Add(new Flare(place, 0, 20, 0, 0.05f, from, true, Fire));
        if (lit) Light(place, Fire, 0.001f, 160, 0.05f, from); // el suelo cambia de sombreador con la primera luz
    }

    private void Impact(Vector2 at, float angle, bool body)
    {
        if (!Session.Effects.InSight(at)) return;
        Source from = Happens(at);
        var place = new Vector3(at.X, Space3D.GunHeight, at.Y);
        Vector3 Spray(float turn, float spread, float up) => Space3D.Direction(turn + Chance(-spread, spread)) + Vector3.Up * Chance(0, up);
        if (body)
        {
            for (int i = 0; i < 10; i++) Fly(Shape.Chunk, place, Spray(angle, 0.8f, 0.9f) * Chance(50, 230), Chance(2.5f, 6), Chance(0.35f, 0.7f), 560, Blood.Lightened(Chance(0, 0.15f)), from);
            _flares.Add(new Flare(place, angle, 34, 0, 0.08f, from, false, new Color("ff5a3a")));
            if (Marks(from)) Splat(at + Vector2.FromAngle(angle) * Chance(14, 40), Chance(16, 30), new Color(Blood.Darkened(0.2f), 0.85f));
            return;
        }
        for (int i = 0; i < 8; i++) Fly(Shape.Spark, place, Spray(angle + Mathf.Pi, 1.1f, 1) * Chance(120, 380), 3, Chance(0.1f, 0.28f), 500, Fire, from);
        for (int i = 0; i < 4; i++) Fly(Shape.Chunk, place, Spray(angle + Mathf.Pi, 1, 1) * Chance(50, 130), Chance(2, 4.5f), Chance(0.3f, 0.6f), 520, Dust, from);
        for (int i = 0; i < 2; i++) Fly(Shape.Puff, place, Spray(angle + Mathf.Pi, 0.7f, 0.6f) * 30, Chance(10, 18), Chance(0.3f, 0.55f), -15, new Color(Dust, 0.4f), from);
        _flares.Add(new Flare(place, angle + Mathf.Pi, 26, 0, 0.06f, from, false, Hot));
        Light(place - Space3D.Direction(angle) * 12, Fire, 1.6f, 90, 0.07f, from);
    }

    /// <summary>El aro crece hasta donde llega de verdad, para aprender su alcance.</summary>
    private void Blast(Vector2 at, float radius)
    {
        Source from = Happens(at);
        var place = new Vector3(at.X, 22, at.Y);
        Light(place + Vector3.Up * 30, Fire, 14, radius * 3, 0.45f, from);
        _flares.Add(new Flare(new Vector3(at.X, 6, at.Y), 0, radius, 0, 0.45f, from, true, Fire));
        _flares.Add(new Flare(place, 0, radius * 1.5f, 0, 0.3f, from, false, Hot));
        for (int i = 0; i < 26; i++)
        {
            Vector3 way = Space3D.Direction(Chance(0, Mathf.Tau));
            Fly(Shape.Spark, place, way * Chance(150, 620) + Vector3.Up * Chance(60, 380), 4, Chance(0.25f, 0.6f), 620, Fire, from);
            if (i % 2 == 0) Fly(Shape.Chunk, place, way * Chance(60, 320) + Vector3.Up * Chance(120, 380), Chance(3, 8), Chance(0.5f, 0.9f), 640, Scorch.Lightened(0.15f), from);
            if (i % 2 == 0) Fly(Shape.Puff, place + way * Chance(0, radius * 0.4f), way * Chance(20, 90) + Vector3.Up * Chance(20, 70), Chance(26, 52), Chance(0.6f, 1.3f), -20, new Color(new Color("4a423e"), 0.6f), from);
        }
        if (Marks(from)) Splat(at, radius * 0.75f, new Color(Scorch, 0.8f));
    }

    /// <summary>Chispas y, si son muchas, algún trozo: una cámara que falla o que se rompe.</summary>
    public void Crackle(Vector2 at, float height, int sparks, int pieces)
    {
        Source from = Happens(at);
        var place = new Vector3(at.X, height, at.Y);
        for (int i = 0; i < sparks; i++) Fly(Shape.Spark, place, Space3D.Direction(Chance(0, Mathf.Tau)) * Chance(40, 210) + Vector3.Up * Chance(30, 200), 2.6f, Chance(0.1f, 0.3f), 520, Fire, from);
        for (int i = 0; i < pieces; i++) Fly(Shape.Chunk, place, Space3D.Direction(Chance(0, Mathf.Tau)) * Chance(40, 190) + Vector3.Up * Chance(80, 240), Chance(3, 6), Chance(0.4f, 0.8f), 620, Scorch.Lightened(0.25f), from);
    }

    /// <summary>El polvo que levanta un impulso, hacia atrás.</summary>
    public void Kick(Vector2 at, float way, int puffs)
    {
        Source from = Happens(at);
        var place = new Vector3(at.X, 8, at.Y);
        for (int i = 0; i < puffs; i++)
            Fly(Shape.Puff, place + Space3D.Direction(Chance(0, Mathf.Tau)) * Chance(0, 14), -Space3D.Direction(way + Chance(-0.7f, 0.7f)) * Chance(20, 110) + Vector3.Up * Chance(8, 40), Chance(9, 17), Chance(0.25f, 0.5f), -10, new Color(Dust.Lightened(0.25f), 0.45f), from);
    }

    /// <summary>Una mecha encendida: un par de chispas que saltan y algo de humo.</summary>
    public void Fizz(Vector2 at, float height)
    {
        Source from = Happens(at);
        var place = new Vector3(at.X, height, at.Y);
        for (int i = 0; i < 2; i++) Fly(Shape.Spark, place, new Vector3(Chance(-90, 90), Chance(90, 240), Chance(-90, 90)), 2.6f, Chance(0.12f, 0.3f), 520, Fire, from);
        Fly(Shape.Puff, place, new Vector3(Chance(-8, 8), Chance(14, 34), Chance(-8, 8)), Chance(5, 8), Chance(0.25f, 0.45f), -20, new Color(Dust, 0.4f), from);
    }

    /// <summary>
    /// Si deja mancha en el suelo. Entre jugadores no: en 2D un golpe se borra al momento, y una
    /// mancha diría por dónde anda un rival. Tampoco si no se estaba mirando.
    /// </summary>
    private bool Marks(Source from) => Session.Mode is ZombiesMode && from.Clarity > 0.1f;

    /// <summary>Lo que brilla se suma a lo que hay debajo: a media luz se vería más que en 2D.</summary>
    private static float Shine(float clarity) => clarity * clarity;

    /// <summary>Lo que salta de quien cae, hacia donde sale empujado: cuanto más fuerte, más y más lejos.</summary>
    public void Gush(Vector2 at, Vector2 push)
    {
        Source from = Happens(at);
        var place = new Vector3(at.X, Space3D.GunHeight, at.Y);
        float angle = push.Angle(), strong = Mathf.Clamp(push.Length() / 60, 0.5f, 2);
        for (int i = 0; i < 9 + 7 * strong; i++)
            Fly(Shape.Chunk, place, (Space3D.Direction(angle + Chance(-0.55f, 0.55f)) + Vector3.Up * Chance(0.1f, 0.9f)) * Chance(90, 190 + 110 * strong), Chance(3, 7.5f), Chance(0.4f, 0.8f), 620, Blood.Lightened(Chance(0, 0.18f)), from);
        for (int i = 0; i < 4; i++) Fly(Shape.Puff, place, Space3D.Direction(angle + Chance(-0.5f, 0.5f)) * Chance(30, 110), Chance(12, 22), Chance(0.2f, 0.4f), -10, new Color(Blood.Darkened(0.1f), 0.4f), from);
    }

    /// <summary>El charco bajo quien cae.</summary>
    public void Pool(Vector2 at, float angle)
    {
        Splat(at, 44, new Color(Blood.Darkened(0.25f), 0.9f));
        Splat(at - Vector2.FromAngle(angle) * 26, 26, new Color(Blood.Darkened(0.15f), 0.85f));
    }

    private void Splat(Vector2 at, float size, Color color)
    {
        if (_stains.Count == MaxStains) _stains.RemoveAt(0);
        _stains.Add(new Stain(at, Chance(0, Mathf.Tau), size, 0, Chance(0, 1), color));
    }

    private void Fly(Shape shape, Vector3 at, Vector3 speed, float size, float life, float gravity, Color color, Source from)
    {
        if (_bits.Count < MaxBits) _bits.Add(new Bit { Shape = shape, At = at, Speed = speed, Size = size, Life = life, Gravity = gravity, Color = color, From = from, Spin = Chance(-9, 9) });
    }

    private void Light(Vector3 at, Color color, float energy, float range, float life, Source from)
    {
        // Si están todas ocupadas, la que menos le quede.
        Flash flash = _flashes[0];
        foreach (Flash f in _flashes) if (f.Left < flash.Left) flash = f;
        (flash.Left, flash.Life, flash.Energy, flash.From) = (life, life, energy, from);
        (flash.Light.Position, flash.Light.LightColor, flash.Light.OmniRange) = ((at + Vector3.Up * 14) / Space3D.PixelsPerUnit, color, range / Space3D.PixelsPerUnit);
    }

    // --- Dibujo ---

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _sources.Clear();
        foreach (Bit b in _bits) _sources.Add(b.From);
        foreach (Flare f in _flares) _sources.Add(f.From);
        foreach (Flash f in _flashes) if (f.Left > 0) _sources.Add(f.From);
        foreach (Source s in _sources) if (!s.Hidden) s.Clarity = ClarityAt(s.At);

        foreach (Batch3D batch in _batches) batch.Begin();
        DrawBullets();
        DrawBits(dt);
        DrawFlares(dt);
        DrawStains(dt);
        foreach (Batch3D batch in _batches) batch.End();
        foreach (Flash f in _flashes)
        {
            f.Left -= dt;
            f.Light.Visible = f.Left > 0 && f.From.Clarity > 0.02f;
            if (f.Light.Visible) f.Light.LightEnergy = 0.5f * f.Energy * Shine(f.From.Clarity) * (f.Left + dt) / f.Life;
        }
    }

    /// <summary>Las granadas de este frame: no son un trazo, las dibuja Wild3D.</summary>
    public List<ZombieBox.Netcode.ProjectileSystem.ShownBullet> Grenades { get; } = new();

    private void DrawBullets()
    {
        // Entre dos ticks, como los personajes, para que no vayan a saltos.
        float behind = 1 - (float)Engine.GetPhysicsInterpolationFraction();
        Grenades.Clear();
        foreach (var b in Session.Projectiles.ShownBullets())
        {
            if (b.Weapon.Bounces)
            {
                Grenades.Add(b);
                continue;
            }
            Vector2 head = b.Head - b.Step * behind, way = b.Head - b.Tail;
            float clarity = Shine(b.Clarity * View.InFrame(head));
            if (clarity <= 0 || way.IsZeroApprox()) continue;
            float angle = way.Angle(), length = way.Length() * 2.1f + 8, wide = b.Weapon.Damage >= 70 || b.Weapon.BlastRadius > 0 ? 1.5f : 1;
            Vector2 middle = head - way.Normalized() * length / 2;
            _streaks.Add(Space3D.Flat(angle, new Vector3(length, 1, 15 * wide)), Space3D.At(middle, Space3D.GunHeight), new Color(b.Color, clarity));
            _streaks.Add(Space3D.Flat(angle, new Vector3(length * 0.7f, 1, 7 * wide)), Space3D.At(head - way.Normalized() * length * 0.35f, Space3D.GunHeight + 0.5f), new Color(Colors.White, clarity));
            // Un reflejo en el suelo, justo debajo: se lee a qué altura va.
            _dots.Add(Space3D.Flat(angle, new Vector3(64, 1, 40)), Space3D.At(head, 2), new Color(b.Color, 0.16f * clarity));
        }
    }

    private void DrawBits(float delta)
    {
        Basis facing = View.Camera.GlobalBasis;
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            Bit b = _bits[i];
            b.Age += delta;
            if (b.Age >= b.Life)
            {
                _bits[i] = _bits[^1];
                _bits.RemoveAt(_bits.Count - 1);
                continue;
            }
            b.Speed.Y -= b.Gravity * delta;
            b.At += b.Speed * delta;
            if (b.At.Y < b.Size / 2 && b.Gravity > 0)
            {
                b.At.Y = b.Size / 2;
                b.Speed = new Vector3(b.Speed.X * 0.5f, -b.Speed.Y * 0.3f, b.Speed.Z * 0.5f);
            }
            _bits[i] = b;
            float left = 1 - b.Age / b.Life, clarity = b.From.Clarity;
            if (clarity <= 0.02f) continue;
            Vector3 at = b.At / Space3D.PixelsPerUnit;
            switch (b.Shape)
            {
                case Shape.Spark:
                    Vector3 way = b.Speed.Normalized(), across = way.Cross(facing.Z).Normalized();
                    float length = Mathf.Min(b.Speed.Length() * 0.05f, 26) + 4;
                    _streaks.Add(new Basis(way * length / Space3D.PixelsPerUnit, facing.Z, across * b.Size / Space3D.PixelsPerUnit), at, new Color(b.Color.Lerp(Hot, left * 0.6f), left * Shine(clarity)));
                    break;
                case Shape.Chunk:
                    var turn = new Basis(new Vector3(0.6f, 0.64f, 0.48f).Normalized(), b.Spin * b.Age + b.Spin);
                    _chunks.Add(turn.Scaled(Vector3.One * b.Size * Mathf.Min(1, left * 3) * (clarity > 0.5f ? 1 : clarity) / Space3D.PixelsPerUnit), at, b.Color);
                    break;
                case Shape.Puff:
                    float size = b.Size * (1 + 1.4f * (1 - left)) * 2 / Space3D.PixelsPerUnit;
                    _puffs.Add(new Basis(facing.X * size, facing.Z * size, -facing.Y * size), at, new Color(b.Color, b.Color.A * left * clarity));
                    break;
            }
        }
    }

    private void DrawFlares(float delta)
    {
        Basis facing = View.Camera.GlobalBasis;
        for (int i = _flares.Count - 1; i >= 0; i--)
        {
            Flare f = _flares[i];
            f.Age += delta;
            _flares[i] = f;
            float t = f.Age / f.Life;
            if (t >= 1) { _flares.RemoveAt(i); continue; }
            float clarity = Shine(f.From.Clarity);
            Vector3 at = f.At / Space3D.PixelsPerUnit;
            if (f.Ring)
            {
                _rings.Add(Space3D.Flat(0, Vector3.One * f.Size * 2.1f * Mathf.Sqrt(t)), at, new Color(f.Color, (1 - t) * clarity));
                continue;
            }
            float size = f.Size * (1 - t * 0.4f) / Space3D.PixelsPerUnit;
            _dots.Add(new Basis(facing.X * size * 1.5f, facing.Z, -facing.Y * size * 1.5f), at, new Color(f.Color, (1 - t) * clarity));
            _dots.Add(new Basis(facing.X * size * 0.6f, facing.Z, -facing.Y * size * 0.6f), at, new Color(Hot, (1 - t) * clarity));
            if (f.Life > 0.1f) continue;
            // Lenguas hacia delante y a los lados.
            foreach (var (turn, share) in new[] { (0f, 1.1f), (0.6f, 0.55f), (-0.6f, 0.55f) })
            {
                Vector3 way = Space3D.Direction(f.Angle + turn);
                _streaks.Add(Space3D.Flat(f.Angle + turn + Mathf.Pi, new Vector3(f.Size * share, 1, f.Size * 0.34f)), at + way * size * share * 0.42f, new Color(Hot.Lerp(f.Color, 0.5f), (1 - t) * clarity));
            }
        }
    }

    private void DrawStains(float delta)
    {
        for (int i = _stains.Count - 1; i >= 0; i--)
        {
            Stain s = _stains[i];
            s.Age += delta;
            _stains[i] = s;
            if (s.Age > StainSeconds) { _stains.RemoveAt(i); continue; }
            float grown = s.Size * 2 * Mathf.Min(1, 0.45f + s.Age * 2.2f);
            _splats.Add(Space3D.Flat(s.Angle, Vector3.One * grown), Space3D.At(s.At, 0.5f + i * 0.008f), new Color(s.Color, s.Color.A * Mathf.Min(1, (StainSeconds - s.Age) / 2)), s.Seed);
        }
    }
}
