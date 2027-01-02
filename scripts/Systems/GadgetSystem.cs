using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una nube tal como se ve ahora.</summary>
/// <param name="Radius">Lo que tapa en este momento, en píxeles: lo que se dibuje tiene que medir esto.</param>
/// <param name="Grown">De 0 a 1 al abrirse.</param>
/// <param name="Faded">De 0 a 1 al deshacerse.</param>
/// <param name="Seed">De 0 a 1, distinta en cada una y siempre la misma.</param>
public readonly record struct CloudView(Vector2 Position, float Radius, float Grown, float Faded, float Seed);

/// <summary>Un aparato por el aire.</summary>
/// <param name="Progress">De 0, al salir, a 1, al caer.</param>
/// <param name="Ours">Es mío o de un compañero. Uno de un rival solo se dibuja donde alcanza la vista, aunque ya se sepa dónde cae.</param>
/// <param name="Drops">Solo se ve caer: no se sabe de dónde sale.</param>
public readonly record struct FlightView(Vector2 From, Vector2 To, Vector2 Position, float Progress, bool Ours = true, bool Drops = false)
{
    /// <summary>De 0, en el suelo, a 1, en lo más alto.</summary>
    public float Height => Mathf.Sin(Progress * Mathf.Pi);
}

/// <summary>Lo que se está apuntando: de dónde sale, dónde cae, hasta dónde se llega, lo que ocupará y si ya se puede lanzar.</summary>
/// <param name="Wanted">A dónde se señala.</param>
public readonly record struct AimView(Vector2 From, Vector2 To, float Reach, float Radius, bool Ready, Vector2 Wanted, Gadget Gadget = Gadget.Smoke)
{
    /// <summary>Ahí no se puede, porque hay una pared o no se llega: cae al lado.</summary>
    public bool Blocked => Wanted.DistanceSquaredTo(To) > 36;
}

/// <summary>
/// Aparatos lanzados: el vuelo, el humo y la ayuda para apuntar. El servidor los crea; todos los abren en el
/// tick anunciado. Se dibuja con el tick en que se ven los rivales, para que tape justo a quien tapa. Lo que
/// no se ve detrás del humo lo oscurece FogOverlay.
/// </summary>
public partial class GadgetSystem : Node2D
{
    /// <summary>Un disco blando. El borde es la regla: dentro tapa y fuera no hay nada.</summary>
    private const string CloudShader = @"shader_type canvas_item;
uniform vec2 eyes;
uniform float near;
varying vec2 place;
varying flat float r; // radio en píxeles
void vertex() { place = VERTEX; r = COLOR.r * 256.0; }
void fragment() {
    float far = distance(UV, vec2(0.5)) * 2.0 * r;
    float rim = 1.0 - smoothstep(r - 1.5, r, far), line = smoothstep(r - 3.5, r - 2.0, far);
    vec3 color = mix(vec3(0.74, 0.72, 0.69), vec3(0.6, 0.58, 0.56), smoothstep(0.0, r, far));
    color = mix(color, vec3(0.92, 0.9, 0.87), line * 0.6);
    // De cerca se ve a través, también si hay varias encima.
    float seen = 1.0 - smoothstep(near * 0.8, near, distance(place, eyes));
    COLOR = vec4(color, rim * mix(0.97, 0.1, seen));
}";

    public Sight Sight { get; set; }
    /// <summary>Las cegadoras, que van aparte.</summary>
    public FlashSystem Flashes { get; set; }
    /// <summary>Tick en que se ven los demás, con decimales.</summary>
    public Func<float> ViewTick { get; set; } = () => 0;
    /// <summary>Cliente: quién soy, dónde se dibujan mis ojos y qué estoy apuntando.</summary>
    public Func<int> Me { get; set; } = () => 0;
    public Func<Vector2> Eyes { get; set; } = () => default;
    public Func<AimView?> Aiming { get; set; } = () => null;

    /// <summary>En esta pantalla sale una por el aire, o se abre.</summary>
    public event Action<Smoke> Launched, Popped;

