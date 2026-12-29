using Godot;

/// <summary>Abre y cierra conexiones. No sabe nada de la partida.</summary>
public partial class NetworkSystem : Node
{
    private const int MaxPlayers = 8;

    /// <summary>True si este proceso es un servidor sin jugador local.</summary>
    public bool IsDedicatedServer { get; private set; }

    public override void _Ready()
    {
        Multiplayer.PeerConnected += id => GD.Print($"NetworkSystem: Peer connected: {id}");
        Multiplayer.PeerDisconnected += id => GD.Print($"NetworkSystem: Peer disconnected: {id}");
        Multiplayer.ConnectedToServer += () => GD.Print("NetworkSystem: Connected to server");
        Multiplayer.ConnectionFailed += () => ReturnToMenu("no se pudo conectar");
        Multiplayer.ServerDisconnected += () => ReturnToMenu("se perdió la conexión");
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
        Error error = peer.CreateServer(port, MaxPlayers);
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
        var peer = new ENetMultiplayerPeer();
        Error error = peer.CreateClient(address, port);
        if (error != Error.Ok)
        {
            GD.PrintErr($"NetworkSystem: Cannot connect to {address}:{port}: {error}");
            return;
        }

        GD.Print($"NetworkSystem: Connecting to {address}:{port}...");
        Multiplayer.MultiplayerPeer = peer;
        GetNode<Master>("/root/Master").LoadGame();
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
        GD.Print($"NetworkSystem: Back to menu, {reason}");
        CallDeferred(nameof(Leave));
    }
}
