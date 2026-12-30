using Godot;

/// <summary>Dibujo de un enemigo: su tamaño y color, cómo sale del suelo y el balanceo al andar.</summary>
public partial class EnemyVisuals : Node
{
    private const float EmergeSeconds = 0.7f, BobFrequency = 12, BobAmplitude = 0.15f;

    [Export] public Enemy Enemy { get; set; }
    [Export] public Sprite2D Sprite { get; set; }

    private float _time, _age;

    public override void _Ready()
    {
        Sprite.SelfModulate = Enemy.Kind.Tint;
        _time = GD.Randf() * 10; // que no vayan al compás
    }

    public override void _Process(double delta)
    {
        if (Enemy.Visible) _age += (float)delta;
        float size = Enemy.Kind.Scale * Mathf.SmoothStep(0, EmergeSeconds, _age + 0.1f);
        if (Enemy.Velocity.LengthSquared() > 100) _time += (float)delta * BobFrequency;
        Sprite.Rotation = Mathf.Sin(_time) * BobAmplitude;
        float stretch = 1 + Mathf.Sin(_time * 2) * 0.05f;
        Sprite.Scale = new Vector2(stretch, 2 - stretch) * size;
    }
}
