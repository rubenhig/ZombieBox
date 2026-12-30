using Godot;
using System.Linq;

/// <summary>El primer mordisco infecta; si no llega ninguno, le toca a uno al azar. Se pasa tocando a otro, hasta tres veces, y al acabarse el tiempo explota.</summary>
public class HotPotato : WaveEvent
{
    public const int FuseSeconds = 10, MaxPasses = 3, WaitSeconds = 15;
    public const float Touch = 54;
    /// <summary>Recién recibida no se puede devolver: da tiempo a separarse.</summary>
    public const int HoldTicks = 75;
    private static readonly Color Tint = new("8fd14f");

    public override string Id => "potato";
    public override string Title => "Patata caliente";
    public override string Description => "El primer mordisco infecta. Toca a un compañero para pasársela antes de que explote";
    public override int MinPlayers => 2;

    private const int BombKills = 5;
    private int _left, _held;
    private readonly System.Collections.Generic.HashSet<Player> _touched = new();

    public override void Start()
    {
        _touched.Clear();
        State.EventCount = MaxPasses;
        _left = WaitSeconds * Second;
        State.EventValue = WaitSeconds;
    }

    public override void Bitten(Player victim)
    {
        if (State.EventHolder != 0 || !victim.Standing) return;
        Stage.Tell($"¡{victim.DisplayName} tiene la patata!");
        Give(victim);
    }

    private void Give(Player to)
    {
        _touched.Add(to);
        State.EventHolder = to.PeerId;
        (_left, _held) = (FuseSeconds * Second, 0);
        State.EventValue = FuseSeconds;
    }

    public override bool Step()
    {
        if (State.EventHolder == 0)
        {
            State.EventValue = CeilSeconds(--_left);
            Player[] standing = Standing.ToArray();
            if (_left <= 0 && standing.Length > 0) Bitten(standing[GD.RandRange(0, standing.Length - 1)]);
            return true;
        }
        if (Holder is not { Standing: true } holder) return false; // ha caído o se ha ido: se apaga con él
        _held++;
        State.EventValue = CeilSeconds(--_left);
        if (_left <= 0)
        {
            Stage.Tell($"¡{holder.DisplayName} ha explotado!");
            Player[] lucky = Standing.Where(p => !_touched.Contains(p)).ToArray();
            if (Stage.Explode(holder.Position, holder) >= BombKills) Stage.Earn(holder, "bomb");
            foreach (Player p in lucky) Stage.Earn(p, "no_potato");
            holder.TakeDamage(new DamageInfo(1000, null, holder.Position));
            return false;
        }
        if (State.EventCount == 0 || _held < HoldTicks) return true;
        Player next = Standing.Where(p => p != holder && p.Position.DistanceTo(holder.Position) < Touch).MinBy(p => p.Position.DistanceSquaredTo(holder.Position));
        if (next == null) return true;
        State.EventCount--;
        Stage.Tell($"{holder.DisplayName} le ha pasado la patata a {next.DisplayName}");
        Give(next);
        return true;
    }

    public override EventGoal? GoalFor(Player bot) =>
        bot != Holder || State.EventCount == 0 || Standing.Where(p => p != bot).MinBy(p => p.Position.DistanceSquaredTo(bot.Position)) is not { } mate ? null : new EventGoal(mate.Position, 10, false);

    public override string Status(Player me) => Holder is not { } holder ? $"Para el primero al que muerdan, o para cualquiera en {State.EventValue}"
        : holder != me ? $"La tiene {holder.DisplayName}: {State.EventValue}"
        : State.EventCount > 0 ? $"¡La tienes tú! Pásala tocando a alguien: {State.EventValue}" : $"¡La tienes tú y ya no se puede pasar! Aléjate: {State.EventValue}";

    public override void Draw(Node2D canvas)
    {
        if (Holder is { IsAlive: true } holder) DrawHolder(canvas, holder, State.EventValue <= 3 ? Ui.Danger : Tint, State.EventValue / (float)FuseSeconds);
    }
}
