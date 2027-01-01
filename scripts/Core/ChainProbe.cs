using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>Pruebas de lo más alocado de Zombies. Las usa tools/chain.sh.</summary>
public partial class IntegrationProbe
{
    /// <summary>40 enemigos, la mitad explosivos, junto a los bidones: mide los ticks mientras revientan. Luego, un muñeco entre otros 40.</summary>
    private async Task ChainsAndDoll()
    {
        const int crowd = 40;
        await Until("empieza la primera oleada", () => Session != null && State == GameState.Playing && Session.GameState.Wave > 0);
        Vector2 middle = Session.Barrels.All.OrderBy(b => b.Position.DistanceTo(Session.Level.PlayerSpawns[2])).First().Position;
        void Crowd(Vector2 at, Func<int, int> kind)
        {
            foreach (Enemy e in Session.Enemies.All.ToList()) e.QueueFree();
            var spots = new List<Vector2>();
            for (int ring = 1; spots.Count < crowd; ring++)
                for (int i = 0; i < ring * 6 && spots.Count < crowd; i++)
                    if (at + Vector2.FromAngle(i * Mathf.Tau / (ring * 6)) * ring * 48 is var p && !Session.Level.Visibility.IsInsideWall(p, 24) && Session.Level.Visibility.LineOfSight(at, p)) spots.Add(p);
            for (int i = 0; i < crowd; i++) Session.SpawnEnemy(spots[i], kind(i));
        }
        (double Average, double Worst) Measured()
        {
            var s = Session.Netcode.Stats;
            return (s.TickMsSum / Math.Max(1, s.Ticks), s.TickMsMax);
        }
        void Restart() => (Session.Netcode.Stats.TickMsSum, Session.Netcode.Stats.TickMsMax, Session.Netcode.Stats.Ticks) = (0, 0, 0);

        Crowd(middle, i => i % 2 == 0 ? EnemyKind.Bomber : EnemyKind.Tank);
        await Seconds(0.3);
        Restart();
        await Seconds(0.3);
        var quiet = Measured();
        int before = Me.Points;
        Restart();
        Session.Barrels.Damage(Session.Barrels.All.First(b => b.Position == middle), Barrel.MaxHealth, Session.Netcode.Tick, Me.PeerId);
        await Seconds(4);
        var chain = Measured();
        GD.Print($"CADENA x{Session.Chains.Longest}, puntos {Me.Points - before}, ticks sin explosiones {quiet.Average:0.00}/{quiet.Worst:0.0} ms, con la cadena {chain.Average:0.00}/{chain.Worst:0.0} ms (media/máximo)");
        Check("la cadena es larga", Session.Chains.Longest >= 15);
        Check("da puntos a quien la empezó", Me.Points - before >= ChainReactions.Bonus(15));

        foreach (Player p in Session.Players) p.Respawn(Session.Mode.SpawnPosition(p), 60 * 60);
        Vector2 at = Session.Mode.SpawnPosition(Me);
        Crowd(at, _ => EnemyKind.Walker);
        Restart();
        Doll doll = Session.Dolls.Throw(Me, Session.Level, Mathf.Pi / 2, 200, Session.Netcode.Tick, Session.Netcode.Tick);
        await Until("el muñeco está a punto de explotar", () => Session.Netcode.Tick >= doll.EndTick - 20, 15);
        int around = Session.Enemies.All.Count(e => e.Position.DistanceTo(doll.Position) < Doll.Radius), alive = Session.Enemies.All.Count();
        await Until("explota", () => Session.Dolls.All.Count == 0);
        await Seconds(0.3);
        var song = Measured();
        GD.Print($"MUÑECO con {around} de {alive} alrededor, quedan {Session.Enemies.All.Count()}, ticks {song.Average:0.00}/{song.Worst:0.0} ms");
        Check("los atrae", around >= 10 || alive < 15);
        Check("se los lleva por delante", Session.Enemies.All.Count() < alive);
    }
}
