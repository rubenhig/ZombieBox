using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>La sala: quién está, cada uno en su monitor, a qué se va a jugar y el chat. Los ajustes los cambia quien la lleva.</summary>
public partial class RoomPage : Control
{
    private const int Side = 4; // monitores de cada equipo

    public Action<string> Say { get; set; }
    public Func<Func<Task>, Task> Try { get; set; }

    private Label _host, _count, _chat;
    private CodeCards _code;
    private VBoxContainer _members, _settings;
    private Button _start;
    // Lo último dibujado. Solo se rehace lo que cambia: si no, un aviso cualquiera se comería un clic a medias.
    private string _shownMembers, _shownSettings;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Ui.Page(this);

        HBoxContainer top = Ui.Row(Ui.Well(this, 48, 24, 1150, 124), 14);
        top.SizeFlagsVertical = SizeFlags.ExpandFill;
        VBoxContainer whose = Ui.Column(top, 0);
        (whose.SizeFlagsHorizontal, whose.Alignment) = (SizeFlags.ExpandFill, BoxContainer.AlignmentMode.Center);
        _host = Ui.Write(whose, "", 34, Tone.Title).Stretch();
        _count = Ui.Write(whose, "", 24, Tone.Quiet);
        top.AddChild(_code = new CodeCards { SizeFlagsVertical = SizeFlags.ShrinkCenter });
        foreach (Button key in new[]
        {
            Ui.Button(top, "Copiar código", () =>
            {
                DisplayServer.ClipboardSet(Online.Room.Code);
                Say("Código copiado. Pásaselo a tus amigos.");
            }),
            Ui.Button(top, "Personalizar", () => AddChild(new LoadoutScreen { Closed = () => { _shownMembers = null; Refresh(); } })),
            Ui.Button(top, "Salir de la sala", () => _ = Try(Online.LeaveRoom)),
        })
        {
            key.AddThemeFontSizeOverride("font_size", 25);
            (key.SizeFlagsVertical, key.CustomMinimumSize) = (SizeFlags.ShrinkCenter, new Vector2(0, 70));
        }

        _members = Ui.Put(this, Ui.Column(null, 10), 48, 160, 1150, 626);

        VBoxContainer chat = Ui.Paper(this, 48, 804, 640, 252, 8);
        _chat = Ui.Write(chat, "", 20, Tone.Typed).Wrap();
        (_chat.SizeFlagsVertical, _chat.VerticalAlignment, _chat.ClipText) = (SizeFlags.ExpandFill, VerticalAlignment.Bottom, true);
        var say = new LineEdit { PlaceholderText = "Escribe y pulsa Intro", MaxLength = 200, KeepEditingOnTextSubmit = true };
        chat.AddChild(say);
        say.TextSubmitted += text =>
        {
            Online.Say(text);
            say.Text = "";
        };
        Ui.Well(this, 708, 804, 490, 252).AddChild(new FriendsPanel { Title = "Amigos", Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });

        _settings = Ui.Clipboard(this, 1238, 30, 640, 862, 12);
        _start = Ui.Put(this, Ui.Button(null, "", Start, primary: true), 1238, 916, 640, 140);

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
        _host.Text = $"Sala de {room.Members.FirstOrDefault(m => m.User == room.Leader)?.Name}";
        _count.Text = $"Jugadores  {room.Members.Count} / {s.MaxPlayers}";

        string members = JsonSerializer.Serialize(new { room.Members, room.Leader, room.Phase, s.Mode, s.Bots });
        if (members != _shownMembers) Ui.Rebuild(_members, () => ShowMembers(room, leads, idle));
        _shownMembers = members;
        string settings = JsonSerializer.Serialize(new { s, can = leads && idle });
        if (settings != _shownSettings) Ui.Rebuild(_settings, () => ShowSettings(s, leads && idle));
        _shownSettings = settings;

