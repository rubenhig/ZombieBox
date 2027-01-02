using Godot;

/// <summary>Punto de entrada: decide si este proceso es servidor o cliente y cambia de escena.</summary>
public partial class Master : Node
{
    private Node _currentScene;

    public override void _Ready()
    {
        var network = GetNode<NetworkSystem>("/root/NetworkSystem");
        PlayerSettings.Keys.Apply();
        WeaponData.KeepAll();
        Look.UseEverywhere();

        if (LaunchOptions.Probe != null) AddChild(new IntegrationProbe { Name = "IntegrationProbe" });

        if (LaunchOptions.Offscreen && DisplayServer.GetName() != "headless") AddChild(new Offscreen { Name = "Offscreen" });

        if (LaunchOptions.Host != null) AddChild(new GameHost { Name = "GameHost" });
        else if (LaunchOptions.Server)
        {
            if (network.StartDedicatedServer(LaunchOptions.Port)) LoadGame();
            else GetTree().Quit(1);
        }
        else if (!PlayerSettings.Fullscreen) PlayerSettings.ApplyWindow();

        if (LaunchOptions.Host != null || LaunchOptions.Server) return;
        if (!LaunchOptions.View3D || DisplayServer.GetName() == "headless")
        {
            Begin(network);
            return;
        }
        var preheat = new Preheat { Name = "Preheat" };
        preheat.Done += () => Begin(network);
        AddChild(preheat);
    }

    private void Begin(NetworkSystem network)
    {
        if (LaunchOptions.SinglePlayer) network.StartSinglePlayer();
        else if (LaunchOptions.Connect != null) network.StartClient(LaunchOptions.Connect, LaunchOptions.Port);
        else LoadMenu();
    }

    public void LoadMenu() => CallDeferred(nameof(SwitchScene), "res://scenes/ui/Menu.tscn");

    public void LoadGame() => CallDeferred(nameof(SwitchScene), "res://scenes/systems/GameSession.tscn");

    private void SwitchScene(string path)
    {
        if (_currentScene != null)
        {
            // Se saca del árbol ya, para que la escena nueva conserve el nombre: las rutas
            // de los nodos tienen que ser iguales en servidor y clientes.
            RemoveChild(_currentScene);
            _currentScene.QueueFree();
        }

        _currentScene = GD.Load<PackedScene>(path).Instantiate();
        AddChild(_currentScene);
    }
}
