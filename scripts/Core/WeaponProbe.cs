using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>Medidas de equilibrio de las armas: tools/weapons-measure.sh.</summary>
public partial class IntegrationProbe
{
    private static int[] Mains => Enumerable.Range(0, LoadoutScreen.Catalog.Length).Where(i => LoadoutScreen.Catalog[i].Selectable).ToArray();

    /// <summary>Segundos que tarda cada arma en eliminar a quien va de lado a lado.</summary>
    private async Task MeasureTimeToKill()
    {
        await Until("empieza la partida", () => Me != null);
        float[] distances = { 100, 170, 300, 450, 600, 900 };
        int tries = LaunchOptions.Rounds ?? 2000;
        var measure = new TimeToKill(seed: 7);
        var ways = new[] { (Moving: false, Aiming: false, Name: "quieto"), (false, true, "quieto y apuntando"), (true, false, "andando"), (true, true, "andando y apuntando") };
        GD.Print($"MEDIDA arma | cómo | {string.Join(" | ", distances.Select(d => $"{d} px"))}");
        foreach (int weapon in Mains.Prepend(Loadout.Pistol))
        {
            string Cell(float distance, bool moving, bool aiming) => measure.Seconds(Me.Weapons, weapon, distance, moving, tries, aiming) is var s && s > 14.5 ? "-" : s.ToString("0.00");
            foreach (var (moving, aiming, name) in ways) GD.Print($"MEDIDA {LoadoutScreen.Catalog[weapon].DisplayName} | {name} | {string.Join(" | ", distances.Select(d => Cell(d, moving, aiming)))}");
            GD.Print($"MEDIDA {LoadoutScreen.Catalog[weapon].DisplayName} | % que gana apuntar | {string.Join(" | ", distances.Select(d => (100 * measure.WinsAiming(Me.Weapons, weapon, d, 3 * tries)).ToString("0")))}");
        }
    }

    /// <summary>
    /// Duelos entre dos bots, cada principal contra cada una de las demás y las dos con pistola. La mitad aparecen en
    /// dos puntos cualesquiera del mapa y van el uno hacia el otro; la otra mitad, a la vista y a menos de 250 px,
    /// como al doblar una esquina: los bots no saben emboscar. Una línea por duelo; las cuentas, en el script.
    /// </summary>
    private async Task MeasureDuels()
    {
        const int maxTicks = 40 * 60, restTicks = 30;
        await Until("empieza la partida", () => Session != null && State == GameState.Playing && Session.Players.Count() == 2);
        foreach (string path in new[] { "World/Fog", "World/Effects", "UI/HUD", "Sound" }) Session.GetNode(path).ProcessMode = ProcessModeEnum.Disabled;
        GameSettings.Current.RespawnSeconds = 100000; // los coloca esta prueba
        Player[] two = Session.Players.ToArray();
        var random = new Random(LaunchOptions.Port);
        (int, int)[] pairs = Mains.SelectMany(a => Mains.Where(b => b > a).Select(b => (a, b))).Where(p => LaunchOptions.Main == null || WeaponName(p.a) == LaunchOptions.Main || WeaponName(p.b) == LaunchOptions.Main).ToArray();
        int duel = -1, duels = 2 * pairs.Length * (LaunchOptions.Rounds ?? 50), start = 0, over = 0;
        // De cada arma, balas disparadas e impactos: dice si gana por puntería o por daño.
        var shots = new Dictionary<string, (int Fired, int Hit)>();
        void Count(WeaponData weapon, int fired, int hit) => shots[weapon.Id] = shots.GetValueOrDefault(weapon.Id) is var s ? (s.Fired + fired, s.Hit + hit) : default;
        Session.Netcode.ShotFired += player => Count(player.Weapons.Current, player.Weapons.Current.Pellets, 0);
        Session.GetNode<ZombieBox.Netcode.ProjectileSystem>("World/Projectiles").Hit += hit => Count(hit.Weapon, 0, 1);

        bool Close(int number) => number / pairs.Length % 2 == 1;
        Vector2 Beside(Vector2 from)
        {
            while (true)
            {
                Vector2 at = from + Vector2.FromAngle((float)(random.NextDouble() * Math.Tau)) * random.Next(150, 250);
                if (Session.Level.Visibility.LineOfSight(from, at) && !Session.Level.Visibility.IsInsideWall(at, 21)) return at;
            }
        }

        void Next()
        {
            if (++duel >= duels) return;
            (int a, int b) = pairs[duel % pairs.Length];
            Vector2[] spawns = Session.Level.PlayerSpawns.OrderBy(_ => random.Next()).Take(2).ToArray();
            if (Close(duel)) spawns[1] = Beside(spawns[0]);
            for (int i = 0; i < 2; i++)
            {
                two[i].Input.Controls = new BotControls(peaceful: false);
                two[i].NextLoadout = Loadout.WithPistol(i == duel / pairs.Length / 2 % 2 ? a : b);
                two[i].Respawn(spawns[i], 0);
            }
            (start, over) = (Session.Netcode.Tick, 0);
        }

        void Look()
        {
            if (duel >= duels) return;
            int tick = Session.Netcode.Tick;
            if (duel < 0 || over > 0 && tick > over + restTicks) { Next(); return; }
            if (over > 0) return;
            bool someoneDied = two.Any(p => !p.IsAlive);
            // Si se pierden, se vuelven a buscar.
            if ((tick - start) % 180 == 1)
                for (int i = 0; i < 2; i++) ((BotControls)two[i].Input.Controls).Hear(two[1 - i].Position);
            if (!someoneDied && tick - start < maxTicks) return;
            over = tick;
            Player winner = two.Count(p => p.IsAlive) == 1 ? two.First(p => p.IsAlive) : null;
            (int a, int b) = pairs[duel % pairs.Length];
            GD.Print($"DUELO {(Close(duel) ? "cerca" : "lejos")} {WeaponName(a)} {WeaponName(b)} {(winner == null ? "nadie" : WeaponName(winner.NextLoadout.First))} {two[0].Position.DistanceTo(two[1].Position):0} {(tick - start) / 60.0:0.0}");
        }
        GetTree().PhysicsFrame += Look;
        while (duel < duels) await Seconds(1);
        GetTree().PhysicsFrame -= Look;
        foreach (var (weapon, (fired, hit)) in shots) GD.Print($"PUNTERÍA {weapon} {fired} {hit}");
    }

