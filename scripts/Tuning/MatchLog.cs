using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

/// <summary>
/// Resumen de una partida, para entender con números lo que se siente al jugar: cuánto
/// duran los duelos, a qué distancia son y si da tiempo a responder. Lo escribe el servidor.
/// </summary>
public class MatchLog
{
    private const double TicksPerSecond = 60, DuelGapSeconds = 5;

    private class Stats
    {
        public int Shots, Hits, Lives, Gadgets, Cuts, Dashes;
        public readonly Dictionary<string, int> ShotsBy = new(), HitsBy = new(), KillsBy = new();
        public readonly List<double> FirstFight = new(), Lifetimes = new();
        public int BornTick, LastShotTick = -1, FirstDamageTick = -1, LastDamageTick = -1;
        public bool FoughtThisLife;
    }

    private readonly Dictionary<Player, Stats> _players = new();
    private readonly List<(double Seconds, float Distance, bool Answered, bool AlreadyHurt, string Killer, string Victim, string Weapon)> _deaths = new();
    private readonly List<string> _left = new();
    private int _start;
    // Muestras de cuánto humo hay: con alguno, cuántos en total y qué parte de la gente está a oscuras dentro de uno.
    private readonly Dictionary<Gadget, int> _kinds = new();
    private int _samples, _smoky, _clouds, _alive, _inside;
    /// <summary>Muertes que no son la baja de otro: por un bidón propio, por ejemplo.</summary>
    public int OwnDeaths { get; private set; }

    private Stats Of(Player p) => _players.TryGetValue(p, out var s) ? s : _players[p] = new Stats();
    private static double Seconds(int ticks) => ticks / TicksPerSecond;
    private static void Count(Dictionary<string, int> d, string key) => d[key] = d.GetValueOrDefault(key) + 1;

    public void Start(int tick)
    {
        _players.Clear();
        _deaths.Clear();
        _left.Clear();
        OwnDeaths = 0;
        _start = tick;
        _kinds.Clear();
        _samples = _smoky = _clouds = _alive = _inside = 0;
    }

    public void Born(Player player, int tick)
    {
        Stats s = Of(player);
        s.Lives++;
        s.BornTick = tick;
        s.FirstDamageTick = s.LastDamageTick = -1;
        s.FoughtThisLife = false;
    }

    public void Shot(Player player, int tick)
    {
        Stats s = Of(player);
        // Con varios proyectiles por disparo, cada uno puede dar.
        s.Shots += player.Weapons.Current.Pellets;
        s.LastShotTick = tick;
        string weapon = player.Weapons.Current.DisplayName;
        s.ShotsBy[weapon] = s.ShotsBy.GetValueOrDefault(weapon) + player.Weapons.Current.Pellets;
    }

    /// <summary>Humos que han tapado a alguien en lo que va de partida.</summary>
    public int Cuts => _players.Values.Sum(s => s.Cuts);

    /// <summary>Lo que hay en un momento cualquiera.</summary>
    /// <param name="inside">De los vivos, cuántos están dentro de un humo.</param>
    public void Look(int clouds, int alive, int inside)
    {
        _samples++;
        if (clouds > 0) _smoky++;
        (_clouds, _alive, _inside) = (_clouds + clouds, _alive + alive, _inside + inside);
    }

    /// <summary>Cuánto se usan y cuánto tapan, en una línea.</summary>
    public string Pace(int tick)
    {
        int uses = _players.Values.Sum(s => s.Gadgets), lives = _players.Values.Sum(s => s.Lives);
        string kinds = string.Join(", ", _kinds.OrderBy(k => k.Key).Select(k => $"{GadgetInfo.Title(k.Key).ToLower()} {k.Value}"));
        return $"{uses} ({kinds}) en {N(Seconds(tick - _start), "0")} s ({N(uses * 60 / Math.Max(1, Seconds(tick - _start)))} por minuto, {N(uses / (double)Math.Max(1, lives), "0.00")} por vida), {Cuts} taparon a alguien; " +
            $"con humo el {Percent(_smoky, _samples)} del tiempo, {N(_clouds / (double)Math.Max(1, _samples), "0.00")} nubes de media, dentro de una el {Percent(_inside, _alive)} de la gente";
    }

    public void GadgetUsed(Player player, Gadget gadget)
    {
        Of(player).Gadgets++;
        _kinds[gadget] = _kinds.GetValueOrDefault(gadget) + 1;
    }
    public void Dashed(Player player) => Of(player).Dashes++;
    /// <summary>Un humo suyo ha tapado la vista a alguien.</summary>
    public void SmokeCut(Player owner) => Of(owner).Cuts++;

    public void Hit(Player attacker, Player victim, WeaponData weapon, int tick)
    {
        Stats a = Of(attacker), v = Of(victim);
        a.Hits++;
        Count(a.HitsBy, weapon.DisplayName);
        // Si hace rato que no le daban, empieza otro duelo.
        if (v.FirstDamageTick < 0 || Seconds(tick - v.LastDamageTick) > DuelGapSeconds) v.FirstDamageTick = tick;
        v.LastDamageTick = tick;
        foreach (Stats s in new[] { a, v })
        {
            if (s.FoughtThisLife) continue;
            s.FoughtThisLife = true;
            s.FirstFight.Add(Seconds(tick - s.BornTick));
        }
    }

    public void Death(Player victim, Player killer, WeaponData weapon, int tick)
    {
        if (killer == null || killer == victim) OwnDeaths++;
        Stats v = Of(victim);
        v.Lifetimes.Add(Seconds(tick - v.BornTick));
        if (killer == null || weapon == null) return;
        Count(Of(killer).KillsBy, weapon.DisplayName);
        _deaths.Add((Seconds(tick - v.FirstDamageTick), killer.Position.DistanceTo(victim.Position),
            v.LastShotTick >= v.FirstDamageTick, v.FirstDamageTick == tick && weapon.Damage < Player.MaxHealth, killer.DisplayName, victim.DisplayName, weapon.DisplayName));
    }