        _start.Text = room.Phase == "starting" ? "Preparando la partida…" : Online.CanPlay ? "Volver a la partida" : leads ? "Empezar" : "Esperando a que empiece";
        _start.AddThemeFontSizeOverride("font_size", _start.Text.Length > 10 ? 46 : 70);
        _start.Disabled = !Online.Connected || room.Phase == "starting" || !Online.CanPlay && !leads;
        _chat.Text = string.Join("\n", Online.Chat.TakeLast(14).Select(c => $"{c.From}: {c.Text}"));
    }

    // --- Jugadores ---

    private void ShowMembers(RoomInfo room, bool leads, bool idle)
    {
        RoomSettings s = room.Settings;
        if (!GameMode.IsTeam(s.Mode))
        {
            // Zombies son cuatro: se ven más grandes.
            GridContainer all = Monitors(s.MaxPlayers > 4 ? 4 : 2);
            foreach (RoomMember m in room.Members) Member(all, m, room, leads);
            for (int i = room.Members.Count; i < s.MaxPlayers; i++) Empty(all, i < s.Bots);
            return;
        }
        int mine = room.Members.FirstOrDefault(m => m.User == Online.UserId)?.Team ?? 0;
        foreach (var (team, title) in new[] { (1, "EQUIPO A"), (2, "EQUIPO B") })
        {
            List<RoomMember> here = room.Members.Where(m => m.Team == team).ToList();
            HBoxContainer head = Head();
            Ui.Tape(head, title, (mine == 0 ? team == 1 : team == mine) ? Look.Blue : Look.Red, 26);
            Ui.Write(head, team == mine ? "El tuyo. Compartís lo que veis." : "", 24, Tone.Quiet).Stretch();
            if (idle && mine != team) Ui.Small(head, "Ir aquí", () => Online.ChooseTeam(team));
            GridContainer row = Monitors(Math.Max(Side, here.Count));
            foreach (RoomMember m in here) Member(row, m, room, leads);
            for (int i = here.Count; i < Side; i++) Empty(row, false);
        }

        HBoxContainer any = Head();
        Ui.Write(any, "Les da igual:", 24, Tone.Quiet);
        var names = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        names.AddThemeConstantOverride("h_separation", 20);
        any.AddChild(names);
        List<RoomMember> loose = room.Members.Where(m => m.Team == 0).ToList();
        if (loose.Count == 0) Ui.Write(names, "nadie", 24, Tone.Quiet);
        foreach (RoomMember m in loose)
        {
            HBoxContainer one = Ui.Row(names, 8);
            Ui.Write(one, m.Name + (m.User == room.Leader ? " (anfitrión)" : ""), 24, m.User == Online.UserId ? Tone.Loud : Tone.Strong);
            if (leads && m.User != Online.UserId) Ui.Small(one, "Echar", () => Online.Kick(m.User)).AddThemeFontSizeOverride("font_size", 19);
        }
        if (s.Bots > room.Members.Count) Ui.Write(any, $"Los bots completan hasta {s.Bots}.", 24, Tone.Quiet);
        if (idle && mine != 0) Ui.Small(any, "Me da igual", () => Online.ChooseTeam(0));
    }

    private HBoxContainer Head()
    {
        HBoxContainer head = Ui.Row(_members, 14);
        head.CustomMinimumSize = new Vector2(0, 46);
        return head;
    }

    private GridContainer Monitors(int columns)
    {
        GridContainer grid = Ui.Grid(_members, columns, 16, 14);
        grid.SizeFlagsVertical = SizeFlags.ExpandFill;
        return grid;
    }

    private static Crt Monitor(Node parent, string caption)
    {
        var screen = new Crt(caption, small: true, padding: 10) { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        parent.AddChild(screen);
        return screen;
    }

    private void Member(Node parent, RoomMember m, RoomInfo room, bool leads)
    {
        bool me = m.User == Online.UserId;
        Crt screen = Monitor(parent, m.Name);
        screen.Mine = me;
        // De los demás no se sabe qué personaje llevan hasta que empieza: salen sin color.
        screen.Show(Photos.Head(me ? PlayerSettings.Skin : 0), color: me);
        Ui.Spring(screen.Glass);
        if (me || m.User == room.Leader) screen.Tag(m.User == room.Leader ? "ANFITRIÓN" : "TÚ");
        if (leads && !me) Ui.Small(screen.Glass, "Echar", () => Online.Kick(m.User)).SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
    }

    private static void Empty(Node parent, bool bot)
    {
        Crt screen = Monitor(parent, bot ? "Bot" : "Hueco libre");
        if (bot)
        {
            screen.Show(Photos.Head(0), color: false, light: 0.55f);
            return;
        }
        Ui.Spring(screen.Glass);
        Ui.Write(screen.Glass, "SIN\nSUJETO", 32, Tone.Quiet, HorizontalAlignment.Center);
        Ui.Spring(screen.Glass);
    }

    // --- Partida ---

    private void ShowSettings(RoomSettings s, bool can)
    {
        OrderSheet.Fill(_settings, s, RoomSettings.Modes, can, mode => Online.ChangeSettings(new { mode }), map => Online.ChangeSettings(new { map }));
        Ui.Spring(_settings);
        VBoxContainer rest = Ui.Column(_settings, 0);
        void Setting(string title, string value, Func<int, object> change) => Ui.Stepper(rest, title, value, can ? step => Online.ChangeSettings(change(step)) : null, 130);
        if (s.Mode != GameMode.Zombies) Setting(s.Goal.Title, $"{s.Score}", step => new { score = s.Score + step * s.Goal.Step });
        if (s.Mode is not GameMode.Zombies and not GameMode.LastStanding) Setting("Tiempo", $"{s.Minutes} min", step => new { minutes = s.Minutes + step });
        Setting("Bots", s.Bots == 0 ? "No" : $"hasta {s.Bots}", step => new { bots = s.Bots + step });
        Setting("Entra", s.IsPublic ? "cualquiera" : "con código", _ => new { isPublic = !s.IsPublic });
    }
}
