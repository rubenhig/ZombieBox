using Godot;

/// <summary>
/// Personaje de un jugador: vida, marcador y armas. No conoce la red ni las reglas del modo;
/// avisa con señales y otros deciden.
/// </summary>
public partial class Player : CharacterBody2D, IDamageable
{
    private const uint PlayerLayer = 2;
    public const int MaxHealth = 100;

    [Signal] public delegate void HealthChangedEventHandler(int newHealth);
    [Signal] public delegate void ScoreChangedEventHandler();

    /// <summary>Muerte, con lo que la causó. Solo servidor.</summary>
    public event System.Action<Player, DamageInfo> Died;
    /// <summary>Le han quitado vida, justo antes de Died si era la última. Solo servidor.</summary>
    public event System.Action<Player, DamageInfo> Hurt;

    [Export] public PlayerInput Input { get; private set; }
    [Export] public PlayerController Controller { get; private set; }
    [Export] public PlayerVisuals Visuals { get; private set; }
    [Export] public WeaponHolder Weapons { get; private set; }

    /// <summary>Id de conexión del dueño. Va en el nombre, que ya replica el spawner.</summary>
    public int PeerId => _peerId ??= int.TryParse(Name, out int id) ? id : 0;
    private int? _peerId;

    // --- Estado replicado por ServerSynchronizer ---

    private int _health = MaxHealth;
    [Export]
    public int Health
    {
        get => _health;
        set
        {
            if (_health == value) return;
            bool reborn = _health <= 0;
            _health = value;
            if (reborn && IsAlive) Weapons?.Refill(); // también en su dueño, que lleva su propia cuenta
            Visible = IsAlive;
            Solid = IsAlive; // un muerto no estorba
            EmitSignal(SignalName.HealthChanged, _health);
        }
    }

    private int _startHealth = MaxHealth, _lives, _life = -1;
    /// <summary>
    /// Lo único de la vida que se replica a todos: 0 si está muerto o, si no, con cuánta empezó y qué vida es.
    /// La que le queda va en el snapshot, a quien lo ve: cuándo baja diría a qué distancia está quien se esconde.
    /// </summary>
    [Export]
    public int Life
    {
        get => IsAlive ? (_lives & 0xFFFF) << 8 | _startHealth : 0;
        set
        {
            if (value == _life) return;
            _life = value;
            Health = value & 255;
        }
    }

    /// <summary>Servidor: la vida con la que empieza esta ronda.</summary>
    public void StartWith(int health) => Health = _startHealth = health;

    /// <summary>Nombre para el marcador. Lo fija el servidor.</summary>
    [Export] public string DisplayName { get; set; } = "Jugador";

    /// <summary>Qué personaje es (ver CharacterSkins). Lo reparte el servidor.</summary>
    [Export] public int Skin { get; set; }

    /// <summary>Rastro de sus balas (ver Trail).</summary>
    [Export] public int Trail { get; set; }
    /// <summary>Logro que lleva como título: su posición en Achievement.All más uno, o 0.</summary>
    [Export] public int Badge { get; set; }

    /// <summary>1 o 2, o 0 si cada uno va por su cuenta. Lo reparte el servidor.</summary>
    [Export] public int Team { get; set; }
    public bool IsMate(Player other) => Team != 0 && other != this && other.Team == Team;

    private int _kills, _deaths, _wins;
    [Export] public int Kills { get => _kills; set { _kills = value; EmitSignal(SignalName.ScoreChanged); } }
    [Export] public int Deaths { get => _deaths; set { _deaths = value; EmitSignal(SignalName.ScoreChanged); } }

    /// <summary>Rondas ganadas, en los modos que las tienen.</summary>
    [Export] public int Wins { get => _wins; set { _wins = value; EmitSignal(SignalName.ScoreChanged); } }

    /// <summary>Lo que tiene para gastar en la partida, en los modos con compras.</summary>
    [Export] public int Points { get; set; }

    /// <summary>Segundos que le quedan a un caído, o 0 si está en pie.</summary>
    [Export] public int BleedSeconds { get; set; }
    /// <summary>De 0 a 100, cuánto falta para que lo reanimen.</summary>
    [Export] public int ReviveShare { get; set; }
    /// <summary>En el suelo: se arrastra, no dispara y nadie le hace más daño.</summary>
    public bool Downed => IsAlive && BleedSeconds > 0;
    public bool Standing => IsAlive && !Downed;
    /// <summary>Servidor: segundos que aguanta en el suelo en vez de morir, o 0 si muere sin más. Lo fija el modo.</summary>
    public int FallSeconds { get; set; }
    /// <summary>Cae al suelo. Solo servidor.</summary>
    public event System.Action<Player> Fell;
    private const float CrawlShare = 0.25f;
    private DamageInfo _lastDamage;

