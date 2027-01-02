using Godot;

/// <summary>La ficha de un arma o un aparato: una hoja del manual con su foto, para qué vale y cómo se usa.</summary>
public static class ItemCard
{
    public static void Fill(PanelContainer sheet, WeaponData weapon)
    {
        VBoxContainer page = Ui.Manual(sheet, weapon.DisplayName);
        Photo(page, Photos.Gun(weapon), 240);
        Line(page, "+", weapon.Description, Tone.Good);
        Line(page, "–", weapon.Weakness, Tone.Alert);
        GridContainer bars = Ui.Grid(page, 2, 20, 16);
        Bar(bars, "Daño", weapon.Damage * weapon.Pellets, 110);
        Bar(bars, "Cadencia", weapon.ShotsPerSecond, 9);
        Bar(bars, "Alcance", weapon.BulletSpeed * weapon.RangeSeconds, 2550);
        Bar(bars, "Cargador", weapon.MagazineSize, 60);
        HBoxContainer load = Ui.Row(page, 14);
        load.AddChild(new KeyPicture(KeyMap.Label("reload")));
        Ui.Write(load, "Recargar", 24, Tone.Strong);
    }

    /// <param name="action">Con qué tecla se usa, o vacío si no se lleva.</param>
    public static void Fill(PanelContainer sheet, Gadget gadget, string action)
    {
        VBoxContainer page = Ui.Manual(sheet, GadgetInfo.Title(gadget));
        Photo(page, Photos.Gadget(gadget), 260);
        Ui.Write(page, GadgetInfo.Description(gadget), 25, Tone.Strong).Wrap();
        page.AddChild(new HSeparator { Modulate = Colors.Transparent, CustomMinimumSize = new Vector2(0, 16) });
        string key = action == "" ? "su tecla" : $"la tecla {KeyMap.Label(action)}";
        Step(page, 1, "Apunta con el ratón");
        Step(page, 2, $"Toca {key} y sale hacia el cursor");
        Step(page, 3, "Mantenla para ver antes dónde cae. Pasa por encima de las paredes");
        Ui.Write(page, $"{KeyMap.CancelClick}: cancelar sin gastar nada.", 21, Tone.Quiet).Wrap();
    }

    private static void Photo(Node page, TextureRect photo, float height)
    {
        var frame = new PanelContainer { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        StyleBoxFlat box = Look.Flat(Look.Photo, 0, 12);
        box.SetBorderWidthAll(4);
        box.BorderColor = Look.Print;
        frame.AddThemeStyleboxOverride("panel", box);
        page.AddChild(frame);
        frame.AddChild(photo);
    }

    /// <summary>Para qué es buena o su punto débil. El signo lo dice también sin el color.</summary>
    private static void Line(Node page, string sign, string text, string tone)
    {
        HBoxContainer row = Ui.Row(page, 12);
        Label mark = Ui.Write(row, sign, 32, tone);
        (mark.CustomMinimumSize, mark.SizeFlagsVertical) = (new Vector2(22, 0), Control.SizeFlags.ShrinkBegin);
        Label label = Ui.Write(row, text, 24, Tone.Strong).Wrap();
        (label.SizeFlagsHorizontal, label.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, Control.SizeFlags.ShrinkCenter);
    }

    private static void Bar(Node grid, string name, float value, float most)
    {
        Ui.Write(grid, name, 24, Tone.Strong);
        grid.AddChild(new Blocks { Share = value / most, CustomMinimumSize = new Vector2(150, 20) });
    }

    /// <summary>Un paso de las instrucciones, con su número.</summary>
    public static void Step(Node page, int number, string text)
    {
        HBoxContainer row = Ui.Row(page, 16);
        row.AddChild(new StepNumber(number));
        Label label = Ui.Write(row, text, 25, Tone.Strong).Wrap();
        (label.SizeFlagsHorizontal, label.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, Control.SizeFlags.ShrinkCenter);
    }
}
