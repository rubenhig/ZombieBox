using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Las medallas que se van ganando, de una en una y por encima del personaje, sin tapar la pelea. La primera
/// vez que sale una explica por qué; después, solo su nombre.
/// </summary>
public partial class MedalPopup : Control
{
    /// <summary>Lo que dura cada una, y lo que dura si hay más esperando o si además hay que leerla.</summary>
    private const double Seconds = 1.6, HurriedSeconds = 0.9, ReadingSeconds = 2.4, FadeSeconds = 0.2;

    private static readonly HashSet<int> Explained = new();
    private readonly Queue<int> _waiting = new();
    private Label _title, _why;
    private double _left;

    /// <summary>Cada vez que sale una.</summary>
    public Action Shown { get; set; } = () => { };
    public int Count { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(column);
        column.SetAnchorsPreset(LayoutPreset.CenterTop);
        column.AnchorTop = column.AnchorBottom = 0.26f;
        column.GrowHorizontal = GrowDirection.Both;
        _title = Ui.Title(column, "", 32, Ui.Accent, HorizontalAlignment.Center).Outlined();
        _why = Ui.Label(column, "", 22, null, HorizontalAlignment.Center).Outlined();
        Modulate = Colors.Transparent;
    }

    public void Show(int[] medals)
    {
        foreach (int i in medals) if (i >= 0 && i < Medal.All.Length) _waiting.Enqueue(i);
    }

    public void Clear()
    {
        _waiting.Clear();
        _left = 0;
    }

    public override void _Process(double delta)
    {
        _left -= delta;
        if (_left <= 0 && _waiting.Count > 0) Next();
        Modulate = new Color(1, 1, 1, Mathf.Clamp((float)(_left / FadeSeconds), 0, 1));
    }

    private void Next()
    {
        int index = _waiting.Dequeue();
        bool isNew = Explained.Add(index);
        _title.Text = Medal.All[index].Title;
        _why.Text = Medal.All[index].Description;
        _why.Visible = isNew;
        _left = isNew ? ReadingSeconds : _waiting.Count > 0 ? HurriedSeconds : Seconds;
        Count++;
        Shown();
    }
}
