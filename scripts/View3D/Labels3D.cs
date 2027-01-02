using Godot;
using System.Collections.Generic;

/// <summary>
/// Lo que se escribe en pantalla sobre el mundo 3D: nombres, la vida de los compañeros, precios y de dónde
/// viene el disparo recibido. Los nombres no se pisan: manda el más cercano a la mirilla y los demás se
/// apartan hacia arriba. El de un compañero que estorba al apuntar se quita.
/// </summary>
public partial class Labels3D : Node2D
{
    private const float HeadHeight = 104, WoundSeconds = 1.2f;
    private const int TextSize = 18;
    /// <summary>A esta distancia de la mirilla, o de la línea de tiro, el nombre de un compañero estorba.</summary>
    private const float AimRoom = 95, LineRoom = 46;
    private const int MaxLifts = 4; // si ni así cabe, se queda sin nombre

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;
    private readonly List<(float Angle, double Born)> _wounds = new();
    private double _now;

    private class Tag
    {
        public Player Of;
        public Vector2 Head;
        public float Clarity, Near, Lift, Shown; // Lift y Shown se mueven poco a poco, para que nada salte
        public float Width;
        public string Name;
        public bool Mate;
    }
    private readonly Dictionary<Player, Tag> _tags = new();
    private readonly List<Tag> _order = new();
    private readonly List<Rect2> _taken = new();
    private readonly List<Player> _gone = new();
    private readonly Vector2[] _arc = new Vector2[25];
    private readonly Color[] _arcColors = new Color[25];
    private static float _scale = 1;
    /// <summary>Lo que crece la letra en esta ventana.</summary>
    public static float Growth => _scale;

    public override void _Ready()
    {
        ProcessPriority = 13;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Session.Netcode.Wounded += angle => _wounds.Add((angle, _now));
        GetTree().Root.SizeChanged += Measure;
        Measure();
    }

    public override void _ExitTree() => GetTree().Root.SizeChanged -= Measure;

    /// <summary>
    /// Cuánto crece la letra. La pantalla siempre mide 1920 de ancho para el juego: en una ventana pequeña, o en un
    /// Mac Retina, que junta dos píxeles en cada punto, la misma letra se queda en menos.
    /// </summary>
    private void Measure()
    {
        float points = GetTree().Root.Size.X / Mathf.Max(1, DisplayServer.ScreenGetScale());
        _scale = TextScale(points);
        foreach (Tag tag in _tags.Values) tag.Name = null;
    }

    public static float TextScale(float windowPoints) => Mathf.Clamp(1920 / Mathf.Max(1, windowPoints), 1, 1.4f);

    public override void _Process(double delta)
    {
        Visible = !View.Replay.On;
        _now += delta;
        _wounds.RemoveAll(w => _now - w.Born > WoundSeconds);
        if (!Visible || Session.Level == null) return;
        Arrange((float)delta);
        QueueRedraw();
    }

    // --- Quién lleva nombre y dónde ---

