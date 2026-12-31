using Godot;
using Nakama;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Un amigo, o alguien que ha pedido serlo.</summary>
public record Friend(string User, string Name, bool IsOnline, FriendState State);
public enum FriendState { Friend, Asked, AsksMe, Blocked }

/// <summary>
/// La cuenta, los amigos y la sala. Habla con el backend (repositorio ZombieBox-backend); la partida en sí
/// va aparte, por NetworkSystem. Sigue conectado mientras se juega, para volver a la misma sala.
/// </summary>
public partial class Online : Node
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private const string ServerKey = "zombiebox"; // va dentro del juego: no es un secreto
    private const int InviteCode = 100, ReconnectSeconds = 3, ChatLines = 60;
    // Los mismos números que en src/room.ts.
    private const long OpSettings = 1, OpTeam = 2, OpChat = 3, OpStart = 4, OpInvite = 5, OpKick = 6;
    private const long OpState = 10, OpChatted = 11, OpGo = 12, OpNotice = 13, OpKicked = 14;

    private static string SavedPath => LaunchOptions.Probe == null ? "user://session.cfg" : $"user://session-{LaunchOptions.Probe}-{LaunchOptions.Port}.cfg";

    private Client _client;
    private ISession _session;
    private ISocket _socket;
    // Los avisos llegan en otro hilo y Godot solo se puede tocar desde el suyo.
    private readonly ConcurrentQueue<Action> _pending = new();
    private bool _reconnecting;
    private Go _go;
    /// <summary>En qué partida se ha entrado, para no volver a entrar si el aviso se repite.</summary>
    private string _playing = "";
    private record Go(string Address, int Port, string Ticket, string Match);
    private record Chatted(string From, string Text);
    private record Notice(string Text);
    public record Invitation(string Code, string From, string Mode);

    public bool LoggedIn => _session != null;
    /// <summary>Ha entrado con Google por primera vez y le falta elegir nombre.</summary>
    public bool Nameless { get; private set; }
    /// <summary>False mientras se recupera la conexión.</summary>
    public bool Connected => _socket is { IsConnected: true };
    public string UserId => _session?.UserId ?? "";
    public string UserName => _session?.Username ?? "";
    public RoomInfo Room { get; private set; }
    public bool Leads => Room != null && Room.Leader == UserId;
    public List<(string From, string Text)> Chat { get; } = new();
    public List<Friend> Friends { get; private set; } = new();
    public Invitation Invited { get; private set; }

    /// <summary>Ha cambiado algo de lo de arriba.</summary>
    public event Action Changed = () => { };
    /// <summary>Algo que contar a quien juega.</summary>
    public event Action<string> Told = _ => { };

    public override void _Process(double delta)
    {
        while (_pending.TryDequeue(out Action action)) action();
    }

    // --- Cuenta ---

    /// <summary>Entra con lo guardado la última vez. False si hay que escribir la contraseña.</summary>
    public async Task<bool> Resume()
    {
        var file = new ConfigFile();
        if (LoggedIn || file.Load(SavedPath) != Error.Ok) return LoggedIn;
        ISession saved = Session.Restore(file.GetValue("session", "token").AsString(), file.GetValue("session", "refresh").AsString());
        if (saved == null || saved.HasRefreshExpired(DateTime.UtcNow)) return false;
        Client client = NewClient();
        await Enter(client, await client.SessionRefreshAsync(saved));
        return true;
    }

    public async Task Login(string email, string password)
    {
        Client client = NewClient();
        await Enter(client, await client.AuthenticateEmailAsync(email.Trim(), password, null, false));
    }

    public async Task Register(string name, string email, string password)
    {
        Client client = NewClient();
        await Enter(client, await client.AuthenticateEmailAsync(email.Trim(), password, name.Trim(), true));
    }

    private CancellationTokenSource _browser;

    /// <summary>Abre el navegador para entrar con Google. Si ya se estaba esperando, empieza de nuevo.</summary>
    public async Task LoginWithGoogle()
    {
        StopWaiting();
        CancellationTokenSource mine = _browser = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            BrowserLogin.Answer a = await BrowserLogin.Ask(ProjectSettings.GetSetting("application/config/google_client_id").AsString(), url => OS.ShellOpen(url), mine.Token);
            Client client = NewClient();
            var vars = new Dictionary<string, string> { ["verifier"] = a.Verifier, ["redirect"] = a.Redirect };
            await Enter(client, await client.AuthenticateGoogleAsync(a.Code, null, true, vars));
            DisplayServer.WindowMoveToForeground();
        }
        catch (OperationCanceledException) when (mine.IsCancellationRequested) { }
        finally { if (_browser == mine) _browser = null; }
    }

    /// <summary>Deja de esperar al navegador.</summary>
    public void StopWaiting() => _browser?.Cancel();

    public async Task ChooseName(string name)
    {
        await _client.RpcAsync(_session, "account_name", JsonSerializer.Serialize(new { name = name.Trim() }, Json));
        // El nombre va dentro de la sesión: hace falta una nueva.
        await Enter(_client, await _client.SessionRefreshAsync(_session));
    }

    public void Logout()
    {
        Nameless = false;
        ISocket socket = _socket;
        (_session, _socket, Room, Invited, _go) = (null, null, null, null, null);
        Friends = new();
        _ = Quietly(async () => { if (socket != null) await socket.CloseAsync(); });
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavedPath));
        Profile.Load();
        Changed();
    }

    private static Client NewClient()
    {
        if (!Uri.TryCreate(PlayerSettings.Backend, UriKind.Absolute, out Uri uri) || uri.Scheme is not ("http" or "https")) throw new InvalidOperationException("Esta versión del juego no tiene servidor.");
        return new Client(uri.Scheme, uri.Host, uri.Port, ServerKey) { Timeout = 8, GlobalRetryConfiguration = new RetryConfiguration(200, 1) };
    }

    private async Task Enter(Client client, ISession session)
    {
        if (_client != client) client.ReceivedSessionUpdated += s => _pending.Enqueue(Save);
        (_client, _session) = (client, session);
        Save();
        IApiAccount account = await _client.GetAccountAsync(_session);
        Nameless = !string.IsNullOrEmpty(account.User.GoogleId) && !account.User.Metadata.Contains("\"named\"");
        if (Nameless)
        {
            Changed();
            return;
        }
        await Connect();
        await LoadProfile();
        await LoadFriends();
    }

    private void Save()
    {
        if (_session == null) return;
        var file = new ConfigFile();
        file.SetValue("session", "token", _session.AuthToken);
        file.SetValue("session", "refresh", _session.RefreshToken);
        file.Save(SavedPath);
    }

    private async Task Connect()
    {
        // El de serie no completa la conexión con HTTPS; este usa la de .NET, que comprueba el certificado.
        ISocket socket = Nakama.Socket.From(_client, new WebSocketStdlibAdapter());
        socket.ReceivedMatchState += m => _pending.Enqueue(() => { if (m.MatchId == Room?.Id) Receive(m.OpCode, Encoding.UTF8.GetString(m.State)); });
        socket.ReceivedNotification += n => _pending.Enqueue(() => Receive(n));
        socket.Closed += reason => _pending.Enqueue(() => { if (_socket == socket) _ = Reconnect(); });
        await socket.ConnectAsync(_session, true);
        _socket = socket;
        Changed();
    }

    private async Task Reconnect()
    {
        if (_reconnecting) return;
        _reconnecting = true;
        Changed();
        while (LoggedIn && !Connected)
        {
            await ToSignal(GetTree().CreateTimer(ReconnectSeconds), SceneTreeTimer.SignalName.Timeout);
            if (!LoggedIn) break;
            try
            {
                if (_session.HasExpired(DateTime.UtcNow.AddMinutes(1))) _session = await _client.SessionRefreshAsync(_session);
                await Connect();
            }
            catch (Exception e) { GD.Print($"Online: {e.Message}"); }
        }
        _reconnecting = false;
        if (Connected && Room is { } room)
        {
            try { await Enter(room.Id, room.Code); }
            catch (Exception) { LeftRoom("La sala ya no existe."); }
        }
        Changed();
    }

    public async Task LoadProfile()
    {
        IApiStorageObjects found = await _client.ReadStorageObjectsAsync(_session, new IApiReadStorageObjectId[] { new StorageObjectId { Collection = "profile", Key = "stats", UserId = UserId } });
        Profile.UseAccount(found.Objects.FirstOrDefault()?.Value);
        Changed();
    }

    // --- Amigos ---

    public async Task LoadFriends()
    {
        IApiFriendList list = await _client.ListFriendsAsync(_session, null, 200, null);
        Friends = list.Friends.Select(f => new Friend(f.User.Id, f.User.Username, f.User.Online, (FriendState)f.State))
            .OrderBy(f => f.State == FriendState.AsksMe ? 0 : 1).ThenBy(f => f.State).ThenBy(f => !f.IsOnline).ThenBy(f => f.Name).ToList();
        Changed();
    }

    public Task LoadFriendsQuietly() => Quietly(LoadFriends);

    /// <summary>Pide amistad, o la acepta si ya la había pedido el otro.</summary>
    public async Task AddFriend(string name)
    {
        await _client.AddFriendsAsync(_session, Array.Empty<string>(), new[] { name.Trim() });
        await LoadFriends();
    }

    /// <summary>Quita a un amigo o rechaza su petición.</summary>
    public async Task RemoveFriend(string user)
    {
        await _client.DeleteFriendsAsync(_session, new[] { user });
        await LoadFriends();
    }

    // --- Sala ---

    public async Task CreateRoom() => await Enter(await Ask<RoomInfo>("room_create", new { version = GameVersion.Current }));
    public async Task JoinRoom(string code) => await Enter(await Ask<RoomInfo>("room_find", new { code }));
    public async Task<List<OpenRoom>> OpenRooms() => (await Ask<Dictionary<string, List<OpenRoom>>>("room_list", new { version = GameVersion.Current }))["rooms"];

    private async Task<T> Ask<T>(string rpc, object body) =>
        JsonSerializer.Deserialize<T>((await _client.RpcAsync(_session, rpc, JsonSerializer.Serialize(body, Json))).Payload, Json);

    private async Task Enter(RoomInfo found)
    {
        if (!Connected) throw new InvalidOperationException("Se está recuperando la conexión. Prueba en un momento.");
        if (Room != null) await LeaveRoom();
        Chat.Clear();
        Room = found; // ya: el primer aviso puede llegar antes que la respuesta
        try { await Enter(found.Id, found.Code); }
        catch
        {
            Room = null;
            throw;
        }
        Invited = null;
        Changed();
    }

    private Task Enter(string id, string code) => _socket.JoinMatchAsync(id, new Dictionary<string, string> { ["code"] = code, ["version"] = GameVersion.Current });

    public async Task LeaveRoom()
    {
        if (Room is not { } room) return;
        LeftRoom("");
        await Quietly(() => _socket.LeaveMatchAsync(room.Id));
    }

    private void LeftRoom(string why)
    {
        (Room, _go) = (null, null);
        if (why != "") Told(why);
        Changed();
    }

    public void ChangeSettings(object change) => Send(OpSettings, change);
    public void ChooseTeam(int team) => Send(OpTeam, new { team });
    public void Say(string text) => Send(OpChat, new { text });
    public void StartMatch() => Send(OpStart, new { });
    public void Invite(string user) => Send(OpInvite, new { user });
    public void Kick(string user) => Send(OpKick, new { user });
    public void DropInvitation()
    {
        Invited = null;
        Changed();
    }

    private void Send(long op, object data)
    {
        if (Room != null && Connected) _ = Quietly(() => _socket.SendMatchStateAsync(Room.Id, op, JsonSerializer.Serialize(data, Json)));
    }

    private void Receive(long op, string text)
    {
        switch (op)
        {
            case OpState:
                string before = Room.Phase, id = Room.Id;
                Room = JsonSerializer.Deserialize<RoomInfo>(text, Json);
                Room.Id = id;
                if (Room.Phase != "playing") _go = null;
                // Ha acabado: los logros y los números ya son otros.
                if (before == "playing" && Room.Phase == "lobby") _ = Quietly(LoadProfile);
                break;
            case OpChatted:
                var line = JsonSerializer.Deserialize<Chatted>(text, Json);
                Chat.Add((line.From, line.Text));
                if (Chat.Count > ChatLines) Chat.RemoveAt(0);
                break;
            case OpGo:
                _go = JsonSerializer.Deserialize<Go>(text, Json);
                Play();
                break;
            case OpNotice: Told(JsonSerializer.Deserialize<Notice>(text, Json).Text); break;
            case OpKicked: LeftRoom(JsonSerializer.Deserialize<Notice>(text, Json).Text); return;
        }
        Changed();
    }

    public bool CanPlay => _go != null;

    /// <summary>Entra en la partida de la sala, también si se había salido de ella.</summary>
    public void Play()
    {
        bool outside = Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer or null;
        if (_go == null || !outside && _playing == _go.Match) return;
        // Puede que aún se estén viendo los resultados de la anterior.
        if (!outside) Multiplayer.MultiplayerPeer.Close();
        _playing = _go.Match;
        GetNode<NetworkSystem>("/root/NetworkSystem").StartClient(_go.Address, _go.Port, _go.Ticket);
    }

    private void Receive(IApiNotification n)
    {
        if (n.Code == InviteCode)
        {
            Invited = JsonSerializer.Deserialize<Invitation>(n.Content, Json);
            Changed();
        }
        // Los números negativos son de Nakama: peticiones de amistad y respuestas.
        else if (n.Code < 0) _ = Quietly(LoadFriends);
    }

    // --- Errores ---

    /// <summary>Para lo que, si falla, no hay nada que decir ni que hacer.</summary>
    private static async Task Quietly(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) { GD.Print($"Online: {e.Message}"); }
    }

    /// <summary>Lo que ha pasado, para enseñarlo.</summary>
    public static string Explain(Exception e) => e switch
    {
        ApiResponseException { Message: "Invalid credentials." } or ApiResponseException { Message: "User account not found." } => "El correo o la contraseña no son correctos.",
        ApiResponseException { Message: var m } when m.Contains("Invalid email") => "Ese correo no parece correcto.",
        ApiResponseException { Message: var m } when m.Contains("Password must be") => "La contraseña tiene que tener al menos 8 caracteres.",
        ApiResponseException { StatusCode: >= 500 or 0 } => "El servidor no responde. Prueba en un momento.",
        ApiResponseException api => api.Message,
        InvalidOperationException => e.Message,
        HttpRequestException or TaskCanceledException or TimeoutException or System.Net.Sockets.SocketException => "No se puede conectar con el servidor.",
        _ => e.Message,
    };
}
