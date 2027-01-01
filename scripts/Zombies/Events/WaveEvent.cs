using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Lo que un evento puede hacer con la partida. En los clientes solo hacen falta los tres primeros.</summary>
public class EventStage
{
    public GameStateManager State { get; init; }
    public Func<IEnumerable<Player>> Players { get; init; } = () => Array.Empty<Player>();
    /// <summary>Si donde está ya hay algo que usar.</summary>
    public Func<Player, bool> IsBusy { get; init; } = _ => false;
    public Action<string> Tell { get; init; } = _ => { };
    /// <summary>Un sitio al que se pueda llegar, lejos de todos si es posible.</summary>
    public Func<Vector2> FreeSpot { get; init; } = () => Vector2.Zero;
    /// <summary>Devuelve cuántos enemigos ha eliminado.</summary>
    public Func<Vector2, Player, int> Explode { get; init; } = (_, _) => 0;
    /// <summary>Concede un logro.</summary>
    public Action<Player, string> Earn { get; init; } = (_, _) => { };
    public Action<Vector2> ClearWave { get; init; } = _ => { };
}

/// <summary>Adónde va un bot por un evento, a qué distancia le vale y si allí pulsa usar.</summary>
public readonly record struct EventGoal(Vector2 At, float Near, bool Use);

/// <summary>
/// Algo que cambia las reglas de una oleada. Lo que tienen que saber los clientes está en
/// GameStateManager (EventSpot, EventHolder, EventValue y EventCount); cada evento le da su sentido.
/// Para añadir uno basta con su clase y su línea en Create, al final: por la red viaja su posición.
/// </summary>
public abstract class WaveEvent
{
    public const float PickUp = 60;
    protected const int Second = 60;

    public static WaveEvent[] Create(EventStage stage)
    {
        WaveEvent[] all = [new HotPotato(), new SacrificeZone(), new ZombieMagnet(), new Darkness(), .. WaveTheme.All];
        foreach (WaveEvent e in all) e.Stage = stage;
        return all;
    }

    protected EventStage Stage { get; private set; }
    protected GameStateManager State => Stage.State;
    protected IEnumerable<Player> Standing => Stage.Players().Where(p => p.Standing);
    /// <summary>Quien lleva lo que haya que llevar, o null.</summary>
    protected Player Holder => State.EventHolder == 0 ? null : Stage.Players().FirstOrDefault(p => p.PeerId == State.EventHolder);

    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Description { get; }
    public virtual int MinPlayers => 1;
    /// <summary>Oleada desde la que puede salir.</summary>
    public virtual int FromWave => 1;

    // --- Servidor ---

    public virtual void Start() { }
    /// <summary>Un tick. Devuelve false cuando ya ha terminado.</summary>
    public abstract bool Step();
    /// <summary>La oleada se ha superado con el evento en marcha.</summary>
    public virtual void WaveWon() { }
    /// <summary>Un enemigo ha mordido a alguien.</summary>
    public virtual void Bitten(Player victim) { }
    /// <summary>Alguien ha pulsado usar. True si ha servido para algo.</summary>
    public virtual bool Interact(Player player) => false;
    /// <summary>A los únicos que persiguen, o null si a cualquiera.</summary>
    public virtual IEnumerable<Player> Lures => null;
    public virtual EventGoal? GoalFor(Player bot) => null;

    // --- También en los clientes ---

    /// <summary>Hasta dónde ve alguien, o 0 sin límite.</summary>
    public virtual float SightOf(Player player) => 0;
    public virtual bool CanFire(Player player) => true;
    public virtual string Prompt(Player me) => "";
    /// <summary>Cómo va, en una línea.</summary>
    public virtual string Status(Player me) => "";
    public virtual void Draw(Node2D canvas) { }

    /// <summary>Si es de los que están en pie el más cercano a un sitio.</summary>
    protected bool IsNearest(Player player, Vector2 to) => Standing.MinBy(p => p.Position.DistanceSquaredTo(to)) == player;

    protected static int CeilSeconds(int ticks) => (ticks + Second - 1) / Second;

    protected static void DrawObject(Node2D canvas, Vector2 at, Color color)
    {
        float beat = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 200f);
        canvas.DrawCircle(at, 34 + 8 * beat, new Color(color, 0.18f));
        canvas.DrawCircle(at, 15, color);
        canvas.DrawArc(at, 20, 0, Mathf.Tau, 32, Colors.White, 2.5f);
    }

    /// <summary>Marca a quien lo lleva.</summary>
    protected static void DrawHolder(Node2D canvas, Player holder, Color color, float share)
    {
        canvas.DrawArc(holder.GlobalPosition, 34, 0, Mathf.Tau, 48, new Color(0, 0, 0, 0.5f), 8);
        canvas.DrawArc(holder.GlobalPosition, 34, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * share, 48, color, 6);
    }
}
