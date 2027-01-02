using Godot;

/// <summary>
/// La pantalla de carga: el manual abierto sobre la mesa, con lo justo para jugar. La llevan la espera de una
/// partida y la preparación de los gráficos. Solo dibuja en 2D: cuando sale, el 3D puede no estar listo.
/// </summary>
public static class ManualCover
{
    /// <summary>Devuelve la columna libre, abajo a la derecha.</summary>
    public static VBoxContainer Build(Control root)
    {
        Ui.Desk(root);
        root.AddChild(new TabStart { Page = root });
        VBoxContainer page = Ui.Manual(Ui.Put(root, new PanelContainer(), 300, 120, 1320, 840), "Manual del sujeto", 0, margin: 44);
        HBoxContainer halves = Ui.Row(page, 60);
        halves.SizeFlagsVertical = Control.SizeFlags.ExpandFill;

        VBoxContainer steps = Ui.Column(halves, 22);
        steps.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Ui.Write(steps, "Léelo antes de entrar.\nDentro no da tiempo.", 40, Tone.Title);
        Step(steps, 1, "Muévete, y salta para cubrirte", KeyMap.MoveLabel, KeyMap.Label("dash"));
        Step(steps, 2, "Apunta con el ratón y dispara", KeyMap.ShootClick);
        Step(steps, 3, "Mantén para apuntar mejor, pero más despacio", KeyMap.CancelClick, KeyMap.Label("aim"));
        Step(steps, 4, "Recarga antes de que haga falta", KeyMap.Label("reload"));
        Step(steps, 5, "Aparatos: un toque los lanza al cursor", KeyMap.Label("gadget_1"), KeyMap.Label("gadget_2"));
        Ui.Spring(steps);
        Ui.Write(steps, "Si algo te muerde, no era de tu equipo.", 24, Tone.Quiet);

        var line = new ColorRect { Color = Look.Print, CustomMinimumSize = new Vector2(4, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        halves.AddChild(line);
        VBoxContainer side = Ui.Column(halves, 18);
        side.CustomMinimumSize = new Vector2(440, 0);
        return side;
    }

    private static void Step(Node page, int number, string what, params string[] keys)
    {
        HBoxContainer row = Ui.Row(page, 20);
        row.AddChild(new StepNumber(number));
        VBoxContainer said = Ui.Column(row, 8);
        Ui.Write(said, what, 28, Tone.Strong);
        HBoxContainer pictures = Ui.Row(said, 10);
        foreach (string key in keys) pictures.AddChild(new KeyPicture(key, 26));
    }
}
