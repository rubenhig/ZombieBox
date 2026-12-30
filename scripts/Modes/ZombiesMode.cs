using Godot;

/// <summary>Cooperativo por oleadas. Por ahora es el prototipo: acaba cuando no queda nadie vivo.</summary>
public class ZombiesMode : GameMode
{
    public override string Summary => "Aguantad juntos todas las oleadas que podáis";
    public override string DefaultMap => MapInfo.Arena;
    public override Loadout? FixedLoadout => Loadout.Default;
    public override bool CanHit(int shooter, Player victim) => false;
    public override bool IsOver => Session.AlivePlayers == 0;

    public override void Begin()
    {
        Session.WaveSystem.Configure(Session.Level.SpawnPoints, Session.SpawnSystem);
        Session.WaveSystem.StartWaves();
    }

    public override void End() => Session.WaveSystem.StopWaves();

    public override void EnemyKilled(Player attacker) => attacker.Kills++;

    public override void PlayerDied(Player victim, DamageInfo damage) => victim.Deaths++;

    public override Vector2 SpawnPosition(Player player) =>
        new Vector2(960, 540) + Vector2.FromAngle(player.GetIndex() * Mathf.Tau / 8) * 150;
}
