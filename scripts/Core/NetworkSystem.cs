using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Abre y cierra conexiones. No sabe nada de la partida.</summary>
public partial class NetworkSystem : Node
{
    /// <summary>Plazas de más para poder decirle "está lleno" a quien sobra, en vez de no contestar.</summary>
    private const int RejectionSlots = 4;
    private const double ConnectTimeoutSeconds = 8;
    private const string Welcome = "ok";
    /// <summary>Lo que se envía al entrar, además de la versión. Vacío en servidores sin salas.</summary>
    private string _ticket = "";
    /// <summary>Servidor de salas: con qué pase ha entrado cada uno.</summary>
    public Dictionary<long, Ticket> Tickets { get; } = new();

    /// <summary>Servidor de salas: lee el pase de quien llega, o null si no vale. Sin esto entra cualquiera.</summary>
    public Func<string, Ticket> ReadTicket { get; set; }

    // Servidor: a quién se ha dejado entrar.
    private readonly HashSet<long> _accepted = new();
    /// <summary>Los que están entrando en el sitio de su propia conexión anterior.</summary>
    private readonly HashSet<long> _returning = new();
    /// <summary>Servidor: alguien ha dejado su sitio y está volviendo a entrar. Mientras, la partida no se da por vacía.</summary>
    public bool SomeoneReturns => _returning.Count > 0;
    /// <summary>Servidor: volvía y al final no ha entrado.</summary>
    public event Action ReturnFailed;
    private SceneMultiplayer Scene => (SceneMultiplayer)Multiplayer;

    public static int MaxPlayers => LaunchOptions.MaxPlayers ?? 8;

    private string _leaveReason = "";

    /// <summary>True si este proceso es un servidor sin jugador local.</summary>
    public bool IsDedicatedServer { get; private set; }

    public override void _Ready()
    {
        Scene.AuthCallback = Callable.From<int, byte[]>(OnAuthMessage);
        Scene.AuthTimeout = 5;
        Scene.PeerAuthenticating += OnAuthenticating;
        Scene.PeerAuthenticationFailed += id =>
        {
            _accepted.Remove(id);
            Tickets.Remove(id);
            if (_returning.Remove(id)) ReturnFailed?.Invoke();
        };
        Multiplayer.PeerDisconnected += id =>
        {
            _accepted.Remove(id);
            _returning.Remove(id);
            // Después de que la partida haya apuntado sus resultados.
            Callable.From(() => Tickets.Remove(id)).CallDeferred();
        };
        Multiplayer.PeerConnected += id => _returning.Remove(id);
        Multiplayer.PeerConnected += id => GD.Print($"NetworkSystem: Peer connected: {id}");
        Multiplayer.PeerDisconnected += id => GD.Print($"NetworkSystem: Peer disconnected: {id}");
        Multiplayer.ConnectedToServer += () => GD.Print("NetworkSystem: Connected to server");
        Multiplayer.ConnectionFailed += () => ReturnToMenu("No se ha podido conectar con el servidor.");
        Multiplayer.ServerDisconnected += () => ReturnToMenu("Se ha perdido la conexión con el servidor.");
    }

    /// <param name="practice">A qué se juega contra bots. Sin él, Zombies en solitario.</param>
    public void StartSinglePlayer(RoomSettings practice = null)
    {
        LaunchOptions.Override(practice?.Practice() ?? new());
        IsDedicatedServer = false;
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        GetNode<Master>("/root/Master").LoadGame();
    }

    public bool StartDedicatedServer(int port)
    {
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateServer(port, MaxPlayers + RejectionSlots);
        if (error != Error.Ok)
        {
            GD.PrintErr($"NetworkSystem: Cannot listen on port {port}: {error}");
            return false;
        }

        IsDedicatedServer = true;
        Multiplayer.MultiplayerPeer = peer;
        GD.Print($"NetworkSystem: Dedicated server listening on port {port}");
        return true;
    }

    /// <param name="ticket">El pase que da la sala, si se entra desde una.</param>
    public void StartClient(string address, int port, string ticket = "")
    {
        _ticket = ticket;
        IsDedicatedServer = false;
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateClient(address, port);
        if (error != Error.Ok)
        {
            ReturnToMenu("No se encuentra el servidor de la partida.");
            return;
        }

        GD.Print($"NetworkSystem: Connecting to {address}:{port}...");
        Multiplayer.MultiplayerPeer = peer;
        GetNode<Master>("/root/Master").LoadGame();

        GetTree().CreateTimer(ConnectTimeoutSeconds).Timeout += () =>
        {
            if (Multiplayer.MultiplayerPeer == peer && peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connecting)
                ReturnToMenu("El servidor de la partida no responde.");
        };
    }

