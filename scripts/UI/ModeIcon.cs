using Godot;

/// <summary>Un dibujo sencillo para reconocer cada modo de un vistazo.</summary>
public partial class ModeIcon : Control
{
    private readonly string _mode;

    public ModeIcon() : this(GameMode.Deathmatch) { }
    public ModeIcon(string mode)
    {
        _mode = mode;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(44, 44);
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        // Dibujado sobre 44 x 44.
        DrawSetTransform(Size / 2 - new Vector2(22, 22));
        Color main = Ui.Text, mark = Ui.Accent;
        switch (_mode)
        {
            case GameMode.Teams:
                Person(new Vector2(14, 22), Ui.Mate);
                Person(new Vector2(31, 22), Ui.Rival);
                break;
            case GameMode.CaptureFlag:
                DrawRect(new Rect2(10, 4, 4, 38), main);
                DrawColoredPolygon(new Vector2[] { new(14, 5), new(38, 13), new(14, 23) }, mark);
                break;
            case GameMode.Domination:
                DrawArc(new Vector2(22, 22), 18, 0, Mathf.Tau, 32, main, 3, true);
                DrawArc(new Vector2(22, 22), 18, -Mathf.Pi / 2, Mathf.Pi * 0.8f, 24, mark, 5, true);
                DrawCircle(new Vector2(22, 22), 7, mark);
                break;
            case GameMode.KillConfirmed:
                DrawArc(new Vector2(22, 11), 8, 0, Mathf.Tau, 24, main, 3, true);
                DrawRect(new Rect2(11, 17, 22, 24), mark);
                foreach (int y in new[] { 23, 29, 35 }) DrawRect(new Rect2(15, y, 14, 2), Ui.Background);
                break;
            case GameMode.LastStanding:
                foreach (int inset in new[] { 3, 10 }) DrawRect(new Rect2(inset, inset, 44 - inset * 2, 44 - inset * 2), inset == 3 ? new Color(main, 0.4f) : main, false, 3);
                DrawCircle(new Vector2(22, 22), 5, mark);
                break;
            case GameMode.Zombies:
                DrawRect(new Rect2(7, 5, 30, 26), Ui.Good);
                DrawRect(new Rect2(13, 31, 18, 8), Ui.Good);
                DrawRect(new Rect2(12, 14, 7, 8), Ui.Background);
                DrawRect(new Rect2(25, 14, 7, 8), Ui.Danger);
                foreach (int x in new[] { 18, 24 }) DrawRect(new Rect2(x, 31, 2, 8), Ui.Background);
                break;
            default:
                DrawArc(new Vector2(22, 22), 14, 0, Mathf.Tau, 32, main, 3, true);
                foreach (Vector2 d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }) DrawLine(new Vector2(22, 22) + d * 8, new Vector2(22, 22) + d * 21, mark, 4);
                break;
        }
    }

    private void Person(Vector2 at, Color color)
    {
        DrawCircle(at + new Vector2(0, -9), 6, color);
        DrawRect(new Rect2(at + new Vector2(-7, -1), new Vector2(14, 16)), color);
    }
}
