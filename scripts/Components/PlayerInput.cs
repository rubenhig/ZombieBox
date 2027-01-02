using Godot;
using ZombieBox.Netcode;

/// <summary>Convierte los controles del jugador local en el comando de cada tick.</summary>
public partial class PlayerInput : Node
{
    /// <summary>De dónde salen los controles: teclado y ratón, un bot o, más adelante, un mando.</summary>
    public IControlSource Controls { get; set; }

    /// <summary>Hueco del aparato que se está apuntando, 1 o 2, o 0, y a qué distancia.</summary>
    public int Holding { get; private set; }
    public float Distance { get; private set; }
    /// <summary>Apunta con el arma: va más despacio, dispersa menos y ve más lejos.</summary>
    public bool Aiming { get; private set; }

    /// <summary>Ha tocado la tecla de un aparato sin apuntar: cuál.</summary>
    public event System.Action<int> Tapped;
    /// <summary>Ha querido lanzarlo cuando las reglas aún no dejan.</summary>
    public event System.Action TooSoon;
    /// <summary>Quiere marcar algo para su equipo: qué, dónde y qué tick veía al pulsar.</summary>
    public event System.Action<MarkKind, Vector2, int> Marked;

    /// <summary>Tick en que se ve a los demás mientras se leen los controles.</summary>
    public int SeenTick { get; private set; }

    private Player _player;
    private float _lastAim;

    public override void _Ready()
    {
        _player = GetParent<Player>();
        Controls ??= LaunchOptions.Bot ? new BotControls(LaunchOptions.BotPeaceful) : new KeyboardMouseControls();
    }

    /// <summary>Ha caído o la partida no está en marcha: deja de apuntar.</summary>
    public void Release()
    {
        (Holding, Aiming) = (0, false);
        Controls.Cancel();
    }

    public PlayerCommand Read(int tick, int viewTick)
    {
        SeenTick = viewTick;
        ControlState state = Controls.Read(_player);
        (Holding, Distance) = (state.Holding, state.Distance);
        Aiming = state.Aiming && Holding == 0 && _player.Standing;
        if (state.Aim != Vector2.Zero) _lastAim = state.Aim.Angle();
        if (state.Tapped) Tapped?.Invoke(Holding);
        if (state.Mark is { } mark) Marked?.Invoke(mark.Kind, mark.Place, mark.SeenTick);
        bool throws = state.Throw && _player.Controller.CanUse(_player.Gadgets[Holding], tick);
        if (state.Throw && !throws) TooSoon?.Invoke();
        return new PlayerCommand
        {
            Tick = tick,
            ViewTick = viewTick,
            Move = state.Move,
            Aim = _lastAim,
            Aiming = Aiming,
            Fire = _player.Weapons.WantsToFire(tick, state),
            Reload = _player.Weapons.Reloading,
            Weapon = _player.Weapons.Index,
            Use = throws ? (Use)Holding : state.Interact ? Use.Interact : Use.Nothing,
            Distance = throws ? Distance : 0,
        }.Quantized();
    }
}
