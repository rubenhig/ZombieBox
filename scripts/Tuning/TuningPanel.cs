using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Panel de ajuste (F2). Es una herramienta de desarrollo, no parte de la interfaz del juego.</summary>
public partial class TuningPanel : CanvasLayer
{
    public TuningSystem Tuning { get; set; }
    private readonly List<(TuningValue Value, HSlider Slider, Label Number)> _rows = new();
    private bool _refreshing;

    public override void _Ready()
    {
        Layer = 20;
        Visible = false;
        var panel = new PanelContainer { OffsetLeft = 24, OffsetTop = 70 };
        AddChild(panel);
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 16);
        panel.AddChild(margin);
        var list = new VBoxContainer();
        // Con todas las armas no cabe en la pantalla.
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(610, 860), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        margin.AddChild(scroll);
        scroll.AddChild(list);

        foreach (var group in Tuning.Values.GroupBy(v => v.Group))
        {
            var title = new Label { Text = group.Key, Modulate = new Color(1, 0.85f, 0.4f) };
            title.AddThemeFontSizeOverride("font_size", 20);
            list.AddChild(title);
            foreach (TuningValue value in group) list.AddChild(Row(value));
        }

        var buttons = new HBoxContainer();
        list.AddChild(buttons);
        buttons.AddChild(Button("Guardar", button => { Tuning.Save(); button.Text = "Guardado"; GetTree().CreateTimer(1.5).Timeout += () => { if (IsInstanceValid(button)) button.Text = "Guardar"; }; }));
        buttons.AddChild(Button("Valores originales", _ => Tuning.ResetAll()));
        buttons.AddChild(new Label { Text = "F2 para cerrar", Modulate = new Color(1, 1, 1, 0.6f) });

        Tuning.Changed += Refresh;
        Refresh();
    }

    private Control Row(TuningValue value)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = value.Label, CustomMinimumSize = new Vector2(250, 0) });
        // Sin foco de teclado: si no, WASD movería los valores en lugar del personaje.
        var slider = new HSlider
        {
            MinValue = value.Min, MaxValue = value.Max, Step = value.Step, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(220, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        var number = new Label { CustomMinimumSize = new Vector2(60, 0), HorizontalAlignment = HorizontalAlignment.Right };
        slider.ValueChanged += v => { if (!_refreshing) Tuning.Change(value.Key, (float)v); };
        row.AddChild(slider);
        row.AddChild(number);
        _rows.Add((value, slider, number));
        return row;
    }

    private static Button Button(string text, System.Action<Button> pressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += () => pressed(button);
        return button;
    }

    private void Refresh()
    {
        _refreshing = true;
        foreach (var (value, slider, number) in _rows)
        {
            slider.Value = value.Get();
            number.Text = value.Get().ToString("0.##");
        }
        _refreshing = false;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F2 } && Tuning.Enabled) Visible = !Visible;
    }
}
