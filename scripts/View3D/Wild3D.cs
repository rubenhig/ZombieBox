using Godot;
using System.Collections.Generic;

/// <summary>
/// Lo más alocado de Zombies en 3D: el muñeco con su música, las granadas que rebotan y los bidones encendidos de
/// una cadena. Solo lee: cuándo revienta cada cosa lo dice el servidor.
/// </summary>
public partial class Wild3D : Node3D
{
    private const float DollScale = 1.45f, GrenadeScale = 2.3f, ShadowHeight = 1.2f, FizzSeconds = 0.05f;
    private const int Notes = 7, WarmFrames = 8;
    /// <summary>Desde qué parte de la mecha se enseña hasta dónde va a reventar.</summary>
    private const float ShownFrom = 0.3f;
    private static readonly Color Lit = new("ff9a3c"), Halo = new("ffcf7a");
    private static readonly Color[] Tunes = { new("ffd23f"), new("ff6fae"), new("63d8ff"), new("a6f06a") };

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private Marks3D _marks;
    private Reaches3D _reaches;
    private Batch3D _boxes, _heads, _grenades, _notes, _lights, _shadows;
    private Batch3D[] _batches;
    private float _clock, _fizz, _barrelReach;
    private int _warming = WarmFrames;

    public override void _Ready() => ProcessPriority = 13; // después de Effects3D, que le da las granadas

    public override void _Process(double delta)
    {
        bool on = Session.Level != null && Session.Mode is { ChainsBlasts: true } && !View.Replay.On;
        Visible = on;
        if (!on) return;
        if (_batches == null) Build();
        _clock += (float)delta;
        bool fizz = (_fizz += (float)delta) > FizzSeconds;
        if (fizz) _fizz = 0;
        foreach (Batch3D batch in _batches) batch.Begin();
        _marks.Begin((float)delta);
        _reaches.Begin((float)delta);
        if (_warming > 0) Warm();
        List<DollView> playing = Session.Dolls.Playing;
        foreach (DollView d in playing) DrawDoll(d);
        foreach (var g in View.Effects.Grenades) DrawGrenade(g, fizz);
        DrawLitBarrels(fizz);
        _reaches.End();
        _marks.End();
        foreach (Batch3D batch in _batches) batch.End();
    }

