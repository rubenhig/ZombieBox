using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una cegadora por el aire o en el suelo.</summary>
/// <param name="Progress">De 0, al salir, a 1, al caer.</param>
/// <param name="Fuse">En el suelo, de 0 a 1, lo que le falta para estallar.</param>
/// <param name="Harmless">Es de un compañero: no te ciega.</param>
/// <param name="Ours">Es mía o de un compañero (ver FlightView).</param>
/// <param name="Drops">Solo se ve caer: no se sabe de dónde sale.</param>
public readonly record struct FlashView(Vector2 From, Vector2 To, Vector2 Position, float Progress, float Fuse, bool Harmless, bool Ours = true, bool Drops = false)
{
    public float Height => Mathf.Sin(Progress * Mathf.Pi);
}

/// <summary>Un estallido.</summary>
/// <param name="Age">De 0 a 1.</param>
/// <param name="Drowned">Ha caído dentro del humo: lo deshace y no ciega.</param>
public readonly record struct FlashPopView(Vector2 Position, float Radius, float Age, bool Drowned);

/// <summary>Cómo de ciego está quien mira esta pantalla: de 0 a 1 lo oscura que se ve, y hasta dónde distingue.</summary>
public readonly record struct BlindView(float Strength, float Radius);

/// <summary>Un cegado a la vista de esta pantalla.</summary>
/// <param name="Strength">De 0 a 1; baja al recuperarse.</param>
public readonly record struct BlindedView(Player Player, float Strength);

/// <summary>
/// Cegadoras: el vuelo, el estallido y a quién ciegan (la regla está en Flash). El servidor las crea y decide.
/// El cliente hace la misma cuenta con su propio personaje, para oscurecerse sin esperar.
/// </summary>
public partial class FlashSystem : Node2D
{
    private const int PopTicks = 24;

    public Sight Sight { get; set; }
    /// <summary>Tick del propio personaje, con decimales: en él caen y estallan.</summary>
    public Func<float> OwnTick { get; set; } = () => 0;
    /// <summary>Tick en que se ven los demás: con él va la ceguera.</summary>
    public Func<float> ViewTick { get; set; } = () => 0;
    public Func<Player> Viewed { get; set; } = () => null;
    public Func<IEnumerable<Player>> Players { get; set; } = Array.Empty<Player>;

    /// <summary>En esta pantalla sale una por el aire, cae al suelo o estalla.</summary>
    public event Action<Flash> Launched, Landed, Popped;
    /// <summary>Ciega a quien mira esta pantalla.</summary>
    public event Action Blinded;

    public int Thrown { get; private set; }
    /// <summary>Servidor: a cuántos ha cegado, y humos deshechos.</summary>
    public int BlindedCount { get; set; }
    public int SmokesCleared { get; set; }
    public int CamerasBlinded { get; set; }

    private readonly List<Flash> _all = new();
    /// <summary>Cliente: las que acaba de lanzar y el servidor aún no ha confirmado.</summary>
    private readonly List<Flash> _foreseen = new();
    private readonly Dictionary<int, EyesTrail> _trails = new();
    private bool _wasBlind;

    public IReadOnlyList<Flash> All => _all;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer + 2; // se ve venir aunque caiga en la penumbra: quien no debe saber de ella no la recibe
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    // --- Para dibujar ---

    private bool IsHidden(Vector2 at) => Viewed() is { } me && Sight.Blind.IsBlind(me.PeerId, ViewTick()) && !BlindField.Reaches(me.Position, at);

    public IEnumerable<FlashView> Flights
    {
        get
        {
            float tick = OwnTick();
            return _all.Concat(_foreseen).Where(f => tick >= f.StartTick && tick < f.PopTick && !IsHidden(f.InFlight(tick)))
                .Select(f => new FlashView(f.From, f.Position, f.InFlight(tick), f.ProgressAt(tick), Mathf.Clamp((tick - f.LandTick) / Flash.FuseTicks, 0, 1), f.IsMates, f.IsMine || f.IsMates, f.Drops));
        }
    }

    public IEnumerable<FlashPopView> Pops
    {
        get
        {
            float tick = OwnTick();
            return _all.Where(f => tick >= f.PopTick && tick < f.PopTick + PopTicks)
                .Select(f => new FlashPopView(f.Position, Flash.Radius, (tick - f.PopTick) / PopTicks, f.Drowning(Sight.Smokes).Any()));
        }
    }

    public BlindView Blindness => new(Viewed() is { } me ? Sight.Blind.Strength(me.PeerId, ViewTick()) : 0, BlindField.Near);

    /// <summary>Los demás que se ven y están cegados.</summary>
    public IEnumerable<BlindedView> BlindedPlayers
    {
        get
        {
            float tick = ViewTick();
            return Players().Where(p => p != Viewed() && p.IsAlive && p.Visible && p.Visuals.Clarity > 0 && Sight.Blind.IsBlind(p.PeerId, tick)).Select(p => new BlindedView(p, Sight.Blind.Strength(p.PeerId, tick)));
        }
    }

    // --- Reglas ---

    public void Watch(int id, int tick, Vector2 position, float facing)
    {
        if (!_trails.TryGetValue(id, out EyesTrail trail)) _trails[id] = trail = new EyesTrail();
        trail.Record(tick, position, facing);
    }

    public bool Blinds(Flash flash, int id) => flash.Blinds(Sight, _trails.GetValueOrDefault(id));

