using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// Todo lo que hay antes de la partida: entrar, el menú y la sala. Enseña la página que toque según
/// cómo esté la cuenta (ver Online) y, encima, los avisos y las invitaciones.
/// </summary>
public partial class Menu : Control
{
    private enum Page { None, Waiting, Login, Home, Room, Offline }

    private Control _root, _content;
    private Page _page;
    private Label _message;
    private PanelContainer _messageBox, _invitation;
    private Label _invitationText;
    private double _messageFor;
    private bool _offline;

    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");
    private Online Online => GetNode<Online>("/root/Online");

    public string Message => _message.Text;

    public override void _Ready()
    {
        _root = Ui.Root(this);
        Ui.Full(_root, new ColorRect { Color = Ui.Background });
        BuildNotices();
        Say(Network.TakeLeaveReason());

        Online.Changed += Refresh;
        Online.Told += Say;
        // Las pruebas entran a mano; y con --backend no se debe tocar la cuenta de quien juega.
        if (!Online.LoggedIn && LaunchOptions.Probe == null) _ = Resume();
        else Refresh();
    }

    public override void _ExitTree()
    {
        Online.Changed -= Refresh;
        Online.Told -= Say;
    }

    private async Task Resume()
    {
        Show(Page.Waiting);
        await Try(Online.Resume);
        if (IsInstanceValid(this) && IsInsideTree()) Refresh();
    }

    private void Refresh()
    {
        Show(Online.Room != null ? Page.Room : Online.LoggedIn ? Page.Home : _offline ? Page.Offline : Page.Login);
        _invitation.Visible = Online.Invited != null;
        if (Online.Invited is { } i) _invitationText.Text = $"{i.From} te invita a jugar a {GameMode.TitleOf(i.Mode)}";
    }

    private void Show(Page page)
    {
        if (page == _page) return;
        _page = page;
        _content?.QueueFree();
        _content = page switch
        {
            Page.Room => new RoomPage { Say = Say, Try = Try },
            Page.Home => new HomePage { Say = Say, Try = Try, SinglePlayer = SinglePlayer, Direct = Direct },
            Page.Login => new LoginPage { Say = Say, Offline = () => { _offline = true; Refresh(); } },
            Page.Offline => new OfflinePage { Say = Say, SinglePlayer = SinglePlayer, Direct = Direct, Back = () => { _offline = false; Refresh(); } },
            _ => new Control { MouseFilter = MouseFilterEnum.Ignore },
        };
        _root.AddChild(_content);
        _root.MoveChild(_content, 1); // encima del fondo y debajo de los avisos
    }

    /// <summary>Hace algo que puede fallar y enseña el motivo.</summary>
    private async Task Try(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e)
        {
            GD.Print($"Menu: {e.GetType().Name}: {e.Message}");
            if (IsInstanceValid(this) && IsInsideTree()) Say(Online.Explain(e));
        }
    }

    // --- Sin salas ---

    private void SinglePlayer() => Network.StartSinglePlayer();
    private void Direct() => AddChild(new DirectScreen { Connect = Join });

    /// <summary>Entra en un servidor por su dirección, sin cuenta ni sala.</summary>
    public void Join(string name, string address, string port)
    {
        if (address.Trim() == "") { Say("Escribe la dirección del servidor."); return; }
        if (!int.TryParse(port.Trim(), out int number) || number is < 1 or > 65535) { Say("El puerto debe ser un número entre 1 y 65535."); return; }
        (PlayerSettings.Name, PlayerSettings.Address, PlayerSettings.Port) = (name.Trim(), address.Trim(), number);
        PlayerSettings.Save();
        Network.StartClient(PlayerSettings.Address, number);
    }

    // --- Avisos ---

    private void BuildNotices()
    {
        var top = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _root.AddChild(top);
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 12);
        top.GrowHorizontal = GrowDirection.Both;
        _messageBox = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _messageBox.AddThemeStyleboxOverride("panel", Ui.Box(new Color("3d4a5c"), 8, 10));
        top.AddChild(_messageBox);
        _message = Ui.Label(_messageBox, "", 22, null, HorizontalAlignment.Center);

        _invitation = new PanelContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        top.AddChild(_invitation);
        HBoxContainer row = Ui.Row(_invitation, 16);
        _invitationText = Ui.Label(row, "", 24);
        Ui.Button(row, "Entrar", () => _ = Try(() => Online.JoinRoom(Online.Invited.Code)), primary: true);
        Ui.Button(row, "Ahora no", Online.DropInvitation);
    }

    private void Say(string message)
    {
        _message.Text = message;
        _messageBox.Visible = message != "";
        _messageFor = 8;
    }

    public override void _Process(double delta)
    {
        _messageFor -= delta;
        if (_messageFor <= 0) _messageBox.Visible = false;
    }
}
