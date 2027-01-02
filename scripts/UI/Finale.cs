using Godot;

/// <summary>
/// El cierre de la partida: la palabra en grande, con qué se ha decidido, y enseguida los resultados. La partida ya
/// está parada, así que aquí no se tapa a nadie.
/// </summary>
public partial class Finale : Control
{
    private const double Seconds = 2.3, FadeSeconds = 0.25;
    /// <summary>Si no llegara a decirse nada, los resultados no esperan más.</summary>
    private const double Longest = 3.3;

    private string _word = "", _detail = "";
    private Side _side;
    private double _age = 99, _waited = 99;

    /// <summary>Mientras dura, los resultados esperan.</summary>
    public bool Busy => _waited < Longest && _age < Seconds;
    public string Word => _word;

    public Finale() => (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);

    /// <summary>La partida ha acabado: queda por saber cómo.</summary>
    public void Wait() => (_waited, _age, _word, Visible) = (0, 0, "", true);

    public void Play(string word, string detail, Side side) => (_word, _detail, _side, _age) = (word, detail, side, 0);

    public void Stop() => (_waited, _age, Visible) = (99, 99, false);

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _waited += delta;
        if (_word != "") _age += delta;
        Visible = Busy;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_word == "") return;
        float age = (float)_age, alpha = Popping.Fade(Seconds - _age, (float)FadeSeconds), open = 1 - Mathf.Pow(1 - Mathf.Min(1, age / 0.22f), 3);
        var center = new Vector2(Size.X / 2, Size.Y * 0.36f);
        Color main = _side switch { Side.Ours => Look.Phosphor, Side.Theirs => Ui.Rival, _ => Look.Cream }, line = _side switch { Side.Ours => Look.Phosphor, Side.Theirs => Look.Red, _ => Look.Sand };
        float half = _detail == "" ? 92 : 124, wide = Size.X / 2 * open;
        // La banda se abre desde el centro.
        DrawRect(new Rect2(center.X - wide, center.Y - half, wide * 2, half * 2), new Color(Look.Deep, 0.9f * alpha));
        foreach (float y in new[] { -half, half - 6 }) DrawRect(new Rect2(center.X - wide, center.Y + y, wide * 2, 6), new Color(line, alpha));
        float size = Popping.Scale(age, 1.1f);
        Write(Look.Bold, _word, center + new Vector2(0, _detail == "" ? 0 : -24), 150, size, new Color(main, alpha * Mathf.Min(1, age / 0.06f)));
        if (_detail != "") Write(Look.Body, _detail, center + new Vector2(0, 78), 44, 1, new Color(Look.Cream, alpha * Mathf.Clamp((age - 0.3f) / 0.15f, 0, 1)));
        if (_side == Side.Ours) Burst(center, age, alpha);
    }

    private void Write(Font font, string text, Vector2 at, int letters, float scale, Color color)
    {
        Vector2 size = font.GetStringSize(text, fontSize: letters);
        DrawSetTransform(at, 0, Vector2.One * scale);
        DrawString(font, new Vector2(-size.X / 2, font.GetAscent(letters) / 2 - font.GetDescent(letters) / 2), text, fontSize: letters, modulate: color);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Papelitos que salen de la palabra y caen. Con la misma semilla cada frame: cada uno sigue su camino.</summary>
    private void Burst(Vector2 center, float age, float alpha)
    {
        float t = age - 0.08f;
        if (t <= 0) return;
        var random = new System.Random(7);
        for (int i = 0; i < 130; i++)
        {
            float a = random.NextSingle() * Mathf.Tau, fast = 250 + 1100 * random.NextSingle(), drag = (1 - Mathf.Exp(-2.6f * t)) / 2.6f;
            Vector2 at = center + new Vector2(Mathf.Cos(a) * 1.5f, Mathf.Sin(a) * 0.75f - 0.35f) * fast * drag + Vector2.Down * 150 * t * t;
            Color color = (i % 4) switch { 0 => Look.Phosphor, 1 => Look.Cream, 2 => Ui.Mate, _ => Look.Green };
            DrawSetTransform(at, a + t * (i % 2 == 0 ? 5 : -7), new Vector2(1, 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 6 + i))));
            DrawRect(new Rect2(-9, -6, 18, 12), new Color(color, alpha * Mathf.Clamp(2.4f - t, 0, 1)));
        }
        DrawSetTransform(Vector2.Zero);
    }
}
