using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Oscurece lo que el jugador local no ve. El suelo se sigue reconociendo; las paredes se
/// dibujan por encima. Ocultar a los rivales no es cosa suya: el servidor no los envía.
/// </summary>
public partial class FogOverlay : Node2D
{
    public const int Layer = 10;
    private static readonly Color Darkness = new(0.05f, 0.06f, 0.1f, 0.72f);
    private const float Far = 6000;

    public VisibilityMap Map { get; set; }
    public Func<Player> LocalPlayer { get; set; } = () => null;

    public override void _Ready()
    {
        ZIndex = Layer;
        ProcessPhysicsPriority = 101; // después de NetcodeSystem, que mueve al personaje
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    // Godot dibuja al personaje entre dos ticks; la niebla debe salir de ese mismo punto.
    private Vector2 _previous, _current;

    public override void _PhysicsProcess(double delta)
    {
        if (LocalPlayer() is not { } me) return;
        bool jumped = me.Position.DistanceTo(_current) > 100;
        _previous = jumped ? me.Position : _current;
        _current = me.Position;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (Map is not { HasWalls: true } || LocalPlayer() == null) return;

        Vector2 origin = _previous.Lerp(_current, (float)Engine.GetPhysicsInterpolationFraction());
        List<Vector2> edge = Map.Polygon(origin);
        int n = edge.Count;

        // Cada par de puntos seguidos del contorno proyecta su sombra hacia fuera. Los
        // sectores no se pisan, así que la oscuridad es uniforme.
        var points = new Vector2[n * 2];
        var colors = new Color[n * 2];
        var indices = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            points[i * 2] = edge[i];
            points[i * 2 + 1] = origin + (edge[i] - origin).Normalized() * Far * 1.5f;
            colors[i * 2] = colors[i * 2 + 1] = Darkness;
            int a = i * 2, b = (i + 1) % n * 2, k = i * 6;
            (indices[k], indices[k + 1], indices[k + 2]) = (a, a + 1, b);
            (indices[k + 3], indices[k + 4], indices[k + 5]) = (b, a + 1, b + 1);
        }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), indices, points, colors);
    }
}