    // --- Entrada ---
    // Ocurre antes de que Godot dé a nadie por conectado, así que también funciona entre
    // versiones que no se entenderían. El cliente manda su versión y el servidor contesta.

    private void OnAuthenticating(long id)
    {
        KeepEveryPacket((int)id);
        if (!IsDedicatedServer) Scene.SendAuth((int)id, (_ticket == "" ? GameVersion.Current : $"{GameVersion.Current}\n{_ticket}").ToUtf8Buffer());
    }

    /// <summary>
    /// ENet, si nota que los mensajes tardan de repente, tira a propósito hasta 31 de cada 32 de los que van sin
    /// acuse: los comandos y los snapshots. Un tirón al cargar el mapa lo dejaba así varios segundos.
    /// </summary>
    private void KeepEveryPacket(int id) =>
        (Multiplayer.MultiplayerPeer as ENetMultiplayerPeer)?.GetPeer(id)?.ThrottleConfigure(interval: 5000, acceleration: (int)ENetPacketPeer.PacketThrottleScale, deceleration: 0);

    private void OnAuthMessage(int id, byte[] data)
    {
        string text = data.GetStringFromUtf8();
        if (!IsDedicatedServer)
        {
            if (text == Welcome) Scene.CompleteAuth(id);
            else ReturnToMenu(text);
            return;
        }

        string[] lines = text.Split('\n', 2);
        text = lines[0];
        Ticket ticket = lines.Length < 2 ? null : ReadTicket?.Invoke(lines[1]);
        // La misma cuenta dos veces: se queda la última conexión. La otra puede seguir abierta, o haberse cortado sin que se sepa aún.
        List<long> old = ticket == null ? new() : Tickets.Where(t => t.Value.User == ticket.User).Select(t => t.Key).ToList();
        string reason =
            text != GameVersion.Current ? $"Tu versión es la {text.Left(20)} y la del servidor, la {GameVersion.Current}. Descarga la misma versión." :
            ReadTicket != null && ticket == null ? "A esta partida se entra desde una sala." :
            _accepted.Count(a => !old.Contains(a)) >= MaxPlayers ? "El servidor está lleno. Prueba dentro de un rato." : null;
        Scene.SendAuth(id, (reason ?? Welcome).ToUtf8Buffer());
        if (reason == null)
        {
            _accepted.Add(id);
            if (old.Count > 0) _returning.Add(id);
            old.ForEach(Kick);
            if (ticket != null) Tickets[id] = ticket;
            Scene.CompleteAuth(id);
        }
        else GD.Print($"NetworkSystem: Rejected {id}: {reason}"); // se va él al leerlo; si no, caduca AuthTimeout
    }

    /// <summary>Servidor: echa a alguien. Godot no avisa de quien echa uno mismo, y todos tienen que enterarse como si se hubiera ido él.</summary>
    private void Kick(long id)
    {
        Scene.DisconnectPeer((int)id);
        Scene.EmitSignal(MultiplayerApi.SignalName.PeerDisconnected, id);
    }

    /// <summary>Por qué se volvió al menú. Se muestra una sola vez.</summary>
    public string TakeLeaveReason()
    {
        string reason = _leaveReason.Trim();
        _leaveReason = "";
        return reason;
    }

    /// <summary>Cierra la conexión y vuelve al menú.</summary>
    public void Leave()
    {
        LaunchOptions.Override(new());
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        GetNode<Master>("/root/Master").LoadMenu();
    }

    private void ReturnToMenu(string reason)
    {
        // Tras el primer motivo puede llegar además el de la desconexión.
        if (_leaveReason != "") return;
        // Al acabar, el servidor se apaga: no es un fallo, se vuelve a la sala.
        if (GetNode<Online>("/root/Online").Room is { Phase: "lobby" }) reason = " ";
        _leaveReason = reason;
        GD.Print($"NetworkSystem: Back to menu: {reason}");
        CallDeferred(nameof(Leave));
    }
}
