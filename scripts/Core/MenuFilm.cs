using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// Una foto de cada menú sin backend ni partida: las salas y los amigos son de mentira, solo aquí. Comprueba
/// además que el visor 3D se para cuando no se ve y que con Tab se llega a las teclas. Lo usa tools/menus.sh.
/// </summary>
public class MenuFilm
{
    private readonly Node _host;
    private Control _root;
    private Online Online => _host.GetNode<Online>("/root/Online");
    private static readonly string Only = System.Environment.GetEnvironmentVariable("ONLY") ?? "";

    public MenuFilm(Node host) => _host = host;

    private sealed class FakeSession : Nakama.ISession
    {
        public string AuthToken => ""; public string RefreshToken => "";
        public bool Created => true; public bool IsExpired => false; public bool IsRefreshExpired => false;
        public long CreateTime => 0; public long ExpireTime => 0; public long RefreshExpireTime => 0;
        public string Username => "Lola"; public string UserId => "yo";
        public IDictionary<string, string> Vars => null;
        public void Update(string authToken, string refreshToken) { }
        public bool HasExpired(DateTime offset) => false; public bool HasRefreshExpired(DateTime offset) => false;
    }

    private void Set(string name, object value)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        if (typeof(Online).GetField(name, all) is { } field) field.SetValue(Online, value);
        else typeof(Online).GetProperty(name, all).SetValue(Online, value);
    }

    private async Task Page(string name, Control page, Func<Task> also = null)
    {
        if (Only != "" && !Only.Split(',').Any(name.StartsWith)) { page.Free(); return; }
        _root.AddChild(page);
        await Seconds(0.9); // que salgan las fotos en 3D
        if (also != null) await also();
        await Shot(name);
        _root.RemoveChild(page);
        page.QueueFree();
        await Seconds(0.1);
    }

    public async Task Run()
    {
        while (_host.GetNode("/root/Master").GetChildren().OfType<Menu>().FirstOrDefault(m => m.IsNodeReady()) is null) await Frame();
        Menu menu = _host.GetNode("/root/Master").GetChildren().OfType<Menu>().First();
        menu.Visible = false;
        string[] size = (System.Environment.GetEnvironmentVariable("SIZE") ?? "1280x720").Split('x');
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(int.Parse(size[0]), int.Parse(size[1])));
        await Seconds(0.5);
        GD.Print($"MENUS: ventana de {DisplayServer.WindowGetSize()}");
        var layer = new CanvasLayer();
        _host.AddChild(layer);
        _root = Ui.Root(layer);
        Ui.Desk(_root);
        Profile.Clear();
        PlayerSettings.Badge = 2;
        foreach (string id in new[] { "first_blood", "last_heart", "rescue", "zone", "wave5" }) Profile.Earn(id);
        Action<string> say = _ => { };
        Func<Func<Task>, Task> attempt = _ => Task.CompletedTask;

        await Page("entrar", new LoginPage { Say = say, Offline = () => { } });
        await Page("crear-cuenta", new LoginPage { Say = say, Offline = () => { } }, async () => { Named("Crear cuenta").EmitSignal(BaseButton.SignalName.Pressed); await Frame(); });
        await Page("nombre", new NamePage { Say = say });
        await Page("version-nueva", new LoginPage { Say = say, Offline = () => { } }, async () => { _root.FindChildren("*", "Button", true, false).OfType<UpdateNotice>().First().Tell("9.9.9"); await Frame(); });
        await Page("sin-conexion", new OfflinePage { Back = () => { } });

        Set("_session", new FakeSession());
        Set("Friends", new List<Friend> { new("a", "Marcos", true, FriendState.Friend), new("b", "Nerea", true, FriendState.Friend), new("c", "Iván", false, FriendState.AsksMe), new("d", "MariaDelCarmen16", false, FriendState.Friend), new("e", "Sara", false, FriendState.Asked) });
        HomePage home = null;
        await Page("inicio", home = new HomePage { Say = say, Try = attempt }, async () =>
        {
            home.ShowRooms(new List<OpenRoom> { new() { Code = "ABCDE", Mode = GameMode.CaptureFlag, Map = "warehouse", Host = "Nerea", Phase = "lobby", Players = 5, Max = 8 }, new() { Code = "ABCDF", Mode = GameMode.LastStanding, Map = "", Host = "MariaDelCarmen16", Phase = "playing", Players = 3, Max = 8 } });
            await Frame();
        });
        await Page("inicio-teclado", new HomePage { Say = say, Try = attempt }, async () =>
        {
            for (int i = 0; i < 3; i++) await Tab();
            Check("con Tab se llega a las teclas", _host.GetViewport().GuiGetFocusOwner() is Button or LineEdit);
        });
        await Page("parado", home = new HomePage { Say = say, Try = attempt }, async () =>
        {
            var studio = home.FindChildren("*", "TextureRect", true, false).OfType<Studio>().First();
            Check("el visor 3D dibuja", studio.Drawn > 3);
            home.AddChild(new SettingsScreen());
            await Frame();
            int before = studio.Drawn;
            await Seconds(0.4);
            Check("y se para cuando no se ve", studio.Drawn == before);
        });

        foreach (var (name, room) in Rooms())
        {
            Set("Room", room);
            // Aquí no hay conexión y la tecla de empezar sale apagada: se enciende para la foto.
            await Page(name, new RoomPage { Say = say, Try = attempt }, async () =>
            {
                foreach (Button key in _root.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text == "Empezar")) key.Disabled = false;
                await Frame();
            });
        }
        Set("Room", null);

        var loadout = new LoadoutScreen();
        await Page("personalizar", loadout);
        await Page("personalizar-aparato", loadout = new LoadoutScreen { Note = "El arma cambia en tu próxima vida; el personaje, al volver a entrar." }, async () => { loadout.Pick(Gadget.Camera); await Seconds(0.8); });
        await Page("practica", new PracticeScreen());
        await Page("practica-mapa", new PracticeScreen(), async () => { Named("Estación").EmitSignal(BaseButton.SignalName.Pressed); await Frame(); });
        await Page("logros", new AchievementsScreen());
        await Page("ajustes", new SettingsScreen { Logout = () => { } });
        await Page("ajustes-cambiando", new SettingsScreen(), async () => { _root.FindChildren("*", "Control", true, false).OfType<KeyboardView>().First().Picked("reload"); await Frame(); });
        await Page("teclas-nuevas", new KeysNotice());
        var pause = new PauseScreen { Session = () => null };
        await Page("pausa", pause, async () => { pause.Visible = true; await Frame(); });
        var wait = new LobbyScreen();
        var cover = new Control();
        cover.AddChild(wait);
        await Page("espera", cover, async () => { wait.ShowPlayers(new[] { "Lola", "Marcos" }, 4); await Frame(); });
        await Page("piezas-partida", MatchPieces());
        await Notices(menu);
        GD.Print("MENUS: correcto");
    }

    /// <summary>El menú de verdad, con una invitación y un aviso a la vez.</summary>
    private async Task Notices(Menu menu)
    {
        if (Only != "" && !Only.Contains("invitacion")) return;
        _root.Visible = false;
        menu.Visible = true;
        Set("Invited", new Online.Invitation("K7PXQ", "Marcos", GameMode.CaptureFlag));
        foreach (var (method, argument) in new (string, object[])[] { ("Refresh", null), ("Say", new object[] { "Código copiado. Pásaselo a tus amigos." }) })
            typeof(Menu).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(menu, argument);
        await Seconds(0.6);
        await Shot("invitacion");
    }

    /// <summary>Las piezas de Plates sobre un fondo claro y otro oscuro, que es donde cuesta leerlas.</summary>
    private static Control MatchPieces()
    {
        var page = new Control();
        Ui.Put(page, new ColorRect { Color = new("d9b184") }, 0, 0, 960, 1080);
        Ui.Put(page, new ColorRect { Color = new("2b2f38") }, 960, 0, 960, 1080);
        foreach (int x in new[] { 80, 1040 })
        {
            VBoxContainer column = Ui.Put(page, Ui.Column(null, 40), x, 120, 800, 800);
            HBoxContainer life = Plates.Plate(column);
            Plates.Number(life, "72");
            life.AddChild(new Blocks { Ink = Look.Green, Share = 0.72f, CustomMinimumSize = new Vector2(260, 30) });
            HBoxContainer gun = Plates.Plate(column, lit: true);
            TextureRect photo = Photos.Gun(LoadoutScreen.Catalog[1]);
            photo.CustomMinimumSize = new Vector2(130, 60);
            gun.AddChild(photo);
            Plates.Number(gun, "17");
            Ui.Write(gun, "/ 24", 34, Tone.Quiet).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            HBoxContainer teams = Ui.Row(column);
            Plates.Team(teams, "Tu equipo", mine: true);
            Plates.Team(teams, "Rivales", mine: false);
            Plates.KeyTag(teams, "Q");
            Plates.KeyTag(teams, "F", lit: true);
            Plates.Notice(column, Photos.Gadget(Gadget.Smoke), "Cortina de humo", "Baja a través de tu propio humo");
        }
        return page;
    }

    private IEnumerable<(string, RoomInfo)> Rooms()
    {
        RoomMember Who(string name, int team = 0) => new() { User = name == "Lola" ? "yo" : name, Name = name, Team = team };
        Online.Chat.Clear();
        Online.Chat.AddRange(new[] { ("Marcos", "esta vez la bandera la llevo yo"), ("Nerea", "eso dijiste en la anterior"), ("Iván", "y aún te estamos buscando") });
        RoomSettings Game(string mode, string map, int bots) => new() { Mode = mode, Map = map, Bots = bots, Score = 20, Minutes = 10 };
        yield return ("sala", new RoomInfo { Code = "K7PXQ", Leader = "yo", Members = { Who("Lola") }, Settings = Game(GameMode.Deathmatch, "", 6) });
        yield return ("sala-equipos", new RoomInfo { Code = "K7PXQ", Leader = "yo", Members = { Who("Lola", 1), Who("Marcos", 1), Who("Nerea", 2), Who("MariaDelCarmen16", 2), Who("Iván") }, Settings = Game(GameMode.CaptureFlag, "warehouse", 8) });
        yield return ("sala-invitado", new RoomInfo { Code = "K7PXQ", Leader = "Marcos", Phase = "playing", Members = { Who("Marcos", 1), Who("Lola", 1), Who("Nerea", 1), Who("Iván", 1), Who("Sara", 1), Who("Pepe", 2) }, Settings = Game(GameMode.Domination, "station", 0) });
        yield return ("sala-zombies", new RoomInfo { Code = "K7PXQ", Leader = "yo", Members = { Who("Lola"), Who("Marcos") }, Settings = Game(GameMode.Zombies, "", 0) });
    }

    // --- Ayudas ---

    private Button Named(string text) => _root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.StartsWith(text, StringComparison.OrdinalIgnoreCase));

    private async Task Tab()
    {
        foreach (bool pressed in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Keycode = Key.Tab, Pressed = pressed });
        await Seconds(0.06);
    }

    private static void Check(string what, bool ok)
    {
        GD.Print($"MENUS {(ok ? "bien" : "MAL")}: {what}");
        if (!ok) throw new Exception($"no se cumple: {what}");
    }

    /// <summary>Avisa de lo que se corta o se sale de la pantalla.</summary>
    private void Measure(string name)
    {
        var screen = new Rect2(0, 0, 1920, 1080);
        foreach (Control c in _root.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree()))
        {
            if (InScroll(c)) continue;
            if (c is Label or Button && !screen.Encloses(c.GetGlobalRect())) GD.Print($"MENUS {name}: se sale {c.GetType().Name} «{(c as Label)?.Text ?? (c as Button)?.Text}» {c.GetGlobalRect()}");
            if (c is Label { ClipText: false, AutowrapMode: TextServer.AutowrapMode.Off } l && l.GetMinimumSize().X > l.Size.X + 1) GD.Print($"MENUS {name}: no cabe «{l.Text}»");
            if (c.CustomMinimumSize != Vector2.Zero && c.GetParent() is not Container && (c.Size.Y > c.CustomMinimumSize.Y + 1 || c.Size.X > c.CustomMinimumSize.X + 1) && c.AnchorRight == 0 && c.Size.Y > 50) GD.Print($"MENUS {name}: crece {c.GetType().Name} de {c.CustomMinimumSize} a {c.Size}");
        }
    }

    private static bool InScroll(Node node) => node != null && (node is ScrollContainer || InScroll(node.GetParent()));

    private async Task Frame() => await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Seconds(double s) => await _host.ToSignal(_host.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name)
    {
        Measure(name);
        await Seconds(0.1);
        RenderingServer.ForceDraw(false);
        _host.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(LaunchOptions.PlaytestDir, name + ".png"));
    }
}
