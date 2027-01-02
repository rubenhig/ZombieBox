using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>La sala: quién está, a qué se va a jugar y el chat. Los ajustes los cambia quien la lleva.</summary>
public partial class RoomPage : Control
{
    public Action<string> Say { get; set; }
    public Func<Func<Task>, Task> Try { get; set; }
    public Action Dressed { get; set; }

    private Label _count, _chat, _code;
    private VBoxContainer _members, _settings;
    private Button _start;
    // Lo último dibujado. Solo se rehace lo que cambia: si no, un aviso cualquiera se comería un clic a medias.
    private string _shownMembers, _shownSettings;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer page = Ui.Screen(this, 24);

        HBoxContainer top = Ui.Row(page, 16);
        Ui.Title(top, "Sala", 40).SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", Ui.Framed(Ui.Background, Ui.Accent, 8));
        top.AddChild(plate);
        _code = Ui.Title(plate, "", 40, Ui.Accent, HorizontalAlignment.Center);
        _code.CustomMinimumSize = new Vector2(230, 0);
        Ui.Button(top, "Copiar código", () =>
        {
            DisplayServer.ClipboardSet(Online.Room.Code);
            Say("Código copiado. Pásaselo a tus amigos.");
        });
        Ui.Spring(top);
        Ui.Button(top, "Personalizar", () => AddChild(new LoadoutScreen { Closed = () => Dressed() }));
        Ui.Button(top, "Salir de la sala", () => _ = Try(Online.LeaveRoom));

        HBoxContainer columns = Ui.Row(page, 20);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        VBoxContainer players = Ui.Card(columns, "", 420);
        _count = Ui.Title(players, "", 20, Ui.Muted);
        _members = Ui.Scroll(players);

        VBoxContainer game = Ui.Card(columns, "");
        _settings = Ui.Column(game, 12);
        _settings.SizeFlagsVertical = SizeFlags.ExpandFill;
        _start = Ui.Button(game, "", Start, primary: true);
        _start.CustomMinimumSize = new Vector2(0, 78);
        _start.AddThemeFontSizeOverride("font_size", 32);

        VBoxContainer people = Ui.Column(columns, 20);
        people.CustomMinimumSize = new Vector2(400, 0);
        VBoxContainer chat = Ui.Card(people, "Chat");
        _chat = Ui.Label(chat, "", 20);
        (_chat.SizeFlagsVertical, _chat.VerticalAlignment, _chat.ClipText, _chat.AutowrapMode) = (SizeFlags.ExpandFill, VerticalAlignment.Bottom, true, TextServer.AutowrapMode.WordSmart);
        var say = new LineEdit { PlaceholderText = "Escribe y pulsa Intro", MaxLength = 200, KeepEditingOnTextSubmit = true };
        say.AddThemeFontSizeOverride("font_size", 20);
        chat.AddChild(say);
        say.TextSubmitted += text =>
        {
            Online.Say(text);
            say.Text = "";
        };
        Ui.Card(people, "Amigos").AddChild(new FriendsPanel { Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });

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
        bool leads = Online.Leads, idle = room.Phase == "lobby";
        RoomSettings s = room.Settings;
        _code.Text = room.Code;
        _count.Text = $"Jugadores  {room.Members.Count} / {s.MaxPlayers}";

        string members = JsonSerializer.Serialize(new { room.Members, room.Leader, room.Phase, s.Mode, s.Bots });
        if (members != _shownMembers) ShowMembers(room, leads, idle);
        _shownMembers = members;
        string settings = JsonSerializer.Serialize(new { s, can = leads && idle });
        if (settings != _shownSettings) ShowSettings(s, leads && idle);
        _shownSettings = settings;

