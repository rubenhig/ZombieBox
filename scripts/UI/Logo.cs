using Godot;
using System.Collections.Generic;

/// <summary>El nombre del juego, hecho de bloques como sus mapas. La primera O es un ojo de zombie.</summary>
public partial class Logo : Control
{
    private static readonly Dictionary<char, string[]> Letters = new()
    {
        ['Z'] = new[] { "#####", "...##", "..##.", "##...", "#####" },
        ['O'] = new[] { "#####", "#...#", "#...#", "#...#", "#####" },
        ['M'] = new[] { "##.##", "#####", "#.#.#", "#...#", "#...#" },
        ['B'] = new[] { "####.", "#..##", "####.", "#..##", "#####" },
        ['I'] = new[] { "##", "##", "##", "##", "##" },
        ['E'] = new[] { "#####", "##...", "####.", "##...", "#####" },
        ['X'] = new[] { "##.##", ".###.", "..#..", ".###.", "##.##" },
    };

    private readonly float _block;
    private double _time;

    public Logo() : this(12) { }
    public Logo(float block)
    {
        _block = block;
        MouseFilter = MouseFilterEnum.Ignore;
        float width = 0;
        foreach (char c in "ZOMBIEBOX") width += Letters[c][0].Length + 1;
        CustomMinimumSize = new Vector2((width - 1) * block, 5 * block);
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Process(double delta)
    {
        // Parpadea de vez en cuando: solo entonces hay algo que volver a dibujar.
        _time += delta;
        bool closed = _time % 5 < 0.12;
        if (closed != _closed) QueueRedraw();
        _closed = closed;
    }
    private bool _closed;

    public override void _Draw()
    {
        float x = 0;
        for (int i = 0; i < 9; i++)
        {
            string[] rows = Letters["ZOMBIEBOX"[i]];
            // Primero el resplandor y luego las letras, como en una pantalla vieja.
            foreach (bool glow in new[] { true, false })
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == '#')
                            DrawRect(new Rect2(x + c * _block, r * _block, _block + 0.5f, _block + 0.5f).Grow(glow ? _block * 0.35f : 0), glow ? new Color("ff8a1a", 0.1f) : Look.Phosphor);
            if (i == 1)
            {
                float open = _closed ? 0.15f : 1;
                DrawRect(new Rect2(x + _block * 1.9f, _block * (2.5f - 0.6f * open), _block * 1.2f, _block * 1.2f * open), new Color("d8ff6a"));
            }
            x += (rows[0].Length + 1) * _block;
        }
    }
}
