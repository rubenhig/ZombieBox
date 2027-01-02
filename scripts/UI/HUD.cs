using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Lo que se ve durante la partida: vida, arma, tiempo, puesto y bajas recientes. Encima,
/// según el momento: muerte, marcador (Tab), pausa (Esc) y resultados.
/// Solo lee el estado; lo que pide el jugador sale por señales.
/// </summary>
public partial class HUD : CanvasLayer
{
    [Signal] public delegate void RestartRequestedEventHandler();

    private const double KillFeedSeconds = 4, KillFadeSeconds = 1;
    private const int MaxKills = 5;

    private SessionSystem _session;
    private Control _root, _death, _scoreboard, _pause, _results;
    private Label _time, _card, _cardRule, _notice, _standing, _healthNumber, _weapon, _ammo, _deathText, _deathCause, _deathHint, _resultsTitle;
    private ProgressBar _health, _reload;
    private VBoxContainer _killFeed;
    private GridContainer _scoreboardTable, _resultsTable;
    private StyleBoxFlat _healthFill;
    private Crosshair _crosshair;
    private GadgetBar _gadgets;
    public MedalPopup Medals { get; private set; }
    public HitMarks Hits { get; private set; }
    private Label _help;
    public HurtEdge Hurt { get; private set; }
    public MomentBanner Banner { get; private set; }
    public Finale Finale { get; private set; }
    private Button _next, _change;
    public System.Action LoadoutChanged { get; set; } = () => { };
    private Label _prompt, _message, _perks, _pointsChange;
    private Label _achievement, _resultsEarned, _resultsMedals;
    private int _lastPoints;
    private double _achievementFor;
    private double _messageFor;
    private string _killer;
    private DeathCause _cause;
    private double _deadFor;

    public void Bind(SessionSystem session) => _session = session;

    public override void _Ready()
    {
        _root = Ui.Root(this);

        Hurt = Ui.Full(_root, new HurtEdge { Name = "Hurt" });
        _crosshair = Ui.Full(_root, new Crosshair());
        Hits = Ui.Full(_root, new HitMarks { Name = "HitMarks" });
        Medals = Ui.Full(_root, new MedalPopup
        {
            Shown = () => _session.Sound.Play("medal"), Top = () => _time.GetParent<Control>().GetGlobalRect().End.Y,
            Character = () => _session.LocalPlayer is { } me ? _session.Cameras.ToScreen(me.Position) : null,
            Busy = NotToCover, Taken = () => Banner.Showing,
        });
        Banner = Ui.Full(_root, new MomentBanner { Name = "Banner", Top = Medals.Top, Busy = NotToCover });

        _time = Ui.Label(Corner(Control.LayoutPreset.CenterTop), "", 40, null, HorizontalAlignment.Center).Outlined();

        _card = Ui.Label((VBoxContainer)_time.GetParent(), "", 24, Ui.Accent, HorizontalAlignment.Center).Outlined();
        _cardRule = Ui.Label((VBoxContainer)_time.GetParent(), "", 24, null, HorizontalAlignment.Center).Outlined();
        _notice = Ui.Label((VBoxContainer)_time.GetParent(), "", 28, null, HorizontalAlignment.Center).Outlined();

        VBoxContainer topRight = Corner(Control.LayoutPreset.TopRight);
        _standing = Ui.Label(topRight, "", 26, null, HorizontalAlignment.Right).Outlined();
        _pointsChange = Ui.Label(topRight, "", 24, null, HorizontalAlignment.Right).Outlined();
        _killFeed = new VBoxContainer();
        topRight.AddChild(_killFeed);

        VBoxContainer bottomLeft = Corner(Control.LayoutPreset.BottomLeft);
        _perks = Ui.Label(bottomLeft, "", 20, Ui.Accent).Outlined();
        _healthNumber = Ui.Label(bottomLeft, "", 34).Outlined();
        _health = Bar(bottomLeft, Player.MaxHealth, 300, 16);
        _healthFill = Ui.Box(Ui.Good, 6, 0);
        _health.AddThemeStyleboxOverride("fill", _healthFill);

        VBoxContainer bottomRight = Corner(Control.LayoutPreset.BottomRight);
        bottomRight.AddChild(_gadgets = new GadgetBar());
        _weapon = Ui.Label(bottomRight, "", 22, null, HorizontalAlignment.Right).Outlined();
        _ammo = Ui.Label(bottomRight, "", 40, null, HorizontalAlignment.Right).Outlined();
        _reload = Bar(bottomRight, 1, 240, 10);
        _reload.AddThemeStyleboxOverride("fill", Ui.Box(Ui.Accent, 6, 0));

        VBoxContainer bottom = Corner(Control.LayoutPreset.CenterBottom);
        _achievement = Ui.Label(bottom, "", 30, Ui.Good, HorizontalAlignment.Center).Outlined();
        _message = Ui.Label(bottom, "", 30, Ui.Accent, HorizontalAlignment.Center).Outlined();
        _prompt = Ui.Label(bottom, "", 26, null, HorizontalAlignment.Center).Outlined();
        _help = Ui.Label(bottom, "", 24, null, HorizontalAlignment.Center).Outlined();
        Ui.Label(bottom, "", 60); // que no tape al personaje cuando está pegado al borde de abajo

        _death = Ui.Full(_root, new CenterContainer());
        var deathColumn = new VBoxContainer();
        _death.AddChild(deathColumn);
        _deathText = Ui.Title(deathColumn, "", 48, Ui.Danger, HorizontalAlignment.Center).Outlined();
        _deathCause = Ui.Label(deathColumn, "", 30, Ui.Accent, HorizontalAlignment.Center).Outlined();
        _deathHint = Ui.Label(deathColumn, "", 28, null, HorizontalAlignment.Center).Outlined();

        _scoreboard = Ui.Full(_root, new CenterContainer());
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(640, 0) };
        _scoreboard.AddChild(panel);
        _scoreboardTable = Table(panel);

