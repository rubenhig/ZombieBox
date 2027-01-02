using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Lo que se ve durante la partida: marcador, bajas recientes, vida, aparatos y arma, cada cosa en su pieza. Encima,
/// según el momento: muerte, clasificación (Tab), pausa (Esc) y resultados.
/// Solo lee el estado; lo que pide el jugador sale por señales.
/// </summary>
public partial class HUD : CanvasLayer
{
    [Signal] public delegate void RestartRequestedEventHandler();

    private SessionSystem _session;
    private Control _root, _scoreboard, _pause;
    private ScorePlate _score;
    private SayPlate _card, _notice, _achievement, _message, _prompt, _help;
    private KillFeed _killFeed;
    private HealthPlate _health;
    private WeaponPlate _weapon;
    private DeathPanel _death;
    private ScoreTable _table;
    private ResultsScreen _results;
    private Crosshair _crosshair;
    private GadgetBar _gadgets;
    private DashBar _dash;
    public MedalPopup Medals { get; private set; }
    public HitMarks Hits { get; private set; }
    public HurtEdge Hurt { get; private set; }
    public MomentBanner Banner { get; private set; }
    public Finale Finale { get; private set; }
    public bool ResultsShown => _results.Visible;
    public System.Action LoadoutChanged { get; set; } = () => { };
    private bool _started;
    private double _achievementFor;
    private double _messageFor;
    private string _messageText = "", _achievementText = "";
    private string _killer, _killedWith = "";
    private DeathCause _cause;

    public void Bind(SessionSystem session) => _session = session;

    public override void _Ready()
    {
        _root = Ui.Root(this);

        Hurt = Ui.Full(_root, new HurtEdge { Name = "Hurt" });
        _crosshair = Ui.Full(_root, new Crosshair());
        Hits = Ui.Full(_root, new HitMarks { Name = "HitMarks", Aside = BesideDeath });
        Medals = Ui.Full(_root, new MedalPopup
        {
            Shown = () => _session.Sound.Play("medal"), Top = Below,
            Character = () => _session.LocalPlayer is { } me ? _session.Cameras.ToScreen(me.Position) : null,
            Busy = NotToCover, Taken = () => Banner.Showing,
        });
        Banner = Ui.Full(_root, new MomentBanner { Name = "Banner", Top = Medals.Top, Busy = NotToCover });

        VBoxContainer top = Corner(Control.LayoutPreset.CenterTop, 8);
        top.AddChild(_score = new ScorePlate());
        top.AddChild(_card = new SayPlate(28));
        top.AddChild(_notice = new SayPlate(28));

        Corner(Control.LayoutPreset.TopRight).AddChild(_killFeed = new KillFeed());
        Corner(Control.LayoutPreset.BottomLeft).AddChild(_health = new HealthPlate());

        // Los aparatos, junto al arma: lo que se mira a la vez antes de entrar a por alguien.
        VBoxContainer bottomRight = Corner(Control.LayoutPreset.BottomRight, 12);
        bottomRight.AddChild(_dash = new DashBar());
        HBoxContainer hands = Ui.Row(bottomRight, 12);
        hands.Alignment = BoxContainer.AlignmentMode.End;
        hands.AddChild(_gadgets = new GadgetBar());
        hands.AddChild(_weapon = new WeaponPlate());

        VBoxContainer bottom = Corner(Control.LayoutPreset.CenterBottom, 8);
        (bottom.OffsetTop, bottom.OffsetBottom) = (-154, -154); // por encima de las placas de los lados
        bottom.AddChild(_achievement = new SayPlate(30, Sign.Crown));
        bottom.AddChild(_message = new SayPlate(28));
        bottom.AddChild(_prompt = new SayPlate(28));
        bottom.AddChild(_help = new SayPlate(24));

        _death = new DeathPanel { Visible = false };
        _root.AddChild(_death);
        _death.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        (_death.AnchorTop, _death.AnchorBottom) = (0.62f, 0.62f);
        _death.GrowHorizontal = Control.GrowDirection.Both;

        _scoreboard = Ui.Full(_root, new CenterContainer());
        _table = new ScoreTable { CustomMinimumSize = new Vector2(960, 0) };
        _scoreboard.AddChild(_table);

        IgnoreMouse(_root);

        // Desde aquí, pantallas con botones: estas sí capturan el ratón.
        AddChild(_pause = new PauseScreen { Session = () => _session, InRoom = InRoom, Leave = Leave, LoadoutChanged = () => LoadoutChanged() });

        Finale = Ui.Full(_root, new Finale { Name = "Finale" });
        _results = Ui.Full(this, new ResultsScreen(() => { if (InRoom) Leave(); else EmitSignal(SignalName.RestartRequested); }, InRoom ? null : Leave));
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

    /// <summary>Al caer, a un lado de la tarjeta: el que no tape a nadie.</summary>
    private Vector2? BesideDeath()
    {
        if (!_death.Visible) return null;
        Rect2 card = _death.Card;
        Vector2 left = new(card.Position.X - 110, card.GetCenter().Y), right = new(card.End.X + 110, left.Y);
        return NotToCover().Skip(1).Any(p => p.DistanceTo(left) < 130) ? right : left;
    }

    public override void _ExitTree() => Input.MouseMode = Input.MouseModeEnum.Visible;

    // --- Avisos de la sesión ---

    private const double MessageSeconds = 3.5;

    /// <summary>Algo que acaba de pasar y no se ve en otro sitio.</summary>
    public void ShowMessage(string text) => (_messageText, _messageFor) = (text, MessageSeconds);

    public void ShowAchievement(string title) => (_achievementText, _achievementFor) = (title, 5);

    public void ShowKill(string killer, string victim, string weapon, bool isMe, DeathCause cause, Color? killerColor = null, Color? victimColor = null)
    {
        if (isMe) (_killer, _killedWith, _cause) = (killer, weapon, cause);
        _killFeed.Add(killer, victim, weapon, isMe || killer == _session?.LocalPlayer?.DisplayName, killerColor, victimColor);
    }

    public void OnStateChanged(GameState state)
    {
        _root.Visible = state is GameState.Playing or GameState.GameOver;
        _results.Forget(); // sale al acabar Finale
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
            _messageFor = _achievementFor = 0;
        }
    }

