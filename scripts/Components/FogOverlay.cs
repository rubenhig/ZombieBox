using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Oscurece lo que el jugador local no ve: lo que tapan las paredes o el humo y lo que le queda a la
/// espalda. El suelo se sigue reconociendo; las paredes se dibujan por encima. A los rivales
/// que no se ven el servidor ni los envía; en el borde de la mirada se desvanecen (ver Sight.Clarity).
/// </summary>
public partial class FogOverlay : Node2D
{
    public const int Layer = 10;
    public static readonly Color Darkness = new(0.05f, 0.06f, 0.1f, 0.72f);
    private const float Far = 6000;

    /// <summary>Nubes que se tienen en cuenta a la vez, las más cercanas. En una partida no hay más.</summary>
    private const int MaxSmokes = 16;

    // La opacidad de cada vértice dice si una pared lo tapa. La mirada es la misma cuenta que Gaze.Clarity, y el
    // humo, la de SmokeField: lo que hay detrás queda en sombra y, desde dentro, no se ve más allá de lo cercano.
    private const string GazeShader = @"shader_type canvas_item;
uniform vec4 darkness;
uniform vec2 eyes;
uniform vec2 forward;
uniform float half_angle;
uniform float side;
uniform float near;
uniform float near_share;
uniform float range;
uniform float range_share;
uniform vec3 smokes[16]; // centro y radio
uniform int smoke_count;
uniform float smoke_near;
uniform float time;
uniform float blind; // de 0 a 1
varying vec2 place;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}
void vertex() { place = VERTEX; }
void fragment() {
    vec2 offset = place - eyes;
    float far = length(offset);
    float angle = acos(clamp(dot(offset / max(far, 0.001), forward), -1.0, 1.0));
    float unseen = smoothstep(half_angle - side, half_angle, angle) * smoothstep(near * near_share, near, far);
    if (range > 0.0) unseen = max(unseen, smoothstep(range * range_share, range, far));
    unseen = max(unseen, COLOR.a);
    float behind = 0.0, inside = 0.0;
    for (int i = 0; i < smoke_count; i++) {
        vec2 center = smokes[i].xy - eyes;
        float r = smokes[i].z;
        // Dentro de una nube no hay sombra suya: se ve la nube. Lo que se suaviza va por fuera: todo lo que esconde, se ve tapado.
        float within = smoothstep(r, r + 3.0, length(center));
        inside = max(inside, 1.0 - within);
        vec2 closest = offset * clamp(dot(center, offset) / max(far * far, 0.001), 0.0, 1.0);
        float cut = 1.0 - smoothstep(r, r + 3.0, distance(closest, center));
        behind = max(behind, cut * (distance(place, smokes[i].xy) < r ? 1.0 - within : 1.0));
    }
    behind *= smoothstep(smoke_near * 0.85, smoke_near, far);
    vec4 fog = vec4(darkness.rgb, darkness.a * max(unseen, behind));
    if (inside > 0.0) {
        float puffs = noise(place / 46.0 + time * 0.12) * 0.6 + noise(place / 19.0 - time * 0.2) * 0.4;
        vec4 grey = vec4(mix(vec3(0.44, 0.47, 0.51), vec3(0.68, 0.71, 0.74), puffs), 0.985);
        fog = mix(fog, grey, inside * behind);
    }
    // Cegado: todo casi negro menos lo que se tiene al lado. Nunca blanco.
    COLOR = mix(fog, vec4(0.015, 0.015, 0.03, 0.97), blind * smoothstep(near * 0.8, near, far));
}";

    public VisibilityMap Map { get; set; }
    /// <summary>Las nubes que hay ahora: centro y radio.</summary>
    public Func<IEnumerable<Vector3>> Smokes { get; set; } = Array.Empty<Vector3>;
    public Func<Player> Viewed { get; set; } = () => null;

    /// <summary>Hasta dónde se ve, o 0 sin límite.</summary>
    public Func<float> SightRange { get; set; } = () => 0;

    /// <summary>De 0 a 1, lo cegado que está quien mira.</summary>
    public Func<float> Blindness { get; set; } = () => 0;

    // Godot dibuja al personaje entre dos ticks; la niebla debe salir de ese mismo punto.
    private Vector2 _previous, _current;
    /// <summary>Dónde se dibuja en este frame a quien mira.</summary>
    public Vector2 Eyes { get; private set; }
    private float _previousFacing, _currentFacing, _facing;
    private readonly ShaderMaterial _gaze = new() { Shader = new Shader { Code = GazeShader } };

    /// <summary>Si se da, se mira desde ahí y no desde un jugador: la repetición.</summary>
    public (Vector2 Eyes, float Facing)? Held { get; set; }

    private bool Active => Map is { HasWalls: true } && (Held != null || Viewed() != null);

    /// <summary>Hacia dónde se dibuja mirando.</summary>
    public float Facing => _facing;

    public override void _Ready()
    {
        ZIndex = Layer;
        Material = _gaze;
        _item = GetCanvasItem();
        ProcessPriority = -1; // los demás dibujan según lo que se calcula aquí
        ProcessPhysicsPriority = 101; // después de NetcodeSystem, que mueve al personaje
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _gaze.SetShaderParameter("darkness", Darkness);
        _gaze.SetShaderParameter("side", Mathf.DegToRad(Gaze.SideDegrees));
        _gaze.SetShaderParameter("near_share", Gaze.NearShare);
        _gaze.SetShaderParameter("range_share", Gaze.RangeShare);
        _gaze.SetShaderParameter("smoke_near", SmokeField.Near);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Viewed() is not { } me) return;
        bool jumped = me.Position.DistanceTo(_current) > 100;
        (_previous, _previousFacing) = jumped ? (me.Position, me.Rotation) : (_current, _currentFacing);
        (_current, _currentFacing) = (me.Position, me.Rotation);
    }

    public override void _Process(double delta)
    {
        float t = (float)Engine.GetPhysicsInterpolationFraction();
        Eyes = _previous.Lerp(_current, t);
        _facing = Mathf.LerpAngle(_previousFacing, _currentFacing, t);
        if (Held is { } held) (Eyes, _facing) = held;
        QueueRedraw();
    }

    // Los mismos de un frame a otro, para no dar trabajo al recolector.
    private readonly List<Vector2> _edge = new();
    private Rid _item;
    private Vector2[] _points = Array.Empty<Vector2>();
    private Color[] _colors;
    private int[] _indices;

    public override void _Draw()
    {
        if (!Active) return;

        float degrees = GameSettings.Current.VisionDegrees;
        _gaze.SetShaderParameter("eyes", Eyes);
        _gaze.SetShaderParameter("forward", Vector2.FromAngle(_facing));
        _gaze.SetShaderParameter("half_angle", degrees >= 360 ? 100 : Mathf.DegToRad(degrees / 2));
        _gaze.SetShaderParameter("range", SightRange());
        _gaze.SetShaderParameter("near", GameSettings.Current.VisionNear);
        Vector3[] smokes = Smokes().OrderBy(s => Eyes.DistanceSquaredTo(new Vector2(s.X, s.Y))).Take(MaxSmokes).ToArray();
        _gaze.SetShaderParameter("smoke_count", smokes.Length);
        if (smokes.Length > 0) _gaze.SetShaderParameter("smokes", smokes);
        _gaze.SetShaderParameter("blind", Blindness());
        _gaze.SetShaderParameter("time", Time.GetTicksMsec() / 1000f);

        List<Vector2> edge = Map.Polygon(Eyes, _edge);
        int n = edge.Count;

        // Cada par de puntos seguidos del contorno proyecta su sombra hacia fuera y, hacia dentro,
        // cierra un triángulo con los ojos. Nada se pisa, así que la oscuridad es uniforme.
        if (_points.Length != n * 3 + 1) (_points, _colors, _indices) = (new Vector2[n * 3 + 1], new Color[n * 3 + 1], new int[n * 9]);
        var (points, colors, indices) = (_points, _colors, _indices);
        points[n * 3] = Eyes;
        colors[n * 3] = Colors.Transparent;
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            points[i] = points[n + i] = edge[i];
            points[n * 2 + i] = Eyes + (edge[i] - Eyes).Normalized() * Far * 1.5f;
            colors[i] = Colors.Transparent;
            colors[n + i] = colors[n * 2 + i] = Colors.White;
            int k = i * 9, a = n + i, b = n + next, farA = n * 2 + i, farB = n * 2 + next;
            (indices[k], indices[k + 1], indices[k + 2]) = (a, farA, b);
            (indices[k + 3], indices[k + 4], indices[k + 5]) = (b, farA, farB);
            (indices[k + 6], indices[k + 7], indices[k + 8]) = (n * 3, i, next);
        }
        RenderingServer.CanvasItemAddTriangleArray(_item, indices, points, colors);
    }
}
