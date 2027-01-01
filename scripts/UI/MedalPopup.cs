using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Las medallas que se van ganando, de una en una y por encima del personaje, sin tapar la pelea. La primera
/// vez que sale una explica por qué; después, solo su nombre.
/// </summary>
public partial class MedalPopup : Control
{
    /// <summary>Lo que dura cada una, y lo que dura si hay más esperando o si además hay que leerla.</summary>
    private const double Seconds = 1.6, HurriedSeconds = 0.9, ReadingSeconds = 2.4, FadeSeconds = 0.2;
    /// <summary>Las que se enseñan de una misma baja, y lo que puede esperar una: después ya no se sabe de qué jugada es.</summary>
    private const int MostAtOnce = 2;
    private const double StaleSeconds = 3;

    private static readonly HashSet<int> Explained = new();
    private readonly Queue<(int Medal, double Since)> _waiting = new();
    private Label _title, _why;
    private double _left, _now;

    /// <summary>Cada vez que sale una.</summary>
    public Action Shown { get; set; } = () => { };
    public int Count { get; private set; }
    public string Title => _title.Text;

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

    /// <summary>Las que se acaban de ganar con una jugada. Salen las que más dicen; todas cuentan igual al final.</summary>
    public void Show(int[] medals)
    {
        foreach (int i in medals.Where(i => i >= 0 && i < Medal.All.Length).Order().Take(MostAtOnce)) _waiting.Enqueue((i, _now));
    }

    public void Clear()
    {
        _waiting.Clear();
        _left = 0;
    }

    public override void _Process(double delta)
    {
        _now += delta;
        _left -= delta;
        while (_waiting.Count > 0 && _now - _waiting.Peek().Since > StaleSeconds) _waiting.Dequeue();
        if (_left <= 0 && _waiting.Count > 0) Next();
        Modulate = new Color(1, 1, 1, Mathf.Clamp((float)(_left / FadeSeconds), 0, 1));
    }

    private void Next()
    {
        int index = _waiting.Dequeue().Medal;
        // Con otra esperando no da tiempo a leer: ya se explicará la próxima vez.
        bool hurried = _waiting.Count > 0, isNew = !hurried && Explained.Add(index);
        _title.Text = Medal.All[index].Title;
        _why.Text = Medal.All[index].Description;
        _why.Visible = isNew;
        _left = hurried ? HurriedSeconds : isNew ? ReadingSeconds : Seconds;
        Count++;
        Shown();
    }
}