    public int Thrown { get; private set; }
    private readonly Random _random = new();
    private Node2D _clouds, _aim;
    /// <summary>Cliente: los que acaba de lanzar y el servidor aún no ha confirmado. Solo vuelan: no tapan nada.</summary>
    private readonly List<Smoke> _foreseen = new();
    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = CloudShader } };

    public override void _Ready()
    {
        // En el suelo y debajo de la niebla, que también lo tapa a él.
        ZIndex = FogOverlay.Layer - 1;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _clouds = new Node2D { Name = "Clouds", Material = _material, ShowBehindParent = true, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        _clouds.Draw += DrawClouds;
        AddChild(_clouds);
        _aim = new Node2D { Name = "Aim", ZIndex = 3, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; // sobre la niebla
        _aim.Draw += () => { if (Aiming() is { } aim) DrawAim(aim); };
        AddChild(_aim);
        _material.SetShaderParameter("near", SmokeField.Near);
    }

    public IReadOnlyList<Smoke> Smokes => Sight.Smokes.All;

    /// <summary>Lo que hay que dibujar en este instante. Quien lo dibuje solo necesita esto y Aiming.</summary>
    public IEnumerable<CloudView> Clouds
    {
        get
        {
            float tick = ViewTick();
            return Smokes.Where(s => s.RadiusAt(tick) > 0).Select(s => new CloudView(s.Position, s.RadiusAt(tick), s.GrownAt(tick), s.FadedAt(tick), s.Id / 64f));
        }
    }

    public IEnumerable<FlightView> Flights
    {
        get
        {
            float tick = ViewTick();
            return Smokes.Concat(_foreseen).Where(s => tick >= s.StartTick && tick < s.PopTick)
                .Select(s => new FlightView(s.From, s.Position, s.InFlight(tick), s.ProgressAt(tick), s.Owner == Me() || s.IsMates || s.Slot > 0, s.PopTick - s.StartTick <= GadgetRules.FallTicks));
        }
    }

    public void Clear()
    {
        Sight.Smokes.Remove(_ => true);
        _foreseen.Clear();
        Flashes.Clear();
    }

    public void Forget(float tick) => Sight.Smokes.Remove(s => s.IsOver(tick));
    /// <summary>
    /// Cliente: empieza una ronda en ese tick y olvida lo de las anteriores. Lo que haya lanzado sin confirmar,
    /// todo: si lo lanzó antes de enterarse de la ronda nueva, el servidor lo ha rechazado aunque el tick sea posterior.
    /// </summary>
    public void ForgetBefore(int tick)
    {
        Sight.Smokes.Remove(s => s.IsBefore(tick));
        _foreseen.Clear();
        Flashes.ForgetBefore(tick);
    }

    /// <summary>Cliente: lo que de verdad le queda a uno mismo, sin lo que ha lanzado y el servidor aún no ha descontado.</summary>
    public GadgetSlots WithoutForeseen(GadgetSlots slots)
    {
        foreach (Smoke s in _foreseen) if (slots.Left(s.Slot) > 0) slots = slots.Spend(s.Slot);
        return Flashes.WithoutForeseen(slots);
    }

    /// <summary>Servidor.</summary>
    public Smoke Throw(Player player, float aim, float distance, int tick)
    {
        Thrown++;
        var smoke = new Smoke
        {
            Id = _random.Next(64), Owner = player.PeerId, From = player.Position.Round(), StartTick = tick,
            Position = GadgetRules.Landing(Sight.Walls, player.Position, aim, distance), PopTick = tick + GadgetRules.FlightTicks,
        };
        Sight.Smokes.Add(smoke);
        Launched?.Invoke(smoke);
        return smoke;
    }

    /// <summary>Cliente: el servidor cuenta uno. Si es mío, sustituye al que ya se veía volar.</summary>
    public void Add(Smoke smoke)
    {
        int known = _foreseen.RemoveAll(s => smoke.Owner == Me() && s.PopTick == smoke.PopTick);
        Sight.Smokes.Add(smoke);
        if (known == 0 && ViewTick() < smoke.PopTick) Launched?.Invoke(smoke);
    }

    /// <summary>Cliente: enseña ya el que acaba de lanzar, sin esperar al servidor.</summary>
    public void Foresee(int slot, Vector2 from, Vector2 to, int tick, int viewTick)
    {
        var smoke = new Smoke { Slot = slot, From = from, StartTick = viewTick, Position = to, PopTick = tick + GadgetRules.FlightTicks };
        _foreseen.Add(smoke);
        Launched?.Invoke(smoke);
    }

    // --- Dibujo ---

    public override void _Process(double delta)
    {
        float tick = ViewTick();
        _foreseen.RemoveAll(s => tick >= s.PopTick);
        foreach (Smoke s in Smokes.Where(s => !s.HasPopped && tick >= s.PopTick).ToList())
        {
            s.HasPopped = true;
            // Las que se descubren ya abiertas no suenan.
            if (tick < s.PopTick + Smoke.GrowTicks) Popped?.Invoke(s);
        }
        if (View3D.Current != null) return; // en 3D no se ve
        QueueRedraw();
        _clouds.QueueRedraw();
        _aim.QueueRedraw();
    }

    private void DrawClouds()
    {
        _material.SetShaderParameter("eyes", Eyes());
        // El color le lleva al dibujo el radio: así todas comparten material.
        foreach (CloudView c in Clouds) _clouds.DrawRect(new Rect2(c.Position, Vector2.Zero).Grow(c.Radius), new Color(c.Radius / 256, 0, 0));
    }

    public override void _Draw()
    {
        foreach (FlightView f in Flights) DrawGrenade(f.Position, f.Progress, f.Height);
    }

    private void DrawGrenade(Vector2 at, float t, float height)
    {
        DrawCircle(at + new Vector2(3, 5 + 14 * height), 8, new Color(0, 0, 0, 0.3f));
        DrawSetTransform(at, t * 14, Vector2.One * (1 + 0.5f * height));
        DrawRect(new Rect2(-9, -6, 18, 12), new Color("1d242e"));
        DrawRect(new Rect2(-7, -4, 14, 8), new Color("8b98a8"));
        DrawRect(new Rect2(-2, -4, 4, 8), Colors.White);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Hasta dónde llega, por dónde va y lo que tapará.</summary>
    private void DrawAim(AimView aim)
    {
        (Vector2 from, Vector2 to) = (aim.From, aim.To);
        Color color = aim.Ready ? Colors.White : Ui.Danger;
        _aim.DrawArc(from, aim.Reach, 0, Mathf.Tau, 96, new Color(color, 0.22f), 2);
        _aim.DrawDashedLine(from, to, new Color(color, 0.85f), 3, 12);
        _aim.DrawCircle(to, aim.Radius, new Color(color, 0.14f));
        _aim.DrawArc(to, aim.Radius, 0, Mathf.Tau, 64, new Color(color, 0.85f), 3);
        _aim.DrawCircle(to, 5, color);
    }
}
