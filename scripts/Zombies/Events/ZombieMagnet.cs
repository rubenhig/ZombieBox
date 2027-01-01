using Godot;
using System.Collections.Generic;

/// <summary>Quien coge el imán se lleva a todos detrás durante un rato.</summary>
public class ZombieMagnet : WaveEvent
{
    public const int Seconds = 15;
    private static readonly Color Tint = new("d8433b");

    public override string Id => "magnet";
    public override string Title => "Imán de zombies";
    public override string Description => "Quien coja el imán se los lleva a todos detrás. Los demás, libres";

    private int _left;

    public override void Start() => State.EventSpot = Stage.FreeSpot();

    public override bool Step()
    {
        if (State.EventHolder == 0) return true;
        if (Holder is not { Standing: true } holder) return false;
        State.EventValue = CeilSeconds(--_left);
        if (_left <= 0) Stage.Earn(holder, "magnet");
        return _left > 0;
    }

    private bool CanTake(Player player) => State.EventHolder == 0 && player.Standing && player.Position.DistanceTo(State.EventSpot) < PickUp;

    public override bool Interact(Player player)
    {
        if (!CanTake(player)) return false;
        State.EventHolder = player.PeerId;
        _left = Seconds * Second;
        State.EventValue = Seconds;
        Stage.Tell($"{player.DisplayName} tiene el imán: ¡van todos detrás!");
        return true;
    }

    public override IEnumerable<Player> Lures => Holder is { Standing: true } holder ? new[] { holder } : null;

    public override EventGoal? GoalFor(Player bot) => State.EventHolder == 0 && bot.Health > ZombiesMode.Heart && IsNearest(bot, State.EventSpot) ? new EventGoal(State.EventSpot, PickUp - 15, true) : null;

    public override string Prompt(Player me) => CanTake(me) ? $"{KeyMap.Hint("interact")} Coger el imán" : "";

    public override string Status(Player me) => Holder is not { } holder ? "El imán está en el suelo"
        : holder == me ? $"¡Van todos a por ti! {State.EventValue}" : $"Van todos detrás de {holder.DisplayName}: {State.EventValue}";

    public override void Draw(Node2D canvas)
    {
        if (Holder is { } holder) DrawHolder(canvas, holder, Tint, State.EventValue / (float)Seconds);
        else if (State.EventHolder == 0) DrawObject(canvas, State.EventSpot, Tint);
    }
}