    // --- Pintado ---

    public override void _Process(double delta)
    {
        if (_session?.GameState?.CurrentState == GameState.GameOver && !Finale.Busy) (_results.Visible, _root.Visible) = (true, false);
        if (_session?.Mode == null || _session.LocalPlayer is not { } me) return;
        _root.Modulate = _session.Replay.Covers ? Colors.Transparent : Colors.White;
        List<Player> ranking = _session.Ranking.ToList();
        bool playing = _session.GameState.CurrentState == GameState.Playing;
        GameMode mode = _session.Mode;
        int tick = _session.Netcode.Tick;

        // Con un rival debajo, lo de los bordes se aclara: nadie se esconde detrás de una placa. En el primer frame la cámara aún no está puesta.
        List<Vector2> rivals = _started ? NotToCover().Skip(1).ToList() : new();
        _started = true;
        foreach (Control plate in _corners.SelectMany(c => c.GetChildren().OfType<Control>()).Where(c => c.Visible))
            plate.Modulate = new Color(1, 1, 1, Popping.Clear(plate.GetGlobalRect(), rivals, plate.Modulate.A, delta, 0.4f));

        _score.Show(_session, me, ranking, tick, delta);
        // La carta o el evento, en grande mientras se puede leer con calma y después solo su nombre.
        (string card, string rule, bool reading) = playing ? mode.Banner(tick, me) : ("", "", false);
        _card.Show(card, rule, reading ? 46 : 24);
        Notice notice = playing && !Banner.Showing ? mode.Notice(tick, me) : default;
        _notice.Show(notice.Text ?? "", urgent: notice.Urgent);

        // La mirilla sustituye al cursor, salvo encima de botones o paneles.
        bool aiming = playing && me.IsAlive && !_pause.Visible && GetViewport().GuiGetHoveredControl() == null;
        _crosshair.Player = me;
        _crosshair.Visible = aiming;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = _session.PlayerCamera.MouseMode(aiming, playing && !_pause.Visible);

        _messageFor -= delta;
        _achievementFor -= delta;
        _achievement.Show(_achievementFor > 0 ? _achievementText : "", "Logro conseguido");
        _message.Show(_messageFor > 0 ? _messageText : "");
        _prompt.Show(playing && me.IsAlive ? mode.Prompt(me) : "");

        _health.Show(me, delta);
        _gadgets.Show(me, tick, mode.NextTurn ?? "");
        _help.Show(_gadgets.Help);
        _dash.Show(me, tick);
        _weapon.Show(me.Weapons, tick, delta);

        if (me.IsAlive) (_killer, _killedWith, _cause) = (null, "", DeathCause.None);
        _scoreboard.Visible = playing && Input.IsActionPressed("scoreboard");
        if (_scoreboard.Visible) _table.Show(mode, ranking, me);
        if (playing && !me.IsAlive && !_scoreboard.Visible)
            _death.Show(_killer, _killedWith, _cause, mode is DeathmatchMode ? GameSettings.Current.RespawnSeconds : 0, _session.Viewed != me ? _session.Viewed.DisplayName : null, delta);
        else _death.Visible = false;

        if (!_results.Visible) return;
        int nextIn = _session.GameState.NextIn;
        _results.Show(_session, ranking, me, InRoom ? "Volver a la sala" : nextIn >= 0 ? $"Siguiente partida ({nextIn})" : "Revancha", delta);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } && _session?.GameState.CurrentState == GameState.Playing)
            _pause.Visible = !_pause.Visible;
    }

    /// <summary>Lo que se ve mientras se juega y capturaría el ratón, impidiendo disparar. Debe estar vacío.</summary>
    public IEnumerable<Control> MouseBlockers() => FindChildren("*", "Control", true, false).OfType<Control>()
        .Where(c => c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore);

    // --- Piezas ---

    private bool InRoom => GetNode<Online>("/root/Online").Room != null;
    private void Leave() => GetNode<NetworkSystem>("/root/NetworkSystem").Leave();

    private readonly List<VBoxContainer> _corners = new();

    /// <summary>De lo que se apartan las flechas: lo escrito ahora en los bordes (el reloj, el marcador, la vida, los aparatos…) y mi personaje.</summary>
    public IEnumerable<Rect2> Written => _corners.SelectMany(c => c.GetChildren().OfType<Control>()).Where(c => c.Visible && c.Size.Y > 0).Select(c => c.GetGlobalRect())
        .Concat(Medals.Character() is { } me ? new[] { new Rect2(me - new Vector2(50, 100), new Vector2(100, 130)) } : System.Array.Empty<Rect2>());

    /// <summary>Hasta dónde llega el marcador con la carta: desde ahí salen los avisos grandes.</summary>
    private float Below() => (_card.Visible ? _card : (Control)_score).GetGlobalRect().End.Y;

    private VBoxContainer Corner(Control.LayoutPreset preset, int separation = 8)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", separation);
        _root.AddChild(column);
        _corners.Add(column);
        column.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize, 24);
        // Que crezca hacia dentro de la pantalla al cambiar el texto.
        bool right = preset is Control.LayoutPreset.TopRight or Control.LayoutPreset.BottomRight;
        bool bottom = preset is Control.LayoutPreset.BottomLeft or Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterBottom;
        column.GrowHorizontal = right ? Control.GrowDirection.Begin : preset is Control.LayoutPreset.CenterTop or Control.LayoutPreset.CenterBottom ? Control.GrowDirection.Both : Control.GrowDirection.End;
        column.GrowVertical = bottom ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        return column;
    }

    private static void IgnoreMouse(Control control)
    {
        control.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (Control child in control.GetChildren().OfType<Control>()) IgnoreMouse(child);
    }
}
