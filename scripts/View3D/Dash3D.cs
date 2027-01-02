using Godot;
using System.Collections.Generic;

/// <summary>La estela de un impulso: un trazo en el suelo por donde ha pasado, y polvo. Cada trozo se ve si se ve su sitio.</summary>
public partial class Dash3D : Node3D
{
    private const float Seconds = 0.4f, Wide = 50, Overlap = 60, MinClarity = 0.1f;
    private const int Most = 256;
    private static readonly Color Pale = new("ffe9c2");

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private record struct Piece(Vector2 From, Vector2 To, float Age);
    private readonly List<Piece> _pieces = new();
    private readonly Dictionary<Player, Vector2> _last = new();
    private Batch3D _streaks;

    public override void _Ready()
    {
        ProcessPriority = 12; // con todos ya en su sitio
        ShaderMaterial glow = View.Material("glow");
        glow.SetShaderParameter("shape", 0);
        AddChild(_streaks = new Batch3D(new PlaneMesh { Size = Vector2.One }, glow, Most));
        Session.Dashes.Started += p => { if (Clarity(p.Position) > MinClarity) View.Effects.Kick(p.Position, p.Velocity.Angle(), 9); };
        Session.GameState.RoundStarted += _pieces.Clear;
    }

    private float Clarity(Vector2 at) => Session.Effects.Clarity(at) * View.InFrame(at);

    public override void _Process(double delta)
    {
        foreach (Player p in Session.Dashes.Now)
        {
            Vector2 at = View.Actors.PlaceOf(p);
            if (_last.TryGetValue(p, out Vector2 before) && before.DistanceTo(at) is > 3 and < 100 && _pieces.Count < Most && View.Actors.ClarityOf(p) > MinClarity) _pieces.Add(new Piece(before, at, 0));
            else if (_last.ContainsKey(p) && before.DistanceTo(at) <= 3) continue; // aún no se ha movido lo bastante
            _last[p] = at;
        }
        if (Session.Dashes.Now.Count == 0) _last.Clear();

        _streaks.Begin();
        for (int i = _pieces.Count - 1; i >= 0; i--)
        {
            Piece piece = _pieces[i];
            piece.Age += (float)delta;
            if (piece.Age >= Seconds) { _pieces.RemoveAt(i); continue; }
            _pieces[i] = piece;
            Vector2 middle = (piece.From + piece.To) / 2, way = piece.To - piece.From;
            float clarity = Clarity(middle), left = 1 - piece.Age / Seconds;
            if (clarity <= MinClarity) continue;
            // Cada trozo se alarga hacia atrás y se pisa con los anteriores, para que no se noten las juntas.
            Vector2 back = middle - way.Normalized() * Overlap / 2;
            _streaks.Add(Space3D.Flat(way.Angle(), new Vector3(way.Length() + Overlap, 1, Wide * (0.4f + 0.6f * left))), Space3D.At(back, 4), new Color(Pale, 0.45f * left * clarity * clarity));
        }
        _streaks.End();
    }
}
