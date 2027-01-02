using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Teclado dibujado con las teclas del juego encendidas. Arrastrar una mueve todo el bloque por columnas;
/// pulsarla sin arrastrar la elige para cambiarla.
/// </summary>
public partial class KeyboardView : Control
{
    private const float Unit = 76, Gap = 6;
    /// <summary>Lo que sobresale una tecla que hace algo. Las demás están hundidas.</summary>
    private const float Depth = 6;

    /// <summary>Lo que se enseña.</summary>
    public KeyMap Map { get; set; } = KeyMap.Default;
    /// <summary>La acción a la que se le está buscando tecla, o null.</summary>
    public string Chosen { get; set; }
    /// <summary>Mientras se arrastra, cómo van quedando; al soltar se avisa otra vez, con true.</summary>
    public Action<KeyMap, bool> Dragged { get; set; } = (_, _) => { };
    public Action<string> Picked { get; set; } = _ => { };

    /// <summary>Una tecla en su sitio. La de Intro europea ocupa dos filas y son dos piezas.</summary>
    private record Cap(Key Key, Rect2 Area, Rect2? More = null, bool IsTwin = false);

    private readonly List<Cap> _caps = Caps();
    private Cap _hover;
    private KeyMap _grabbed;
    private float _grabX;
    private bool _moved;

    public KeyboardView()
    {
        CustomMinimumSize = new Vector2(15, 5) * Unit;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        MouseExited += () => { _hover = null; QueueRedraw(); };
    }

    private static List<Cap> Caps()
    {
        var caps = new List<Cap>();
        Key[][] rows = Keyboard.Rows;
        bool european = Keyboard.IsEuropean;
        float x = 0;
        int y = 0;
        void Add(Key key, float width, bool twin = false)
        {
            caps.Add(new Cap(key, new Rect2(new Vector2(x, y) * Unit, new Vector2(width, 1) * Unit).Grow(-Gap / 2), IsTwin: twin));
            x += width;
        }
        void Row(int number, Key before, float widthBefore, Key after = Key.None, float last = 1)
        {
            (x, y) = (0, number);
            if (before != Key.None) Add(before, widthBefore);
            foreach (Key key in rows[number]) Add(key, key == rows[number][^1] ? last : 1);
            if (after != Key.None) Add(after, 15 - x);
        }

        Row(0, Key.None, 0, Key.Backspace);
        if (european)
        {
            Row(1, Key.Tab, 1.5f);
            Rect2 top = new Rect2(new Vector2(x, 1) * Unit, new Vector2(15 - x, 1) * Unit).Grow(-Gap / 2);
            Row(2, Key.Capslock, 1.75f);
            caps.Add(new Cap(Key.Enter, top, new Rect2(new Vector2(x, 1) * Unit, new Vector2(15 - x, 2) * Unit).Grow(-Gap / 2)));
        }
        else
        {
            Row(1, Key.Tab, 1.5f, last: 1.5f);
            Row(2, Key.Capslock, 1.75f, Key.Enter);
        }
        (x, y) = (0, 3);
        Add(Key.Shift, european ? 1.25f : 2.25f);
        foreach (Key key in rows[3]) Add(key, 1);
        Add(Key.Shift, 15 - x, twin: true);
        (x, y) = (0, 4);
        Add(Key.Ctrl, 1.5f);
        Add(Key.Meta, 1.25f);
        Add(Key.Alt, 1.25f);
        Add(Key.Space, 7);
        Add(Key.Alt, 1.25f, twin: true);
        Add(Key.Menu, 1.25f);
        Add(Key.Ctrl, 1.5f, twin: true);
        return caps;
    }

    // --- Ratón ---

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            _hover = _caps.FirstOrDefault(c => (c.Area.HasPoint(motion.Position) || c.More?.HasPoint(motion.Position) == true) && ActionOn(c) != null);
            if (_grabbed != null)
            {
                int columns = Mathf.RoundToInt((motion.Position.X - _grabX) / Unit);
                _moved |= Mathf.Abs(motion.Position.X - _grabX) > Unit / 4;
                if (columns + _grabbed.Offset != Map.Offset) Dragged(_grabbed.Moved(columns), false);
            }
            MouseDefaultCursorShape = _grabbed != null && _moved ? CursorShape.Drag : _hover != null ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed && _hover != null) (_grabbed, _grabX, _moved) = (Map, button.Position.X, false);
            else if (!button.Pressed && _grabbed != null)
            {
                _grabbed = null;
                if (_moved) Dragged(Map, true);
                else if (_hover != null) Picked(ActionOn(_hover).Action);
            }
            AcceptEvent();
        }
    }

    /// <summary>Qué hace esa tecla, o null. De las repetidas, como Shift, solo se enciende la izquierda.</summary>
    private GameKey ActionOn(Cap cap) => cap.IsTwin ? null : Map.ActionOf(cap.Key);

    // --- Dibujo ---

    public override void _Draw()
    {
        foreach (Cap cap in _caps)
        {
            GameKey action = ActionOn(cap);
            bool chosen = action != null && action.Action == Chosen, hover = action != null && cap == _hover;
            Color top = action == null ? new Color("8d795a") : chosen ? Look.Phosphor : hover ? Colors.White : new Color("f3e8d0");
            Color side = action == null ? new Color("7a684c") : chosen ? new Color("8f5510") : new Color("6f5c40");
            Color text = action == null ? new Color("3b2d1e") : Look.Ink;
            Rect2[] parts = new[] { cap.Area }.Concat(cap.More is { } more ? new[] { more } : Array.Empty<Rect2>()).ToArray();
            // Primero los cantos de todas las piezas y luego las caras, para que no se vea la junta.
            foreach (Rect2 part in parts) DrawStyleBox(Look.Flat(side, 7, 0), part);
            foreach (Rect2 part in parts) DrawStyleBox(Look.Flat(top, 7, 0), action == null ? part.Grow(-2) : part.GrowSide(Godot.Side.Bottom, -Depth));
            // A la elegida, además del color, un marco.
            if (chosen) DrawStyleBox(Look.Frame(Look.Seal, 4), cap.Area.Grow(2));

            bool letter = Keyboard.Find(cap.Key) != null;
            string label = cap.Key == Key.Meta ? "" : Keyboard.Label(cap.Key);
            Write(cap.Area, label, letter ? 30 : 20, action == null ? 0.5f : 0.33f, text);
            if (action == null) continue;
            if (action.Short != "") Write(cap.Area, action.Short, 18, 0.7f, text);
            else Arrow(cap.Area.Position + cap.Area.Size * new Vector2(0.5f, 0.7f), action.Action, text);
        }
    }

    private void Write(Rect2 area, string text, int size, float height, Color color)
    {
        Font font = size >= 30 ? Look.Bold : Look.Body;
        float baseline = area.Position.Y + area.Size.Y * height + (font.GetAscent(size) - font.GetDescent(size)) / 2;
        DrawString(font, new Vector2(area.Position.X, baseline), text, HorizontalAlignment.Center, area.Size.X, size, color);
    }

    private void Arrow(Vector2 center, string action, Color color)
    {
        float turn = action switch { "move_up" => 0, "move_right" => 1, "move_down" => 2, _ => 3 };
        DrawColoredPolygon(new[] { new Vector2(0, -7), new Vector2(8, 6), new Vector2(-8, 6) }.Select(p => center + p.Rotated(turn * Mathf.Pi / 2)).ToArray(), color);
    }
}
