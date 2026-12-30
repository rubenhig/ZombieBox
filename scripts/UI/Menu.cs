using Godot;

/// <summary>Pantalla de inicio: a qué servidor entrar y con qué nombre. Explica por qué se volvió a ella.</summary>
public partial class Menu : Control
{
    private LineEdit _name, _address, _port;
    private Label _message;
    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");

    public string Message => _message.Text;

    public override void _Ready()
    {
        Control root = Ui.Root(this);
        VBoxContainer column = Ui.Dialog(root, Ui.Background, 620);

        Ui.Label(column, "ZombieBox", 72, Ui.Accent, HorizontalAlignment.Center);
        _message = Ui.Label(column, "", 22, Ui.Danger, HorizontalAlignment.Center);
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Show(Network.TakeLeaveReason());

        _name = Ui.Field(column, "Tu nombre", PlayerSettings.Name, "Jugador", 16);
        var server = new HBoxContainer();
        server.AddThemeConstantOverride("separation", 16);
        column.AddChild(server);
        _address = Ui.Field(server, "Dirección del servidor", PlayerSettings.Address, "127.0.0.1", 253);
        _port = Ui.Field(server, "Puerto", PlayerSettings.Port.ToString(), "7777", 5);
        ((Control)_port.GetParent()).SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _port.CustomMinimumSize = new Vector2(130, 54);
        foreach (LineEdit field in new[] { _name, _address, _port }) field.TextSubmitted += _ => Join();

        Ui.Button(column, "Jugar online", Join, primary: true);
        Ui.Button(column, "Un jugador (Zombies)", () => { Remember(); Network.StartSinglePlayer(); });
        Ui.Button(column, "Personalizar", () => AddChild(new LoadoutScreen()));
        Ui.Button(column, $"Logros ({Profile.Count} de {Achievement.All.Length})", () => AddChild(new AchievementsScreen()));
        Ui.VolumeSlider(column);
        Ui.Label(root, $"v{GameVersion.Current}", 18, Ui.Muted).Position = new Vector2(20, 16);
        Ui.Button(column, "Salir", () => GetTree().Quit());
    }

    /// <summary>Rellena los campos y entra, como haría una persona.</summary>
    public void Join(string name, string address, string port)
    {
        (_name.Text, _address.Text, _port.Text) = (name, address, port);
        Join();
    }

    private void Join()
    {
        if (_address.Text.Trim() == "") { Show("Escribe la dirección del servidor."); return; }
        if (!int.TryParse(_port.Text.Trim(), out int port) || port is < 1 or > 65535) { Show("El puerto debe ser un número entre 1 y 65535."); return; }
        Remember();
        PlayerSettings.Port = port;
        PlayerSettings.Save();
        Network.StartClient(PlayerSettings.Address, port);
    }

    private void Remember()
    {
        PlayerSettings.Name = _name.Text.Trim();
        PlayerSettings.Address = _address.Text.Trim();
        PlayerSettings.Save();
    }

    private void Show(string message)
    {
        _message.Text = message;
        _message.Visible = message != "";
    }
}