    private void Build()
    {
        AddChild(_reaches = new Reaches3D { Name = "Reaches", View = View });
        AddChild(_marks = new Marks3D { Name = "Marks", View = View });
        Batch3D Batch(Mesh mesh, string shader, string setting, Variant value, int capacity, int order, bool shadow)
        {
            ShaderMaterial material = View.Material(shader);
            material.RenderPriority = order;
            material.SetShaderParameter(setting, value);
            var batch = new Batch3D(mesh, material, capacity) { CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(batch);
            return batch;
        }
        var sheet = new PlaneMesh { Size = Vector2.One };
        _boxes = Batch(Guns3D.Thing("doll"), "prop", "readable", 1, 8, 0, true);
        _heads = Batch(Guns3D.Thing("doll_head"), "prop", "readable", 1, 8, 0, true);
        _grenades = Batch(Guns3D.Thing("grenade"), "prop", "readable", 1, 48, 0, true);
        _notes = Batch(NoteMesh(), "prop", "readable", 1, 8 * Notes, 0, false);
        ((ShaderMaterial)_notes.MaterialOverride).SetShaderParameter("glow", new Color(0.3f, 0.3f, 0.3f)); // se leen también en lo oscuro
        _lights = Batch(sheet, "glow", "shape", 1, 96, 21, false);
        _shadows = Batch(sheet, "stain", "shape", 2, 64, 2, false);
        _batches = new[] { _boxes, _heads, _grenades, _notes, _lights, _shadows };
        _barrelReach = Blast.Barrel.BlastRadius;
    }

    /// <summary>De todo una vez bajo el suelo: así lo primero que sale no da un tirón (ver Warmup).</summary>
    private void Warm()
    {
        _warming--;
        Vector2 at = View.Frame.GetCenter();
        foreach (Batch3D batch in _batches) batch.Add(Basis.Identity, Space3D.At(at, -60), Colors.White);
        _marks.Show(new Mark(MarkShape.Circle, at, Vector2.One * 40, Lit), 90);
    }

    /// <summary>Una corchea de cara a la cámara. Blanca: el color lo pone cada copia.</summary>
    private static Mesh NoteMesh() => new BoxBuilder()
        .Add(new Vector3(-0.09f, -0.2f, 0), new Vector3(0.26f, 0.19f, 0.08f), Colors.White, new Basis(Vector3.Back, 0.35f))
        .Add(new Vector3(0.02f, 0.06f, 0), new Vector3(0.055f, 0.54f, 0.07f), Colors.White)
        .Add(new Vector3(0.12f, 0.24f, 0), new Vector3(0.24f, 0.11f, 0.07f), Colors.White, new Basis(Vector3.Back, -0.5f))
        .Commit();

    private void Shine(Vector2 at, float height, float size, Color color) => _lights.Add(Space3D.Flat(0, Vector3.One * size), Space3D.At(at, height), color);
    private void Shadow(Vector2 at, float size, float dark) => _shadows.Add(Space3D.Flat(0, Vector3.One * size), Space3D.At(at, ShadowHeight), new Color(0, 0, 0, dark));

    // --- El muñeco ---

    /// <summary>Por qué parte de la melodía va, de 0 a 1. Corre cada vez más: la misma cuenta que music_box en tools/make_sounds.py.</summary>
    private static float Tune(float progress) => (1.35f - Mathf.Sqrt(1.35f * 1.35f - 1.4f * progress)) / 0.7f;
    private const int TuneNotes = 30;

    private void DrawDoll(DollView d)
    {
        if (View.InFrame(d.Position) <= 0) return;
        float beat = Tune(d.Progress) * TuneNotes / 2, hop = Mathf.Abs(Mathf.Sin(beat * Mathf.Pi)), side = Mathf.PosMod(beat, 2) < 1 ? 1 : -1;
        // En el último segundo se enciende a golpes, cada vez más seguidos.
        float last = Mathf.Clamp((d.Progress - 0.8f) / 0.2f, 0, 1);
        bool alarm = last > 0 && Mathf.PosMod(last * (4 + 6 * last), 1) < 0.5f;
        Color tint = alarm ? new Color(2.4f, 0.55f, 0.4f) : Colors.White;
        float swell = DollScale * (1 + 0.14f * last);

        // Aparece de un salto, como de una caja sorpresa; la caja se aplasta cuando la cabeza baja.
        float born = Mathf.Min(1, d.Progress * Doll.SongTicks / 10);
        var box = new Basis(Vector3.Up, 0.12f * side * hop);
        _boxes.Add(box.Scaled(new Vector3(swell, swell * (0.94f + 0.06f * hop), swell)), Space3D.At(d.Position), tint);
        float neck = Guns3D.DollNeck * swell * born * (0.8f + 0.34f * hop);
        var nod = new Basis(Vector3.Back, -0.34f * side * hop) * new Basis(Vector3.Up, 0.3f * side * hop);
        Vector3 head = Space3D.At(d.Position) + new Vector3(0.12f * side * hop, neck, 0);
        _heads.Add(nod.Scaled(Vector3.One * swell * Mathf.Max(0.05f, born)), head, tint);

        // Hasta dónde revienta, con las ondas de la música, y un aro que se cierra al acabar.
        var danger = new Color(Ui.Danger, 0.55f + 0.4f * d.Progress);
        _reaches.Show(new Reach(d.Position, Doll.Radius, danger, 0.1f + 0.14f * d.Progress, 4, Waves: true), Session.Level.Visibility);
        _marks.Show(new Mark(MarkShape.Circle, d.Position, Vector2.One * Mathf.Lerp(Doll.Radius, 24, d.Progress), danger, Fill: 0.05f, Edge: 5));
        Shadow(d.Position, 80, 0.75f);
        Shine(d.Position, 3, 190, new Color(alarm ? Ui.Danger : Halo, alarm ? 0.75f : 0.16f + 0.16f * hop));
        if (d.Progress < 0.97f) DrawNotes(d.Position, d.Id);
    }

    /// <summary>Notas que suben balanceándose y se encogen al final.</summary>
    private void DrawNotes(Vector2 at, int id)
    {
        Basis facing = View.Camera.GlobalBasis;
        for (int i = 0; i < Notes; i++)
        {
            float life = _clock * 0.62f + i / (float)Notes, t = Mathf.PosMod(life, 1);
            int turn = Mathf.FloorToInt(life) * 5 + i + id;
            float out_ = Mathf.PosMod(turn * 0.618f, 1) * 2 - 1, size = 1.5f * Mathf.Min(1, t * 7) * Mathf.Min(1, (1 - t) * 3.5f);
            if (size < 0.02f) continue;
            var place = new Vector3(at.X + out_ * (26 + 60 * t) + Mathf.Sin(t * 9 + i) * 8, 62 + 120 * t, at.Y + 6);
            _notes.Add((facing * new Basis(Vector3.Back, 0.35f * Mathf.Sin(_clock * 5 + i * 1.7f))).Scaled(Vector3.One * size), place / Space3D.PixelsPerUnit, Tunes[Mathf.PosMod(turn, Tunes.Length)]);
        }
    }

    // --- Las granadas ---

    private void DrawGrenade(ZombieBox.Netcode.ProjectileSystem.ShownBullet g, bool fizz)
    {
        // Entre dos ticks, como las balas.
        float behind = 1 - (float)Engine.GetPhysicsInterpolationFraction(), fuse = Mathf.Clamp(g.Fuse - behind / g.Weapon.LifetimeTicks, 0, 1);
        Vector2 at = g.Head - g.Step * behind;
        float clarity = g.Clarity * View.InFrame(at);
        if (clarity < 0.3f) return;
        // Cae del cañón al suelo y da botes cada vez más bajos. Solo es dibujo: en la regla va plana.
        const float falls = 0.2f;
        float after = (fuse - falls) / (1 - falls);
        float height = 7 + (fuse < falls ? (Space3D.GunHeight - 7) * Mathf.Cos(fuse / falls * Mathf.Pi / 2) : 30 * (1 - after) * (1 - after) * Mathf.Abs(Mathf.Sin(after * 3 * Mathf.Pi)));
        var turn = new Basis(Vector3.Up, Space3D.Yaw(g.Step.Angle())) * new Basis(Vector3.Right, 30 * fuse * (1 - 0.45f * fuse));
        // La luz parpadea cada vez más deprisa.
        bool blink = Mathf.PosMod(fuse * (4 + 9 * fuse), 1) < 0.5f;
        Color light = blink ? Ui.Danger : g.Weapon.BulletColor;
        _grenades.Add(turn.Scaled(Vector3.One * GrenadeScale), Space3D.At(at, height), blink && fuse > 0.6f ? new Color(2.2f, 0.7f, 0.5f) : Colors.White);
        Shadow(at, 30 + height * 0.3f, 0.85f);
        Shine(at, height + 8, 44 + 26 * fuse, new Color(light, 0.8f * clarity));
        if (fizz) View.Effects.Fizz(at, height + 6);
        if (fuse < ShownFrom) return;
        float shown = (fuse - ShownFrom) / (1 - ShownFrom);
        _marks.Show(new Mark(MarkShape.Circle, at, Vector2.One * g.Weapon.BlastRadius, new Color(Ui.Danger, 0.25f + 0.55f * shown), Fill: 0.16f, Edge: 3.5f, Dashes: 20, Progress: shown));
    }

    // --- La cadena ---

    /// <summary>Los bidones a punto de reventar: la mecha y hasta dónde llegan. Así se ve por dónde va a seguir la cadena.</summary>
    private void DrawLitBarrels(bool fizz)
    {
        float tick = Session.Netcode.Tick - 1 + (float)Engine.GetPhysicsInterpolationFraction();
        foreach (Barrel b in Session.Barrels.All)
        {
            if (!b.Broken || !b.IsUp(Session.Netcode.Tick) || View.InFrame(b.Position) <= 0) continue;
            float burnt = 1 - Mathf.Clamp((b.GoneTick - tick) / BarrelSystem.FuseTicks, 0, 1);
            _marks.Show(new Mark(MarkShape.Circle, b.Position, Vector2.One * _barrelReach, new Color(Lit, 0.45f + 0.45f * burnt), Fill: 0.2f, Edge: 4.5f, Progress: burnt));
            Shine(b.Position, 54, 70 + 70 * burnt, new Color(Lit, 0.9f));
            if (fizz) View.Effects.Fizz(b.Position, 50);
        }
    }
}
