using Godot;

/// <summary>Las últimas bajas: quién, con qué y a quién, cada nombre con el color de su equipo. Las tuyas, con el borde encendido.</summary>
public partial class KillFeed : VBoxContainer
{
    private const double Seconds = 4.5, FadeSeconds = 0.6;
    private const int Most = 4, Letters = 24;

    public KillFeed()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }

    /// <param name="mine">La has hecho tú, o te la han hecho.</param>
    public void Add(string killer, string victim, string weapon, bool mine, Color? killerColor, Color? victimColor)
    {
        // Solo las últimas, y cada una se apaga sola.
        while (GetChildCount() >= Most)
        {
            Node oldest = GetChild(0);
            RemoveChild(oldest);
            oldest.QueueFree();
        }
        StyleBoxFlat frame = Look.Flat(new Color(Look.Deep, 0.94f), 3, mine ? 3 : 0);
        if (mine) frame.SetBorderWidthAll(3);
        frame.BorderColor = Look.Phosphor;
        var line = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        line.AddThemeStyleboxOverride("panel", frame);
        AddChild(line);
        HBoxContainer row = Ui.Row(line, 0);
        if (killer != "") Name(row, killer, killerColor);
        if (killer == "") Name(row, victim, victimColor);
        Word(row, killer == "" ? "ha muerto" : weapon == "" ? "elimina a" : weapon);
        if (killer != "") Name(row, victim, victimColor);
        Tween fade = line.CreateTween();
        fade.TweenProperty(line, "modulate:a", 0, FadeSeconds).SetDelay(Seconds);
        fade.TweenCallback(Callable.From(line.QueueFree));
    }

    /// <summary>Sin equipos, el nombre va sobre la placa, sin color.</summary>
    private static void Name(Node row, string name, Color? team)
    {
        if (team is { } color) Plates.Team(row, name, color == Ui.Mate, Letters);
        else Word(row, name, Tone.Title);
    }

    private static void Word(Node row, string text, string tone = Tone.Normal) => Ui.Write(Ui.Margin(row, 12, 4), text, Letters, tone);
}
