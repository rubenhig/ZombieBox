using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>Amigos, peticiones y quién está conectado. Desde una sala, además, se les invita.</summary>
public partial class FriendsPanel : VBoxContainer
{
    private const double RefreshSeconds = 10;

    public Action<string> Say { get; set; }
    public Func<Func<Task>, Task> Try { get; set; }
    private VBoxContainer _list;
    private double _since;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 12);
        HBoxContainer add = Ui.Row(this);
        var name = new LineEdit { PlaceholderText = "Nombre del jugador", MaxLength = 16, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        add.AddChild(name);
        void Add()
        {
            string who = name.Text.Trim();
            if (who == "") return;
            name.Text = "";
            _ = Try(async () =>
            {
                await Online.AddFriend(who);
                bool known = Online.Friends.Any(f => f.Name.Equals(who, StringComparison.OrdinalIgnoreCase));
                Say(known ? "" : $"No hay nadie que se llame {who}.");
            });
        }
        name.TextSubmitted += _ => Add();
        Ui.Small(add, "Añadir", Add);
        _list = Ui.Scroll(this);
        Online.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree() => Online.Changed -= Refresh;

    public override void _Process(double delta)
    {
        // Nakama avisa de las peticiones, pero no de quién entra y sale.
        _since += delta;
        if (_since < RefreshSeconds || !Online.Connected) return;
        _since = 0;
        _ = Online.LoadFriendsQuietly();
    }

    private void Refresh()
    {
        Ui.Clear(_list);
        if (Online.Friends.Count == 0) Ui.Label(_list, "Añade a alguien por su nombre\npara jugar juntos.", 20, Ui.Muted);
        foreach (Friend f in Online.Friends.Where(f => f.State != FriendState.Blocked))
        {
            HBoxContainer row = Ui.Row(_list, 8);
            bool friend = f.State == FriendState.Friend;
            Ui.Label(row, "●", 18, friend && f.IsOnline ? Ui.Good : new Color(Ui.Muted, 0.35f));
            Label name = Ui.Label(row, f.Name, 22, friend && f.IsOnline ? null : Ui.Muted);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.ClipText = true;
            if (f.State == FriendState.AsksMe) Ui.Small(row, "Aceptar", () => _ = Try(() => Online.AddFriend(f.Name)));
            else if (f.State == FriendState.Asked) Ui.Label(row, "pendiente", 16, Ui.Muted);
            else if (f.IsOnline && Online.Room is { } room && room.Members.All(m => m.User != f.User)) Ui.Small(row, "Invitar", () =>
            {
                Online.Invite(f.User);
                Say($"Invitación enviada a {f.Name}.");
            });
            Button remove = Ui.Small(row, "✕", () => _ = Try(() => Online.RemoveFriend(f.User)));
            remove.TooltipText = friend ? "Quitar de amigos" : "Rechazar";
        }
    }
}