        IgnoreMouse(_root);

        // Desde aquí, pantallas con botones: estas sí capturan el ratón.
        _pause = Overlay();
        VBoxContainer pause = Ui.Dialog(_pause, new Color(0, 0, 0, 0.45f), 440);
        Ui.Title(pause, "Pausa", 40, Ui.Accent, HorizontalAlignment.Center);
        Ui.Label(pause, "La partida sigue en marcha", 20, Ui.Muted, HorizontalAlignment.Center);
        Ui.VolumeSlider(pause);
        Ui.Button(pause, "Seguir jugando", () => _pause.Visible = false, primary: true);
        _change = Ui.Button(pause, "Cambiar de arma", () => _pause.AddChild(new LoadoutScreen { Note = "El arma cambia en tu próxima vida; el personaje, al volver a entrar.", Closed = () => LoadoutChanged() }));
        Ui.Button(pause, "Ajustes", () => _pause.AddChild(new SettingsScreen()));
        VBoxContainer mutes = Ui.Column(pause, 8);
        _pause.VisibilityChanged += () => { if (_pause.Visible) FillMutes(mutes); };
        Ui.Button(pause, InRoom ? "Volver a la sala" : "Salir al menú", Leave);

        Finale = Ui.Full(_root, new Finale { Name = "Finale" });
        _results = Overlay();
        VBoxContainer results = Ui.Dialog(_results, new Color(0, 0, 0, 0.7f), 700);
        _resultsTitle = Ui.Title(results, "", 48, Ui.Accent, HorizontalAlignment.Center);
        _resultsTable = Table(results, 5);
        _resultsMedals = Ui.Label(results, "", 20, Ui.Accent, HorizontalAlignment.Center);
        _resultsMedals.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _resultsEarned = Ui.Label(results, "", 22, Ui.Good, HorizontalAlignment.Center);
        _resultsEarned.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _next = Ui.Button(results, "Revancha", () => { if (InRoom) Leave(); else EmitSignal(SignalName.RestartRequested); }, primary: true);
        if (!InRoom) Ui.Button(results, "Salir al menú", Leave);
    }

    /// <summary>Dónde están en la pantalla los rivales que se ven y la mirilla: los avisos se apartan de ellos.</summary>
    private IEnumerable<Vector2> NotToCover()
    {
        yield return Crosshair.Center(_root);
        if (_session.LocalPlayer is not { } me) yield break;
        foreach (Player p in _session.Players)
            if (p != me && p.IsAlive && p.Visible && !me.IsMate(p) && p.Visuals.Clarity > 0.3f) yield return _session.Cameras.ToScreen(p.Position) + Body;
        foreach (Enemy e in _session.Enemies.All) if (e.Visible && e.Modulate.A > 0.3f) yield return _session.Cameras.ToScreen(e.Position) + Body;
    }
    private static readonly Vector2 Body = new(0, -30);

    public override void _ExitTree() => Input.MouseMode = Input.MouseModeEnum.Visible;

    /// <summary>Un botón por compañero que marca, para dejar de ver y oír sus marcas. Los bots, con número negativo, no marcan.</summary>
    private void FillMutes(Node list)
    {
        Ui.Clear(list);
        if (_session?.LocalPlayer is not { Team: not 0 } me) return;
        foreach (Player mate in _session.Players.Where(p => p != me && p.IsMate(me) && p.PeerId > 0))
        {
            (int id, string name) = (mate.PeerId, mate.DisplayName);
            string Text() => _session.Marks.IsMuted(id) ? $"Volver a ver las marcas de {name}" : $"Silenciar las marcas de {name}";
            Button button = null;
            button = Ui.Small(list, Text(), () =>
            {
                _session.Marks.Mute(id, !_session.Marks.IsMuted(id));
                button.Text = Text();
            });
        }
    }

    // --- Avisos de la sesión ---

    private const double MessageSeconds = 3.5;

    /// <summary>Algo que acaba de pasar y no se ve en otro sitio.</summary>
    public void ShowMessage(string text) => (_message.Text, _messageFor) = (text, MessageSeconds);

    public void ShowAchievement(string title) => (_achievement.Text, _achievementFor) = ($"★ Logro: {title}", 5);

    public void ShowKill(string killer, string victim, string weapon, bool isMe, DeathCause cause, Color? killerColor = null, Color? victimColor = null)
    {
        if (isMe) (_killer, _cause) = (killer, cause);
        HBoxContainer line = Ui.Row(_killFeed, 0);
        line.Alignment = BoxContainer.AlignmentMode.End;
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        void Part(string text, Color? color) => Ui.Label(line, text, 20, color).Outlined();
        Color? rest = isMe ? Ui.Danger : null;
        if (killer != "") Part(killer, killerColor ?? rest);
        if (killer != "") Part("  ›  ", rest);
        Part(victim, victimColor ?? rest);
        Part(killer == "" ? " ha muerto" : $"   {weapon}", rest);
        // Sin tapar la partida: solo las últimas, y cada una se apaga.
        while (_killFeed.GetChildCount() > MaxKills)
        {
            Node oldest = _killFeed.GetChild(0);
            _killFeed.RemoveChild(oldest);
            oldest.QueueFree();
        }
        Tween fade = line.CreateTween();
        fade.TweenProperty(line, "modulate:a", 0, KillFadeSeconds).SetDelay(KillFeedSeconds);
        fade.TweenCallback(Callable.From(line.QueueFree));
    }

    public void OnStateChanged(GameState state)
    {
        _root.Visible = state is GameState.Playing or GameState.GameOver;
        _results.Visible = false; // sale al acabar Finale
        if (state == GameState.GameOver) Finale.Wait();
        else Finale.Stop();
        _pause.Visible = false;
        Medals.Clear();
        Hits.Clear();
        Banner.Clear();
        if (state == GameState.Playing)
        {
            _killer = null;
            Ui.Clear(_killFeed);
        }
    }

    // --- Pintado ---

    public override void _Process(double delta)
    {
        if (_session?.GameState?.CurrentState == GameState.GameOver && !Finale.Busy) _results.Visible = true;
        if (_session?.Mode == null || _session.LocalPlayer is not { } me) return;
        _root.Modulate = _session.Replay.Covers ? Colors.Transparent : Colors.White;
        List<Player> ranking = _session.Ranking.ToList();
        bool playing = _session.GameState.CurrentState == GameState.Playing;
        GameMode mode = _session.Mode;
        bool versus = mode is not ZombiesMode;
        int tick = _session.Netcode.Tick;

        int seconds = _session.GameState.SecondsLeft;
        _time.Text = seconds >= 0 ? $"{seconds / 60}:{seconds % 60:00}" : _session.GameState.Wave > 0 ? $"Oleada {_session.GameState.Wave}" : "";
        _time.Modulate = seconds is >= 0 and <= 30 && mode.CanShoot(tick) ? Ui.Danger : Colors.White;
        // La carta o el evento, en grande mientras se puede leer con calma y después solo su nombre.
        (_card.Text, _cardRule.Text, bool reading) = playing ? mode.Banner(tick, me) : ("", "", false);
        _card.Visible = _card.Text != "";
        _cardRule.Visible = _cardRule.Text != "";
        if (_card.GetThemeFontSize("font_size") is var size && size != (reading ? 52 : 22)) _card.AddThemeFontSizeOverride("font_size", reading ? 52 : 22);
        Notice notice = playing ? mode.Notice(tick, me) : default;
        _notice.Text = Banner.Showing ? "" : notice.Text ?? "";
        _notice.Modulate = notice.Urgent ? Ui.Danger : Colors.White;
        _standing.Text = mode.HasTeams && me.Team != 0
            ? $"Tu equipo {mode.TeamScore(me.Team)}  ·  Rivales {mode.TeamScore(3 - me.Team)}   a {_session.ScoreLimit} {mode.ScoreName}"
            : versus
            ? $"{ranking.IndexOf(me) + 1}.º de {ranking.Count}   {mode.Score(me)}{(_session.ScoreLimit > 0 ? $" / {_session.ScoreLimit}" : "")} {mode.ScoreName}"
            : $"{me.Points} puntos";

        // Lo último ganado o gastado, un momento.
        if (me.Points != _lastPoints && !versus)
        {
            _pointsChange.Text = $"{me.Points - _lastPoints:+0;-0}";
            _pointsChange.Modulate = me.Points > _lastPoints ? Ui.Good : Ui.Accent;
        }
        _lastPoints = me.Points;
        _pointsChange.Modulate = new Color(_pointsChange.Modulate, Mathf.MoveToward(_pointsChange.Modulate.A, 0, (float)delta * 0.8f));

        // La mirilla sustituye al cursor, salvo encima de botones o paneles.
        bool aiming = playing && me.IsAlive && !_pause.Visible && GetViewport().GuiGetHoveredControl() == null;
        _prompt.Text = playing && me.IsAlive ? mode.Prompt(me) : "";
        _messageFor -= delta;
        _message.Visible = _messageFor > 0;
        _achievementFor -= delta;
        _achievement.Visible = _achievementFor > 0;
        _crosshair.Player = me;
        _crosshair.Visible = aiming;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = aiming ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;

        _healthNumber.Text = me.Health.ToString();
        _perks.Text = string.Join("  ·  ", PerkInfo.All.Where(p => me.Has(p.Perk)).Select(p => p.Title));
        _health.MaxValue = me.FullHealth;
        _health.Value = me.Health;
        Color level = me.Health > 60 ? Ui.Good : me.Health > 34 ? Ui.Accent : Ui.Danger;
        if (_healthFill.BgColor != level) _healthFill.BgColor = level; // ponerlo, aunque sea igual, vuelve a dibujar la barra

        WeaponHolder weapons = me.Weapons;
        _gadgets.Show(me, _session.Netcode.Tick, _session.Mode?.NextTurn ?? "");
        _help.Text = _gadgets.Help;
        _weapon.Text = weapons.Carried.Count == 2 ? $"{KeyMap.Hint($"weapon_{(weapons.Index == weapons.Carried.First ? 2 : 1)}")} {weapons.Weapons[weapons.Carried.Other(weapons.Index)].DisplayName}   ·   {weapons.Current.DisplayName}" : weapons.Current.DisplayName;
        _change.Visible = mode.FixedLoadout == null;
        _ammo.Text = weapons.Reloading ? "Recargando" : $"{weapons.Ammo} / {weapons.Current.MagazineSize}";
        _ammo.Modulate = !weapons.Reloading && weapons.Ammo <= weapons.Current.MagazineSize / 4 ? Ui.Danger : Colors.White;
        _reload.Value = weapons.ReloadProgress(_session.Netcode.Tick);
        // Transparente y no oculta, para que el texto no salte.
        _reload.Modulate = weapons.Reloading ? Colors.White : Colors.Transparent;

        _deadFor = me.IsAlive ? 0 : _deadFor + delta;
        if (me.IsAlive) (_killer, _cause) = (null, DeathCause.None);
        _scoreboard.Visible = playing && Input.IsActionPressed("scoreboard");
        _death.Visible = playing && !me.IsAlive && !_scoreboard.Visible;
        // Si se sigue a otro, el aviso deja verlo enseguida.
        _deathText.Modulate = _deathCause.Modulate = _session.Viewed != me && _deadFor > 2 ? Colors.Transparent : Colors.White;
        _deathText.Text = string.IsNullOrEmpty(_killer) ? "Has muerto" : $"Te ha matado {_killer}";
        _deathCause.Text = DeathCauseInfo.Text(_cause);
        _deathCause.Visible = _deathCause.Text != "";
        _deathHint.Text = _session.Viewed != me ? $"Sigues a {_session.Viewed.DisplayName}" : mode is DeathmatchMode ? $"Vuelves en {Mathf.CeilToInt(Mathf.Max(0, GameSettings.Current.RespawnSeconds - _deadFor))}" : "";

        if (_scoreboard.Visible) Fill(_scoreboardTable, mode, ranking, me);
        if (_results.Visible)
        {
            Fill(_resultsTable, mode, ranking, me, p => MedalsOf(p, 3));
            _resultsMedals.Text = MedalsOf(me, Medal.All.Length) is not "" and var mine ? $"Tus medallas: {mine}" : "";
            _resultsMedals.Visible = _resultsMedals.Text != "";
            _resultsEarned.Text = _session.EarnedNow.Count == 0 ? "" : "★ " + string.Join("  ·  ", _session.EarnedNow);
            _resultsEarned.Visible = _resultsEarned.Text != "";
            int nextIn = _session.GameState.NextIn;
            _next.Text = InRoom ? "Volver a la sala" : nextIn >= 0 ? $"Siguiente partida ({nextIn})" : "Revancha";
            bool tie = ranking.Count > 1 && mode.Score(ranking[0]) == mode.Score(ranking[1]) && ranking[0].Deaths == ranking[1].Deaths;
            int ahead = mode.HasTeams && me.Team != 0 ? mode.TeamScore(me.Team) - mode.TeamScore(3 - me.Team) : 0;
            _resultsTitle.Text = mode.HasTeams ? ahead == 0 ? "Empate" : ahead > 0 ? "¡Gana tu equipo!" : "Gana el equipo rival" : !versus ? $"Habéis llegado a la oleada {_session.GameState.Wave}" : tie ? "Empate" : ranking[0] == me ? "¡Has ganado!" : $"Gana {ranking[0].DisplayName}";
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } && _session?.GameState.CurrentState == GameState.Playing)
            _pause.Visible = !_pause.Visible;
    }

    /// <summary>Las medallas de alguien al acabar, las mejores primero, y cuántas más hay si no caben.</summary>
    private string MedalsOf(Player p, int most)
    {
        if (!_session.MedalTable.TryGetValue(p.PeerId, out int[] counts)) return "";
        var won = Enumerable.Range(0, counts.Length).Where(i => counts[i] > 0).ToList();
        int more = won.Skip(most).Sum(i => counts[i]);
        return string.Join("  ·  ", won.Take(most).Select(i => Medal.All[i].Title + (counts[i] > 1 ? $" ×{counts[i]}" : ""))) + (more > 0 ? $"  +{more}" : "");
    }

    /// <param name="medals">Lo que va en la quinta columna, si la tabla la tiene.</param>
    private static void Fill(GridContainer table, GameMode mode, List<Player> ranking, Player me, System.Func<Player, string> medals = null)
    {
        string[] Row(params string[] row) => row.Take(table.Columns).ToArray();
        string[] cells = Row("", "Jugador", mode.Columns[0].Title, mode.Columns[1].Title, mode is ZombiesMode ? "" : "Medallas")
            .Concat(ranking.SelectMany((p, i) => Row($"{i + 1}", p.DisplayName + (p.Badge > 0 && p.Badge <= Achievement.All.Length ? $"  ·  {Achievement.All[p.Badge - 1].Title}" : ""), $"{mode.Columns[0].Value(p)}", $"{mode.Columns[1].Value(p)}", medals?.Invoke(p) ?? ""))).ToArray();
        while (table.GetChildCount() > cells.Length)
        {
            Node last = table.GetChild(-1);
            table.RemoveChild(last);
            last.QueueFree();
        }
        while (table.GetChildCount() < cells.Length)
        {
            int column = table.GetChildCount() % table.Columns;
            Label cell = Ui.Label(table, "", column == 4 ? 20 : 26, null, column is 2 or 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            if (column == 1) cell.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        int mine = ranking.IndexOf(me) + 1;
        for (int i = 0; i < cells.Length; i++)
        {
            var cell = table.GetChild<Label>(i);
            cell.Text = cells[i];
            cell.Modulate = i < table.Columns ? Ui.Muted : i / table.Columns == mine ? Ui.Accent : me.Team == 0 ? Colors.White : ranking[i / table.Columns - 1].Team == me.Team ? Ui.Mate : Ui.Rival;
        }
    }

    /// <summary>Lo que se ve mientras se juega y capturaría el ratón, impidiendo disparar. Debe estar vacío.</summary>
    public IEnumerable<Control> MouseBlockers() => FindChildren("*", "Control", true, false).OfType<Control>()
        .Where(c => c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore);

    // --- Piezas ---

    private bool InRoom => GetNode<Online>("/root/Online").Room != null;
    private void Leave() => GetNode<NetworkSystem>("/root/NetworkSystem").Leave();

    private Control Overlay()
    {
        Control overlay = Ui.Root(this);
        overlay.Visible = false;
        return overlay;
    }

    private readonly List<VBoxContainer> _corners = new();

    /// <summary>De lo que se apartan las flechas: lo escrito ahora en los bordes (el reloj, el marcador, la vida, los aparatos…) y mi personaje.</summary>
    public IEnumerable<Rect2> Written => _corners.SelectMany(c => c.GetChildren().OfType<Control>()).Where(c => c.Visible && c is not Label { Text: "" } && c.Size.Y > 0).Select(c => c.GetGlobalRect())
        .Concat(Medals.Character() is { } me ? new[] { new Rect2(me - new Vector2(50, 100), new Vector2(100, 130)) } : System.Array.Empty<Rect2>());

    private VBoxContainer Corner(Control.LayoutPreset preset)
    {
        var column = new VBoxContainer();
        _root.AddChild(column);
        _corners.Add(column);
        column.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize, 28);
        // Que crezca hacia dentro de la pantalla al cambiar el texto.
        bool right = preset is Control.LayoutPreset.TopRight or Control.LayoutPreset.BottomRight;
        bool bottom = preset is Control.LayoutPreset.BottomLeft or Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterBottom;
        column.GrowHorizontal = right ? Control.GrowDirection.Begin : preset is Control.LayoutPreset.CenterTop or Control.LayoutPreset.CenterBottom ? Control.GrowDirection.Both : Control.GrowDirection.End;
        column.GrowVertical = bottom ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        return column;
    }

    private static ProgressBar Bar(Node parent, double max, float width, float height)
    {
        var bar = new ProgressBar { MaxValue = max, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(width, height) };
        parent.AddChild(bar);
        return bar;
    }

    private static GridContainer Table(Node parent, int columns = 4)
    {
        var table = new GridContainer { Columns = columns };
        table.AddThemeConstantOverride("h_separation", 32);
        table.AddThemeConstantOverride("v_separation", 10);
        parent.AddChild(table);
        return table;
    }

    private static void IgnoreMouse(Control control)
    {
        control.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (Control child in control.GetChildren().OfType<Control>()) IgnoreMouse(child);
    }
}