    /// <summary>Ventajas compradas (ver Perk).</summary>
    [Export]
    public int Perks
    {
        get => _perks;
        set
        {
            _perks = value;
            if (Weapons != null) Weapons.ReloadShare = Has(Perk.Hands) ? PerkInfo.ReloadShare : 1;
        }
    }
    private int _perks;
    public bool Has(Perk perk) => ((Perk)_perks & perk) != 0;
    /// <summary>Toda la vida que puede tener.</summary>
    public int FullHealth => MaxHealth + (Has(Perk.Armor) ? PerkInfo.ArmorHealth : 0);
    public float SpeedShare => Downed ? CrawlShare : Has(Perk.Boots) ? PerkInfo.SpeedShare : 1;

    /// <summary>El impulso: cuándo hizo el último. De los rivales no se sabe nada.</summary>
    public Dash Dash { get; } = new();

    /// <summary>Aparatos que lleva y cuántos usos le quedan. No se replica: NetcodeSystem se lo cuenta solo a él y a su equipo.</summary>
    public GadgetSlots Gadgets { get; set; }

    /// <summary>
    /// Servidor: lo que ha elegido llevar. Se aplica al aparecer, no en mitad de una vida. Lo que lleva
    /// (Weapons.Carried) tampoco se replica: diría de quién es una bala sin dueño.
    /// </summary>
    public Loadout NextLoadout { get; set; } = Loadout.Default;

    /// <summary>
    /// Servidor: acaba de entrar y aún puede recibir en esta vida lo que ha elegido, armas y aparatos. Se acaba al
    /// disparar, al lanzar algo, al morir o a los 2 s de jugar. Cuentan desde su primer comando: antes no se le envía nada.
    /// </summary>
    public bool CanStillEquip => _equipTicks > 0;
    public void AwaitChoices() => _equipTicks = EquipTicks;
    public void CloseChoices() => _equipTicks = 0;
    private const int EquipTicks = 120;
    private int _equipTicks;

    public bool IsAlive => _health > 0;

    /// <summary>Si los demás chocan con él.</summary>
    public bool Solid { get => CollisionLayer != 0; set => CollisionLayer = value ? PlayerLayer : 0; }

    /// <summary>Recién reaparecido: no recibe daño hasta que pase el tiempo, dispare o lance un aparato.</summary>
    public bool Invulnerable { get; set; }
    private int _invulnerableTicks;

    public override void _Ready()
    {
        if (Input == null || Controller == null || Weapons == null)
            GD.PrintErr($"Player {Name}: faltan componentes por asignar en player.tscn");
    }

    // --- Servidor ---

    public void TakeDamage(DamageInfo damage)
    {
        if (!Standing || Invulnerable) return;
        _lastDamage = damage;
        if (Health <= damage.Amount && FallSeconds > 0)
        {
            BleedSeconds = FallSeconds;
            Health = 1;
            Fell?.Invoke(this);
            return;
        }
        Health = Mathf.Max(0, Health - damage.Amount);
        Hurt?.Invoke(this, damage);
        if (!IsAlive) Died?.Invoke(this, damage);
    }

    /// <summary>Un caído al que nadie ha ayudado a tiempo.</summary>
    public void Die()
    {
        BleedSeconds = ReviveShare = 0;
        Health = 0;
        Died?.Invoke(this, _lastDamage);
    }

    /// <summary>Lo han reanimado.</summary>
    public void GetUp(int health, int protectedTicks)
    {
        BleedSeconds = ReviveShare = 0;
        Health = health;
        Protect(protectedTicks);
    }

    private void Protect(int ticks)
    {
        _invulnerableTicks = ticks;
        Invulnerable = ticks > 0;
    }

    /// <summary>Deja al jugador como al empezar una partida.</summary>
    public void ResetForMatch(Vector2 position)
    {
        Kills = 0;
        Deaths = 0;
        Wins = 0;
        Points = 0;
        Weapons.Carried = NextLoadout;
        Respawn(position, 0);
    }

    public void Respawn(Vector2 position, int invulnerableTicks)
    {
        Position = position;
        Velocity = Vector2.Zero;
        Perks = 0;
        Dash.Clear();
        CloseChoices();
        Weapons.Carried = NextLoadout;
        Weapons.Refill();
        BleedSeconds = ReviveShare = 0;
        Protect(invulnerableTicks);
        _lives++;
        StartWith(MaxHealth);
    }

    /// <summary>Lanzar un aparato quita la protección de recién aparecido, como disparar.</summary>
    public void LoseProtection()
    {
        CloseChoices();
        Protect(0);
    }

    /// <summary>Descuenta la protección y el rato para recibir lo elegido. Disparar quita las dos cosas.</summary>
    public void TickInvulnerability(bool fired)
    {
        _equipTicks = fired ? 0 : Mathf.Max(0, _equipTicks - 1);
        // En el cliente vale 0: allí la protección la dice el servidor.
        if (_invulnerableTicks <= 0) return;
        if (fired) _invulnerableTicks = 1;
        if (--_invulnerableTicks == 0) Invulnerable = false;
    }
}
