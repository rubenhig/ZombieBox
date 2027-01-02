using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>El menú con la sesión iniciada: el monitor, las teclas para jugar, tu expediente, las salas abiertas y los amigos.</summary>
public partial class HomePage : Control
{
    private const float Right = 1290, RightWidth = 590;

    public Action<string> Say { get; set; }
    /// <summary>Hace algo que puede fallar y enseña el motivo.</summary>
    public Func<Func<Task>, Task> Try { get; set; }
    public Action SinglePlayer { get; set; }
    public Action<RoomSettings> Practice { get; set; }

    private VBoxContainer _rooms;
    private Label _name, _title, _subject;
    private Label[] _numbers;
    private Button _achievements;
    private Control _portrait;
    private Studio _studio;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Ui.Page(this);
        (_studio, _subject) = MainMonitor(this, 48, 36, 1200, 776);

        Ui.Put(this, Ui.BigKey(null, "Crear sala", "Elige modo y mapa con tus amigos", () => _ = Try(Online.CreateRoom), 58, primary: true).Key, 48, 842, 410, 178);
        VBoxContainer enter = Ui.Well(this, 486, 842, 392, 178, 10);
        Ui.Write(enter, "¿Te han pasado un código?", 26);
        HBoxContainer join = Ui.Row(enter, 14);
        join.SizeFlagsVertical = SizeFlags.ExpandFill;
        var code = new Wheels { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        join.AddChild(code);
        code.TextSubmitted += _ => Join(code.Text);
        Ui.Button(join, "Unirse", () => Join(code.Text));
        Ui.Put(this, Ui.BigKey(null, "Zombies en solitario", "Aguanta todas las oleadas que puedas", () => SinglePlayer(), 29).Key, 906, 842, 342, 84);
        Ui.Put(this, Ui.BigKey(null, "Practicar con bots", "Cualquier modo y mapa, sin conexión", () => AddChild(new PracticeScreen { Start = Practice }), 29).Key, 906, 936, 342, 84);

        BuildFile();

        var screen = Ui.Put(this, new Crt("Salas abiertas", small: true, padding: 12), Right, 514, RightWidth, 198);
        Button reload = Ui.Small(screen.Foot, "Actualizar", () => _ = Try(LoadRooms));
        reload.AddThemeFontSizeOverride("font_size", 20);
        _rooms = Ui.Scroll(screen.Glass, 2);

        Ui.Well(this, Right, 728, RightWidth, 290).AddChild(new FriendsPanel { Title = "Amigos", Columns = 2, Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });

        HBoxContainer foot = Ui.Put(this, Ui.Row(null, 14), Right, 1026, RightWidth, 46);
        Ui.Write(foot, $"Versión {GameVersion.Current}", 22, Tone.Quiet).Stretch();
        Ui.Small(foot, "Ajustes", () => AddChild(new SettingsScreen { Logout = Online.Logout }));
        Ui.Small(foot, "Salir", () => GetTree().Quit());
        AddChild(new UpdateNotice());

        Online.Changed += Refresh;
        Refresh();
        Photos.Prepare();
        _ = Try(LoadRooms);
    }

    public override void _ExitTree() => Online.Changed -= Refresh;

    /// <summary>El monitor grande con tu personaje. Lo llevan también las pantallas de entrar y sin conexión.</summary>
    public static (Studio Studio, Label Subject) MainMonitor(Node page, float x, float y, float width, float height)
    {
        Crt screen = Ui.Put(page, new Crt("Monitor principal", padding: 44), x, y, width, height);
        Studio studio = screen.Show(new Studio(Studio.Place.Waiting), dusk: 0.82f);
        Ui.Write(screen.Glass, "CÁM 01 · SALA DE ESPERA", 38);
        Ui.Spring(screen.Glass);
        HBoxContainer low = Ui.Row(screen.Glass, 20);
        low.AddChild(new Logo(14) { SizeFlagsVertical = SizeFlags.ShrinkEnd });
        Ui.Spring(low);
        Label subject = Ui.Write(low, "", 34, align: HorizontalAlignment.Right);
        return (studio, subject);
    }

