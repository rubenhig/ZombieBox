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
        CustomMinimumSize = new Vector2((width - 1) * block, 5.6f * block);
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float x = 0;
        for (int i = 0; i < 9; i++)
        {
            string[] rows = Letters["ZOMBIEBOX"[i]];
            Color color = i < 6 ? Ui.Text : Ui.Accent;
            foreach (bool shadow in new[] { true, false })
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == '#')
                            DrawRect(new Rect2(x + c * _block, r * _block + (shadow ? _block * 0.6f : 0), _block + 0.5f, _block + 0.5f), shadow ? color.Darkened(0.65f) : color);
            if (i == 1)
            {
                // Parpadea de vez en cuando.
                float open = _time % 5 < 0.12 ? 0.15f : 1;
                DrawRect(new Rect2(x + _block * 1.6f, _block * (2.5f - 0.9f * open), _block * 1.8f, _block * 1.8f * open), Ui.Danger);
            }
            x += (rows[0].Length + 1) * _block;
        }
    }
}
