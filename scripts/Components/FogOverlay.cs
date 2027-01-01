using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Oscurece lo que el jugador local no ve: lo que tapan las paredes y lo que le queda a la
/// espalda. El suelo se sigue reconociendo; las paredes se dibujan por encima. A los rivales
/// que no se ven el servidor ni los envía; ClarityAt solo los desvanece en el borde de la mirada.
/// </summary>
public partial class FogOverlay : Node2D
{
    public const int Layer = 10;
    public static readonly Color Darkness = new(0.05f, 0.06f, 0.1f, 0.72f);
    private const float Far = 6000;

    // La opacidad de cada vértice dice si una pared lo tapa. La mirada es la misma cuenta que Gaze.Clarity.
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
varying vec2 place;
void vertex() { place = VERTEX; }
void fragment() {
    vec2 offset = place - eyes;
    float far = length(offset);
    float angle = acos(clamp(dot(offset / max(far, 0.001), forward), -1.0, 1.0));
    float unseen = smoothstep(half_angle - side, half_angle, angle) * smoothstep(near * near_share, near, far);
    if (range > 0.0) unseen = max(unseen, smoothstep(range * range_share, range, far));
    COLOR = vec4(darkness.rgb, darkness.a * max(COLOR.a, unseen));
}";

    public VisibilityMap Map { get; set; }
    public Func<Player> Viewed { get; set; } = () => null;

    /// <summary>Hasta dónde se ve, o 0 sin límite.</summary>
    public Func<float> SightRange { get; set; } = () => 0;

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

    /// <summary>Con qué claridad se ve ese punto según hacia dónde se mira, sin contar paredes.</summary>
    public float ClarityAt(Vector2 position) => Active ? Gaze.Clarity(Eyes, _facing, position, SightRange()) : 1;

    public override void _Ready()
    {
        ZIndex = Layer;
        Material = _gaze;
        ProcessPriority = -1; // los demás dibujan según lo que se calcula aquí
        ProcessPhysicsPriority = 101; // después de NetcodeSystem, que mueve al personaje
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _gaze.SetShaderParameter("darkness", Darkness);
        _gaze.SetShaderParameter("side", Mathf.DegToRad(Gaze.SideDegrees));
        _gaze.SetShaderParameter("near_share", Gaze.NearShare);
        _gaze.SetShaderParameter("range_share", Gaze.RangeShare);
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

    public override void _Draw()
    {
        if (!Active) return;

        float degrees = GameSettings.Current.VisionDegrees;
        _gaze.SetShaderParameter("eyes", Eyes);
        _gaze.SetShaderParameter("forward", Vector2.FromAngle(_facing));
        _gaze.SetShaderParameter("half_angle", degrees >= 360 ? 100 : Mathf.DegToRad(degrees / 2));
        _gaze.SetShaderParameter("range", SightRange());
        _gaze.SetShaderParameter("near", GameSettings.Current.VisionNear);

        List<Vector2> edge = Map.Polygon(Eyes);
        int n = edge.Count;

        // Cada par de puntos seguidos del contorno proyecta su sombra hacia fuera y, hacia dentro,
        // cierra un triángulo con los ojos. Nada se pisa, así que la oscuridad es uniforme.
        var points = new Vector2[n * 3 + 1];
        var colors = new Color[n * 3 + 1];
        var indices = new int[n * 9];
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
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), indices, points, colors);
    }
}
