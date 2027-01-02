using Godot;

/// <summary>
/// Los bordes en rojo al recibir daño, más por el lado del que viene si se sabe. El centro queda libre para seguir
/// jugando. Solo sabe de dónde viene lo que el servidor le cuenta a quien lo recibe.
/// </summary>
public partial class HurtEdge : ColorRect
{
    private const string Code = @"shader_type canvas_item;
uniform vec2 way = vec2(0.0);
void fragment() {
    vec2 out_ = UV - vec2(0.5);
    float side = length(way) < 0.5 ? 0.75 : 0.12 + 0.95 * smoothstep(0.1, 0.95, dot(normalize(out_ + vec2(0.0001)), way));
    COLOR = vec4(0.86, 0.09, 0.07, clamp(COLOR.a * side * smoothstep(0.38, 0.8, length(out_)), 0.0, 0.6));
}";
    private static readonly StringName Way = "way";
    /// <summary>La dirección y el daño llegan por su lado, en cualquier orden.</summary>
    private const double Together = 0.25;

    private double _since = 99, _toldAt = 99;
    private float _angle, _strength;

    public HurtEdge()
    {
        (Color, Modulate, MouseFilter) = (Colors.White, Colors.Transparent, MouseFilterEnum.Ignore);
        Material = new ShaderMaterial { Shader = new Shader { Code = Code } };
    }

    /// <param name="share">Qué parte de la vida ha quitado.</param>
    public void Show(float share)
    {
        _strength = Mathf.Clamp(Mathf.Max(_strength * (1 - (float)_since), 0.45f + 1.1f * share), 0, 1);
        _since = 0;
        Point();
    }

    /// <summary>De dónde ha venido, en la pantalla.</summary>
    public void From(float angle)
    {
        (_angle, _toldAt) = (angle, 0);
        if (_since < Together) Point();
    }

    private void Point() => ((ShaderMaterial)Material).SetShaderParameter(Way, _toldAt < Together ? Vector2.FromAngle(_angle) : Vector2.Zero);

    public override void _Process(double delta)
    {
        _since += delta;
        _toldAt += delta;
        // Aguanta un instante y se va en medio segundo.
        float left = _strength * Mathf.Clamp(1 - ((float)_since - 0.08f) / 0.55f, 0, 1);
        if (Modulate.A != left) Modulate = new Color(1, 1, 1, left);
    }
}