    private void Arrange(float delta)
    {
        Player me = Session.LocalPlayer;
        Vector2 aim = Crosshair.Fixed ?? View.Mouse;
        bool aiming = me is { IsAlive: true };
        Vector2 muzzle = aiming ? View.OnScreen(View.Actors.PlaceOf(me), Space3D.GunHeight) : aim;
        Font font = ThemeDB.FallbackFont;
        int size = Mathf.RoundToInt(TextSize * _scale);

        _gone.Clear();
        foreach (Player p in _tags.Keys) if (!IsInstanceValid(p) || !p.IsInsideTree()) _gone.Add(p);
        foreach (Player p in _gone) _tags.Remove(p);

        _order.Clear();
        foreach (Player p in View.Actors.People)
        {
            float clarity = p == me || !p.Visible || !p.IsAlive ? 0 : View.Actors.ClarityOf(p);
            if (!_tags.TryGetValue(p, out Tag tag))
            {
                if (clarity <= 0) continue;
                _tags[p] = tag = new Tag { Of = p };
            }
            tag.Clarity = clarity;
            if (clarity <= 0) { tag.Shown = tag.Lift = 0; continue; } // nada se queda en pantalla de quien ya no se ve
            if (tag.Name != p.DisplayName) (tag.Name, tag.Width) = (p.DisplayName, font.GetStringSize(p.DisplayName, HorizontalAlignment.Left, -1, size).X);
            tag.Mate = me != null && p.Team != 0 && me.IsMate(p);
            Vector2 place = View.Actors.PlaceOf(p), chest = View.OnScreen(place, Space3D.GunHeight);
            tag.Head = View.OnScreen(place, HeadHeight);
            tag.Near = chest.DistanceSquaredTo(aim);
            _order.Add(tag);
        }
        _order.Sort((a, b) => a.Near.CompareTo(b.Near));

        _taken.Clear();
        foreach (Tag tag in _order)
        {
            Rect2 box = BoxOf(tag, 0);
            Vector2 middle = box.GetCenter();
            bool inTheWay = tag.Mate && aiming && (middle.DistanceTo(aim) < AimRoom + tag.Width / 4
                || Geometry2D.GetClosestPointToSegment(middle, muzzle, aim).DistanceTo(middle) < LineRoom);
            float lift = 0;
            bool fits = false;
            for (int i = 0; i <= MaxLifts && !fits && !inTheWay; i++)
            {
                fits = true;
                foreach (Rect2 other in _taken)
                {
                    if (!BoxOf(tag, lift).Intersects(other)) continue;
                    fits = false;
                    lift = box.End.Y - other.Position.Y + 2; // justo encima del que estorba
                    break;
                }
            }
            if (fits) _taken.Add(BoxOf(tag, lift));
            if (tag.Shown < 0.05f) tag.Lift = lift;
            tag.Lift = Mathf.Lerp(tag.Lift, lift, 1 - Mathf.Exp(-16 * delta));
            tag.Shown = Mathf.MoveToward(tag.Shown, fits ? 1 : 0, delta * 7);
        }
    }

    private Rect2 BoxOf(Tag tag, float lift)
    {
        float tall = (TextSize + 4 + (tag.Mate ? 9 : 0)) * _scale, wide = Mathf.Max(tag.Width, tag.Mate ? 56 * _scale : 0) + 12;
        // Que no se salga por arriba ni por los lados: en el borde es donde más falta hace.
        float x = Mathf.Clamp(tag.Head.X, wide / 2 + 6, GetViewportRect().Size.X - wide / 2 - 6);
        return new Rect2(x - wide / 2, Mathf.Max(6, tag.Head.Y - tall) - lift, wide, tall);
    }

    // --- Dibujo ---

    public override void _Draw()
    {
        if (Session.Level == null) return;
        Player me = Session.LocalPlayer;
        int size = Mathf.RoundToInt(TextSize * _scale);
        BlindField blinds = Session.Netcode.Sight.Blind;
        float tick = Session.Netcode.ViewTick;
        // Del más lejano a la mirilla al más cercano, que queda encima.
        for (int i = _order.Count - 1; i >= 0; i--)
        {
            Tag tag = _order[i];
            float seen = tag.Clarity * tag.Shown;
            if (seen <= 0.01f) continue;
            Rect2 box = BoxOf(tag, tag.Lift);
            Color color = me == null || tag.Of.Team == 0 ? Ui.Text : tag.Mate ? Ui.Mate : Ui.Rival;
            Text(new Vector2(box.GetCenter().X, box.Position.Y + TextSize * _scale), tag.Name, size, new Color(color, seen));
            // Cegado: se marca a quien ya se ve, mientras lo está de verdad.
            if (blinds.IsBlind(tag.Of.PeerId, tick)) Blinded(new Vector2(box.GetCenter().X, box.Position.Y - 20 * _scale), tag.Clarity);
            if (!tag.Mate) continue;
            // La vida, solo la de los compañeros: la de un rival sería una ventaja.
            float full = 52 * _scale, health = Mathf.Clamp(tag.Of.Health / (float)tag.Of.FullHealth, 0, 1);
            var bar = new Rect2(box.GetCenter().X - full / 2, box.End.Y - 7 * _scale, full, 5 * _scale);
            DrawRect(bar.Grow(1.5f), new Color(0, 0, 0, 0.75f * seen));
            DrawRect(new Rect2(bar.Position, new Vector2(full * health, bar.Size.Y)), new Color(health > 0.6f ? Ui.Good : health > 0.34f ? Ui.Accent : Ui.Danger, seen));
        }
        bool dark = Session.Gadgets.Flashes.Blindness.Strength > 0; // cegado, ni lo escrito en el suelo de lejos
        bool Reads(Vector2 at) => View.Frame.HasPoint(at) && (!dark || BlindField.Reaches(Session.Fog.Eyes, at));
        foreach (var (at, height, text, color) in View.Props.Tags())
            if (Reads(at)) Text(View.OnScreen(at, height), text, size, color);
        foreach (var (at, height, text, color) in View.Objectives.Tags())
            if (Reads(at)) Text(View.OnScreen(at, height), text, Mathf.RoundToInt(24 * _scale), color);
        if (me is { IsAlive: true }) foreach (var (angle, born) in _wounds) DrawWound(View.Actors.PlaceOf(me), angle, (float)((_now - born) / WoundSeconds));
    }

