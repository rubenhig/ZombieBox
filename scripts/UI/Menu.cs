using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// Todo lo que hay antes de la partida: entrar, el menú y la sala. Enseña la página que toque según
/// cómo esté la cuenta (ver Online) y, encima, los avisos y las invitaciones.
/// </summary>
public partial class Menu : Control
{
    private enum Page { None, Waiting, Login, Name, Home, Room, Offline }

    private Control _root, _content;
    private Backdrop _backdrop;
    private Page _page;
    private Label _message;
    private PanelContainer _messageBox, _invitation;
    private Label _invitationText;
    private double _messageFor;
    // De una partida sin cuenta se vuelve a donde se estaba, no a la pantalla de entrar.
    private static bool _offline;

    private NetworkSystem Network => GetNode<NetworkSystem>("/root/NetworkSystem");
    private Online Online => GetNode<Online>("/root/Online");

    public string Message => _message.Text;

    public override void _Ready()
    {
        _root = Ui.Root(this);
        AddChild(_backdrop = new Backdrop());
        BuildNotices();
        Say(Network.TakeLeaveReason());

        Online.Changed += Refresh;
        Online.Told += Say;
        // Las pruebas entran a mano; y con --backend no se debe tocar la cuenta de quien juega.
        if (!Online.LoggedIn && LaunchOptions.Probe == null) _ = Resume();
        else Refresh();
        if (PlayerSettings.KeysChanged && LaunchOptions.Probe == null) _root.AddChild(new KeysNotice());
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
        Show(Online.Room != null ? Page.Room : Online.Nameless ? Page.Name : Online.LoggedIn ? Page.Home : _offline ? Page.Offline : Page.Login);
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
            Page.Room => new RoomPage { Say = Say, Try = Try, Dressed = _backdrop.Dress },
            Page.Home => new HomePage { Say = Say, Try = Try, SinglePlayer = SinglePlayer, Practice = Network.StartSinglePlayer, Dressed = _backdrop.Dress },
            Page.Name => new NamePage { Say = Say },
            Page.Login => new LoginPage { Say = Say, Offline = () => { _offline = true; Refresh(); } },
            Page.Offline => new OfflinePage { SinglePlayer = SinglePlayer, Practice = Network.StartSinglePlayer, Back = () => { _offline = false; Refresh(); } },
            _ => new Control { MouseFilter = MouseFilterEnum.Ignore },
        };
        _root.AddChild(_content);
        _root.MoveChild(_content, 0); // debajo de los avisos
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

    private void SinglePlayer() => Network.StartSinglePlayer();

    // --- Avisos ---

    private void BuildNotices()
    {
        var top = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _root.AddChild(top);
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 12);
        top.GrowHorizontal = GrowDirection.Both;
        _messageBox = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _messageBox.AddThemeStyleboxOverride("panel", Ui.Framed(Ui.Background, Ui.Accent, 14));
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
