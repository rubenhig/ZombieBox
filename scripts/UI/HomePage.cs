using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>El menú con la sesión iniciada: jugar a la izquierda, la gente a la derecha y el juego en medio.</summary>
public partial class HomePage : Control
{
    private const float Side = 500;

    public Action<string> Say { get; set; }
    /// <summary>Hace algo que puede fallar y enseña el motivo.</summary>
    public Func<Func<Task>, Task> Try { get; set; }
    public Action SinglePlayer { get; set; }
    public Action<RoomSettings> Practice { get; set; }
    /// <summary>Ha cambiado el aspecto del personaje.</summary>
    public Action Dressed { get; set; }

    private VBoxContainer _rooms;
    private Label _name, _title, _achievements;
    private Label[] _numbers;
    private TextureRect _portrait;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer page = Ui.Screen(this, 36);
        page.AddChild(new UpdateNotice());

        HBoxContainer top = Ui.Row(page, 18);
        top.AddChild(new Logo(9));
        Ui.Spring(top);
        VBoxContainer who = Ui.Column(top, 0);
        who.Alignment = BoxContainer.AlignmentMode.Center;
        _name = Ui.Title(who, "", 28, null, HorizontalAlignment.Right);
        _name.Uppercase = false;
        _title = Ui.Label(who, "", 18, Ui.Accent, HorizontalAlignment.Right);
        top.AddChild(_portrait = new TextureRect { CustomMinimumSize = new Vector2(68, 68), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize });
        Button settings = Ui.Button(top, "Ajustes", () => AddChild(new SettingsScreen { Logout = Online.Logout })), exit = Ui.Button(top, "Salir", () => GetTree().Quit());
        settings.SizeFlagsVertical = exit.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        HBoxContainer columns = Ui.Row(page, 28);
        columns.MouseFilter = MouseFilterEnum.Ignore;
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer left = Ui.Column(columns, 14);
        left.CustomMinimumSize = new Vector2(Side, 0);
        Play(left, new ModeIcon(GameMode.Deathmatch), "Crear sala", "Elige modo y mapa, y juega con tus amigos", () => _ = Try(Online.CreateRoom), primary: true);
        VBoxContainer enter = Ui.Card(left, "¿Te han pasado un código?");
        ((Control)enter.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        HBoxContainer join = Ui.Row(enter);
        var code = new LineEdit { PlaceholderText = "ABCDE", MaxLength = 5, Alignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 58) };
        code.AddThemeFontOverride("font", Ui.Heavy);
        code.AddThemeFontSizeOverride("font_size", 30);
        join.AddChild(code);
        code.TextSubmitted += _ => Join(code.Text);
        Ui.Button(join, "Unirse", () => Join(code.Text));
        Play(left, new ModeIcon(GameMode.Zombies), "Zombies en solitario", "Aguanta todas las oleadas que puedas", () => SinglePlayer());
        Play(left, new ModeIcon(GameMode.LastStanding), "Practicar con bots", "Cualquier modo y mapa, sin conexión", () => AddChild(new PracticeScreen { Start = Practice }));
        Play(left, null, "Personalizar", "Tu personaje, tus armas y tus aparatos", () => AddChild(new LoadoutScreen { Closed = () => { Refresh(); Dressed(); } }));
        _achievements = Play(left, null, "Logros", "", () => AddChild(new AchievementsScreen()));
        Ui.Spring(left);
        HBoxContainer numbers = Ui.Row(left, 34);
        _numbers = Array.ConvertAll(new[] { "partidas", "ganadas", "bajas", "mejor oleada" }, what =>
        {
            VBoxContainer one = Ui.Column(numbers, 0);
            Label n = Ui.Title(one, "", 34);
            Ui.Label(one, what, 17, Ui.Muted);
            return n;
        });

        Ui.Spring(columns);

        VBoxContainer right = Ui.Column(columns, 20);
        right.CustomMinimumSize = new Vector2(Side, 0);
        Ui.Card(right, "Amigos").AddChild(new FriendsPanel { Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });
        VBoxContainer open = Ui.Card(right, "");
        HBoxContainer head = Ui.Row(open);
        Ui.Title(head, "Salas abiertas", 20, Ui.Muted).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Ui.Small(head, "Actualizar", () => _ = Try(LoadRooms));
        _rooms = Ui.Scroll(open);

