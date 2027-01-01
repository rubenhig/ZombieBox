using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un señuelo en el suelo.</summary>
public class Decoy
{
    public int Id, StartTick;
    public Vector2 Position;
    /// <summary>Servidor: el arma que imita, la que llevaba en la mano quien lo lanzó.</summary>
    public int Weapon;
    /// <summary>Servidor: quién lo ve o lo ha visto, y sabe que es falso.</summary>
    public readonly HashSet<int> KnownBy = new();
}

/// <summary>
/// Señuelos: durante unos segundos imitan a alguien que camina y dispara. Quien no lo ve recibe
/// los mismos avisos de ruido que daría un jugador, así que ni mirando la red se distingue.
/// </summary>
public partial class DecoySystem : Node2D
{
    public const int LandTicks = 30, NoisyTicks = 330;
    private const float Reach = 420, WallMargin = 24, WalkRadius = 90;
    /// <summary>Un paso cada tantos ticks: los de alguien a velocidad normal.</summary>
    private static int StepTicks => Mathf.RoundToInt(PlayerVisuals.StepLength / GameSettings.Current.PlayerSpeed * Engine.PhysicsTicksPerSecond);
    private static readonly int[] ShotTicks = { 70, 92, 180, 262, 280 };

    private readonly Dictionary<int, Decoy> _all = new();
    private int _nextId;

    public VisibilityMap Visibility { get; set; } = new(Array.Empty<Rect2>());
    public IEnumerable<Decoy> All => _all.Values;
    public int Thrown { get; private set; }
    public Func<int> CurrentTick { get; set; } = () => 0;
    /// <summary>Cliente: desde dónde y hasta dónde se va a lanzar.</summary>
    public Func<(Vector2 From, Vector2 To)?> Preview { get; set; } = () => null;

    public override void _Ready()
    {
        ZIndex = FogOverlay.Layer - 1; // en el suelo: la niebla lo tapa
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public void Clear() => _all.Clear();
    public void Forget(int tick)
    {
        foreach (Decoy d in _all.Values.Where(d => tick > d.StartTick + NoisyTicks).ToList()) _all.Remove(d.Id);
    }

    /// <summary>Cae delante, tan lejos como llegue sin atravesar una pared.</summary>
    public Vector2 Landing(Player player, Item item = Item.Decoy)
    {
        float reach = item == Item.Alarm ? AlarmSystem.PlaceReach : Reach;
        Vector2 forward = Vector2.FromAngle(player.Rotation);
        float free = Visibility.FreeDistance(player.Position, forward * (reach + WallMargin));
        return player.Position + forward * Mathf.Clamp(free - WallMargin, 0, reach);
    }

    public Decoy Set(int id, Vector2 position, int startTick) => _all[id] = new Decoy { Id = id, Position = position, StartTick = startTick };

    public Decoy Throw(Player player, int tick)
    {
        Thrown++;
        Decoy decoy = Set(++_nextId, Landing(player), tick + LandTicks);
        decoy.Weapon = player.Weapons.Current.Silent ? Loadout.Pistol : player.Weapons.Index; // un ruido de silenciada lo delataría
        return decoy;
    }

    /// <summary>Servidor: ruidos de este tick, con su sitio y si son un disparo.</summary>
    public IEnumerable<(Decoy Decoy, Vector2 Position, bool Shot)> Noises(int tick)
    {
        foreach (Decoy d in _all.Values)
        {
            int age = tick - d.StartTick;
            if (age < 0 || age > NoisyTicks) continue;
            // Da vueltas, como quien se mueve: quieto en un punto se notaría.
            Vector2 at = d.Position + Vector2.FromAngle(age / (float)StepTicks * PlayerVisuals.StepLength / WalkRadius + d.Id) * WalkRadius;
            if (!Visibility.LineOfSight(d.Position, at)) at = d.Position;
            if (age % StepTicks == 0) yield return (d, at, false);
            if (Array.IndexOf(ShotTicks, age) >= 0) yield return (d, at, true);
        }
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        int tick = CurrentTick();
        foreach (Decoy d in _all.Values.Where(d => tick <= d.StartTick + NoisyTicks))
        {
            bool on = tick >= d.StartTick;
            DrawCircle(d.Position + new Vector2(2, 3), 13, new Color(0, 0, 0, 0.3f));
            DrawCircle(d.Position, 12, new Color("2f3947"));
            DrawCircle(d.Position, 6, on && tick / 6 % 2 == 0 ? Ui.Danger : Ui.Muted);
            if (on) DrawArc(d.Position, 14 + (tick - d.StartTick) % 30, 0, Mathf.Tau, 32, new Color(Ui.Accent, 1 - (tick - d.StartTick) % 30 / 30f), 2);
        }
        if (Preview() is not { } throwing) return;
        DrawDashedLine(throwing.From, throwing.To, new Color(Ui.Good, 0.8f), 3, 12);
        DrawArc(throwing.To, 14, 0, Mathf.Tau, 32, Ui.Good, 3);
    }
}