        _start.Text = (room.Phase == "starting" ? "Preparando la partida…" : Online.CanPlay ? "Volver a la partida" : leads ? "Empezar" : "Esperando a que empiece").ToUpper();
        _start.Disabled = !Online.Connected || room.Phase == "starting" || !Online.CanPlay && !leads;
        _chat.Text = Online.Chat.Count == 0 ? "" : string.Join("\n", Online.Chat.TakeLast(14).Select(c => $"{c.From}: {c.Text}"));
    }

    // --- Jugadores ---

    private void ShowMembers(RoomInfo room, bool leads, bool idle)
    {
        Ui.Clear(_members);
        if (!GameMode.IsTeam(room.Settings.Mode))
        {
            foreach (RoomMember m in room.Members) Member(m, room, leads, Ui.Line);
            Free(room.Settings.MaxPlayers - room.Members.Count, room.Settings.Bots - room.Members.Count);
            return;
        }
        int mine = room.Members.FirstOrDefault(m => m.User == Online.UserId)?.Team ?? 0;
        foreach (var (team, title) in new[] { (1, "Equipo A"), (2, "Equipo B"), (0, "Les da igual") })
        {
            Color color = team == 0 ? Ui.Muted : mine == 0 ? team == 1 ? Ui.Mate : Ui.Rival : team == mine ? Ui.Mate : Ui.Rival;
            List<RoomMember> here = room.Members.Where(m => m.Team == team).ToList();
            HBoxContainer head = Ui.Row(_members);
            Ui.Title(head, title, 20, color).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (idle && mine != team) Ui.Small(head, team == 0 ? "Me da igual" : "Ir aquí", () => Online.ChooseTeam(team));
            foreach (RoomMember m in here) Member(m, room, leads, color);
            if (team != 0 && here.Count == 0) Slot("Nadie todavía");
            _members.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
        }
        if (room.Settings.Bots > room.Members.Count) Ui.Label(_members, $"Los bots completan hasta {room.Settings.Bots}.", 18, Ui.Muted);
    }

    private void Member(RoomMember m, RoomInfo room, bool leads, Color edge)
    {
        bool me = m.User == Online.UserId;
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 58) };
        StyleBoxFlat box = Ui.Box(me ? Ui.Lit : Ui.Raised, 4, 8);
        box.BorderWidthLeft = 5;
        box.BorderColor = me ? Ui.Accent : edge;
        panel.AddThemeStyleboxOverride("panel", box);
        _members.AddChild(panel);
        HBoxContainer row = Ui.Row(panel, 12);
        Avatar(row, m.Name);
        Label name = Ui.Label(row, m.Name, 24, me ? Ui.Accent : null);
        (name.SizeFlagsHorizontal, name.SizeFlagsVertical, name.ClipText) = (SizeFlags.ExpandFill, SizeFlags.ShrinkCenter, true);
        if (m.User == room.Leader) Ui.Label(row, "anfitrión", 16, Ui.Muted).SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (leads && !me) Ui.Small(row, "Echar", () => Online.Kick(m.User));
    }

    private void Free(int free, int bots)
    {
        for (int i = 0; i < free; i++) Slot(i < bots ? "Bot" : "Hueco libre");
    }

    private void Slot(string text)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 52) };
        panel.AddThemeStyleboxOverride("panel", Ui.Framed(new Color(Ui.Background, 0.4f), new Color(Ui.Line, 0.6f), 10));
        _members.AddChild(panel);
        Ui.Label(panel, text, 19, new Color(Ui.Muted, text == "Bot" ? 0.9f : 0.5f)).SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// <summary>La inicial sobre un color propio de cada nombre.</summary>
    public static void Avatar(Node parent, string name)
    {
        uint hash = 17;
        foreach (char c in name) hash = hash * 31 + c;
        var plate = new PanelContainer { CustomMinimumSize = new Vector2(38, 38), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        plate.AddThemeStyleboxOverride("panel", Ui.Box(Color.FromHsv(hash % 360 / 360f, 0.5f, 0.55f), 4, 0));
        parent.AddChild(plate);
        Label letter = Ui.Title(plate, name.Left(1), 22, null, HorizontalAlignment.Center);
        letter.VerticalAlignment = VerticalAlignment.Center;
    }

    // --- Partida ---

    private void ShowSettings(RoomSettings s, bool can)
    {
        Ui.Clear(_settings);
        Choices(_settings, s, RoomSettings.Modes, can, mode => Online.ChangeSettings(new { mode }), map => Online.ChangeSettings(new { map }));

        Ui.Spring(_settings);
        GridContainer rest = Grid(_settings, 2);
        rest.AddThemeConstantOverride("h_separation", 28);
        if (s.Mode != GameMode.Zombies) Setting(rest, s.Goal.Title, $"{s.Score}", can, step => new { score = s.Score + step * s.Goal.Step });
        if (s.Mode is not GameMode.Zombies and not GameMode.LastStanding) Setting(rest, "Tiempo", $"{s.Minutes} min", can, step => new { minutes = s.Minutes + step });
        Setting(rest, "Bots", s.Bots == 0 ? "No" : $"hasta {s.Bots}", can, step => new { bots = s.Bots + step });
        Setting(rest, "Entra", s.IsPublic ? "cualquiera" : "con código", can, _ => new { isPublic = !s.IsPublic });
    }

    /// <summary>Casillas para elegir modo y mapa. También las usa PracticeScreen.</summary>
    public static void Choices(Node parent, RoomSettings s, IEnumerable<string> offered, bool can, Action<string> pickMode, Action<string> pickMap)
    {
        Ui.Title(parent, "Modo", 20, Ui.Muted);
        GridContainer modes = Grid(parent, 4);
        foreach (string mode in offered)
        {
            VBoxContainer column = Pick(modes, 92, mode == s.Mode, can, () => pickMode(mode));
            column.AddChild(new ModeIcon(mode));
            Ui.Label(column, GameMode.TitleOf(mode), 17, mode == s.Mode ? Ui.Accent : null, HorizontalAlignment.Center);
        }
        Ui.Label(parent, s.Summary, 20, Ui.Text);

        Ui.Title(parent, "Mapa", 20, Ui.Muted);
        GridContainer maps = Grid(parent, 5);
        IEnumerable<string> all = s.Maps.Select(m => m.Id);
        // Con un solo mapa no hay nada que sortear.
        foreach (string map in s.Maps.Length > 1 ? all.Append("") : all)
        {
            bool chosen = map == s.Map || s.Maps.Length == 1;
            VBoxContainer column = Pick(maps, 122, chosen, can, () => pickMap(map));
            var preview = new MapPreview { CustomMinimumSize = new Vector2(0, 76) };
            column.AddChild(preview);
            preview.Show(map);
            Ui.Label(column, map == "" ? "Al azar" : MapInfo.Get(map).Title, 17, chosen ? Ui.Accent : null, HorizontalAlignment.Center);
        }
    }

    private static GridContainer Grid(Node parent, int columns)
    {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        parent.AddChild(grid);
        return grid;
    }

    private static VBoxContainer Pick(Node parent, float height, bool chosen, bool can, Action pressed)
    {
        Button tile = Ui.Tile(parent, new Vector2(0, height), chosen, pressed);
        tile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tile.Disabled = !can;
        if (!can && !chosen) tile.Modulate = new Color(1, 1, 1, 0.45f);
        var margin = Ui.Full(tile, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 8);
        VBoxContainer column = Ui.Column(margin, 4);
        column.Alignment = BoxContainer.AlignmentMode.Center;
        return column;
    }

    private static void Setting(Node parent, string title, string value, bool can, Func<int, object> change)
    {
        HBoxContainer row = Ui.Row(parent, 8);
        row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.CustomMinimumSize = new Vector2(0, 44);
        Label name = Ui.Label(row, title, 20, Ui.Muted);
        (name.SizeFlagsHorizontal, name.ClipText) = (SizeFlags.ExpandFill, true);
        Online online = row.GetNode<Online>("/root/Online");
        if (can) Ui.Small(row, " ‹ ", () => online.ChangeSettings(change(-1)));
        Label shown = Ui.Label(row, value, 21, null, HorizontalAlignment.Center);
        shown.CustomMinimumSize = new Vector2(112, 0);
        if (can) Ui.Small(row, " › ", () => online.ChangeSettings(change(1)));
    }
}
