using Godot;

/// <summary>
/// Lee los controles del jugador local y los deja listos para enviarse al servidor.
/// Solo se ejecuta en el dueño del personaje.
/// </summary>
public partial class PlayerInput : Node, ITickSystemUser
{
    // Sincronizado por InputSynchronizer
    [Export] public Vector2 MoveVector { get; set; } = Vector2.Zero;
    [Export] public Vector2 AimDirection { get; set; } = Vector2.Right;
    [Export] public bool IsShooting { get; set; } = false;
    [Export] public uint InputTick { get; set; } = 0;

    /// <summary>De dónde salen los controles: teclado y ratón, un bot o, más adelante, un mando.</summary>
    public IControlSource Controls { get; set; }

    private Player _player;
    private TickManager _tickManager;

    /// <summary>Puede llamarse antes o después de _Ready.</summary>
    public void Initialize(TickManager tickManager)
    {
        _tickManager = tickManager;
        SetPhysicsProcess(true);
    }

    public override void _Ready()
    {
        _player = GetParent<Player>();
        Controls ??= LaunchOptions.Bot ? new BotControls(LaunchOptions.BotPeaceful) : new KeyboardMouseControls();
        SetPhysicsProcess(_tickManager != null);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsMultiplayerAuthority() && _player.IsAlive) ReadInput();
    }

    private void ReadInput()
    {
        InputTick = _tickManager.GetClientTick();

        ControlState state = Controls.Read(_player);
        bool shootJustPressed = state.Fire && !IsShooting;

        MoveVector = state.Move;
        if (state.Aim != Vector2.Zero) AimDirection = state.Aim;
        IsShooting = state.Fire;

        if (shootJustPressed) _player.TryShoot();
        if (state.SwitchWeapon) _player.TrySwitchWeapon();
    }
}
