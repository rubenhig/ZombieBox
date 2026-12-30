using Godot;
using System.Linq;

/// <summary>
/// Dos equipos. Suma quien elimina a un rival y gana el equipo que llegue antes al límite. Las balas
/// no dañan a los compañeros, y lo que ve uno lo ven todos.
/// </summary>
public class TeamDeathmatchMode : DeathmatchMode
{
    public override string Summary => $"Dos equipos que comparten lo que ven: gana el que llegue a {Session.ScoreLimit} bajas";
    public override bool HasTeams => true;
    public override bool CanHit(int shooter, Player victim) => Session.FindPlayer(shooter) is not { } attacker || !attacker.IsMate(victim);
    public override int ScoreLimit { get; } = LaunchOptions.KillLimit ?? 25;
    public override int TeamScore(int team) => Session.GameState.TeamScores[team - 1];

    /// <summary>Lo que suma al equipo cada baja.</summary>
    protected virtual int PointsPerKill => 1;

    public override bool IsOver => base.IsOver || new[] { 1, 2 }.Any(team => Session.Players.All(p => p.Team != team));
    protected override bool LimitReached => TeamScore(1) >= ScoreLimit || TeamScore(2) >= ScoreLimit;

    public override void Begin()
    {
        base.Begin();
        Session.GameState.TeamScores = Vector2I.Zero;
    }

    public override void PlayerDied(Player victim, DamageInfo damage)
    {
        base.PlayerDied(victim, damage);
        // Se guarda aparte de las bajas de cada uno para no perder las de quien se va.
        if (damage.Attacker is not { Team: > 0 } attacker || attacker == victim) return;
        Vector2I scores = Session.GameState.TeamScores;
        scores[attacker.Team - 1] += PointsPerKill;
        Session.GameState.TeamScores = scores;
    }
}