    /// <summary>Tu expediente: quién eres, tus números y lo que llevas.</summary>
    private void BuildFile()
    {
        VBoxContainer file = Ui.Folder(this, "Expediente", Right, 16, RightWidth, 482, 12);
        HBoxContainer top = Ui.Row(file, 24);
        top.SizeFlagsVertical = SizeFlags.ExpandFill;
        VBoxContainer left = Ui.Column(top, 12);
        var photo = new Polaroid(new Vector2(200, 204), -2, 22);
        left.AddChild(photo);
        _portrait = photo.Inside;
        left.AddChild(new Stamp("Reutilizable", 27) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
        VBoxContainer who = Ui.Column(top, 0);
        who.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name = Ui.Write(who, "", 44, Tone.Title).Stretch();
        _title = Ui.Write(who, "", 20, Tone.Typed).Stretch();
        Ui.Spring(who);
        _numbers = Array.ConvertAll(new[] { "Partidas", "Ganadas", "Bajas", "Mejor oleada" }, what => Entry(who, what));
        HBoxContainer keys = Ui.Row(file, 16);
        foreach (Button key in new[]
        {
            Ui.Button(keys, "Personalizar", () => AddChild(new LoadoutScreen { Closed = Refresh })),
            _achievements = Ui.Button(keys, "", () => AddChild(new AchievementsScreen())),
        }) (key.SizeFlagsHorizontal, key.CustomMinimumSize) = (SizeFlags.ExpandFill, new Vector2(0, 64));
    }

    /// <summary>Una línea de un impreso: qué es y su valor. Devuelve el valor.</summary>
    public static Label Entry(Node parent, string what)
    {
        var line = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        StyleBoxFlat rule = Look.Flat(Colors.Transparent, 0, 0);
        (rule.BorderWidthBottom, rule.BorderColor) = (2, new Color(Look.Ink, 0.33f));
        line.AddThemeStyleboxOverride("panel", rule);
        parent.AddChild(line);
        HBoxContainer row = Ui.Row(line, 10);
        Ui.Write(row, what, 23, Tone.Quiet).Stretch();
        Label value = Ui.Write(row, "", 25, Tone.Typed, HorizontalAlignment.Right);
        return value;
    }

    private void Join(string code) => _ = Try(() => Online.JoinRoom(code));

    private void Refresh()
    {
        _name.Text = Online.UserName;
        _subject.Text = $"{Online.UserName.ToUpper()} · APTO\nEL OTRO · NO TANTO";
        bool titled = PlayerSettings.Badge != 0 && Profile.Has(Achievement.All[PlayerSettings.Badge - 1].Id);
        _title.Text = titled ? $"«{Achievement.All[PlayerSettings.Badge - 1].Title}»" : "";
        _title.Visible = titled;
        string[] counters = { "matches", "wins", "kills", "wave" };
        for (int i = 0; i < _numbers.Length; i++) _numbers[i].Text = $"{Profile.Get(counters[i])}";
        _achievements.Text = $"Logros {Profile.Count}/{Achievement.All.Length}";
        Ui.Clear(_portrait);
        Ui.Full(_portrait, Photos.Head(PlayerSettings.Skin)).StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        _studio.Dress(PlayerSettings.Skin, LoadoutScreen.Catalog[PlayerSettings.Loadout.First]);
    }

    private async Task LoadRooms()
    {
        List<OpenRoom> rooms = await Online.OpenRooms();
        if (IsInstanceValid(_rooms)) ShowRooms(rooms);
    }

    public void ShowRooms(List<OpenRoom> rooms)
    {
        Ui.Clear(_rooms);
        if (rooms.Count == 0) Ui.Write(_rooms, "AHORA NO HAY NINGUNA.\nCREA LA TUYA Y ÁBRELA A CUALQUIERA.", 30, Tone.Quiet);
        foreach (OpenRoom room in rooms)
        {
            string where = room.Map == "" ? "mapa al azar" : MapInfo.Get(room.Map).Title;
            Button line = Ui.Key(_rooms, $"{GameMode.TitleOf(room.Mode).ToUpper()} · {where} · {room.Host}{(room.Phase == "lobby" ? "" : " · jugando")}", () => Join(room.Code), Look.Line);
            (line.Alignment, line.ClipText, line.TextOverrunBehavior, line.CustomMinimumSize) = (HorizontalAlignment.Left, true, TextServer.OverrunBehavior.TrimEllipsis, new Vector2(0, 42));
            foreach (string state in new[] { "normal", "hover", "pressed" })
            {
                var box = (StyleBoxFlat)line.GetThemeStylebox(state).Duplicate();
                (box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (70, 3, 3); // para cuántos hay
                line.AddThemeStyleboxOverride(state, box);
            }
            Label count = Ui.Write(line, $"{room.Players}/{room.Max}", 31, align: HorizontalAlignment.Right);
            count.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            count.OffsetRight = -10;
            count.VerticalAlignment = VerticalAlignment.Center;
            void Light(bool on) { if (on) count.AddThemeColorOverride("font_color", Look.Glass); else count.RemoveThemeColorOverride("font_color"); }
            line.MouseEntered += () => Light(true);
            line.MouseExited += () => Light(false);
        }
    }
}
