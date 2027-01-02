using Godot;

/// <summary>
/// Las piezas que van encima de la partida: opacas, sin material ni brillos, para que se lean sobre cualquier
/// suelo. Ninguna captura el ratón: si no, no se podría disparar.
/// </summary>
public static class Plates
{
    /// <summary>Placa oscura con borde claro. Devuelve la fila de dentro.</summary>
    /// <param name="lit">Con el borde encendido: lo que se está usando o lo que te ha pasado a ti.</param>
    public static HBoxContainer Plate(Node parent, bool lit = false, int separation = 16)
    {
        PanelContainer panel = Sheet(parent, Look.Plate(lit));
        return Ui.Row(panel, separation);
    }

    /// <summary>Un número que hay que leer de un vistazo: la vida, la munición, los puntos.</summary>
    public static Label Number(Node parent, string text, int size = 64)
    {
        Label number = Ui.Write(parent, text, size, Tone.Title, HorizontalAlignment.Right);
        number.AddThemeColorOverride("font_color", Colors.White);
        number.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return number;
    }

    /// <summary>Un nombre sobre el color de su equipo. El texto debe decir también de qué equipo es, o estar en su lado.</summary>
    /// <param name="mine">Del equipo de quien mira: azul. Si no, rojo.</param>
    public static Label Team(Node parent, string text, bool mine, int size = 24)
    {
        StyleBoxFlat box = Look.Flat(mine ? Look.Blue : Look.Red, 2, 5);
        (box.ContentMarginLeft, box.ContentMarginRight) = (14, 14);
        Label label = Ui.Write(Sheet(parent, box), text, size, Tone.Title);
        label.AddThemeColorOverride("font_color", Colors.White);
        return label;
    }

    /// <summary>Tarjeta de aviso: un dibujo sobre rojo y, al lado, qué ha pasado en un papel.</summary>
    /// <param name="picture">Puede ser null.</param>
    public static (Label Title, Label What) Notice(Node parent, Control picture, string title, string what)
    {
        HBoxContainer row = Ui.Row(Sheet(parent, Look.Flat(Look.Paper, 3, 0)), 0);
        if (picture != null)
        {
            if (picture.CustomMinimumSize == Vector2.Zero) picture.CustomMinimumSize = new Vector2(66, 66);
            Sheet(row, Look.Flat(Look.Seal, 2, 8)).AddChild(picture);
        }
        VBoxContainer text = Ui.Column(Ui.Margin(row, 22, 6), -4).On(Surface.Paper);
        text.Alignment = BoxContainer.AlignmentMode.Center;
        Label said = Ui.Write(text, title, 40, Tone.Title);
        return (said, Ui.Write(text, what, 25));
    }

    /// <summary>La etiqueta con la tecla que hay que pulsar.</summary>
    public static Label KeyTag(Node parent, string key, bool lit = false, int size = 24)
    {
        StyleBoxFlat box = Look.Flat(lit ? Look.Phosphor : Look.Deep, 2, 3);
        (box.ContentMarginLeft, box.ContentMarginRight) = (10, 10);
        Label label = Ui.Write(Sheet(parent, box), key, size, Tone.Title, HorizontalAlignment.Center);
        label.AddThemeColorOverride("font_color", lit ? Look.Ink : Look.Cream);
        return label;
    }

    private static PanelContainer Sheet(Node parent, StyleBox shape)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }.On(Surface.Desk);
        panel.AddThemeStyleboxOverride("panel", shape);
        parent.AddChild(panel);
        return panel;
    }
}
