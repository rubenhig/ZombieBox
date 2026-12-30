using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>La sala: quién está, a qué se va a jugar y el chat. Los ajustes los cambia quien la lleva.</summary>
public partial class RoomPage : Control
{
    public Action<string> Say { get; set; }
    public Func<Func<Task>, Task> Try { get; set; }

    private Label _code, _count, _chat;
    private VBoxContainer _members, _settings;
    private Button _start;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var margin = Ui.Full(this, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 70);
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 24);
        margin.AddChild(rows);

        HBoxContainer top = Ui.Row(rows, 20);
        _code = Ui.Label(top, "", 52, Ui.Accent);
        Ui.Button(top, "Copiar código", () =>
        {
            DisplayServer.ClipboardSet(Online.Room.Code);
            Say("Código copiado.");
        });
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        Ui.Button(top, "Personalizar", () => AddChild(new LoadoutScreen()));
        Ui.Button(top, "Salir de la sala", () => _ = Try(Online.LeaveRoom));

        HBoxContainer columns = Ui.Row(rows, 24);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        VBoxContainer players = Ui.Card(columns, "");
        _count = Ui.Label(players, "", 26, Ui.Accent);
        _members = Ui.Scroll(players);

        VBoxContainer game = Ui.Card(columns, "Partida", 560);
        _settings = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _settings.AddThemeConstantOverride("separation", 14);
        game.AddChild(_settings);
        _start = Ui.Button(game, "", Start, primary: true);
        _start.CustomMinimumSize = new Vector2(0, 76);

        var side2 = new VBoxContainer { CustomMinimumSize = new Vector2(460, 0) };
        side2.AddThemeConstantOverride("separation", 24);
        columns.AddChild(side2);
        VBoxContainer chat = Ui.Card(side2, "Chat");
        _chat = Ui.Label(chat, "", 20);
        (_chat.SizeFlagsVertical, _chat.VerticalAlignment, _chat.ClipText, _chat.AutowrapMode) = (SizeFlags.ExpandFill, VerticalAlignment.Bottom, true, TextServer.AutowrapMode.WordSmart);
        var say = new LineEdit { PlaceholderText = "Escribe y pulsa Intro", MaxLength = 200, KeepEditingOnTextSubmit = true };
        chat.AddChild(say);
        say.TextSubmitted += text =>
        {
            Online.Say(text);
            say.Text = "";
        };
        VBoxContainer friends = Ui.Card(side2, "Amigos");
        friends.AddChild(new FriendsPanel { Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });

        Online.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree() => Online.Changed -= Refresh;

    private void Start()
    {
        if (Online.CanPlay) Online.Play();
        else Online.StartMatch();
    }

    private void Refresh()
    {
        if (Online.Room is not { } room) return;
        bool leads = Online.Leads, idle = room.Phase == "lobby", teams = room.Settings.Mode == GameMode.Teams;
        _code.Text = $"Sala {room.Code}";
        _count.Text = $"Jugadores  {room.Members.Count} / {room.Settings.MaxPlayers}";

        int mine = room.Members.FirstOrDefault(m => m.User == Online.UserId)?.Team ?? 0;
        Ui.Clear(_members);
        foreach (RoomMember m in room.Members)
        {
            HBoxContainer row = Ui.Row(_members);
            Label name = Ui.Label(row, m.Name + (m.User == room.Leader ? "  ★" : ""), 26, m.User == Online.UserId ? Ui.Accent : null);
            (name.SizeFlagsHorizontal, name.ClipText) = (SizeFlags.ExpandFill, true);
            string side = m.Team switch { 1 => "Equipo A", 2 => "Equipo B", _ => "Da igual" };
            if (teams && m.User == Online.UserId && idle) Ui.Small(row, $"‹ {side} ›", () => Online.ChooseTeam((m.Team + 1) % 3));
            else if (teams) Ui.Label(row, side, 20, m.Team == 0 || mine == 0 ? Ui.Muted : m.Team == mine ? Ui.Mate : Ui.Rival);
            if (leads && m.User != Online.UserId) Ui.Small(row, "Echar", () => Online.Kick(m.User));
        }

        Ui.Clear(_settings);
        RoomSettings s = room.Settings;
        bool can = leads && idle;
        string[] maps = new[] { "" }.Concat(s.Maps.Select(m => m.Id)).ToArray();
        Setting("Modo", GameMode.TitleOf(s.Mode), can, step => new { mode = Turn(RoomSettings.Modes, s.Mode, step) });
        Setting("Mapa", s.MapTitle, can && s.Maps.Length > 1, step => new { map = Turn(maps, s.Map, step) });
        if (s.Mode == GameMode.LastStanding) Setting("Rondas para ganar", $"{s.Score}", can, step => new { score = s.Score + step });
        else if (s.Mode != GameMode.Zombies)
        {
            Setting("Bajas para ganar", $"{s.Score}", can, step => new { score = s.Score + step * 5 });
            Setting("Tiempo", $"{s.Minutes} min", can, step => new { minutes = s.Minutes + step });
        }
        Setting("Rellenar con bots", s.Bots == 0 ? "No" : $"hasta {s.Bots}", can, step => new { bots = s.Bots + step });
        Setting("Quién puede entrar", s.IsPublic ? "Cualquiera" : "Con el código", can, _ => new { isPublic = !s.IsPublic });

        _start.Text = room.Phase == "starting" ? "Preparando la partida…" : Online.CanPlay ? "Volver a la partida" : leads ? "Empezar" : "Esperando a que empiece";
        _start.Disabled = !Online.Connected || room.Phase == "starting" || !Online.CanPlay && !leads;
        _chat.Text = string.Join("\n", Online.Chat.TakeLast(14).Select(c => $"{c.From}: {c.Text}"));
    }

    private void Setting(string title, string value, bool can, Func<int, object> change)
    {
        HBoxContainer row = Ui.Row(_settings);
        Label name = Ui.Label(row, title, 22, Ui.Muted);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (can) Ui.Small(row, " ‹ ", () => Online.ChangeSettings(change(-1)));
        Label shown = Ui.Label(row, value, 24, null, HorizontalAlignment.Center);
        shown.CustomMinimumSize = new Vector2(190, 0);
        if (can) Ui.Small(row, " › ", () => Online.ChangeSettings(change(1)));
    }

    private static string Turn(string[] all, string now, int step) => all[Mathf.PosMod(Array.IndexOf(all, now) + step, all.Length)];
}