    /// <summary>
    /// Con cada principal, duelos entre dos bots iguales salvo en que uno apunta siempre y el otro nunca, a la vista el
    /// uno del otro y a tres distancias. Dice a partir de dónde compensa. Con AIM=1 en tools/weapons-measure.sh.
    /// </summary>
    private async Task MeasureAiming()
    {
        const int maxTicks = 20 * 60, restTicks = 20;
        await Until("empieza la partida", () => Session != null && State == GameState.Playing && Session.Players.Count() == 2);
        foreach (string path in new[] { "World/Fog", "World/Effects", "UI/HUD", "Sound" }) Session.GetNode(path).ProcessMode = ProcessModeEnum.Disabled;
        GameSettings.Current.RespawnSeconds = 100000;
        Player[] two = Session.Players.ToArray();
        var random = new Random(LaunchOptions.Port);
        (int Near, int Far)[] bands = { (120, 200), (300, 420), (550, 800) };
        int[] guns = Mains.Prepend(Loadout.Pistol).ToArray();
        int duel = -1, kinds = guns.Length * bands.Length, duels = kinds * (LaunchOptions.Rounds ?? 50), start = 0, over = 0, aims = 0;

        (Vector2, Vector2) Places((int Near, int Far) band)
        {
            Rect2 map = Session.Level.Bounds.Value;
            bool Free(Vector2 at) => map.Grow(-40).HasPoint(at) && !Session.Level.Visibility.IsInsideWall(at, 21);
            while (true)
            {
                Vector2 a = map.Position + map.Size * new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                Vector2 b = a + Vector2.FromAngle((float)(random.NextDouble() * Math.Tau)) * random.Next(band.Near, band.Far);
                if (Free(a) && Free(b) && Session.Level.Visibility.LineOfSight(a, b)) return (a, b);
            }
        }
        void Look()
        {
            if (duel >= duels) return;
            int tick = Session.Netcode.Tick;
            if (duel < 0 || over > 0 && tick > over + restTicks)
            {
                if (++duel >= duels) return;
                (Vector2 a, Vector2 b) = Places(bands[duel % bands.Length]);
                aims = duel / kinds % 2;
                for (int i = 0; i < 2; i++)
                {
                    two[i].Input.Controls = new BotControls(peaceful: false) { Aims = i == aims ? BotControls.Aiming.Always : BotControls.Aiming.Never };
                    two[i].NextLoadout = new Loadout(guns[duel / bands.Length % guns.Length]);
                    two[i].Respawn(i == 0 ? a : b, 0);
                }
                (start, over) = (tick, 0);
                return;
            }
            if (over > 0 || two.All(p => p.IsAlive) && tick - start < maxTicks) return;
            over = tick;
            string winner = two.Count(p => p.IsAlive) != 1 ? "nadie" : two[aims].IsAlive ? "apunta" : "no";
            GD.Print($"APUNTAR {WeaponName(guns[duel / bands.Length % guns.Length])} {bands[duel % bands.Length].Near}-{bands[duel % bands.Length].Far} {winner} {(tick - start) / 60.0:0.0}");
        }
        GetTree().PhysicsFrame += Look;
        while (duel < duels) await Seconds(1);
        GetTree().PhysicsFrame -= Look;
    }

    private static string WeaponName(int weapon) => LoadoutScreen.Catalog[weapon].Id;
}