    private static string N(double v, string format = "0.0") => v.ToString(format, CultureInfo.InvariantCulture);
    private static string Median(IEnumerable<double> values, string format = "0.0")
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? "-" : N(sorted[sorted.Count / 2], format);
    }
    private static string Percent(int part, int total) => total == 0 ? "-" : $"{100 * part / total} %";

    /// <summary>Lo de un jugador, con un renglón por arma.</summary>
    private string Line(Player p)
    {
        var text = new StringBuilder();
        Stats s = Of(p);
        text.AppendLine($"  {p.DisplayName}: {p.Kills} bajas, {p.Deaths} muertes, puntería {Percent(s.Hits, s.Shots)} ({s.Hits}/{s.Shots}), " +
            $"vida media {(s.Lifetimes.Count == 0 ? "-" : N(s.Lifetimes.Average()))} s, primer combate a los {Median(s.FirstFight)} s de aparecer");
        foreach (string weapon in s.ShotsBy.Keys.OrderBy(k => k))
            text.AppendLine($"    {weapon}: {s.ShotsBy[weapon]} disparos, puntería {Percent(s.HitsBy.GetValueOrDefault(weapon), s.ShotsBy[weapon])}, {s.KillsBy.GetValueOrDefault(weapon)} bajas");
        if (s.Gadgets > 0) text.AppendLine($"    Aparatos: {Used(s.Gadgets, s.Lives, s.Cuts)}");
        return text.ToString();
    }

    private static string Used(int uses, int lives, int cuts) => $"{uses} usos en {lives} vidas ({N(uses / (double)Math.Max(1, lives), "0.00")} por vida), {cuts} humos taparon a alguien";

    /// <summary>Lo de las personas aparte: los bots los usan a su manera y no dicen si gustan.</summary>
    private string Gadgets(bool bots)
    {
        var who = _players.Where(p => p.Key.PeerId < 0 == bots).Select(p => p.Value).ToList();
        return who.Count == 0 ? "-" : Used(who.Sum(s => s.Gadgets), who.Sum(s => s.Lives), who.Sum(s => s.Cuts));
    }

    private string Dashes(bool bots)
    {
        var who = _players.Where(p => p.Key.PeerId < 0 == bots).Select(p => p.Value).ToList();
        int uses = who.Sum(s => s.Dashes), lives = who.Sum(s => s.Lives);
        return who.Count == 0 ? "-" : $"{uses} en {lives} vidas ({N(uses / (double)Math.Max(1, lives), "0.00")} por vida)";
    }

    /// <summary>Guarda lo de quien se va antes de acabar.</summary>
    public void Left(Player player)
    {
        if (_players.ContainsKey(player)) _left.Add(Line(player).Replace($"  {player.DisplayName}:", $"  {player.DisplayName} (se fue):"));
    }

    public string Report(int tick, IEnumerable<Player> ranking, IReadOnlyDictionary<string, float> settings)
    {
        // Rematar a quien ya venía herido de otra pelea no dice cuánto dura un duelo.
        var fresh = _deaths.Where(d => !d.AlreadyHurt).ToList();

        var text = new StringBuilder();
        text.AppendLine($"Partida de {N(Seconds(tick - _start), "0")} s, {_deaths.Count} muertes");
        text.AppendLine();
        text.AppendLine("DUELOS (valor central)");
        text.AppendLine($"  Del primer impacto a la muerte: {Median(fresh.Select(d => d.Seconds), "0.00")} s");
        text.AppendLine($"  Distancia: {Median(_deaths.Select(d => (double)d.Distance), "0")} px");
        text.AppendLine($"  Víctimas que llegaron a disparar tras el primer impacto: {Percent(fresh.Count(d => d.Answered), fresh.Count)}");
        text.AppendLine();
        text.AppendLine("APARATOS");
        text.AppendLine($"  Ritmo: {Pace(tick)}");
        text.AppendLine($"  Personas: {Gadgets(bots: false)}");
        text.AppendLine($"  Bots: {Gadgets(bots: true)}");
        text.AppendLine();
        text.AppendLine("IMPULSOS (prueba)");
        text.AppendLine($"  Personas: {Dashes(bots: false)}");
        text.AppendLine($"  Bots: {Dashes(bots: true)}");
        text.AppendLine();
        text.AppendLine("JUGADORES");
        foreach (Player p in ranking) text.Append(Line(p));
        foreach (string line in _left) text.Append(line);
        text.AppendLine();
        text.AppendLine("MUERTES");
        foreach (var d in _deaths)
            text.AppendLine($"  {d.Killer} mata a {d.Victim} con {d.Weapon} a {N(d.Distance, "0")} px en {N(d.Seconds, "0.00")} s{(d.AlreadyHurt ? ", ya venía herido" : d.Answered ? "" : ", sin respuesta")}");
        text.AppendLine();
        text.AppendLine("VALORES");
        foreach (var (key, value) in settings) text.AppendLine($"  {key} = {N(value, "0.###")}");
        return text.ToString();
    }

    public static void Write(string report)
    {
        string folder = System.IO.Path.Combine(LaunchOptions.PlaytestDir, "playtests");
        System.IO.Directory.CreateDirectory(folder);
        string path = System.IO.Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
        System.IO.File.WriteAllText(path, report);
        GD.Print($"MatchLog: {path}");
    }
}
