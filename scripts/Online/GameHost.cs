using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// Servidor de partida que trabaja para las salas: pregunta al backend si hay algo que jugar, lo juega,
/// envía los resultados y se apaga. tools/host.sh lo vuelve a arrancar, así que cada partida empieza de cero.
/// </summary>
public partial class GameHost : Node
{
    private const double PollSeconds = 1, GatherSeconds = 10, NobodySeconds = 40, ShowResultsSeconds = 15;

    /// <summary>Null si este proceso no trabaja para el backend.</summary>
    public static GameHost Current { get; private set; }

    private static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static string Secret(string name) => OS.GetEnvironment(name);

    public Job Job { get; private set; }
    private readonly Dictionary<string, PlayerResult> _results = new();
    private readonly string _id = LaunchOptions.Host;
    private double _sincePoll = PollSeconds, _open, _over;
    private bool _busy, _polled, _started, _finished, _delivered;

    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");
    private SessionSystem Session => GetNodeOrNull<SessionSystem>("/root/Master/GameSession");

    public override void _EnterTree()
    {
        Current = this;
        Network.ReadTicket = ReadTicket;
    }
    public override void _ExitTree() => Current = null;

    private Ticket ReadTicket(string text) => Ticket.Read(text, Secret("TICKET_SECRET"), Job?.Match, DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    /// <summary>Si ya están todos los de la sala, o se ha esperado bastante.</summary>
    public bool MayStart(int here) => !_finished && (here >= Job.Players.Count || _open > GatherSeconds);

    public override void _Process(double delta)
    {
        _sincePoll += delta;
        if (!_finished && !_busy && _sincePoll >= PollSeconds)
        {
            _sincePoll = 0;
            _ = Poll();
        }
        if (Job == null || Session is not { } session || !session.IsNodeReady()) return;

        _open += delta;
        GameState state = session.GameState.CurrentState;
        if (_finished)
        {
            _over += delta;
            if (_delivered && (_over > ShowResultsSeconds || Network.Tickets.Count == 0)) GetTree().Quit();
        }
        else if (state == GameState.Playing) _started = true;
        else if (state == GameState.WaitingToStart && !_started && _open < NobodySeconds) session.StartWhenReady();
        else Finish(session, state == GameState.GameOver);
    }

    private async Task Poll()
    {
        _busy = true;
        try
        {
            var body = new { id = _id, address = LaunchOptions.PublicAddress, port = LaunchOptions.Port, version = GameVersion.Current, fresh = !_polled };
            Job job = (await Ask<Dictionary<string, Job>>("server_poll", body))["job"];
            if (!_polled) GD.Print($"GameHost: {_id} waiting for matches");
            _polled = true;
            if (_finished) return;
            if (Job == null && job != null) await Open(job);
            else if (Job != null && job?.Match != Job.Match)
            {
                GD.Print("GameHost: the room has given up on this match");
                GetTree().Quit();
            }
            else if (Job != null) Job.Players = job.Players; // puede haber llegado alguien más
        }
        // Un corte corto no debe parar la partida; si dura, la sala se dará cuenta.
        catch (Exception e) { GD.Print($"GameHost: {e.Message}"); }
        finally { _busy = false; }
    }

    private async Task Open(Job job)
    {
        Job = job;
        GD.Print($"GameHost: match {job.Match}: {job.Settings.Mode} in {job.Map}");
        LaunchOptions.Override(job.Options());
        if (!Network.StartDedicatedServer(LaunchOptions.Port))
        {
            GetTree().Quit(1);
            return;
        }
        GetNode<Master>("/root/Master").LoadGame();
        while (Session is not { } session || !session.IsNodeReady()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Ask<object>("server_ready", new { id = _id, match = job.Match });
    }

    // --- Resultados ---

    private PlayerResult ResultOf(string user) => _results.TryGetValue(user, out PlayerResult r) ? r : _results[user] = new PlayerResult { User = user };

    /// <summary>True si es la primera vez que lo consigue.</summary>
    public bool Earned(long peer, string achievement)
    {
        if (!Network.Tickets.TryGetValue(peer, out Ticket ticket) || ticket.Has(achievement)) return false;
        ticket.Achievements.Add(achievement);
        return ResultOf(ticket.User).Achievements.Add(achievement);
    }

    public void Rescued(long helper, string fallen)
    {
        if (!Network.Tickets.TryGetValue(helper, out Ticket ticket)) return;
        Dictionary<string, int> rescued = ResultOf(ticket.User).Rescued;
        rescued[fallen] = rescued.GetValueOrDefault(fallen) + 1;
    }

    /// <summary>Apunta lo que ha hecho alguien, al irse o al acabar.</summary>
    public void Count(Ticket ticket, Player player, bool won)
    {
        if (ticket == null || !_started || _finished) return;
        PlayerResult r = ResultOf(ticket.User);
        // Se suma: puede haberse ido y vuelto, y entonces empieza de cero.
        r.Kills += player.Kills;
        r.Deaths += player.Deaths;
        r.Won = won;
        r.Wave = Session.GameState.Wave;
    }

    private async void Finish(SessionSystem session, bool over)
    {
        if (over) foreach (Player p in session.Players) Count(Network.Tickets.GetValueOrDefault(p.PeerId), p, session.HasWon(p));
        _finished = true;
        for (int i = 0; i < 5; i++)
        {
            try
            {
                await Ask<object>("server_result", new { id = _id, match = Job.Match, players = _results.Values });
                GD.Print($"GameHost: results sent, {_results.Count} player(s)");
                break;
            }
            catch (Exception e) { GD.Print($"GameHost: results not sent: {e.Message}"); }
            await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        }
        _delivered = true;
    }

    private static async Task<T> Ask<T>(string rpc, object body)
    {
        using HttpResponseMessage reply = await Http.PostAsync($"{LaunchOptions.Backend}/v2/rpc/{rpc}?http_key={Secret("HTTP_KEY")}&unwrap",
            new StringContent(JsonSerializer.Serialize(body, Online.Json), Encoding.UTF8, "application/json"));
        string text = await reply.Content.ReadAsStringAsync();
        if (!reply.IsSuccessStatusCode) throw new HttpRequestException($"{rpc}: {(int)reply.StatusCode} {text}");
        return JsonSerializer.Deserialize<T>(text, Online.Json);
    }
}