    /// <summary>Un arco en el suelo alrededor de uno, más intenso en el centro: de ahí ha venido.</summary>
    private void DrawWound(Vector2 at, float angle, float t)
    {
        float open = 0.5f, far = 74 + 14 * (1 - Mathf.Min(1, t * 6)), fade = 1 - t * t;
        foreach (var (wide, color, strength) in new[] { (15f, Colors.Black, 0.45f), (9f, Ui.Danger, 1f), (3f, new Color("ffd2c8"), 0.85f) })
        {
            for (int i = 0; i < _arc.Length; i++)
            {
                float side = 2f * i / (_arc.Length - 1) - 1;
                _arc[i] = View.OnScreen(at + Vector2.FromAngle(angle + open * side) * far, Space3D.GunHeight * 0.5f);
                _arcColors[i] = new Color(color, strength * fade * (1 - side * side));
            }
            DrawPolylineColors(_arc, _arcColors, wide * _scale, true);
        }
        // Y una punta hacia quien disparó.
        Vector2 tip = View.OnScreen(at + Vector2.FromAngle(angle) * (far + 24), Space3D.GunHeight * 0.5f);
        Vector2 left = View.OnScreen(at + Vector2.FromAngle(angle - 0.11f) * (far + 7), Space3D.GunHeight * 0.5f), right = View.OnScreen(at + Vector2.FromAngle(angle + 0.11f) * (far + 7), Space3D.GunHeight * 0.5f);
        DrawColoredPolygon(new[] { tip, left, right }, new Color(Ui.Danger, fade));
    }

    /// <summary>Un ojo tachado.</summary>
    private void Blinded(Vector2 at, float clarity)
    {
        float s = _scale;
        Color eye = new(Colors.White, clarity), back = new(0.05f, 0.06f, 0.09f, 0.85f * clarity);
        DrawCircle(at, 18 * s, back, true, -1, true);
        DrawArc(at, 18 * s, 0, Mathf.Tau, 32, new Color(Ui.Accent, clarity), 2.5f * s, true);
        DrawArc(at + new Vector2(0, 8) * s, 14 * s, Mathf.Pi * 1.2f, Mathf.Pi * 1.8f, 14, eye, 2.8f * s, true);
        DrawArc(at - new Vector2(0, 8) * s, 14 * s, Mathf.Pi * 0.2f, Mathf.Pi * 0.8f, 14, eye, 2.8f * s, true);
        DrawCircle(at, 3.6f * s, eye, true, -1, true);
        DrawLine(at + new Vector2(-10, 10) * s, at + new Vector2(10, -10) * s, back, 7 * s, true);
        DrawLine(at + new Vector2(-10, 10) * s, at + new Vector2(10, -10) * s, new Color(Ui.Danger, clarity), 3.6f * s, true);
    }

    private void Text(Vector2 at, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        at += new Vector2(-150, 0);
        DrawStringOutline(font, at, text, HorizontalAlignment.Center, 300, size, 6, new Color(0, 0, 0, 0.8f * color.A));
        DrawString(font, at, text, HorizontalAlignment.Center, 300, size, color);
    }
}
