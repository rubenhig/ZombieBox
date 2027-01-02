using Godot;

/// <summary>
/// Aspecto del personaje: postura, pasos, retroceso y daño. Solo mueve el dibujo; nunca
/// cambia su posición ni sus colisiones.
/// </summary>
public partial class PlayerVisuals : Node
{
    [Export] public Player PlayerRef { get; set; }
    [Export] public Node2D VisualRoot { get; set; }
    [Export] public Sprite2D Sprite { get; set; }

    /// <summary>Un paso cada estos píxeles: los pies van con el suelo a cualquier velocidad.</summary>
    public const float StepLength = 46;
    private const float FootSwing = 13, RecoilPixels = 7;
    /// <summary>Cuánto queda cada segundo de una corrección del servidor.</summary>
    private const float SmoothingPerSecond = 0.00001f;

    /// <summary>De los demás jugadores solo se sabe por la red si están recargando.</summary>
    public bool RemoteReloading { get; set; }
    /// <summary>Y si apuntan.</summary>
    public bool RemoteAiming { get; set; }
    /// <summary>De 0 a 1, con qué claridad lo ve quien mira la pantalla: a los lados se desvanece y detrás no se ve.</summary>
    public float Clarity { get; set; } = 1;
    /// <summary>Si se le veía en el último frame. Al morir ya no está visible y hace falta saberlo.</summary>
    public bool WasShown { get; private set; }

    /// <summary>Ha puesto un pie en el suelo.</summary>
    public event System.Action Stepped;

    private Node2D _feet, _barrel;
    private WeaponData _barrelOf;
    private Vector2 _offset;
    private float _walked, _recoil, _hurt;
    private int _lastHealth = Player.MaxHealth;

    public override void _Ready()
    {
        // Un servidor dedicado no dibuja.
        if (GetNode<NetworkSystem>("/root/NetworkSystem").IsDedicatedServer) SetProcess(false);

        _feet = new Node2D { Name = "Feet" };
        _feet.Draw += DrawFeet;
        VisualRoot.AddChild(_feet);
        VisualRoot.MoveChild(_feet, 0);
        _barrel = new Node2D { Name = "Barrel" };
        _barrel.Draw += DrawBarrel;
        Sprite.AddChild(_barrel);
        PlayerRef.HealthChanged += health =>
        {
            if (health < _lastHealth && PlayerRef.Visible) _hurt = 1; // no lo que le pasó mientras no se le veía
            _lastHealth = health;
        };
    }

    /// <summary>
    /// Reparte una corrección en unos frames: el personaje ya está en su sitio, pero el
    /// dibujo llega poco a poco.
    /// </summary>
    public void AbsorbCorrection(Vector2 jump) => _offset = (_offset - jump).LimitLength(40);

    public void Recoil() => _recoil = 1;

    public override void _PhysicsProcess(double delta)
    {
        _offset *= Mathf.Pow(SmoothingPerSecond, (float)delta);
        VisualRoot.Position = _offset.Rotated(-PlayerRef.Rotation);
    }

    public override void _Process(double delta)
    {
        WasShown = PlayerRef.Visible && Clarity > 0.1f;
        WeaponHolder weapons = PlayerRef.Weapons;
        Sprite.Texture = CharacterSkins.Get(PlayerRef.Skin, weapons.Reloading || RemoteReloading ? "reload" : weapons.Current.Pose);

        _barrel.Visible = !(weapons.Reloading || RemoteReloading);
        if (_barrelOf != weapons.Current)
        {
            _barrelOf = weapons.Current;
            _barrel.QueueRedraw();
        }

        _recoil = Mathf.MoveToward(_recoil, 0, (float)delta * 10);
        _hurt = Mathf.MoveToward(_hurt, 0, (float)delta * 5);
        Sprite.Position = new Vector2(-_recoil * RecoilPixels, 0);

        // Por encima de 1 el color se aclara: un destello al recibir daño.
        Color tint = Colors.White.Lerp(new Color(2.6f, 0.7f, 0.6f), _hurt);
        if (PlayerRef.Invulnerable && Time.GetTicksMsec() / 120 % 2 == 0) tint.A = 0.35f;
        if (PlayerRef.Downed) tint *= new Color(0.7f, 0.55f, 0.55f);
        tint.A *= Clarity;
        VisualRoot.Modulate = tint;

        float speed = PlayerRef.Velocity.Length();
        int steps = (int)(_walked / StepLength);
        _walked = speed > 5 ? _walked + speed * (float)delta : 0;
        if (_walked > 0 && (int)(_walked / StepLength) != steps && PlayerRef.Visible) Stepped?.Invoke();
        // En el suelo: encogido y de lado.
        Sprite.Rotation = Mathf.Sin(_walked / StepLength * Mathf.Pi) * 0.06f + (PlayerRef.Downed ? 1.2f : 0);
        Sprite.Scale = Vector2.One * (PlayerRef.Downed ? 0.85f : 1);
        if (View3D.Current == null) _feet.QueueRedraw(); // en 3D no se ven
    }

    private void DrawBarrel()
    {
        if (_barrelOf is { BarrelLength: > 0 } w) _barrel.DrawLine(new Vector2(18, 9), new Vector2(24 + w.BarrelLength, 9), w.BarrelColor, w.BarrelWidth);
    }

    private void DrawFeet()
    {
        _feet.DrawCircle(new Vector2(3, 4), 23, new Color(0, 0, 0, 0.22f)); // sombra
        if (_walked == 0) return;
        // Los pies siguen el movimiento, no hacia donde se apunta.
        Vector2 forward = PlayerRef.Velocity.Normalized().Rotated(-PlayerRef.Rotation), side = forward.Orthogonal() * 8;
        float swing = Mathf.Sin(_walked / StepLength * Mathf.Pi) * FootSwing;
        foreach (int foot in new[] { -1, 1 })
        {
            Vector2 center = side * foot + forward * swing * foot;
            _feet.DrawLine(center - forward * 5, center + forward * 7, new Color("2a2320"), 11);
        }
    }
}
