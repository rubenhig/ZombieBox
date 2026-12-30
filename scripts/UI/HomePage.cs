using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>El menú con la sesión iniciada: jugar, tu personaje y tus amigos.</summary>
public partial class HomePage : Control
{
    public Action<string> Say { get; set; }
    /// <summary>Hace algo que puede fallar y enseña el motivo.</summary>
    public Func<Func<Task>, Task> Try { get; set; }
    public Action SinglePlayer { get; set; }
    public Action Direct { get; set; }

    private VBoxContainer _rooms;
    private Label _name, _title, _stats;
    private TextureRect _portrait;
    private Button _achievements;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var margin = Ui.Full(this, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 70);
        HBoxContainer columns = Ui.Row(margin, 28);

        VBoxContainer left = Ui.Card(columns, "", 480);
        Ui.Label(left, "ZombieBox", 64, Ui.Accent);
        Ui.Button(left, "Crear sala", () => _ = Try(Online.CreateRoom), primary: true);
        HBoxContainer join = Ui.Row(left);
        var code = new LineEdit { PlaceholderText = "Código de sala", MaxLength = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 58) };
        join.AddChild(code);
        code.TextSubmitted += _ => Join(code.Text);
        Ui.Button(join, "Unirse", () => Join(code.Text));
        Ui.Button(left, "Un jugador (Zombies)", () => SinglePlayer());
        Ui.Button(left, "Personalizar", () => AddChild(new LoadoutScreen { Closed = Refresh }));
        _achievements = Ui.Button(left, "", () => AddChild(new AchievementsScreen()));
        left.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        Ui.VolumeSlider(left);
        HBoxContainer bottom = Ui.Row(left);
        Ui.Small(bottom, "Conexión directa", () => Direct());
        Ui.Small(bottom, "Cerrar sesión", Online.Logout);
        Ui.Small(bottom, "Salir", () => GetTree().Quit());

        var center = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        center.AddThemeConstantOverride("separation", 28);
        columns.AddChild(center);
        VBoxContainer me = Ui.Card(center, "");
        me.Alignment = BoxContainer.AlignmentMode.Center;
        _portrait = new TextureRect { CustomMinimumSize = new Vector2(0, 260), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        me.AddChild(_portrait);
        _name = Ui.Label(me, "", 44, null, HorizontalAlignment.Center);
        _title = Ui.Label(me, "", 24, Ui.Accent, HorizontalAlignment.Center);
        _stats = Ui.Label(me, "", 20, Ui.Muted, HorizontalAlignment.Center);
        VBoxContainer open = Ui.Card(center, "Salas abiertas");
        _rooms = Ui.Scroll(open);
        Ui.Small(open, "Actualizar", () => _ = Try(LoadRooms));

        VBoxContainer friends = Ui.Card(columns, "Amigos", 440);
        friends.AddChild(new FriendsPanel { Say = Say, Try = Try, SizeFlagsVertical = SizeFlags.ExpandFill });

        Online.Changed += Refresh;
        Refresh();
        _ = Try(LoadRooms);
    }

    public override void _ExitTree() => Online.Changed -= Refresh;

    private void Join(string code) => _ = Try(() => Online.JoinRoom(code));

    private void Refresh()
    {
        _name.Text = Online.UserName;
        _title.Text = PlayerSettings.Badge == 0 || !Profile.Has(Achievement.All[PlayerSettings.Badge - 1].Id) ? "" : Achievement.All[PlayerSettings.Badge - 1].Title;
        _stats.Text = $"{Profile.Get("matches")} partidas  ·  {Profile.Get("wins")} ganadas  ·  {Profile.Get("kills")} bajas  ·  mejor oleada {Profile.Get("wave")}";
        _portrait.Texture = CharacterSkins.Get(PlayerSettings.Skin, "gun");
        _achievements.Text = $"Logros ({Profile.Count} de {Achievement.All.Length})";
    }

    private async Task LoadRooms()
    {
        List<OpenRoom> rooms = await Online.OpenRooms();
        if (!IsInstanceValid(_rooms)) return;
        Ui.Clear(_rooms);
        if (rooms.Count == 0) Ui.Label(_rooms, "Ahora no hay ninguna. Crea la tuya y márcala como abierta.", 20, Ui.Muted);
        foreach (OpenRoom room in rooms)
        {
            HBoxContainer row = Ui.Row(_rooms);
            Label text = Ui.Label(row, $"{room.Host}  ·  {GameMode.TitleOf(room.Mode)}  ·  {(room.Map == "" ? "mapa al azar" : MapInfo.Get(room.Map).Title)}  ·  {room.Players}/{room.Max}{(room.Phase == "lobby" ? "" : "  ·  jugando")}", 20);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Ui.Small(row, "Entrar", () => Join(room.Code));
        }
    }
}
