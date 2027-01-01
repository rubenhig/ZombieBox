using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Dos equipos y algo por lo que pelear que no son las bajas. Lo que hay en el mapa se lleva en
/// GameStateManager; aquí, lo que comparten todos: las bases, los puntos y cómo se dibuja.
/// </summary>
public abstract class ObjectiveMode : TeamDeathmatchMode
{
    protected const int TicksPerSecond = 60;
    /// <summary>A qué distancia se coge algo del suelo.</summary>
    public const float Touch = 46;

    protected GameStateManager State => Session.GameState;
    protected IEnumerable<Player> Alive => Session.Players.Where(p => p.IsAlive);

    // Las bajas cuentan para cada uno, pero no para el equipo.
    protected override int PointsPerKill => 0;

    protected void Score(int team, int points = 1)
    {
        Vector2I scores = State.TeamScores;
        scores[team - 1] = Mathf.Min(scores[team - 1] + points, ScoreLimit);
        State.TeamScores = scores;
    }

    /// <summary>La base de un equipo: los dos puntos de aparición más separados.</summary>
    public Vector2 Base(int team) => Bases(Session.Level.PlayerSpawns)[team - 1];

    public static Vector2[] Bases(IReadOnlyList<Vector2> spawns) => (
        from a in spawns
        from b in spawns
        orderby a.DistanceSquaredTo(b) descending, a.X, a.Y
        select new[] { a, b }).First();

    public override void Dress(Level level) => level.AddChild(new ObjectiveView { Name = "Objective", Mode = this });
    /// <summary>Dibuja lo que haya en el mapa, por encima de la niebla.</summary>
    public abstract void Draw(ObjectiveView view);
}

/// <summary>Lo que se ve de un ObjectiveMode, y con qué colores según de quién sea.</summary>
public partial class ObjectiveView : Node2D
{
    public ObjectiveMode Mode { get; set; }
    public SessionSystem Session { get; private set; }

    public override void _Ready()
    {
        Session = GetNode<SessionSystem>("/root/Master/GameSession");
        ZIndex = FogOverlay.Layer + 2;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta) { if (View3D.Current == null) QueueRedraw(); } // en 3D no se ve

    public override void _Draw()
    {
        if (Session.GameState.CurrentState is GameState.Playing or GameState.GameOver) Mode.Draw(this);
    }

    public Color ColorOf(int team) => team == 0 ? Colors.White : Session.LocalPlayer?.Team == team ? Ui.Mate : Ui.Rival;

    public void Flag(Vector2 at, Color color)
    {
        DrawLine(at + new Vector2(0, 18), at + new Vector2(0, -34), new Color("20262e"), 7);
        DrawLine(at + new Vector2(0, 16), at + new Vector2(0, -32), Colors.White, 3);
        float wave = Mathf.Sin(Time.GetTicksMsec() / 180f) * 4;
        Vector2[] cloth = { at + new Vector2(1, -33), at + new Vector2(34, -26 + wave), at + new Vector2(1, -8) };
        DrawColoredPolygon(cloth, color);
        DrawPolyline(cloth, new Color("20262e"), 3);
    }

    public void Text(Vector2 at, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 half = font.GetStringSize(text, HorizontalAlignment.Left, -1, size) / 2;
        at += new Vector2(-half.X, half.Y / 2);
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 8, new Color(0, 0, 0, 0.85f));
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
