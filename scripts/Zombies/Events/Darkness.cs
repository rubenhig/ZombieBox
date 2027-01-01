using Godot;
using System.Linq;

/// <summary>
/// A oscuras se ve muy poco. Una luz ilumina mucho más a quien la lleva, y como el equipo comparte
/// lo que ve, a todos. Pero con ella en las manos no se dispara.
/// </summary>
public class Darkness : WaveEvent
{
    public const float DarkRange = 250, LightRange = 700;
    private static readonly Color Tint = new("ffe9a8");

    public override string Id => "dark";
    public override string Title => "A oscuras";
    public override string Description => "Quien lleve la luz ve por todos, pero no puede disparar. Protegedle";

    private bool _fell;

    public override void Start()
    {
        _fell = false;
        State.EventSpot = Stage.FreeSpot();
    }

    public override void WaveWon()
    {
        if (!_fell) foreach (Player p in Stage.Players().ToList()) Stage.Earn(p, "dark");
    }

    public override bool Step()
    {
        _fell |= Stage.Players().Any(p => !p.Standing);
        if (Holder is { Standing: true } holder) State.EventSpot = holder.Position; // ahí se queda si cae
        else State.EventHolder = 0;
        return true;
    }

    private bool CanTake(Player player) => State.EventHolder == 0 && player.Standing && player.Position.DistanceTo(State.EventSpot) < PickUp;
    private bool CanDrop(Player player) => player == Holder && !Stage.IsBusy(player);

    public override bool Interact(Player player)
    {
        if (CanTake(player))
        {
            State.EventHolder = player.PeerId;
            Stage.Tell($"{player.DisplayName} lleva la luz");
            return true;
        }
        if (!CanDrop(player)) return false;
        State.EventHolder = 0;
        return true;
    }

    public override float SightOf(Player player) => player != null && State.EventHolder != 0 && player.PeerId == State.EventHolder ? LightRange : DarkRange;
    public override bool CanFire(Player player) => State.EventHolder == 0 || player.PeerId != State.EventHolder;

    public override EventGoal? GoalFor(Player bot) => State.EventHolder == 0 && IsNearest(bot, State.EventSpot) ? new EventGoal(State.EventSpot, PickUp - 15, true) : null;

    public override string Prompt(Player me) => CanTake(me) ? $"{KeyMap.Hint("interact")} Coger la luz" : CanDrop(me) ? $"{KeyMap.Hint("interact")} Dejar la luz" : "";

    public override string Status(Player me) => Holder is not { } holder ? "La luz está en el suelo" : holder == me ? "Llevas la luz: no puedes disparar" : $"{holder.DisplayName} lleva la luz";

    public override void Draw(Node2D canvas)
    {
        // El resplandor se ve desde lejos, la lleve alguien o no.
        Vector2 at = Holder?.GlobalPosition ?? State.EventSpot;
        for (int ring = 1; ring <= 6; ring++) canvas.DrawCircle(at, ring * 32, new Color(Tint, 0.035f));
        if (Holder is { } holder) DrawHolder(canvas, holder, Tint, 1);
        else DrawObject(canvas, State.EventSpot, Tint);
    }
}
