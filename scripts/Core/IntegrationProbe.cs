using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ZombieBox.Netcode;

/// <summary>
/// Prueba de integración dentro del juego real. Cada proceso sigue su guion y termina con
/// código 0 si todo se cumple o 1 si algo falla. Se lanza con tools/integration.sh.
/// </summary>
public partial class IntegrationProbe : Node
{
    private const double StepTimeout = 30;
    /// <summary>Morir ante los zombis puede llevar dos oleadas, y en las máquinas de GitHub con macOS van despacio.</summary>
    private const double ZombiesEndTimeout = 150;
    private static double MatchTimeout => (LaunchOptions.MatchSeconds ?? 60) + 60;
    private SessionSystem Session => GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private GameState State => Session.GetNode<GameStateManager>("Managers/GameStateManager").CurrentState;
    private Player Me => Session?.Players.FirstOrDefault(p => p.Name == Multiplayer.GetUniqueId().ToString());
    private int Count(string group) => GetTree().GetNodesInGroup(group).Count;

    public override async void _Ready()
    {
        try
        {
            switch (LaunchOptions.Probe)
            {
                case "server": await Server(); break;
                case "stays": await Client(leavesAfterRestart: false); break;
                case "leaves": await Client(leavesAfterRestart: true); break;
                case "dm-server": await DeathmatchServer(); break;
                case "dm-asks": await DeathmatchClient(asksRematch: true); break;
                case "dm-1": case "dm-2": case "dm-3": case "dm-4": case "dm-5": case "dm-6": case "dm-7":
                    await DeathmatchClient(asksRematch: false); break;
                case "tdm-server": await TeamServer(); break;
                case "tdm-1": case "tdm-2": case "tdm-3": case "tdm-4": case "tdm-5": case "tdm-6": case "tdm-7": case "tdm-8": await TeamClient(); break;
                case "screens-rounds": await RoundScreens(); break;
                case "screens-smoke": await SmokeScreens(); break;
                case "screens-flash": await FlashScreens(); break;
                case "ls-server": await RoundsServer(); break;
                case "ls-late": await RoundsClient(late: true); break;
                case "ls-leaves": await RoundsClient(leaves: true); break;
                case "ls-1": case "ls-2": case "ls-3": case "ls-4": case "ls-5": case "ls-6": case "ls-7": case "ls-8": await RoundsClient(); break;
                case "screens-teams": await TeamScreens(); break;
                case "screens-marks": await MarkScreens(); break;
                case "screens-raffle": await RaffleScreens(); break;
                case "bots-server": await BotsServer(); break;
                case "bots-1": await BotsClient(asks: false); break;
                case "bots-2": await BotsClient(asks: true); break;
                case "raffle-server": await RaffleServer(); break;
                case "raffle-1": case "raffle-2": await RaffleClient(); break;
                case "raffle-late": await RaffleClient(late: true); break;
                case "dm-full": await FullServer(); break;
                case "old-version": await OldVersion(); break;
                case "no-server": await NoServer(); break;
                case "screens": await Screens(); break;
                case "menus": await new MenuFilm(this).Run(); break;
                case "medals": await Medals(); break;
                case "keys": await Keys(); break;
                case "camera": await CameraModes(); break;
                case "obj-server": await ObjectiveServer(); break;
                case "obj-client": await ObjectiveClient(); break;
                case "online-lead": await OnlineLead(); break;
                case "online-mate": await OnlineMate(); break;
                case "online-intruder": await OnlineIntruder(); break;
                case "single": await SinglePlayer(); break;
                case "practice": await Practice(); break;
                case "z-server": await WavesServer(); break;
                case "z-1": case "z-2": case "z-3": case "z-4": await WavesClient(); break;
                case "z-measure": await MeasureWaves(); break;
                case "z-chain": await ChainsAndDoll(); break;
                case "ttk-measure": await MeasureTimeToKill(); break;
                case "aim-measure": await MeasureAiming(); break;
                case "duel-measure": await MeasureDuels(); break;
                case "screens-zombies": await ZombieScreens(); break;
                case "g-measure": await MeasureGadgets(); break;
                case "measure": await Measure(); break;
                case "peek-server": await new DashProbe(this).Serve(); break;
                case "peek-pops": new DashProbe(this).CountPops(Math.Max(1, LaunchOptions.Rounds ?? 13)); break;
                case "dash-corners": await new DashProbe(this).CountCaught(); break;
                case "peek": await new DashProbe(this).Play(); break;
                case "film": await new Film(this).Run(); break;
                case "replay": await new ReplayShots(this).Run(); break;
                case "gadgets3d": await new GadgetFilm(this).Run(); break;
                case "throws3d": await new ThrowFilm(this).Throws(); break;
                case "hits3d": await new ThrowFilm(this).Hits(); break;
                case "tricks3d": await new TrickFilm(this).Run(); break;
                case "guns3d": await new GunFilm(this).Run(); break;
                case "dash3d": await new DashFilm(this).Run(); break;
                case "aim3d": await new AimFilm(this).Run(); break;
                case "wild3d": await new WildFilm(this).Run(); break;
                case "moments": await new MomentFilm(this).Run(); break;
                case "return-server": await ReturnServer(); break;
                case "return-client": await ReturnClient(); break;
                default: throw new Exception($"prueba desconocida: {LaunchOptions.Probe}");
            }
            GD.Print($"PROBE {LaunchOptions.Probe}: OK");
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            GD.Print($"PROBE {LaunchOptions.Probe}: FAIL {e.Message}");
            // Quedarse sin partida a medias (se corta la conexión) salta donde menos se espera: que se vea dónde.
            if (e is NullReferenceException) GD.Print($"{(Session == null ? "No hay partida: se ha cortado la conexión. " : "")}{e.StackTrace}");
            GetTree().Quit(1);
        }
    }

    private async Task Server()
    {
        await Until("empieza con dos jugadores", () => Session != null && State == GameState.Playing && Session.Players.Count() == 2);
        await Until("aparecen enemigos", () => Count("enemies") > 0);
        await Until("acaba al morir todos", () => State == GameState.GameOver && Session.AlivePlayers == 0, ZombiesEndTimeout);
        await Until("se reinicia con los dos vivos", () => State == GameState.Playing && Session.AlivePlayers == 2);
        await Until("descuenta al que se va", () => Session.Players.Count() == 1 && Session.AlivePlayers == 1);
        await Until("acaba al morir el que queda", () => State == GameState.GameOver, ZombiesEndTimeout);
        await Until("vuelve a la sala al quedarse vacío", () => State == GameState.WaitingToStart && Session.Players.Count() == 0 && Count("enemies") == 0);
    }

    private async Task Client(bool leavesAfterRestart)
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        await MovesAndSeesOther();
        await Until("recibe enemigos", () => Count("enemies") > 0);
        await Until("ve el final", () => State == GameState.GameOver && !Me.IsAlive, ZombiesEndTimeout);

        if (leavesAfterRestart)
        {
            // Si se pide al instante, el otro cliente puede no llegar a ver el final.
            await Seconds(2);
            Session.RequestRestart();
        }
        await Until("vuelve a jugar sin reconectar", () => State == GameState.Playing && Me.IsAlive && Me.Health == Player.MaxHealth);
        if (leavesAfterRestart) { await Seconds(1); return; }

