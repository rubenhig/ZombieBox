using Godot;

/// <summary>
/// Junto a la mirilla, que se ha dado a alguien. Cada cosa tiene su forma, para distinguirla sin el color: una bala,
/// un aspa blanca; eliminarlo, un aspa roja dentro de un aro; una explosión, un estallido de rayos alrededor; y
/// cegar, un ojo tachado con a cuántos, sin decir quién ni dónde. Pueden salir varias a la vez sin taparse.
/// </summary>
public partial class HitMarks : Control
{
    /// <summary>Lo que dura cada una en segundos. Entera casi todo el rato, y se apaga al final.</summary>
    private static readonly float[] Lasts = { 0.28f, 0.6f, 1.6f, 0.5f };
    private const float FadeShare = 0.35f, Opening = 0.07f;
    private static readonly Color Edge = new(0, 0, 0, 0.75f), Blinded = new("bfe3ff"), Blasted = new("ff9f43");

    private readonly float[] _age = { 9, 9, 9, 9 };
    private int _blinded;

    public void Show(HitKind kind, int count)
    {
        _age[(int)kind] = 0;
        if (kind == HitKind.Blind) _blinded = count;
    }

    /// <summary>Si se está viendo. Para las pruebas.</summary>
    public bool IsShowing(HitKind kind) => _age[(int)kind] < Lasts[(int)kind];

    public void Clear() => System.Array.Fill(_age, 9);

    public override void _Process(double delta)
    {
        bool showing = false;
        for (int i = 0; i < _age.Length; i++)
        {
            showing |= _age[i] < Lasts[i];
            _age[i] += (float)delta;
        }
        if (showing) QueueRedraw(); // una vez de más al acabar, que la borra
    }

    public override void _Draw()
    {
        Vector2 center = Crosshair.Center(this);
        // Que quepa también con la mirilla pegada a un borde.
        center = center.Clamp(Vector2.One * 60, Size - Vector2.One * 60);
        if (Shown(HitKind.Blast, out float alpha, out float open)) Burst(center, alpha, open);
        bool kill = Shown(HitKind.Kill, out alpha, out open);
        if (kill)
        {
            Cross(center, 10 + 10 * open, 22, 6.5f, Ui.Danger, alpha);
            Ring(center, 41 + 14 * open, 4.5f, Ui.Danger, alpha);
        }
        else if (Shown(HitKind.Bullet, out alpha, out open)) Cross(center, 9 + 7 * open, 15, 5, Colors.White, alpha);
        if (Shown(HitKind.Blind, out alpha, out open)) Eye(center + new Vector2(0, center.Y > 190 ? -104 : 104), alpha, 1 + 0.35f * open);
    }

    /// <param name="open">De 1 a 0: entra abierta y se cierra enseguida.</param>
    private bool Shown(HitKind kind, out float alpha, out float open)
    {
        float age = _age[(int)kind], lasts = Lasts[(int)kind];
        alpha = Mathf.Clamp((lasts - age) / (lasts * FadeShare), 0, 1);
        open = Mathf.Pow(1 - Mathf.Clamp(age / Opening, 0, 1), 2);
        return age < lasts;
    }

    /// <summary>Con el canto oscuro, para que se lea también sobre el suelo claro.</summary>
    private void Stroke(Vector2 from, Vector2 to, float width, Color color, float alpha)
    {
        Vector2 end = (to - from).Normalized() * 2;
        DrawLine(from - end, to + end, new Color(Edge, Edge.A * alpha), width + 4, true);
        DrawLine(from, to, new Color(color, alpha), width, true);
    }

    private void Cross(Vector2 center, float gap, float length, float width, Color color, float alpha)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 way = Vector2.FromAngle(Mathf.Pi / 4 + i * Mathf.Pi / 2);
            Stroke(center + way * gap, center + way * (gap + length), width, color, alpha);
        }
    }

    private void Ring(Vector2 center, float radius, float width, Color color, float alpha)
    {
        DrawArc(center, radius, 0, Mathf.Tau, 48, new Color(Edge, Edge.A * alpha), width + 4, true);
        DrawArc(center, radius, 0, Mathf.Tau, 48, new Color(color, alpha), width, true);
    }

    /// <summary>Doce rayos, uno largo y dos cortos, por fuera de lo que ocupan las aspas.</summary>
    private void Burst(Vector2 center, float alpha, float open)
    {
        for (int i = 0; i < 12; i++)
        {
            Vector2 way = Vector2.FromAngle(i * Mathf.Tau / 12);
            float from = 52 - 14 * open;
            Stroke(center + way * from, center + way * (from + (i % 3 == 0 ? 22 : 11)), i % 3 == 0 ? 6 : 4, Blasted, alpha);
        }
    }

    private void Eye(Vector2 center, float alpha, float size)
    {
        foreach (var (color, width) in new[] { (new Color(Edge, Edge.A * alpha), 8f), (new Color(Blinded, alpha), 4f) })
        {
            // Dos arcos que se juntan en los extremos.
            foreach (int side in new[] { -1, 1 }) DrawArc(center + new Vector2(0, side * 17) * size, 31 * size, (side > 0 ? Mathf.Pi * 1.5f : Mathf.Pi * 0.5f) - 0.99f, (side > 0 ? Mathf.Pi * 1.5f : Mathf.Pi * 0.5f) + 0.99f, 20, color, width, true);
            DrawCircle(center, (width > 4 ? 9 : 6.5f) * size, color, antialiased: true);
        }
        Stroke(center + new Vector2(-21, 17) * size, center + new Vector2(21, -17) * size, 4.5f, Ui.Danger, alpha);
        string text = _blinded == 1 ? "1 cegado" : $"{_blinded} cegados";
        const int letters = 26;
        var at = new Vector2(center.X - Ui.Heavy.GetStringSize(text, fontSize: letters).X / 2, center.Y + 50);
        DrawStringOutline(Ui.Heavy, at, text, fontSize: letters, size: 8, modulate: new Color(Edge, alpha));
        DrawString(Ui.Heavy, at, text, fontSize: letters, modulate: new Color(Blinded, alpha));
    }
}
