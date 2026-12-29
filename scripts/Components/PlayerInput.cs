using Godot;
using ZombieBox.Netcode;

/// <summary>Convierte los controles del jugador local en el comando de cada tick.</summary>
public partial class PlayerInput : Node
{
    /// <summary>De dónde salen los controles: teclado y ratón, un bot o, más adelante, un mando.</summary>
    public IControlSource Controls { get; set; }

    /// <summary>Si se está eligiendo dónde poner una barricada.</summary>
    public bool Placing { get; private set; }

    /// <summary>Si cabe donde se está apuntando. Lo calcula quien dibuja la silueta.</summary>
    public bool PlacementFits { get; set; }

    private Player _player;
    private float _lastAim;

    public override void _Ready()
    {
        _player = GetParent<Player>();
        Controls ??= LaunchOptions.Bot ? new BotControls(LaunchOptions.BotPeaceful) : new KeyboardMouseControls();
    }

    public PlayerCommand Read(int tick, int viewTick)
    {
        ControlState state = Controls.Read(_player);
        Placing = state.Placing;
        if (state.Aim != Vector2.Zero) _lastAim = state.Aim.Angle();
        return new PlayerCommand
        {
            Tick = tick,
            ViewTick = viewTick,
            Move = state.Move,
            Aim = _lastAim,
            Fire = _player.Weapons.WantsToFire(tick, state),
            Reload = _player.Weapons.Reloading,
            Weapon = _player.Weapons.Index,
            Place = state.Place,
        }.Quantized();
    }
}