        Online.Changed += Refresh;
        Refresh();
        _ = Try(LoadRooms);
    }

    public override void _ExitTree() => Online.Changed -= Refresh;

    /// <summary>Botón grande con dibujo, título y una frase. Devuelve la frase, por si cambia.</summary>
    public static Label Play(Node parent, Control icon, string title, string what, Action pressed, bool primary = false)
    {
        Button button = Ui.Button(parent, "", pressed, primary && icon == null);
        button.CustomMinimumSize = new Vector2(Side, primary ? 122 : icon != null ? 92 : 80);
        if (primary)
        {
            button.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Accent, 4, 14));
            button.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Accent.Lightened(0.3f), 4, 14));
            button.AddThemeStyleboxOverride("pressed", Ui.Box(Ui.Accent.Darkened(0.2f), 4, 14));
        }
        var margin = Ui.Full(button, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        margin.AddThemeConstantOverride("margin_left", 24);
        HBoxContainer row = Ui.Row(margin, 22);
        row.MouseFilter = MouseFilterEnum.Ignore;
        if (icon != null)
        {
            if (primary)
            {
                // El dibujo es claro: sobre el ámbar necesita un fondo oscuro.
                var plate = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
                plate.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Background, 4, 14));
                row.AddChild(plate);
                plate.AddChild(icon);
            }
            else row.AddChild(icon);
        }
        VBoxContainer text = Ui.Column(row, 0);
        text.Alignment = BoxContainer.AlignmentMode.Center;
        Ui.Title(text, title, primary ? 36 : 24, primary ? Ui.Background : null);
        return Ui.Label(text, what, 18, primary ? Ui.Background.Lightened(0.15f) : Ui.Muted);
    }

    private void Join(string code) => _ = Try(() => Online.JoinRoom(code));

    private void Refresh()
    {
        _name.Text = Online.UserName;
        _title.Text = PlayerSettings.Badge == 0 || !Profile.Has(Achievement.All[PlayerSettings.Badge - 1].Id) ? "" : Achievement.All[PlayerSettings.Badge - 1].Title;
        _title.Visible = _title.Text != "";
        string[] counters = { "matches", "wins", "kills", "wave" };
        for (int i = 0; i < _numbers.Length; i++) _numbers[i].Text = $"{Profile.Get(counters[i])}";
        _portrait.Texture = CharacterSkins.Portrait(PlayerSettings.Skin, "gun");
        _achievements.Text = $"{Profile.Count} de {Achievement.All.Length} conseguidos";
    }

    private async Task LoadRooms()
    {
        List<OpenRoom> rooms = await Online.OpenRooms();
        if (!IsInstanceValid(_rooms)) return;
        Ui.Clear(_rooms);
        if (rooms.Count == 0) Ui.Label(_rooms, "Ahora no hay ninguna. Crea la tuya\ny ábrela a cualquiera.", 20, Ui.Muted);
        foreach (OpenRoom room in rooms)
        {
            Button tile = Ui.Tile(_rooms, new Vector2(0, 74), false, () => Join(room.Code));
            var margin = Ui.Full(tile, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
            foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 14);
            HBoxContainer row = Ui.Row(margin, 14);
            row.MouseFilter = MouseFilterEnum.Ignore;
            row.AddChild(new ModeIcon(room.Mode));
            VBoxContainer text = Ui.Column(row, 0);
            (text.Alignment, text.SizeFlagsHorizontal) = (BoxContainer.AlignmentMode.Center, SizeFlags.ExpandFill);
            Ui.Label(text, GameMode.TitleOf(room.Mode), 20);
            Ui.Label(text, $"{room.Host}  ·  {(room.Map == "" ? "mapa al azar" : MapInfo.Get(room.Map).Title)}{(room.Phase == "lobby" ? "" : "  ·  jugando")}", 16, Ui.Muted);
            Ui.Title(row, $"{room.Players}/{room.Max}", 22, Ui.Accent).SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }
}
