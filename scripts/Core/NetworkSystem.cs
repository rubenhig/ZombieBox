using Godot;
using System.Collections.Generic;

/// <summary>Abre y cierra conexiones. No sabe nada de la partida.</summary>
public partial class NetworkSystem : Node
{
    /// <summary>Plazas de más para poder decirle "está lleno" a quien sobra, en vez de no contestar.</summary>
    private const int RejectionSlots = 4;
    private const double ConnectTimeoutSeconds = 8;
    private const string Welcome = "ok";

    // Servidor: a quién se ha dejado entrar.
    private readonly HashSet<long> _accepted = new();
    private SceneMultiplayer Scene => (SceneMultiplayer)Multiplayer;

    public static int MaxPlayers => LaunchOptions.MaxPlayers ?? 8;

    /// <summary>Servidor al que se está conectado o conectando.</summary>
    public string Address { get; private set; } = "";
    private string _leaveReason = "";

    /// <summary>True si este proceso es un servidor sin jugador local.</summary>
    public bool IsDedicatedServer { get; private set; }

    public override void _Ready()
    {
        Scene.AuthCallback = Callable.From<int, byte[]>(OnAuthMessage);
        Scene.AuthTimeout = 5;
        Scene.PeerAuthenticating += OnAuthenticating;
        Scene.PeerAuthenticationFailed += id => _accepted.Remove(id);
        Multiplayer.PeerDisconnected += id => _accepted.Remove(id);
        Multiplayer.PeerConnected += id => GD.Print($"NetworkSystem: Peer connected: {id}");
        Multiplayer.PeerDisconnected += id => GD.Print($"NetworkSystem: Peer disconnected: {id}");
        Multiplayer.ConnectedToServer += () => GD.Print("NetworkSystem: Connected to server");
        Multiplayer.ConnectionFailed += () => ReturnToMenu("No se ha podido conectar con el servidor.");
        Multiplayer.ServerDisconnected += () => ReturnToMenu("Se ha perdido la conexión con el servidor.");
    }

    public void StartSinglePlayer()
    {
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

    public void StartClient(string address, int port)
    {
        IsDedicatedServer = false;
        Address = $"{address}:{port}";
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateClient(address, port);
        if (error != Error.Ok)
        {
            ReturnToMenu($"No se encuentra el servidor {Address}. Revisa la dirección.");
            return;
        }

        GD.Print($"NetworkSystem: Connecting to {address}:{port}...");
        Multiplayer.MultiplayerPeer = peer;
        GetNode<Master>("/root/Master").LoadGame();

        GetTree().CreateTimer(ConnectTimeoutSeconds).Timeout += () =>
        {
            if (Multiplayer.MultiplayerPeer == peer && peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connecting)
                ReturnToMenu($"El servidor {Address} no responde.");
        };
    }

    // --- Entrada ---
    // Ocurre antes de que Godot dé a nadie por conectado, así que también funciona entre
    // versiones que no se entenderían. El cliente manda su versión y el servidor contesta.

    private void OnAuthenticating(long id)
    {
        if (!IsDedicatedServer) Scene.SendAuth((int)id, GameVersion.Current.ToUtf8Buffer());
    }

    private void OnAuthMessage(int id, byte[] data)
    {
        string text = data.GetStringFromUtf8();
        if (!IsDedicatedServer)
        {
            if (text == Welcome) Scene.CompleteAuth(id);
            else ReturnToMenu(text);
            return;
        }

        string reason =
            text != GameVersion.Current ? $"Tu versión es la {text.Left(20)} y la del servidor, la {GameVersion.Current}. Descarga la misma versión." :
            _accepted.Count >= MaxPlayers ? "El servidor está lleno. Prueba dentro de un rato." : null;
        Scene.SendAuth(id, (reason ?? Welcome).ToUtf8Buffer());
        if (reason == null)
        {
            _accepted.Add(id);
            Scene.CompleteAuth(id);
        }
        else GD.Print($"NetworkSystem: Rejected {id}: {reason}"); // se va él al leerlo; si no, caduca AuthTimeout
    }

    /// <summary>Por qué se volvió al menú. Se muestra una sola vez.</summary>
    public string TakeLeaveReason()
    {
        string reason = _leaveReason;
        _leaveReason = "";
        return reason;
    }

    /// <summary>Cierra la conexión y vuelve al menú.</summary>
    public void Leave()
    {
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        GetNode<Master>("/root/Master").LoadMenu();
    }

    private void ReturnToMenu(string reason)
    {
        // Tras el primer motivo puede llegar además el de la desconexión.
        if (_leaveReason != "") return;
        _leaveReason = reason;
        GD.Print($"NetworkSystem: Back to menu: {reason}");
        CallDeferred(nameof(Leave));
    }
}
