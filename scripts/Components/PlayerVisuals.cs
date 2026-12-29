using Godot;

/// <summary>Aspecto del personaje. Nunca cambia su posición ni sus colisiones.</summary>
public partial class PlayerVisuals : Node
{
    [Export] public Player PlayerRef { get; set; }
    [Export] public Node2D VisualRoot { get; set; }
    [Export] public Sprite2D Sprite { get; set; }

    private const float WalkBobFrequency = 15.0f, WalkBobAmplitude = 0.1f;
    /// <summary>Cuánto queda cada segundo de una corrección del servidor.</summary>
    private const float SmoothingPerSecond = 0.00001f;

    private float _bobTime;
    private Vector2 _offset;

    /// <summary>
    /// Reparte una corrección en unos frames: el personaje ya está en su sitio, pero el
    /// dibujo llega poco a poco.
    /// </summary>
    public void AbsorbCorrection(Vector2 jump) => _offset = (_offset - jump).LimitLength(40);

    public override void _PhysicsProcess(double delta)
    {
        _offset *= Mathf.Pow(SmoothingPerSecond, (float)delta);
        VisualRoot.Position = _offset.Rotated(-PlayerRef.Rotation);
    }

    public override void _Process(double delta)
    {
        Sprite.Texture = PlayerRef.Weapons.Current.PlayerSprite;
        Sprite.Modulate = PlayerRef.Invulnerable && Time.GetTicksMsec() / 120 % 2 == 0 ? new Color(1, 1, 1, 0.35f) : Colors.White;

        if (PlayerRef.Velocity.LengthSquared() > 1f)
        {
            _bobTime += (float)delta * WalkBobFrequency;
            Sprite.Rotation = Mathf.Sin(_bobTime) * WalkBobAmplitude;
        }
        else
        {
            Sprite.Rotation = Mathf.Lerp(Sprite.Rotation, 0, (float)delta * 10.0f);
            _bobTime = 0;
        }
    }
}