        await Until("desaparece quien se va", () => Session.Players.Count() == 1);
        await Until("ve el segundo final", () => State == GameState.GameOver, ZombiesEndTimeout);
    }

    /// <summary>Cuatro que se defienden. Se juega hasta que caen o hasta superar unas cuantas oleadas.</summary>
    private async Task WavesServer()
    {
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        int first = 0, kinds = 0, most = 0, falls = 0, saved = 0, eventsSeen = 0, holders = 0, lastHolder = 0, value = 0;
        var down = new System.Collections.Generic.HashSet<Player>();
        double until = Time.GetTicksMsec() / 1000.0 + (LaunchOptions.MatchSeconds ?? 60);
        // En las fáciles nadie caería: así se prueba siempre que un compañero lo levanta.
        bool easy = LaunchOptions.Wave < 5;
        await Until("se juegan oleadas", () =>
        {
            if (easy && falls == 0 && Session.GameState.Wave > 0) Session.Players.First().TakeDamage(new DamageInfo(500, null, Vector2.Zero));
            if (first == 0) first = Session.GameState.Wave;
            foreach (Enemy e in Session.Enemies.All) kinds |= 1 << Array.IndexOf(EnemyKind.All, e.Kind);
            most = Math.Max(most, Session.Enemies.All.Count());
            GameStateManager now = Session.GameState;
            eventsSeen |= 1 << now.Event;
            if (now.EventHolder != lastHolder && (lastHolder = now.EventHolder) != 0) holders++;
            value = Math.Max(value, now.EventValue);
            foreach (Player p in Session.Players)
                if (p.Downed) { if (down.Add(p)) falls++; }
                else if (down.Remove(p) && p.Standing) saved++;
            return State == GameState.GameOver || Time.GetTicksMsec() / 1000.0 > until;
        }, 180);
        GD.Print($"RESULT server {Session.Netcode.Stats}");
        GD.Print($"OLEADAS de {first} a {Session.GameState.Wave}, hasta {most} a la vez, tipos {Convert.ToString(kinds, 2)}, bajas {string.Join(" ", Session.Players.Select(p => $"{p.Kills}/{p.Deaths}/{p.Points}"))}");
        GD.Print($"CAÍDAS {falls}, reanimados {saved}");
        GD.Print($"EVENTOS {Convert.ToString(eventsSeen >> 1, 2)}, cambia de manos {holders} veces, valor máximo {value}");
        if (LaunchOptions.Event != null) Check("se juega el evento", eventsSeen > 1 && (holders + value > 0 || WaveTheme.All.Any(t => t.Id == LaunchOptions.Event)));
        if (easy) Check("levantan al que cae", saved > 0);
        GD.Print($"COMPRAS puertas {Convert.ToString(Session.GameState.Doors, 2)}, armas {string.Join(" ", Session.Players.Select(p => p.Weapons.Carried))}, ventajas {string.Join(" ", Session.Players.Select(p => (Perk)p.Perks))}");
        Check("caen enemigos y dan puntos", Session.Players.Sum(p => p.Kills) > 0 && (LaunchOptions.Points > 0 || Session.Players.Any(p => p.Points > 0 || p.Weapons.Carried.Count == 2)));
        Check("nadie gasta lo que no tiene", Session.Players.All(p => p.Points >= 0));
        // En las difíciles los bots bastante tienen con defenderse.
        if (LaunchOptions.Points > 0 && easy) Check("se compra y se abre camino", Session.GameState.Doors != 0 && Session.Players.Any(p => p.Weapons.Carried.Count == 2));
        await Until("se van todos", () => State == GameState.WaitingToStart, 60);
    }

    private async Task WavesClient()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        await Until("veo la oleada", () => Session.GameState.Wave > 0);
        await Until("veo enemigos", () => Session.Enemies.All.Any(e => e.Visible));
        bool hidden = false, inside = false, eventSeen = false;
        double until = Time.GetTicksMsec() / 1000.0 + LaunchOptions.Seconds;
        await Until("juego un rato", () =>
        {
            hidden |= Session.Enemies.All.Any(e => !e.Visible);
            eventSeen |= Session.GameState.Event != 0;
            inside |= Session.Enemies.All.Any(e => e.Visible && Session.Level.Visibility.IsInsideWall(e.Position));
            return State == GameState.GameOver || Time.GetTicksMsec() / 1000.0 > until;
        }, 120);
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        Check("veo el evento", LaunchOptions.Event == null || eventSeen);
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("no recibo a ningún enemigo oculto", hidden && Session.Netcode.Stats.Leaks == 0);
        Check("ninguno atraviesa paredes", !inside);
        GD.Print("SONIDOS " + string.Join(" ", Session.Sound.Played.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
        Check("suena la oleada", Session.Sound.Played.ContainsKey("wave"));
        GD.Print($"LOGROS {string.Join(", ", Session.EarnedNow)}");
    }

    /// <summary>Partidas enteras de bots, tan rápido como se pueda. Cuenta en ticks, no en segundos de verdad. Lo usa tools/zombies-measure.sh.</summary>
    private async Task MeasureWaves()
    {
        const int near = 500, maxTicks = 90 * 60 * 60; // entre cuatro, alguna pasa de media hora
        int matches = LaunchOptions.Rounds ?? 10;
        var reached = new System.Collections.Generic.List<int>();
        var firsts = EnemyKind.All.Select(_ => new System.Collections.Generic.List<double>()).ToArray();
        var waves = new System.Collections.Generic.SortedDictionary<int, System.Collections.Generic.List<(double Seconds, double Empty, double Calm, int Near, int Falls, bool Lost)>>();
        for (int match = 0; match < matches; match++)
        {
            await Until("empieza la partida", () => Session != null && State == GameState.Playing);
            // Lo que solo se dibuja u oye no cambia nada y es lo que más tarda.
            foreach (string path in new[] { "World/Fog", "World/Effects", "UI/HUD", "Sound" }) Session.GetNode(path).ProcessMode = ProcessModeEnum.Disabled;
            if (Me.Input.Controls is not BotControls) Me.Input.Controls = new BotControls(peaceful: false, plansGadgets: true);
            int start = Session.Netcode.Tick, began = start, wave = 0, empty = 0, calm = 0, mostEmpty = 0, mostCalm = 0, mostNear = 0, falls = 0;
            var seen = new bool[EnemyKind.All.Length];
            var down = new System.Collections.Generic.HashSet<Player>();
            void Close(bool lost)
            {
                if (wave == 0) return;
                if (!waves.TryGetValue(wave, out var list)) waves[wave] = list = new();
                list.Add(((Session.Netcode.Tick - began) / 60.0, mostEmpty / 60.0, mostCalm / 60.0, mostNear, falls, lost));
                wave = 0;
            }
            void Look()
            {
                if (State != GameState.Playing) return;
                if (Session.GameState.Resting) { Close(false); return; }
                if (wave == 0) (wave, began, empty, calm, mostEmpty, mostCalm, mostNear, falls) = (Session.GameState.Wave, Session.Netcode.Tick, 0, 0, 0, 0, 0, 0);
                var enemies = Session.Enemies.All.ToList();
                foreach (Enemy e in enemies)
                {
                    int kind = Array.IndexOf(EnemyKind.All, e.Kind);
                    if (!seen[kind]) firsts[kind].Add((Session.Netcode.Tick - start) / 60.0);
                    seen[kind] = true;
                }
                int close = enemies.Count(e => Session.Players.Any(p => p.Standing && p.Position.DistanceTo(e.Position) < near));
                mostEmpty = Math.Max(mostEmpty, empty = enemies.Count == 0 ? empty + 1 : 0);
                mostCalm = Math.Max(mostCalm, calm = close == 0 ? calm + 1 : 0);
                mostNear = Math.Max(mostNear, close);
                foreach (Player p in Session.Players)
                    if (!p.Downed) down.Remove(p);
                    else if (down.Add(p)) falls++;
            }
            // Sin esperar a cada frame: con cientos de miles de esperas, Godot acaba fallando.
            GetTree().PhysicsFrame += Look;
            while (State == GameState.Playing && Session.Netcode.Tick - start < maxTicks) await Seconds(1);
            GetTree().PhysicsFrame -= Look;
            reached.Add(Session.GameState.Wave);
            Close(true);
            Check("la partida acaba", State == GameState.GameOver);
            Session.RequestRestart();
        }
        reached.Sort();
        GD.Print($"MEDIDA oleada alcanzada: {string.Join(" ", reached)} (media {reached.Average():0.0})");
        GD.Print($"MEDIDA muñecos lanzados: {Session.Dolls.Thrown}, humos: {Session.Gadgets.Thrown}");
        for (int k = 0; k < firsts.Length; k++) GD.Print($"MEDIDA {EnemyKind.All[k].Title}: lo ven en {firsts[k].Count} de {matches}, a los {(firsts[k].Count == 0 ? 0 : firsts[k].Average()):0} s");
        GD.Print("MEDIDA oleada | partidas | acaban aquí | dura | caídas | sin enemigos, máx | sin nadie cerca, máx | cerca a la vez, máx");
        foreach (var (wave, all) in waves)
            GD.Print($"MEDIDA {wave} | {all.Count} | {all.Count(w => w.Lost)} | {all.Average(w => w.Seconds):0} s | {all.Average(w => w.Falls):0.0} | {all.Average(w => w.Empty):0.0} s | {all.Average(w => w.Calm):0.0} s | {all.Average(w => w.Near):0}");
    }

    /// <summary>Servidor: apunta si alguien tiene otra vez un aparato antes de que le toque, muera o lo cambie de hueco. Devuelve quiénes, para mirarlo al acabar.</summary>
    private Func<string> WatchRecharge()
    {
        // Cuándo le toca a cada uno.
        var due = new System.Collections.Generic.Dictionary<(int, Gadget), int>();
        var left = new System.Collections.Generic.Dictionary<Player, GadgetSlots>();
        var early = new System.Collections.Generic.List<string>();
        // Antes del primer uso se guarda lo que llevaba: así se sabe cuál ha gastado.
        void Look()
        {
            if (Session == null || State != GameState.Playing) return;
            foreach (Player p in Session.Players)
            {
                GadgetSlots before = left.GetValueOrDefault(p), now = left[p] = p.Gadgets;
                foreach (int slot in new[] { 1, 2 })
                {
                    Gadget gadget = now[slot];
                    if (gadget == Gadget.None || now.Left(slot) == 0 || new[] { 1, 2 }.Any(s => before[s] == gadget && before.Left(s) > 0)) continue;
                    if (due.TryGetValue((p.PeerId, gadget), out int at) && at != GadgetSlots.NextTurn && Session.Netcode.Tick + 1 < at)
                        early.Add($"{p.DisplayName} ({p.PeerId}) tiene {GadgetInfo.Title(gadget)} en el tick {Session.Netcode.Tick} y le tocaba en el {at}: {before} -> {now}");
                }
            }
        }
        GetTree().PhysicsFrame += Look;
        Session.Netcode.GadgetUsed += (p, gadget) => due[(p.PeerId, gadget)] = Session.Mode.BackAt(gadget, Session.Netcode.Tick);
        // Si se la rompen, la espera empieza entonces.
        Session.Cameras.Broke += camera => due[(camera.Owner, Gadget.Camera)] = Session.Mode.BackIfEnds(Gadget.Camera, Session.Netcode.Tick);
        return () => string.Join("; ", early);
    }

    /// <summary>Servidor: qué parte del mapa se pisa, y dónde se ha quedado alguien 5 s queriendo andar sin salir de una casilla a la redonda.</summary>
    private Func<string> WatchWalks()
    {
        var moves = new System.Collections.Generic.Dictionary<Player, Vector2>();
        var anchors = new System.Collections.Generic.Dictionary<Player, (Vector2 At, int Ticks)>();
        var walked = new System.Collections.Generic.HashSet<Vector2I>();
        var stuck = new System.Collections.Generic.List<string>();
        bool done = false;
        void Look()
        {
            if (done || Session == null || State != GameState.Playing) return;
            foreach (Player p in Session.Players)
            {
                if (p.Input.Controls is not Puppet)
                {
                    IControlSource bot = p.Input.Controls;
                    p.Input.Controls = new Puppet(player =>
                    {
                        ControlState state = bot.Read(player);
                        moves[player] = state.Move;
                        return state;
                    });
                }
                if (!p.IsAlive || !anchors.TryGetValue(p, out var anchor) || anchor.At.DistanceTo(p.Position) > TextLevel.Cell)
                {
                    anchors[p] = (p.Position, 0);
                    continue;
                }
                walked.Add((Vector2I)(p.Position / TextLevel.Cell).Floor());
                if (moves.GetValueOrDefault(p).Length() < 0.5f) continue;
                anchors[p] = (anchor.At, anchor.Ticks + 1);
                if (anchor.Ticks + 1 == 5 * Engine.PhysicsTicksPerSecond) stuck.Add($"{(Vector2I)(p.Position / TextLevel.Cell).Floor()}");
            }
        }
        GetTree().PhysicsFrame += Look;
        return () =>
        {
            done = true;
            GetTree().PhysicsFrame -= Look;
            int free = ((TextLevel)Session.Level).Layout.Count(c => c != '#' && c != '\n');
            return $"se pisa el {100 * walked.Count / free} % del mapa, atascados {stuck.Count} {string.Join(" ", stuck)}".Trim();
        };
    }

    /// <summary>Partidas enteras de bots a toda velocidad: cuántos aparatos se lanzan, cuánto humo hay, cuánto mapa se pisa y si alguien se atasca. Lo usa tools/gadgets-measure.sh.</summary>
    private async Task MeasureGadgets()
    {
        for (int match = 0; match < (LaunchOptions.Rounds ?? 2); match++)
        {
            await Until("empieza la partida", () => Session != null && State == GameState.Playing);
            foreach (string path in new[] { "World/Fog", "World/Effects", "UI/HUD", "Sound" }) Session.GetNode(path).ProcessMode = ProcessModeEnum.Disabled;
            if (Me.Input.Controls is KeyboardMouseControls) Me.Input.Controls = new BotControls(peaceful: false, plansGadgets: true);
            int start = Session.Netcode.Tick;
            Func<string> early = WatchRecharge(), walks = WatchWalks();
            while (State == GameState.Playing && Session.Netcode.Tick - start < 30 * 60 * 60) await Seconds(1);
            string score = Session.Mode.HasTeams ? $"{Session.GameState.TeamScores}" : $"{Session.Mode.Score(Session.Ranking.First())}";
            GD.Print($"MEDIDA {GameMode.TitleOf(Session.Setup.Mode)} en {Session.Setup.Map}, {score}: {Session.Log.Pace(Session.Netcode.Tick)}; {walks()}");
            Check($"nadie recupera un aparato antes de tiempo {early()}".Trim(), early() == "");
            Session.RequestRestart();
        }
    }

    /// <summary>Lo que se ve en Zombies.</summary>
    private async Task ZombieScreens()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        await Seconds(1.5);
        await Shot("zombies-inicio");
        if (LaunchOptions.Event == null)
        {
            await Until("compran", () => Session.GameState.Doors != 0, 40);
            await Shot("zombies-compras");
            await Until("me rodean", () => Session.Enemies.All.Count(e => e.Visible && e.Modulate.A > 0.8f && e.Position.DistanceTo(Me.Position) < 500) >= 4, 60);
            await Shot("zombies-oleada");
        }
        if (LaunchOptions.Event != null)
        {
            await Until("se anuncia el evento", () => Session.GameState.Event != 0, 60);
            await Seconds(1);
            await Shot($"evento-{LaunchOptions.Event}-anuncio");
            if (WaveTheme.All.Any(t => t.Id == LaunchOptions.Event)) await Until("llegan", () => Session.Enemies.All.Count(e => e.Visible && e.Modulate.A > 0.8f && e.Position.DistanceTo(Me.Position) < 500) >= 3, 60);
            else
            {
                await Until("alguien participa", () => Session.GameState.EventHolder != 0 || LaunchOptions.Event == "zone" && Session.GameState.EventValue > 30, 60);
                await Seconds(3);
            }
            await Shot($"evento-{LaunchOptions.Event}");
        }
        await Until("alguien cae", () => Session.Players.Any(p => p.Downed), 120);
        await Shot("zombies-caido");
        await Until("acaba", () => State == GameState.GameOver, 180);
        await Until("salen los resultados", () => GameHud.ResultsShown, 15);
        await Seconds(1.2);
        await Shot("zombies-final");
    }

    private async Task MovesAndSeesOther()
    {
        Vector2 start = Me.GlobalPosition;
        await Until("me muevo", () => Me.GlobalPosition.DistanceTo(start) > 100);
        await Until("veo a otro jugador", () => Session.Players.Count() == 2);
        Player other = Session.Players.First(p => p != Me);
        Vector2 otherStart = other.GlobalPosition;
        float otherAim = other.Rotation;
        await Until("veo moverse y girar al otro", () => other.GlobalPosition.DistanceTo(otherStart) > 50 && other.Rotation != otherAim);
    }

    /// <summary>Juega un rato y escribe las medidas. Lo usa tools/netcode-bench.sh.</summary>
    private async Task Measure()
    {
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        await Seconds(3); // que se asienten los relojes
        Session.Netcode.ResetStats();
        await Seconds(LaunchOptions.Seconds);
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} {(LaunchOptions.Server ? "server" : "client")} {Session.Netcode.Stats}");
    }

    private async Task DeathmatchServer()
    {
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        await Until("aplico el ajuste que pide un cliente", () => GameSettings.Current.RespawnSeconds == 2);
        await Until("alguien muere", () => Session.Players.Any(p => p.Deaths > 0));
        await Until("alguien reaparece con toda la vida", () => Session.Players.Any(p => p.Deaths > 0 && p.IsAlive), 5);
        await Until("acaba al llegar al límite o al tiempo", () => State == GameState.GameOver, MatchTimeout);
        GD.Print($"RESULT server {Session.Netcode.Stats}");
        Check("cada muerte es la baja de otro o culpa suya", Session.Players.Sum(p => p.Kills) + Session.Log.OwnDeaths == Session.Players.Sum(p => p.Deaths));
        await Until("empieza la revancha a cero", () => State == GameState.Playing && Session.Players.All(p => p.IsAlive && p.Kills == 0 && p.Deaths == 0));
        await Until("se van todos", () => State == GameState.WaitingToStart);
    }

    private async Task DeathmatchClient(bool asksRematch)
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        Check("conozco el modo", Session.Mode is DeathmatchMode);
        await Until("el HUD está visible", () => Session.GetNode<HUD>("UI/HUD").IsNodeReady() && Session.ScoreLimit > 0);
        Check("cada jugador tiene su personaje", Session.Players.Select(p => p.Skin).Distinct().Count() == Session.Players.Count());
        Check("el HUD no tapa el ratón", !Session.GetNode<HUD>("UI/HUD").MouseBlockers().Any());
        await Until("el servidor me deja ajustar", () => Session.Tuning.Enabled);
        if (asksRematch)
        {
            Session.Tuning.Change("respawn", 2);
            Session.Tuning.Save();
        }
        await Until("me llega el ajuste", () => GameSettings.Current.RespawnSeconds == 2);
        await Until("acaba la partida", () => State == GameState.GameOver, MatchTimeout);
        await Seconds(1);
        // tools/integration.sh comprueba que todos ven el mismo marcador.
        GD.Print("RANKING " + string.Join(" ", Session.Ranking.Select(p => $"{p.Name}:{p.Kills}/{p.Deaths}")));
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("hay rivales ocultos y no recibo ninguno", Session.Netcode.Stats.HiddenRivals > 0 && Session.Netcode.Stats.Leaks == 0);
        GD.Print("SONIDOS " + string.Join(" ", Session.Sound.Played.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
        Check("suenan disparos, pasos e impactos", new[] { "step", "wall_hit", "match_start" }.All(Session.Sound.Played.ContainsKey) && new[] { "win", "lose", "match_end" }.Any(Session.Sound.Played.ContainsKey) && Session.Sound.Played.Keys.Any(SoundSystem.IsShot));
        if (asksRematch)
        {
            await Seconds(1);
            Session.RequestRestart();
        }
        await Until("empieza la revancha a cero", () => State == GameState.Playing && Me.IsAlive && Me.Kills == 0);
        await Seconds(1);
    }

    /// <summary>Con una bala silenciada sin dueño a la vista, saber quién la lleva sería saber quién dispara.</summary>
    private void CheckLoadouts()
    {
        var known = Session.Netcode.KnownLoadouts;
        Check("sé qué armas llevamos yo y los míos", Session.Players.Where(p => p == Me || p.IsMate(Me)).All(p => known.ContainsKey(p.PeerId) && known[p.PeerId] == p.Weapons.Carried));
        Check("no sé cuáles llevan mis rivales", Session.Players.Where(p => p != Me && !p.IsMate(Me)).All(p => !known.ContainsKey(p.PeerId) && p.Weapons.Carried == Loadout.Default));
    }

    private async Task TeamServer()
    {
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        int Size(int team) => Session.Players.Count(p => p.Team == team);
        Check("dos equipos iguales", Size(1) == Size(2) && Size(1) + Size(2) == Session.Players.Count());
        Player A(int team) => Session.Players.First(p => p.Team == team);
        Player mate = Session.Players.First(p => p.IsMate(A(1)));
        Check("solo se daña al rival", !Session.Mode.CanHit(A(1).PeerId, mate) && Session.Mode.CanHit(A(1).PeerId, A(2)));
        if (LaunchOptions.Gadgets > 0) await ClearASmoke();
        await Until("acaba", () => State == GameState.GameOver, MatchTimeout);
        GD.Print($"MARCAS servidor puestas={Session.Netcode.MarksPlaced} rechazadas={Session.Netcode.MarksRefused}");
        Check("se marca y se frena a quien abusa", Session.Netcode.MarksPlaced > 0 && Session.Netcode.MarksRefused > 0);
        GD.Print($"RESULT server {Session.Netcode.Stats}");
        Check("el equipo suma las bajas de los suyos", new[] { 1, 2 }.All(t => Session.Mode.TeamScore(t) == Session.Players.Where(p => p.Team == t).Sum(p => p.Kills)));
        Check("alguien ha puntuado", Session.Mode.TeamScore(1) + Session.Mode.TeamScore(2) > 0);
        PrintFlashes();
        // En la partida corta lo que llevan los bots es al azar: esto se exige en tools/teams8.sh, donde siempre hay de las dos cosas.
        if (LaunchOptions.Gadgets > 0)
        {
            Check("hay disparos de silenciada que no se han contado a quien no los veía", Session.Netcode.Stats.SilentUntold > 0);
            Check("las cegadoras ciegan", Session.Gadgets.Flashes.BlindedCount > 0);
        }
        await Until("se van todos", () => State == GameState.WaitingToStart);
    }

    /// <summary>Que una cegadora caiga en un humo es cuestión de suerte: aquí se lanza adrede desde quien tenga uno a tiro.</summary>
    private async Task ClearASmoke()
    {
        int next = 0;
        await Until("una cegadora deshace un humo", () =>
        {
            int tick = Session.Netcode.Tick;
            if (Session.Gadgets.Flashes.SmokesCleared > 0) return true;
            if (tick < next) return false;
            foreach (Smoke s in Session.Gadgets.Smokes.Where(s => s.RadiusAt(tick) == Smoke.Radius && s.PopTick + 300 > tick))
            {
                if (Session.Players.FirstOrDefault(p => p.IsAlive && p.Position.DistanceTo(s.Position) < 400 && Session.Level.Visibility.LineOfSight(p.Position, s.Position)) is not { } thrower) continue;
                Vector2 to = s.Position - thrower.Position;
                Session.Gadgets.Flashes.Throw(thrower, to.Angle(), to.Length(), tick);
                next = tick + 120;
                break;
            }
            return false;
        });
    }

    private async Task TeamClient()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Me.Team != 0);
        // El compañero se ve siempre, esté donde esté y mire a donde mire.
        await Until("veo a mis compañeros", () => Session.Players.Where(p => p.IsMate(Me) && p.IsAlive).ToList() is { Count: > 0 } mates && mates.All(p => p.Visible && p.Visuals.Clarity == 1), 5);
        if (LaunchOptions.Probe == "tdm-1") await MuteFromPause();
        var marks = new MarkProbe(Session);
        await Until("acaba la partida", () =>
        {
            if (State == GameState.Playing) marks.Step();
            return State == GameState.GameOver;
        }, MatchTimeout);
        GD.Print($"MARCAS {marks}");
        Check("las marcas llegan a los míos y a nadie más", marks.Mine > 0 && marks.Mates > 0 && marks.Rivals == 0);
        Check("nadie pasa de tres marcas en cinco segundos", marks.MostAtOnce <= MarkLimit.Most);
        Check("los muertos no marcan y nadie elige qué hay bajo su marca", marks.Forged == 0);
        Check("cegado no averiguo dónde están los rivales", marks.Betrayed == 0);
        await Seconds(1);
        GD.Print("RANKING " + string.Join(" ", Session.Ranking.Select(p => $"{p.Name}:{p.Team}:{p.Kills}/{p.Deaths}")) + $" {Session.GameState.TeamScores}");
        await Seconds(4); // quien se va desaparece del marcador de los que aún no lo han apuntado
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        CheckLoadouts();
        // Si volviera a hacerlo, un tirón dejaría al servidor sin comandos durante segundos (ver NetworkSystem.KeepEveryPacket).
        Check("la conexión no tira paquetes por su cuenta", ((ENetMultiplayerPeer)Multiplayer.MultiplayerPeer).GetPeer(1) is { } server
            && server.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottleDeceleration) == 0 && server.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottle) == ENetPacketPeer.PacketThrottleScale);
        GD.Print($"SILENCIADAS vistas={Session.Netcode.Silence.Seen} de paso={Session.Netcode.Silence.Passing}");
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("hay rivales ocultos y no recibo ninguno", Session.Netcode.Stats.HiddenRivals > 0 && Session.Netcode.Stats.Leaks == 0);
        // Cegado, Leaks cuenta también a quien llegue de más allá de lo cercano, sea rival o compañero.
        GD.Print($"PROBE {LaunchOptions.Probe}: estados recibidos cegado {Session.Netcode.Stats.BlindSnapshots}, lanzamientos y disparos {Session.Netcode.Stats.BlindNews}, vuelos de rivales comprobados {Session.Netcode.FlightsJudged}");
        CheckGadgetsAreSecret();
    }

    private async Task MuteFromPause()
    {
        bool AnyMuted() => Session.Players.Any(p => Session.Marks.IsMuted(p.PeerId));
        await Tap(Key.Escape);
        await ShotIfVisible("silenciar");
        await Click(Named("Silenciar las marcas de"));
        Check("desde la pausa silencio a un compañero", Session.Players.Count(p => Session.Marks.IsMuted(p.PeerId) && p.IsMate(Me)) == 1);
        await Click(Named("Volver a ver las marcas de"));
        Check("y vuelvo a oírlo", !AnyMuted());
        await Tap(Key.Escape);
    }

    /// <summary>Lo que ha mandado el servidor, no lo que se enseña.</summary>
    private void CheckGadgetsAreSecret()
    {
        var rivals = Session.Players.Where(p => p != Me && !Me.IsMate(p)).Select(p => p.PeerId).ToHashSet();
        Check("no sé qué les queda a mis rivales", !Session.Netcode.KnownGadgets.Any(rivals.Contains));
        Check("sé lo de mis compañeros", Session.Players.Where(p => Me.IsMate(p)).All(p => Session.Netcode.KnownGadgets.Contains(p.PeerId)));
    }

    /// <summary>Lo que se ve en una partida por equipos.</summary>
    private async Task TeamScreens()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Me.Team != 0);
        await Seconds(1.5);
        await Shot("equipos-inicio");
        await Until("un compañero ve a un rival que yo no", () => Me.IsAlive && Session.Players.Any(p => p.Team != Me.Team && p.Visible && p.ZIndex > 0 && p.Visuals.Clarity > 0.8f
            && Me.GetViewport().GetVisibleRect().Grow(-60).HasPoint(p.GetGlobalTransformWithCanvas().Origin)), 60);
        await Shot("equipos-vista-compartida");
        await Until("acaba la partida", () => State == GameState.GameOver, MatchTimeout);
        await Until("salen los resultados", () => GameHud.ResultsShown, 15);
        await Seconds(1.2);
        await Shot("equipos-resultados");
    }

    /// <summary>Marcas y rueda en Dominio, con la tecla simulada. Lo usa tools/marks.sh.</summary>
    private async Task MarkScreens()
    {
        PlayerSettings.Keys = KeyMap.Default;
        PlayerSettings.Keys.Apply();
        await Until("juego con compañeros", () => Me != null && State == GameState.Playing && Session.Players.Any(p => p.IsMate(Me)), 60);
        await Seconds(1);
        var got = new System.Collections.Generic.List<TeamMark>();
        Session.Netcode.MarkShown += got.Add;
        await Tap(Key.T);
        await Until("un toque marca", () => got.Count == 1 && got[0].Author == Me.PeerId, 3);
        // La tecla mantenida abre la rueda y sin elegir nada no marca.
        Press(Key.T, true);
        await Until("mantenerla abre la rueda", () => Session.Marks.Wheel != null, 3);
        await Seconds(0.1);
        Session.Marks.WheelOf = _ => new WheelView(GetViewport().GetVisibleRect().GetCenter(), MarkKind.Help);
        await ShotIfVisible("marcas-rueda");
        Session.Marks.WheelOf = _ => null;
        Press(Key.T, false);
        await Seconds(5.2);
        got.Clear();
        Vector2 middle = DominationMode.SpotsOf(Session.Level.PlayerSpawns, Session.Level.Visibility)[1];
        await Until("estoy vivo", () => Me.IsAlive);
        Session.Netcode.AskMark(MarkKind.Attack, Me.Position + (Session.Level.Bounds.Value.GetCenter() - Me.Position).LimitLength(200));
        // Con un rival a la vista dentro de la zona, lo marcado es el rival: se repite hasta que salga.
        int retry = 0;
        await Until("la zona se reconoce", () =>
        {
            if (Me.IsAlive && Session.Netcode.Tick >= retry)
            {
                if (retry > 0) GD.Print($"MARCAS zona: vuelvo a marcarla; han llegado {string.Join(", ", got.Select(m => m.Kind))}");
                retry = Session.Netcode.Tick + 120;
                Session.Netcode.AskMark(MarkKind.Here, middle + new Vector2(20, 0));
            }
            return got.Any(m => m.Kind == MarkKind.Goal && m.Position.DistanceTo(middle) < 2);
        }, 20);
        await ShotIfVisible("marcas-zona");
        // Quien esté peleando no viene: se repite hasta que alguno pueda.
        int again = Session.Netcode.Tick + 240;
        await Until("un compañero acude", () =>
        {
            if (Me.IsAlive && Session.Netcode.Tick >= again)
            {
                again += 240;
                Session.Netcode.AskMark(MarkKind.Attack, Me.Position);
            }
            return Session.Players.Any(p => p.IsMate(Me) && p.IsAlive && got.Any(m => p.Position.DistanceTo(m.Position) < 90));
        }, 40);
        await Seconds(5);
        got.Clear();
        int next = 0;
        await Until("marco a un rival", () =>
        {
            if (Me.IsAlive && Session.Netcode.Tick >= next && Session.Players.FirstOrDefault(p => p.Visible && p.IsAlive && p.Team != Me.Team && p.Visuals.Clarity > 0.9f) is { } rival)
            {
                next = Session.Netcode.Tick + 120;
                Session.Netcode.AskMark(MarkKind.Here, rival.Position);
            }
            return got.Any(m => m.Kind == MarkKind.Enemy);
        }, 60);
        await ShotIfVisible("marcas-enemigo");
        if (View3D.Current is not { } view) return;
        await MarkPictures();
        await MarkRunners(view, got);
    }

    /// <summary>En 3D, con el ratón sobre la cabeza o el pecho de rivales que corren y un toque lento. Lo que hay en el suelo detrás queda lejos.</summary>
    private async Task MarkRunners(View3D view, System.Collections.Generic.List<TeamMark> got)
    {
        const int wanted = 8;
        int tried = 0, hits = 0, next = 0;
        float behind = 0;
        bool Runs(Player p) => p.Visible && p.IsAlive && p.Team != Me.Team && view.Actors.ClarityOf(p) > 0.9f && p.Velocity.Length() > 150 && p.Position.DistanceTo(Me.Position) < 1400
            && GetViewport().GetVisibleRect().Grow(-120).HasPoint(view.OnScreen(view.Actors.PlaceOf(p), Space3D.GunHeight));
        double end = Time.GetTicksMsec() / 1000.0 + 150;
        while (tried < wanted && Time.GetTicksMsec() / 1000.0 < end && State == GameState.Playing)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!Me.IsAlive || Session.Netcode.Tick < next || Session.Players.FirstOrDefault(Runs) is not { } rival) continue;
            next = Session.Netcode.Tick + MarkLimit.Ticks / MarkLimit.Most + 20;
            got.Clear();
            Vector2 mouse = view.OnScreen(view.Actors.PlaceOf(rival), tried % 2 == 0 ? 88 : 50);
            float ground = view.Under(mouse, 0).DistanceTo(view.Actors.PlaceOf(rival));
            Point(mouse);
            Press(Key.T, true);
            await Seconds(0.05);
            bool still = rival.Visible && view.Actors.ClarityOf(rival) > 0.9f; // si se esconde justo al pulsar, ya no se le veía
            await Seconds(0.08);
            Press(Key.T, false);
            await Seconds(0.5);
            if (got.LastOrDefault(m => m.Author == Me.PeerId) is not { Author: not 0 } mark) continue;
            // Si uno de los dos ha caído a la vez, tampoco hay a quién señalar.
            if (!still || !Me.IsAlive || !rival.IsAlive || rival.Position.DistanceTo(mark.Position) > 300) continue;
            tried++;
            behind += ground;
            if (mark.Kind == MarkKind.Enemy) hits++;
            else GD.Print($"MARCAS 3D: {mark} con el rival en {rival.Position}");
            if (tried == 1) await Shot("marcas-enemigo-corriendo");
        }
        GD.Print($"RESULT en 3D, {hits} de {tried} toques sobre un rival que corre dicen «Enemigo»; el suelo bajo el ratón quedaba a {behind / Mathf.Max(1, tried):0} px");
        Check("señalo a quien corre apuntando a su cuerpo", tried >= wanted / 2 && hits == tried);
    }

    /// <summary>Solo el dibujo: marcas de cada clase cerca, y fuera de la pantalla hacia el reloj, el marcador y los aparatos.</summary>
    private async Task MarkPictures()
    {
        await Until("estoy vivo para las fotos", () => Me.IsAlive, 20);
        int[] authors = Session.Players.Select(p => p.PeerId).ToArray();
        // En una esquina del mapa, las de cerca se corren hacia el centro: el servidor no deja marcar fuera.
        Rect2 inside = Session.Level.Bounds.Value.Grow(-400);
        Vector2 around = Me.Position.Clamp(inside.Position, inside.End);
        void Put(int i, MarkKind kind, Vector2 offset, string what = "") => Session.Marks.Add(new TeamMark(authors[i % authors.Length], kind, around + offset, Session.Netcode.SeenTick, what));
        Point(GetViewport().GetVisibleRect().GetCenter() + new Vector2(200, 60));
        Session.Marks.Clear();
        Put(0, MarkKind.Here, new Vector2(230, -60));
        Put(1, MarkKind.Enemy, new Vector2(-240, 40));
        Put(2, MarkKind.Help, new Vector2(60, 220));
        Put(3, MarkKind.Coming, new Vector2(-150, -190));
        Put(4, MarkKind.Attack, new Vector2(330, 170));
        Put(5, MarkKind.Goal, new Vector2(-360, 220), "zona B");
        await Seconds(0.6);
        await Shot("marcas-tipos");
        await Tap(Key.Escape);
        await Seconds(0.3);
        await Shot("marcas-bajo-el-menu");
        await Tap(Key.Escape);
        Session.Marks.Clear();
        Put(0, MarkKind.Help, new Vector2(0, -4000));
        Put(1, MarkKind.Enemy, new Vector2(4000, 1700));
        Put(2, MarkKind.Goal, new Vector2(4000, -2100), "nuestra bandera");
        Put(3, MarkKind.Danger, new Vector2(-4000, 300));
        Put(4, MarkKind.Attack, new Vector2(-4000, 2200));
        Put(5, MarkKind.Coming, new Vector2(0, 4000));
        await Seconds(0.6);
        await Shot("marcas-borde");
        Session.Marks.Clear();
        // La flecha de la cámara espía, hacia los aparatos y hacia el reloj.
        var alert = Session.GetNode<CameraAlert>("UI/CameraAlert");
        alert.Sightings = () => new[] { new Vector2(4000, 2600), new Vector2(0, -4000), new Vector2(-4000, 0) }.Select(o => new CameraSighting(0, default, null, Me.Position + o, false, 2)).ToArray();
        await Seconds(0.3);
        await Shot("aviso-camara");
        alert.Sightings = () => Session.Cameras.Sightings;
        MedalPopup popup = Session.GetNode<HUD>("UI/HUD").Medals;
        popup.Show(new[] { Medal.IndexOf("surprise") });
        await Seconds(0.5);
        await Shot("medalla");
    }

    private async Task RoundsServer()
    {
        GameStateManager round = null;
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        round = Session.GameState;
        bool quiet = true;
        CountCameras();
        await Until("acaba la preparación", () =>
        {
            if (Session.Mode.CanShoot(Session.Netcode.Tick)) return true;
            quiet &= Session.Gadgets.Thrown == 0 && Session.Netcode.Stats.ServerShots == 0 && Session.Players.All(p => p.Health == Session.Mode.Card.Health || p.Health == 0 && p.Deaths == 0); // quien llega tarde espera caído
            return false;
        });
        Check("nadie ha disparado, lanzado humo ni recibido daño antes", quiet);
        // Lo que lleva cada bot es al azar, y puede no llevarlo nadie: solo se exige lo que llevan al menos dos.
        int carrying = Session.Players.Count(p => p.IsAlive && p.Gadgets.Has(Gadget.Camera)), flashes = Session.Players.Count(p => p.IsAlive && p.Gadgets.Has(Gadget.Flash));
        await UntilEveryoneSees();
        // Una ronda no puede durar más que la caja en cerrarse y lo que se tarda en morir fuera.
        double limit = round.RoundSeconds + 15;
        int played = 0;
        while (State == GameState.Playing)
        {
            await Until("acaba la ronda a tiempo", () => round.RoundOver || State != GameState.Playing, limit);
            played++;
            if (State != GameState.Playing) break;
            Check("queda uno o ninguno", Session.AlivePlayers <= 1);
            Check("puntúa quien queda vivo", round.RoundWinner == (Session.Players.FirstOrDefault(p => p.IsAlive)?.DisplayName ?? ""));
            await Until("empieza otra con todos vivos", () => !round.RoundOver && Session.Players.All(p => p.IsAlive && p.Health == Session.Mode.Card.Health) || State != GameState.Playing);
        }
        GD.Print($"PROBE ls-server: humos {Session.Gadgets.Thrown}, taparon a alguien {Session.Log.Cuts}");
        Check("quien cae recibe la repetición", Session.Netcode.ReplaysSent > 0);
        GD.Print($"PROBE ls-server: cámaras {Session.Cameras.Thrown}, rotas {_broken}, bajas que explican {_spied}, puestas en la preparación {_early}");
        // En todas las rondas: en la primera, con los relojes aún ajustándose, se pierden comandos.
        Check("las cámaras sí se ponen en la preparación", LaunchOptions.Card != null || carrying < 2 || _early > 0);
        Check("se ha lanzado humo", LaunchOptions.Card != null || Session.Gadgets.Thrown > 0);
        PrintFlashes();
        Check("se ha lanzado alguna cegadora", LaunchOptions.Card != null || flashes < 2 || Session.Gadgets.Flashes.Thrown > 0);
        GD.Print($"RESULT server rondas={played} {Session.Netcode.Stats}");
        Check("alguien llega al límite", Session.Ranking.First().Wins == Session.Mode.ScoreLimit);
        await Until("se van todos", () => State == GameState.WaitingToStart);
    }

    /// <summary>
    /// Servidor: en la primera ronda nadie cae hasta que empieza a cerrarse la caja, y hay un humo junto a cada uno.
    /// Así lo que miran los clientes no depende de cuánto aguanten los bots ni de qué aparatos les toquen.
    /// </summary>
    private async Task UntilEveryoneSees()
    {
        List<Player> playing = Session.Players.Where(p => p.IsAlive).ToList();
        if (Session.Mode.Card.GadgetUses > 0) foreach (Player p in playing) Session.Gadgets.Throw(p, p.Rotation, 150, Session.Netcode.Tick);
        void Hold() { foreach (Player p in playing) if (IsInstanceValid(p) && p.IsAlive) p.Health = 250; }
        GetTree().PhysicsFrame += Hold;
        await Until("empieza a cerrarse la caja", () => Session.Mode.SafeArea(Session.Netcode.Tick) is { } area && area != Session.Level.Bounds || State != GameState.Playing);
        GetTree().PhysicsFrame -= Hold;
        foreach (Player p in playing) if (IsInstanceValid(p) && p.IsAlive) p.Health = Session.Mode.Card.Health;
    }

    /// <summary>Servidor: lo que han hecho las cegadoras.</summary>
    private void PrintFlashes()
    {
        FlashSystem flashes = Session.Gadgets.Flashes;
        GD.Print($"PROBE {LaunchOptions.Probe}: cegadoras {flashes.Thrown}, cegaron {flashes.BlindedCount} veces, humos deshechos {flashes.SmokesCleared}, cámaras apagadas {flashes.CamerasBlinded}");
    }

    private int _broken, _spied, _early;
    /// <summary>Servidor: cuántas cámaras se rompen y cuántas bajas han ayudado a hacer.</summary>
    private void CountCameras()
    {
        Session.Cameras.Broke += _ => _broken++;
        Session.Cameras.Launched += _ => { if (!Session.Mode.CanShoot(Session.Netcode.Tick)) _early++; };
        foreach (Player p in Session.Players) p.Died += (victim, damage) => { if (damage.Attacker is { } killer && Session.Netcode.WasSpied(killer, victim)) _spied++; };
    }

    /// <summary>Lo que han visto las cámaras en este cliente, y que no se sepa más de las rivales.</summary>
    private void CheckCameras()
    {
        GD.Print($"PROBE {LaunchOptions.Probe}: cámaras rivales comprobadas {Session.Netcode.CamerasJudged}, avisos {Session.Sound.Played.GetValueOrDefault("camera_alert")}, pitidos {Session.Sound.Played.GetValueOrDefault("camera_beep")}");
        Check("no sé de quién son las cámaras rivales", Session.Cameras.Field.All.All(c => c.Owner == 0 || c.Owner == Session.Viewed.PeerId || Session.Players.Any(p => p.PeerId == c.Owner && Session.Viewed.IsMate(p))));
    }

    private async Task RoundsClient(bool late = false, bool leaves = false)
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Session.Netcode.ViewedId != 0);
        Check("conozco el modo", Session.Mode is LastStandingMode);
        if (late)
        {
            Check("entro sin jugar la ronda empezada", !Me.IsAlive);
            await Until("la sigo con la vista de otro", () => Session.Viewed != Me && Session.Viewed.IsAlive);
        }
        await Until("juego una ronda", () => Me.IsAlive && Session.Mode.CanShoot(Session.Netcode.Tick), LaunchOptions.RoundSeconds.Value * 2);
        if (leaves) { await Seconds(2); return; }

        bool watched = false, closed = false, smoke = false;
        await Until("acaba la partida", () =>
        {
            if (Session.Viewed is { } v && v != Me && v.Visible) watched = true;
            smoke |= Session.Gadgets.Smokes.Count > 0;
            closed |= Session.Mode.SafeArea(Session.Netcode.Tick) is { } area && area != Session.Level.Bounds;
            return State == GameState.GameOver;
        }, 240);
        await Seconds(1);
        // Quien llega tarde puede jugar solo la última ronda, y que acabe antes de que se cierre o de que alguien lance humo.
        Check("he visto cerrarse la caja", late || closed);
        Check("he visto humo", late || smoke || Session.Mode.Card.GadgetUses == 0);
        // Cada uno es para sí mismo: lo que les queda a los demás no se sabe.
        CheckLoadouts();
        CheckGadgetsAreSecret();
        CheckCameras();
        GD.Print($"PROBE {LaunchOptions.Probe}: he seguido a otro al caer: {watched}");
        GD.Print("RANKING " + string.Join(" ", Session.Ranking.Select(p => $"{p.Name}:{p.Wins}/{p.Kills}")));
        await Seconds(4); // quien se va desaparece del marcador de los que aún no lo han apuntado
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("no recibo a nadie oculto", Session.Netcode.Stats.Leaks == 0);
    }

    private const int RaffleMatches = 3;

    /// <summary>Varias partidas seguidas sin que nadie toque nada: cada una, sorteada.</summary>
    private async Task RaffleServer()
    {
        string last = "";
        for (int i = 0; i < RaffleMatches; i++)
        {
            await Until("se sortea", () => Session != null && State == GameState.Drawing);
            Check("no repite la combinación anterior", Session.Setup.ToString() != last);
            last = Session.Setup.ToString();
            Check("el mapa tiene buen tamaño", Raffle.Options(new[] { 2, LaunchOptions.Bots, Session.Players.Count() }.Max()).Contains(Session.Setup));
            await Until("se juega", () => State == GameState.Playing);
            await Until("acaba", () => State == GameState.GameOver, 90);
        }
        await Until("se van todos", () => State == GameState.WaitingToStart);
    }

    private async Task RaffleClient(bool late = false)
    {
        var played = new System.Collections.Generic.List<string>();
        for (int i = 0; i < RaffleMatches; i++)
        {
            if (late && i == 0) { await Until("entro con la partida empezada", () => Me != null && State == GameState.Playing); }
            else
            {
                await Until("veo el sorteo", () => Session != null && State == GameState.Drawing && Session.GetNode<RaffleScreen>("UI/RaffleScreen").Visible, 60);
                await Until("juego", () => State == GameState.Playing && Me != null && Me.IsAlive);
            }
            Check("tengo el modo y el mapa del servidor", Session.Mode is LastStandingMode == (Session.Setup.Mode == GameMode.LastStanding)
                && Session.Level.SceneFilePath == MapInfo.Get(Session.Setup.Map).Path);
            played.Add(Session.Setup.ToString());
            await Until("acaba", () => State == GameState.GameOver, 90);
            Check("sé cuándo empieza la siguiente", Session.ScoreLimit > 0);
        }
        GD.Print("PARTIDAS " + string.Join(" ", played));
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("no recibo a nadie oculto", Session.Netcode.Stats.Leaks == 0);
    }

    /// <summary>Una persona juega contra bots del servidor, entra otra, un bot le cede el sitio y vuelve al irse.</summary>
    private async Task BotsServer()
    {
        int Bots() => Session.Players.Count(p => p.PeerId < 0);
        await Until("una persona y tres bots", () => Session != null && State == GameState.Playing && Session.Players.Count() == 4 && Bots() == 3);
        int shots = 0;
        Session.Netcode.ShotFired += player => { if (player.PeerId < 0) shots++; };
        await Until("entra otra y se va un bot", () => Session.Players.Count() == 4 && Bots() == 2, 60);
        await Until("se va y vuelve el bot", () => Session.Players.Count() == 4 && Bots() == 3, 90);
        // Bajas no se exigen: con rondas tan cortas, la caja suele matar antes de que acabe un duelo.
        Check("los bots disparan", shots > 0);
        GD.Print($"PROBE bots-server: humos {Session.Gadgets.Thrown}, taparon a alguien {Session.Log.Cuts}");
        GD.Print($"RESULT server {Session.Netcode.Stats}");
        await Until("se van todos, también los bots", () => State == GameState.WaitingToStart && !Session.Players.Any(), 90);
    }

    private async Task BotsClient(bool asks)
    {
        await Until("juego", () => Me != null && Me.IsAlive && State == GameState.Playing, 60);
        Check("los bots tienen nombre", Session.Players.Any(p => p.PeerId < 0 && p.DisplayName.StartsWith("Bot ")));
        await Seconds(asks ? 8 : 40);
        GD.Print($"RESULT rtt={LaunchOptions.SimRttMs} client {Session.Netcode.Stats}");
        Check("mi reloj sigue al del servidor", Math.Abs(Session.Netcode.Stats.Margin) < 120);
        Check("no recibo a nadie oculto", Session.Netcode.Stats.Leaks == 0);
    }

    /// <summary>El sorteo y los mapas pequeños.</summary>
    private async Task RaffleScreens()
    {
        for (int i = 1; i <= 2; i++)
        {
            await Until("veo el sorteo", () => Session != null && State == GameState.Drawing, 90);
            await Seconds(1);
            await Shot($"sorteo-{i}-girando");
            await Seconds(3.5);
            await Shot($"sorteo-{i}");
            await Until("juego", () => State == GameState.Playing && Me != null && Me.IsAlive);
            await Seconds(2);
            await Shot($"sorteo-{i}-{Session.Setup.Mode}-{Session.Setup.Map}");
            await Until("acaba", () => State == GameState.GameOver, 90);
            await Until("salen los resultados", () => GameHud.ResultsShown, 15);
            await Seconds(1.2);
            await Shot($"sorteo-{i}-resultados");
        }
    }

    /// <summary>Entra en un servidor suelto. En el juego no se puede: solo se juega desde una sala.</summary>
    private void Connect(string name)
    {
        PlayerSettings.Name = name;
        PlayerSettings.Save();
        Network.StartClient("127.0.0.1", LaunchOptions.Port);
    }

    private Menu Menu => GetNode("/root/Master").GetChildren().OfType<Menu>().FirstOrDefault(m => m.IsNodeReady() && !m.IsQueuedForDeletion());

    /// <summary>Entra por el menú cuando ya están los cuatro que caben.</summary>
    private async Task FullServer()
    {
        await Until("veo el menú", () => Menu != null);
        await Seconds(6);
        Connect("Sobrante");
        await Until("me dicen que está lleno", () => Menu != null && Menu.Message.Contains("lleno"));
    }

    /// <summary>Recorre las pantallas y guarda una imagen de cada una y el audio. Lo usa tools/screens.sh.</summary>
    private async Task Screens()
    {
        await Until("veo el menú", () => Menu != null);
        await Seconds(4); // que se mueva algo en el fondo
        await Shot("menu");
        var settings = new SettingsScreen();
        Menu.AddChild(settings);
        await Shot("ajustes");
        settings.QueueFree();
        var custom = new LoadoutScreen();
        Menu.AddChild(custom);
        custom.Pick(2);
        await Shot("personalizar");
        custom.Close();
        Check("recuerda el arma elegida", PlayerSettings.Loadout == Loadout.WithPistol(2));
        Profile.Clear();
        foreach (string id in new[] { "first_blood", "rescue", "zone", "wave5" }) Profile.Earn(id);
        Profile.Rescue("Jaime", byMe: false);
        Profile.Load();
        Check("los logros se guardan", Profile.Count == 4 && Profile.Has("zone") && Profile.Mates["Jaime"].Y == 1);
        var achievements = new AchievementsScreen();
        Menu.AddChild(achievements);
        await Shot("logros");
        achievements.QueueFree();
        Connect("Ana");
        await Until("estoy en la sala", () => Session != null);
        await Seconds(1);
        await Shot("sala");
        var recorder = new AudioEffectRecord();
        AudioServer.AddBusEffect(0, recorder);
        recorder.SetRecordingActive(true);
        await Until("juego", () => Me != null && State == GameState.Playing, 60);
        await Seconds(3);
        Check("la partida sigue en marcha", State == GameState.Playing);
        await Shot("partida");
        Press(Key.Tab, true);
        await Shot("marcador");
        Press(Key.Tab, false);
        Press(Key.Escape, true);
        Press(Key.Escape, false);
        await Shot("pausa");
        Press(Key.Escape, true);
        Press(Key.Escape, false);
        // Puede acabar el tiempo sin que pase: entonces se dice, y no se guarda una imagen que no es.
        await Until("me hieren, o acaba antes", () => State == GameState.GameOver || Me.Health < Player.MaxHealth, 60);
        await Seconds(0.1);
        if (State == GameState.Playing) await Shot("herido");
        else GD.Print("PROBE screens: SIN IMAGEN de herido");
        await Until("muero, o acaba antes", () => State == GameState.GameOver || !Me.IsAlive, 60);
        await Seconds(0.5);
        if (State == GameState.Playing) await Shot("muerte");
        else GD.Print("PROBE screens: SIN IMAGEN de muerte");
        await Until("acaba", () => State == GameState.GameOver, 90);
        await Until("salen los resultados", () => GameHud.ResultsShown, 15);
        await Seconds(1.2);
        await Shot("resultados");
        await Seconds(1);
        recorder.GetRecording().SaveToWav(System.IO.Path.Combine(LaunchOptions.PlaytestDir, "audio.wav"));
    }

    /// <summary>Lo que se ve en una partida por rondas. El bot cliente lanza humo cada pocos segundos.</summary>
    private async Task RoundScreens()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Session.Mode is LastStandingMode, 60);
        int Tick() => Session.Netcode.Tick;
        await Until("apunto el humo en la preparación", () => Me.Input.Holding > 0);
        await Seconds(0.3);
        await Shot("ronda-preparacion");
        await Until("puedo lanzarlo", () => Me.Input.Holding > 0 && Session.Mode.CanUse(Gadget.Smoke, Tick()) || !Me.IsAlive);
        await Seconds(0.2);
        await Shot("ronda-apuntar");
        await Until("hay humo", () => Session.Gadgets.Smokes.Any(s => s.RadiusAt(Session.Netcode.ViewTick) == Smoke.Radius) || !Me.IsAlive);
        await Shot("ronda-humo");
        await Until("la caja se está cerrando", () => Session.Mode.SafeArea(Tick()) is { } a && a.Size.X < Session.Level.Bounds.Value.Size.X * 0.7f, 120);
        await Shot("ronda-caja");
        await Until("caigo y sigo a otro", () => !Me.IsAlive && Session.Viewed != Me || State != GameState.Playing, 120);
        await Shot("ronda-siguiendo");
        // Con --bot-peaceful acaba cayendo por un disparo, y no por la caja, en alguna ronda.
        await Until("veo cómo me han eliminado", () => Session.Replay.Playing || State != GameState.Playing, 240);
        if (Session.Replay.Playing)
        {
            await Seconds(2.2);
            await Shot("ronda-repeticion");
        }
        await Until("acaba una ronda", () => Session.GameState.RoundOver || State != GameState.Playing, 120);
        await Shot("ronda-fin");
        await Until("acaba la partida", () => State == GameState.GameOver, 240);
        await Until("salen los resultados", () => GameHud.ResultsShown, 15);
        await Seconds(1.2);
        await Shot("ronda-resultados");
    }

    /// <summary>El humo al apuntar, en el aire, desde fuera y desde dentro. Lo usa tools/smoke.sh.</summary>
    private async Task SmokeScreens()
    {
        (PlayerSettings.Keys, PlayerSettings.SwapMouse) = (KeyMap.Default, false);
        PlayerSettings.Keys.Apply();
        await Until("veo el menú", () => Menu != null);
        var notice = new KeysNotice();
        Menu.AddChild(notice);
        await Shot("aviso-teclas");
        notice.QueueFree();
        Connect("Ana");
        await Until("juego", () => Me != null && State == GameState.Playing && Me.Gadgets.Left(1) > 0, 60);
        await Seconds(1);
        bool Open() => Session.Gadgets.Smokes.Any(s => s.Owner == Me.PeerId && s.RadiusAt(Session.Netcode.ViewTick) == Smoke.Radius);
        // Se maneja desde aquí: el cursor es el de verdad y puede estar en cualquier sitio.
        Session.GetNode("UI").FindChildren("*", "", true, false).OfType<Crosshair>().First().Modulate = Colors.Transparent;
        ControlState state = new() { Aim = Session.Level.Bounds.Value.GetCenter() - Me.Position, Holding = 1, Distance = 330 };
        Me.Input.Controls = new Puppet(_ =>
        {
            ControlState now = state;
            state.Throw = false; // una sola vez
            return now;
        });
        await Seconds(0.3);
        await Shot("humo-apuntar");
        // Guardar la imagen para el juego un momento, y lo que se hace entonces puede llegar tarde: se repite.
        for (int i = 0; i < 5 && !Session.Gadgets.Smokes.Any(s => s.Owner == Me.PeerId); i++)
        {
            await Seconds(0.5);
            (state.Holding, state.Throw) = (1, true);
            await Until("lo lanza", () => !state.Throw);
            state.Holding = 0;
            await Seconds(0.2);
        }
        await Shot("humo-vuelo");
        await Until("se abre", Open);
        await Shot("humo-fuera");
        await Until("se deshace", () => !Open());
        await Seconds(0.3);
        await Shot("humo-deshaciendose");

        // Se pega a un rival y lo echa a los pies de los dos.
        var legs = new BotControls(peaceful: false);
        Player Near(float reach) => Session.Players.Where(p => p != Me && p.Visible && p.IsAlive).FirstOrDefault(p => p.Position.DistanceTo(Me.Position) < reach);
        int next = 0;
        Me.Input.Controls = new Puppet(me =>
        {
            if (Near(600) is not { } rival) return new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
            Vector2 to = rival.Position - me.Position;
            bool now = Session.Netcode.Tick >= next && to.Length() < 75;
            if (now) next = Session.Netcode.Tick + 240; // por si se separan antes de que se abra
            return new ControlState { Move = to.Normalized(), Aim = to, Holding = now ? 1 : 0, Distance = to.Length() / 2, Throw = now };
        });
        await Until("estoy dentro con un rival al lado", () => Near(78) != null && Session.Gadgets.Clouds.Any(c => c.Radius == Smoke.Radius && c.Position.DistanceTo(Me.Position) < 70), 60);
        await Shot("humo-dentro");

        // Una muerte de mentira, solo en esta pantalla: la causa y la repetición con el humo en medio.
        Player killer = Session.Players.First(p => p != Me);
        Vector2 center = Session.Level.Bounds.Value.GetCenter();
        var replay = new Replay { KillerId = killer.PeerId, VictimId = Me.PeerId };
        for (int i = 0; i < Replay.Samples; i++) (replay.Killer[i], replay.Victim[i]) = ((center + new Vector2(-260, i * 2), 0), (center + new Vector2(260, i), Mathf.Pi));
        replay.Smokes.Add(new ReplaySmoke(center, 30));
        for (int tick = 120; tick < Replay.Ticks; tick += 8) replay.Shots.Add(new ReplayShot(tick, true, replay.Killer[tick / Replay.Step].Value.Position, 0.03f, 1));
        Session.FindChildren("*", "", true, false).OfType<HUD>().First().ShowKill(killer.DisplayName, Me.DisplayName, "Metralleta", true, DeathCause.Smoke);
        Me.Health = 0;
        Session.Replay.Play(replay, Session.Level, killer, Me);
        await Seconds(2.4);
        await Shot("humo-repeticion");
    }

    private sealed class Puppet : IControlSource
    {
        private readonly Func<Player, ControlState> _read;
        public Puppet(Func<Player, ControlState> read) => _read = read;
        public ControlState Read(Player player) => _read(player);
    }

    /// <summary>Cambia las teclas desde la pausa, con ratón y teclado simulados, y juega con ellas. Lo usa tools/keys.sh.</summary>
    private async Task Keys()
    {
        (PlayerSettings.Keys, PlayerSettings.SwapMouse, PlayerSettings.AimToggles) = (KeyMap.Default, false, false); // puede quedar lo de otra vez
        PlayerSettings.Keys.Apply();
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing, 60);
        await Tap(Key.Escape);
        await Click(Named("Ajustes"));
        await ShotIfVisible("teclas-normales");

        var keyboard = Find<KeyboardView>(_ => true);
        Vector2 s = keyboard.GlobalPosition + new Vector2(3.25f, 2.5f) * 76; // la S: fila 3, tras Bloq Mayús y la A
        Point(s);
        Button(MouseButton.Left, true);
        for (int i = 1; i <= 12; i++)
        {
            Point(s + Vector2.Right * 38 * i);
            await Seconds(0.03);
        }
        Button(MouseButton.Left, false);
        await Until("arrastro el bloque seis columnas", () => PlayerSettings.Keys.Offset == 6);
        Check("conserva la forma", KeyMap.MoveLabel == "IJKL" && PlayerSettings.Keys["reload"] == Key.P && PlayerSettings.Keys["gadget_2"] == Key.Semicolon && PlayerSettings.Keys["aim"] == Key.Apostrophe);
        await ShotIfVisible("teclas-arrastradas");
        await Click(Named("Zurdos"));
        Check("la de zurdos va en espejo", KeyMap.MoveLabel == "IJKL" && PlayerSettings.Keys["reload"] == Key.Y && PlayerSettings.Keys["scoreboard"] == Key.Backspace);
        await ShotIfVisible("teclas-zurdos");

        // Con choque: recargar pasa a la de usar.
        await Click(Find<Label>(l => l.Text == "Recargar").GetParent<Control>());
        await ShotIfVisible("teclas-esperando");
        await Tap(Key.U);
        Check("si la tecla era de otra, se cambian", PlayerSettings.Keys["reload"] == Key.U && PlayerSettings.Keys["interact"] == Key.Y);
        await ShotIfVisible("teclas-una-cambiada");
        await Click(Find<Label>(l => l.Text == "Primer aparato").GetParent<Control>());
        await Tap(Key.Up);
        await ShotIfVisible("teclas-flecha");
        await Click(Named("Disparar:"));
        await Click(Named("Apuntar:"));
        PlayerSettings.Load();
        Check("queda guardado", PlayerSettings.Keys["reload"] == Key.U && PlayerSettings.Keys["gadget_1"] == Key.Up && PlayerSettings.Keys.IsMirrored && PlayerSettings.SwapMouse && PlayerSettings.AimToggles);
        await Tap(Key.Escape);
        await Tap(Key.Escape);

        Offscreen.Idle = true; // se mide cuánto ando en 0,4 s: con el procesador dibujando no cabe ni un frame
        await Until("estoy vivo", () => Me.IsAlive);
        Press(Key.D, true);
        await Seconds(0.3);
        Check("la D ya no me mueve", Me.Velocity == Vector2.Zero);
        Press(Key.D, false);
        foreach (var (key, way) in new[] { (Key.I, Vector2.Up), (Key.K, Vector2.Down), (Key.J, Vector2.Left), (Key.L, Vector2.Right) })
        {
            Vector2 from = Me.Position;
            Press(key, true);
            await Seconds(0.4);
            Check($"la {key} me mueve hacia {way}", (Me.Position - from).Normalized().Dot(way) > 0.95f);
            Press(key, false);
        }
        await Tap(Key.Semicolon);
        Press(Key.K, true);
        await Seconds(0.2);
        Check("apunto sin mantener la tecla", Me.Input.Aiming && Mathf.IsEqualApprox(Me.Velocity.Length(), GameSettings.Current.PlayerSpeed * GameSettings.Current.AimSpeedShare, 3));
        Press(Key.K, false);
        await Tap(Key.Semicolon);
        Point(new Vector2(500, 500));
        await Seconds(0.2);
        int ammo = Me.Weapons.Ammo;
        await Hold(MouseButton.Left);
        Check("el botón izquierdo ya no dispara: apunta", Me.Weapons.Ammo == ammo && Me.Input.Aiming);
        await Hold(MouseButton.Left);
        Check("y otra vez lo deja", !Me.Input.Aiming);
        await Hold(MouseButton.Right);
        Check("el derecho, sí", Me.Weapons.Ammo < ammo);
        Press(Key.U, true);
        await Until("recargo con la tecla nueva", () => Me.Weapons.Reloading);
        Press(Key.U, false);
        await Until("acabo de recargar", () => !Me.Weapons.Reloading);
        await Tap(Key.Key8);
        await Until("el 8 saca la segunda arma", () => Me.Weapons.Index == Me.Weapons.Carried.Second);
        await Tap(Key.Key9);
        await Until("el 9, la primera", () => Me.Weapons.Index == Me.Weapons.Carried.First);
        await Hold(MouseButton.WheelDown);
        await Until("la rueda cambia", () => Me.Weapons.Index == Me.Weapons.Carried.Second);
        await TryGadget();
        // La tabla, y no un texto: quien juega se puede llamar como una columna.
        bool Scoreboard() => Session.GetNode("UI").FindChildren("*", "", true, false).OfType<ScoreTable>().Any(t => t.IsVisibleInTree());
        Press(Key.Tab, true);
        await Seconds(0.1);
        Check("Tab ya no enseña el marcador", !Scoreboard());
        Press(Key.Tab, false);
        Press(Key.Backspace, true);
        await Until("Borrar, sí", Scoreboard);
        await ShotIfVisible("teclas-partida");
        Press(Key.Backspace, false);
    }

    /// <summary>El gesto de los aparatos, con la flecha de arriba puesta y los botones del ratón cambiados.</summary>
    private async Task TryGadget()
    {
        int Left() => Me.Gadgets.Left(1);
        int had = Left(), ammo = Me.Weapons.Ammo;
        Check("llevo humo", had > 1);
        await Tap(Key.Space);
        Check("el espacio no dispara", Me.Weapons.Ammo == ammo);
        await Tap(Key.Up);
        await Until("un toque lo lanza", () => Left() == had - 1);
        Check("y deja de apuntar", Me.Input.Holding == 0);
        had--;
        Press(Key.Up, true);
        await Seconds(0.3);
        Check("mantener apunta", Me.Input.Holding == 1);
        await Hold(MouseButton.Left);
        Check("el botón de cancelar lo deja", Me.Input.Holding == 0);
        Press(Key.Up, false);
        await Seconds(0.3);
        Check("sin gastarlo", Left() == had);
        Check("ni ponerse a apuntar el arma", !Me.Input.Aiming);
        await Hold(MouseButton.Left);
        Check("volver a pulsarlo, sí", Me.Input.Aiming);
        await Hold(MouseButton.Left);
        Press(Key.Up, true);
        await Seconds(0.3);
        Press(Key.Up, false);
        await Until("al soltar se lanza", () => Left() == had - 1);
        await Until("y se abre", () => Session.Gadgets.Smokes.Any(s => s.HasPopped));
        Press(Key.Up, true);
        await Seconds(0.1);
        Button(MouseButton.Right, true);
        await Until("con el clic también, aunque sea enseguida", () => Left() == had - 2);
        await Seconds(0.3);
        Check("y ese clic no dispara", Me.Weapons.Ammo == ammo);
        Button(MouseButton.Right, false);
        Press(Key.Up, false);
        await Seconds(0.3);
        Check("ni soltar la tecla lanza otro", Left() == had - 2);
        Press(Key.H, true);
        await Seconds(0.3);
        Check("la otra tecla apunta el segundo aparato", Me.Input.Holding == 2);
        await Hold(MouseButton.Left);
        Press(Key.H, false);

        // Ni con un hueco vacío ni al lanzar con un toque se corta la ráfaga.
        if (!Me.Weapons.Current.Automatic) await Tap(PlayerSettings.Keys["weapon_2"]);
        if (!Me.Weapons.Current.Automatic) await Tap(PlayerSettings.Keys["weapon_1"]);
        Check("llevo una automática", Me.Weapons.Current.Automatic);
        foreach (Key key in new[] { Key.H, Key.Up })
        {
            if (Me.Weapons.Ammo < 20)
            {
                await Tap(PlayerSettings.Keys["reload"]);
                await Until("recargo", () => !Me.Weapons.Reloading && Me.Weapons.Ammo >= 20);
            }
            Button(MouseButton.Right, true);
            await Seconds(0.2);
            await Tap(key);
            await Seconds(0.1);
            int before = Me.Weapons.Ammo;
            await Seconds(0.4);
            Check($"la ráfaga sigue tras tocar {key}", Me.Weapons.Ammo < before);
            Button(MouseButton.Right, false);
            await Seconds(0.2);
        }
    }

    /// <summary>Lo que se ve ahora de la interfaz de la partida.</summary>
    private T Find<T>(Func<T, bool> which) where T : Control => Session.GetNode("UI").FindChildren("*", "", true, false).OfType<T>().First(c => c.IsVisibleInTree() && which(c));
    private Button Named(string text) => Find<Button>(b => b.Text.StartsWith(text));

    private async Task Tap(Key key)
    {
        Press(key, true);
        await Seconds(0.1);
        Press(key, false);
        await Seconds(0.1);
    }

    private Vector2 _pointer;
    private void Point(Vector2 at)
    {
        _pointer = GetViewport().GetFinalTransform() * at;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = _pointer, GlobalPosition = _pointer });
    }

    private void Button(MouseButton button, bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = _pointer, GlobalPosition = _pointer });

    private async Task Hold(MouseButton button)
    {
        Button(button, true);
        await Seconds(0.2);
        Button(button, false);
        await Seconds(0.1);
    }

    private async Task Click(Control control)
    {
        Point(control.GetGlobalRect().GetCenter());
        await Seconds(0.1);
        await Hold(MouseButton.Left);
    }

    private static void Press(Key key, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed });

    private async Task Shot(string name)
    {
        await Seconds(0.2);
        // Se pide dibujar: con la ventana tapada o el monitor apagado, el sistema no lo hace solo.
        RenderingServer.ForceDraw(false);
        Image image = GetViewport().GetTexture().GetImage();
        image.Resize(1280, 720, Image.Interpolation.Lanczos);
        image.SavePng(System.IO.Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
    }

    private async Task OldVersion()
    {
        await Until("veo el menú", () => Menu != null);
        Connect("Antigua");
        await Until("me dicen que mi versión es otra", () => Menu != null && Menu.Message.Contains(LaunchOptions.FakeVersion));
    }

    // --- Modos con objetivos (tools/objectives.sh) ---

    /// <summary>Una partida con bots: lo que gano en ella es lo que dice el resumen. Lo usa tools/medals.sh.</summary>
    private async Task Medals()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        MedalPopup popup = Session.GetNode<HUD>("UI/HUD").Medals;
        bool visible = DisplayServer.GetName() != "headless";
        if (visible)
        {
            await Seconds(5);
            popup.Show(new[] { Medal.IndexOf("surprise"), Medal.IndexOf("revenge") });
            await Seconds(0.5);
            await Shot("medalla");
        }
        await Until("acaba la partida", () => State == GameState.GameOver && Session.MedalTable.Count > 0, MatchTimeout);
        await Until("salen los resultados", () => GameHud.ResultsShown, 15);
        await Seconds(1.2);
        await ShotIfVisible("medallas-fin");
        int mine = Session.MedalTable.TryGetValue(Me.PeerId, out int[] counts) ? counts.Sum() : 0, sounds = Session.Sound.Played.TryGetValue("medal", out int played) ? played : 0;
        GD.Print($"RESULT {mine} medallas mías, {popup.Count} enseñadas, {sounds} sonidos");
        Check("cada medalla suena al salir", popup.Count == sounds && (mine == 0 || popup.Count > 0));
    }

    private async Task ObjectiveServer()
    {
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        Func<string> early = WatchRecharge();
        bool taken = false; // en un minuto no siempre da tiempo a llevar una bandera hasta la base
        await Until("acaba", () =>
        {
            taken |= Session.GameState.FlagHolders != Vector2I.Zero;
            return State == GameState.GameOver;
        }, MatchTimeout);
        Check($"nadie recupera un aparato antes de tiempo {early()}".Trim(), early() == "");
        GD.Print($"RESULT aparatos {Session.Log.Pace(Session.Netcode.Tick)}");
        int total = Session.Mode.TeamScore(1) + Session.Mode.TeamScore(2);
        GD.Print($"RESULT {Session.Setup} {Session.GameState.TeamScores} con {Session.Players.Sum(p => p.Kills)} bajas: {Session.Netcode.Stats}");
        Check("alguien ha puntuado o se ha llevado una bandera", total > 0 || taken);
        if (Session.Setup.Mode != GameMode.Domination) Check("el equipo suma lo de los suyos", Session.Players.Sum(p => p.Wins) == total);
        await Until("se van todos", () => State == GameState.WaitingToStart);
    }

    private async Task ObjectiveClient()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing && Me.Team != 0);
        if (LaunchOptions.LateChoices)
        {
            await Until("he lanzado sin haber dicho qué llevo", () => Me.Gadgets.Back(1) != 0, 30);
            int back = Me.Gadgets.Back(1);
            foreach (int _ in new[] { 1, 2 })
            {
                Session.SendChoices();
                await Seconds(1);
                Check("decirlo tarde no me lo devuelve", new[] { 1, 2 }.Any(slot => Me.Gadgets.Left(slot) == 0 && Me.Gadgets.Back(slot) == back));
            }
        }
        bool visible = DisplayServer.GetName() != "headless";
        for (int i = 1; visible && i <= 3; i++)
        {
            await Seconds(7);
            await Until("estoy vivo", () => Me.IsAlive || State != GameState.Playing);
            await Shot($"{Session.Setup.Mode}-{i}");
        }
        await Until("acaba la partida", () => State == GameState.GameOver, MatchTimeout);
        await Seconds(1);
        await ShotIfVisible($"{Session.Setup.Mode}-fin");
        GD.Print($"RESULT cliente {Session.GameState.TeamScores} {Session.Netcode.Stats}");
        Check("no recibo a ningún rival oculto", Session.Netcode.Stats.HiddenRivals > 0 && Session.Netcode.Stats.Leaks == 0);
        CheckGadgetsAreSecret();
    }

    // --- Cuentas y salas (tools/online.sh) ---

    private Online Online => GetNode<Online>("/root/Online");
    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");

    private async Task Register()
    {
        await Until("veo el menú", () => Menu != null);
        await ShotIfVisible("entrar");
        string name = LaunchOptions.PlayerName;
        try
        {
            await Online.Login($"{name}@example.com", "contraseña1");
            throw new Exception("se ha entrado sin cuenta");
        }
        catch (Nakama.ApiResponseException e) { Check("explica que no puede entrar", Online.Explain(e).Contains("no son correctos")); }
        await Online.Register(name, $"{name}@example.com", "contraseña1");
        Check("tengo cuenta", Online.UserName == name && Online.Connected && Profile.Count == 0);
    }

    private async Task PlayOnline(int team = 0)
    {
        await Until("empieza la partida de la sala", () => Session != null && Me != null && State == GameState.Playing, 60);
        await Until("juego con mi nombre", () => Me.DisplayName == Online.UserName);
        await Seconds(1);
        Check("solo llevo lo que me he ganado", Profile.Has(Trail.Get(Me.Trail).Unlock) && (Me.Badge == 0 || Profile.Has(Achievement.All[Me.Badge - 1].Id)));
        // Si el otro acaba de salir, su bot tarda un momento en entrar.
        await Until("hay bots", () => Session.Players.Count() == 6);
        if (team != 0) Check("voy en el equipo que he elegido", Me.Team == team);
    }

    private async Task OnlineLead()
    {
        await Register();
        await ShotIfVisible("inicio");
        await Online.CreateRoom();
        await Until("llevo la sala", () => Online.Leads);
        Online.ChangeSettings(new { isPublic = true, score = 5, bots = 6, map = "patio" });
        await Until("entra el otro y saluda", () => Online.Room.Members.Count == 2 && Online.Chat.Count > 0);
        RoomMember mate = Online.Room.Members[1];
        await Online.AddFriend(mate.Name);
        await Until("somos amigos", () => Online.Friends.Any(f => f.User == mate.User && f.State == FriendState.Friend && f.IsOnline));
        await ShotIfVisible("sala");
        Online.StartMatch();
        await PlayOnline();
        await Until("acaba", () => State == GameState.GameOver, 130);
        int kills = Me.Kills, earned = Session.EarnedNow.Count;
        await ShotIfVisible("resultados-sala");
        await Until("la sala vuelve a esperar", () => Online.Room is { Phase: "lobby" });
        await Until("las estadísticas están en mi cuenta", () => Profile.Get("matches") == 1);
        Check($"y son las mías ({kills} bajas, {earned} logros)", Profile.Get("kills") == kills && Profile.Count == earned);
        await Until("al apagarse el servidor vuelvo a la sala", () => Menu != null && Menu.Message == "", 40);

        // Otra, por equipos y los dos en el mismo. Se van a mitad.
        Online.ChangeSettings(new { mode = GameMode.Teams, map = "patio" });
        Online.ChooseTeam(2);
        await Until("los dos en el mismo equipo", () => Online.Room.Settings.Mode == GameMode.Teams && Online.Room.Members.All(m => m.Team == 2));
        await ShotIfVisible("sala-equipos");
        for (int i = 0; i < 20 && Online.Room.Phase == "lobby"; i++)
        {
            Online.StartMatch(); // el servidor puede estar volviendo a arrancar
            await Seconds(1.5);
        }
        await PlayOnline(team: 2);
        Network.Leave();
        await Until("sigo en la sala y puedo volver", () => Menu != null && Online.CanPlay);
        Online.Play();
        await PlayOnline(team: 2);
        Network.Leave();
        await Until("sin nadie, la partida acaba y cuenta", () => Online.Room.Phase == "lobby" && Profile.Get("matches") == 2);
        Online.Logout();
        Check("al cerrar sesión no queda nada mío", !Online.LoggedIn && Profile.Get("matches") == 0);
    }

    private async Task OnlineMate()
    {
        await Register();
        OpenRoom room = null;
        for (int i = 0; i < 40 && room == null; i++)
        {
            room = (await Online.OpenRooms()).FirstOrDefault();
            await Seconds(0.5);
        }
        Check("encuentro la sala abierta", room != null);
        await Online.JoinRoom(room.Code.ToLower());
        await Until("estoy dentro", () => Online.Room.Members.Count == 2);
        Check("no la llevo", !Online.Leads);
        Online.Say("hola");
        await Until("me piden amistad", () => Online.Friends.Any(f => f.State == FriendState.AsksMe));
        await Online.AddFriend(Online.Friends[0].Name);
        await PlayOnline();
        await Until("acaba", () => State == GameState.GameOver, 130);
        await Until("vuelvo a la sala", () => Menu != null && Online.Room is { Phase: "lobby" }, 40);
        Online.ChooseTeam(2);
        await PlayOnline(team: 2);
        // La partida sigue mientras quede alguien: se espera a que el otro salga y vuelva.
        int People() => Session.Players.Count(p => p.PeerId > 0);
        await Until("el otro se va", () => People() == 1);
        await Until("y vuelve", () => People() == 2);
        await Seconds(2);
        Network.Leave();
        await Until("acaba sin nadie", () => Online.Room.Phase == "lobby", 40);
        Check("he jugado dos", await ProfileSays("matches", 2));
    }

    private async Task<bool> ProfileSays(string counter, int value)
    {
        for (int i = 0; i < 20 && Profile.Get(counter) != value; i++) await Seconds(0.25);
        return Profile.Get(counter) == value;
    }

    /// <summary>Conoce la dirección, pero no ha pasado por la sala.</summary>
    private async Task OnlineIntruder()
    {
        for (int i = 0; i < 40; i++)
        {
            await Until("veo el menú", () => Menu != null);
            Connect("Intruso");
            await Until("vuelvo al menú", () => Menu != null && Menu.Message != "");
            if (Menu.Message.Contains("desde una sala")) return;
            Check($"nunca entro ({Menu.Message})", Menu.Message.Contains("no responde") || Menu.Message.Contains("conectar"));
        }
        throw new Exception("no me han echado");
    }

    private HUD GameHud => Session.GetNode<HUD>("UI/HUD");

    private async Task ShotIfVisible(string name)
    {
        if (DisplayServer.GetName() == "headless") return;
        await Seconds(0.4);
        await Shot(name);
    }

    private async Task NoServer()
    {
        await Until("veo el menú", () => Menu != null);
        Connect("Ana");
        await Until("intento conectar", () => Session != null);
        await Until("explica que no responde", () => Menu != null && Menu.Message != "");
        Check("sin enseñar ninguna dirección", !Menu.Message.Contains("127.0.0.1") && !Menu.Message.Contains($"{LaunchOptions.Port}"));
        PlayerSettings.Name = "";
        PlayerSettings.Load();
        Check("recuerda el nombre", PlayerSettings.Name == "Ana");
    }

    private async Task SinglePlayer()
    {
        if (OS.HasFeature("template")) Check("esta versión sabe dónde está su servidor", PlayerSettings.Backend.StartsWith("https://"));
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        Vector2 start = Me.GlobalPosition;
        await Until("me muevo", () => Me.GlobalPosition.DistanceTo(start) > 100);
        await Until("disparo y mato", () => Me.Kills > 0);
        Check("gano puntos", Me.Points > 0);
    }

    /// <summary>Desde el menú: una práctica de cada modo. La primera, hasta el final y con revancha.</summary>
    private async Task Practice()
    {
        await Until("veo el menú", () => Menu != null);
        await ShotIfVisible("menu");
        int matches = Profile.Get("matches");
        var page = new PracticeScreen();
        Menu.AddChild(page);
        await ShotIfVisible("practica");
        page.QueueFree();
        bool first = true;
        foreach (string mode in RoomSettings.Modes.Where(m => m != GameMode.Zombies))
        {
            GetNode<NetworkSystem>("/root/NetworkSystem").StartSinglePlayer(new RoomSettings { Mode = mode, Bots = first ? 7 : 3 });
            await Until($"{mode}: juego con los bots", () => Me != null && State == GameState.Playing && Session.Setup.Mode == mode && Session.Players.Count() == (first ? 8 : 4));
            Check($"{mode}: en uno de sus mapas ({Session.Setup.Map})", MapInfo.Versus.Any(m => m.Id == Session.Setup.Map));
            var from = Session.Players.Where(p => p != Me).ToDictionary(p => p, p => p.GlobalPosition);
            var moved = new System.Collections.Generic.HashSet<Player>();
            await Until($"{mode}: los bots se mueven", () =>
            {
                foreach (var (bot, start) in from)
                    if (bot.GlobalPosition.DistanceTo(start) > 60) moved.Add(bot);
                return moved.Count > from.Count / 2; // en Dominio, alguno guarda su zona desde el principio
            });
            if (first)
            {
                await Until("acaba", () => State == GameState.GameOver, MatchTimeout);
                Session.RequestRestart();
                await Until("hay revancha", () => State == GameState.Playing && Session.Players.Count() == 8);
            }
            else await ShotIfVisible(mode);
            if (mode == GameMode.Teams) await MarkOffline();
            first = false;
            GetNode<NetworkSystem>("/root/NetworkSystem").Leave();
            await Until($"{mode}: vuelvo al menú", () => Menu != null && Session == null);
        }
        Check("no cuenta para las estadísticas", Profile.Get("matches") == matches);
        GetNode<NetworkSystem>("/root/NetworkSystem").StartSinglePlayer();
        await Until("y Zombies sigue siendo Zombies, yo solo", () => Me != null && State == GameState.Playing && Session.Setup.Mode == GameMode.Zombies && Session.Players.Count() == 1);
        Me.Input.Controls = new BotControls(false);
        await Until("yo solo, oigo que doy y que mato zombies", () => HasHeard(HitKind.Bullet) && HasHeard(HitKind.Kill), 90);
    }

    private bool HasHeard(HitKind kind) => Session.Sound.Played.ContainsKey(HitKindInfo.Sound(kind));

    /// <summary>Sin conexión, señalar a un rival a la vista dice «Enemigo»: se pide como con la tecla, al leer los controles.</summary>
    private async Task MarkOffline()
    {
        var hand = new MarkingHand(Session);
        int asked = 0, enemies = 0;
        Session.Netcode.MarkShown += m => { if (m.Author == Me.PeerId) { asked++; if (m.Kind == MarkKind.Enemy) enemies++; } };
        await Until("sin conexión, marco a los rivales que veo y oigo que les doy", () =>
        {
            // La partida puede acabar antes de cinco marcas: se sigue en la revancha.
            if (State == GameState.GameOver) Session.RequestRestart();
            else if (Me != null && Me.Input.Controls != hand) Me.Input.Controls = hand;
            return asked >= 5 && HasHeard(HitKind.Bullet);
        }, 120);
        GD.Print($"RESULT sin conexión, {enemies} de {asked} marcas sobre un rival dicen «Enemigo»");
        Check("todas dicen «Enemigo»", enemies == asked);
    }

    /// <summary>Juega como un bot y marca a cada rival que ve bien.</summary>
    private class MarkingHand : IControlSource
    {
        private readonly SessionSystem _session;
        private readonly BotControls _legs = new(peaceful: false);
        private int _next;
        public MarkingHand(SessionSystem session) => _session = session;

        public ControlState Read(Player player)
        {
            ControlState state = _legs.Read(player);
            int tick = _session.Netcode.Tick;
            if (_next > tick + MarkLimit.Ticks) _next = 0; // revancha: el reloj ha vuelto a empezar
            if (tick < _next || _session.Players.FirstOrDefault(p => p.IsAlive && p.Visible && p.Team != player.Team && p.Visuals.Clarity > 0.9f
                && _session.Netcode.Sight.Clarity(tick - 1, new Eyes(player.Position, player.Rotation), p.Position, 0) > 0.9f) is not { } rival) return state;
            _next = tick + MarkLimit.Ticks / MarkLimit.Most + 1;
            state.Mark = (MarkKind.Here, rival.Position, player.Input.SeenTick);
            return state;
        }
    }

    private async Task Until(string what, Func<bool> condition, double timeout = StepTimeout)
    {
        double deadline = Time.GetTicksMsec() / 1000.0 + timeout;
        while (!condition())
        {
            if (Time.GetTicksMsec() / 1000.0 > deadline) throw new Exception($"no se cumple: {what}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"PROBE {LaunchOptions.Probe}: {what}");
    }

    private static void Check(string what, bool ok)
    {
        if (!ok) throw new Exception($"no se cumple: {what}");
        GD.Print($"PROBE {LaunchOptions.Probe}: {what}");
    }

    private async Task Seconds(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
}
