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
    public string Title { get; set; } = "";
    /// <summary>Cuántos caben uno al lado del otro.</summary>
    public int Columns { get; set; } = 1;
    private GridContainer _list;
    private double _since;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 10);
        HBoxContainer add = Ui.Row(this);
        if (Title != "") Ui.Write(add, Title, 27, Tone.Title);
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
        _list = Ui.Grid(Ui.Scroll(this), Columns, 10, 8);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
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
        if (Online.Friends.Count == 0) Ui.Write(_list, "Añade a alguien por su nombre para jugar juntos.", 23, Tone.Quiet);
        foreach (Friend f in Online.Friends.Where(f => f.State != FriendState.Blocked))
        {
            bool friend = f.State == FriendState.Friend, here = friend && f.IsOnline;
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
            StyleBoxFlat box = Look.Flat(Look.Table, 8, 6);
            (box.ContentMarginLeft, box.ContentMarginRight) = (12, 8);
            card.AddThemeStyleboxOverride("panel", box);
            _list.AddChild(card);
            HBoxContainer row = Ui.Row(card, 8);
            row.AddChild(new Pilot { Color = here ? Look.Green : Look.CaseEdge });
            VBoxContainer text = Ui.Column(row, -6);
            (text.SizeFlagsHorizontal, text.Alignment) = (SizeFlags.ExpandFill, BoxContainer.AlignmentMode.Center);
            Ui.Write(text, f.Name, 24, here ? Tone.Strong : Tone.Quiet).Stretch();
            // No solo la luz: también se dice.
            Ui.Write(text, f.State switch { FriendState.AsksMe => Columns > 1 ? "Petición" : "Quiere ser tu amigo", FriendState.Asked => "Pendiente", _ => f.IsOnline ? "Conectado" : "Desconectado" }, 20, Tone.Quiet).Stretch();
            if (f.State == FriendState.AsksMe) Ui.Small(row, "Aceptar", () => _ = Try(() => Online.AddFriend(f.Name)));
            else if (here && Online.Room is { } room && room.Members.All(m => m.User != f.User)) Ui.Small(row, "Invitar", () =>
            {
                Online.Invite(f.User);
                Say($"Invitación enviada a {f.Name}.");
            });
            Button remove = Ui.Small(row, "×", () => _ = Try(() => Online.RemoveFriend(f.User)));
            remove.TooltipText = friend ? "Quitar de amigos" : "Rechazar";
            foreach (Button key in row.GetChildren().OfType<Button>()) key.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }
}