    /// <summary>Servidor.</summary>
    public Flash Throw(Player player, float aim, float distance, int tick)
    {
        Thrown++;
        var flash = new Flash { Owner = player.PeerId, Team = player.Team, From = player.Position.Round(), StartTick = tick, Position = GadgetRules.Landing(Sight.Walls, player.Position, aim, distance), PopTick = tick + Flash.TotalTicks };
        _all.Add(flash);
        Launched?.Invoke(flash);
        return flash;
    }

    /// <summary>Cliente: el servidor cuenta una. Si es mía, sustituye a la que ya se veía volar.</summary>
    public void Add(Flash flash, int tick)
    {
        int known = _foreseen.RemoveAll(f => flash.IsMine && f.PopTick == flash.PopTick);
        // El aviso ha tardado en llegar: vuela desde ahora, pero cae cuando toca.
        if (known == 0) flash.StartTick = Mathf.Min(Mathf.Max(flash.StartTick, tick), flash.PopTick);
        (flash.HasLanded, flash.HasPopped) = (tick > flash.LandTick, tick > flash.PopTick + PopTicks);
        _all.Add(flash);
        if (known == 0 && tick < flash.LandTick) Launched?.Invoke(flash);
    }

    /// <summary>Cliente: enseña ya la que acaba de lanzar, sin esperar al servidor.</summary>
    public void Foresee(int slot, Vector2 from, Vector2 to, int tick)
    {
        var flash = new Flash { Slot = slot, IsMine = true, From = from, StartTick = tick, Position = to, PopTick = tick + Flash.TotalTicks };
        _foreseen.Add(flash);
        Launched?.Invoke(flash);
    }

    /// <summary>Cliente: si una me ciega en este tick mío, me oscurezco ya. El servidor lo confirma o lo desmiente después.</summary>
    public void ForeseeBlindness(int me, int tick, int seenTick)
    {
        foreach (Flash f in _all)
            if (f.PopTick == tick && !f.IsMates && Blinds(f, me)) Sight.Blind.Set(me, seenTick, tick + Flash.BlindTicks);
    }

    public void Forget(float tick)
    {
        _all.RemoveAll(f => tick > f.PopTick + Mathf.Max(PopTicks, 60));
        _foreseen.RemoveAll(f => tick >= f.PopTick);
    }

    /// <summary>Cliente: olvida lo de rondas anteriores y todo lo lanzado sin confirmar, como el humo.</summary>
    public void ForgetBefore(int tick)
    {
        _all.RemoveAll(f => f.IsBefore(tick));
        _foreseen.Clear();
    }

    /// <summary>Cliente: descuenta lo que ha lanzado y el servidor aún no ha confirmado.</summary>
    public GadgetSlots WithoutForeseen(GadgetSlots slots)
    {
        foreach (Flash f in _foreseen) if (slots.Left(f.Slot) > 0) slots = slots.Spend(f.Slot);
        return slots;
    }

    public void Clear()
    {
        _all.Clear();
        _foreseen.Clear();
        _trails.Clear();
        Sight.Blind.Clear();
    }

    // --- Dibujo ---

    public override void _Process(double delta)
    {
        float tick = OwnTick();
        foreach (Flash f in _all.ToList())
        {
            if (!f.HasLanded && tick >= f.LandTick)
            {
                f.HasLanded = true;
                if (!IsHidden(f.Position)) Landed?.Invoke(f);
            }
            if (f.HasPopped || tick < f.PopTick) continue;
            f.HasPopped = true;
            Popped?.Invoke(f);
        }
        bool blind = Viewed() is { IsAlive: true } me && Sight.Blind.IsBlind(me.PeerId, ViewTick());
        if (blind && !_wasBlind) Blinded?.Invoke();
        _wasBlind = blind;
        if (View3D.Current == null) QueueRedraw();
    }

    public override void _Draw()
    {
        if (View3D.Current != null) return; // lo dibuja Gadgets3D
        foreach (FlashView f in Flights)
        {
            DrawCircle(f.Position + new Vector2(3, 5 + 14 * f.Height), 7, new Color(0, 0, 0, 0.3f));
            DrawCircle(f.Position, 8 + 4 * f.Height, new Color("1d242e"));
            DrawCircle(f.Position, 5 + 3 * f.Height, f.Harmless ? Ui.Mate : Ui.Accent);
            // En el suelo, un aro que se cierra: cuando se acaba, estalla.
            if (f.Progress >= 1) DrawArc(f.Position, 12 + 34 * (1 - f.Fuse), 0, Mathf.Tau, 32, f.Harmless ? Ui.Mate : Ui.Accent, 3);
        }
        foreach (FlashPopView p in Pops) DrawArc(p.Position, (p.Drowned ? Smoke.Radius : p.Radius) * Mathf.Sqrt(p.Age), 0, Mathf.Tau, 64, new Color(Ui.Accent, 0.5f * (1 - p.Age)), 4);
        foreach (BlindedView b in BlindedPlayers)
        {
            // Un ojo tachado sobre la cabeza.
            Vector2 at = b.Player.GlobalPosition + new Vector2(0, -66);
            var color = new Color(Colors.White, b.Strength * b.Player.Visuals.Clarity);
            DrawCircle(at, 15, new Color(0, 0, 0, 0.7f * color.A));
            DrawArc(at + new Vector2(0, 6), 11, Mathf.Pi * 1.2f, Mathf.Pi * 1.8f, 12, color, 2.5f);
            DrawArc(at - new Vector2(0, 6), 11, Mathf.Pi * 0.2f, Mathf.Pi * 0.8f, 12, color, 2.5f);
            DrawCircle(at, 3, color);
            DrawLine(at + new Vector2(-9, 9), at + new Vector2(9, -9), new Color(Ui.Danger, color.A), 3);
        }
    }
}
