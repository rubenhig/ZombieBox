using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>La orden de experimento: a qué se juega y dónde. La usan la sala y la práctica con bots.</summary>
public static class OrderSheet
{
    /// <param name="can">Si quien mira puede cambiarlo; si no, solo lo lee.</param>
    public static void Fill(VBoxContainer sheet, RoomSettings s, IEnumerable<string> offered, bool can, Action<string> pickMode, Action<string> pickMap)
    {
        HBoxContainer top = Ui.Row(sheet);
        Ui.Write(top, "Orden de experimento", 42, Tone.Title).Stretch();
        top.AddChild(new Stamp("Autorizado", 26, 4) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });

        GridContainer modes = Ui.Grid(sheet, 2, 4, 0);
        foreach (string mode in offered)
            modes.AddChild(new Checkbox(GameMode.TitleOf(mode), mode == s.Mode, () => pickMode(mode)) { Disabled = !can, CustomMinimumSize = new Vector2(0, 38) });

        StyleBoxFlat strip = Look.Flat(new Color(Look.Manila, 0.5f), 0, 9);
        (strip.ContentMarginLeft, strip.BorderWidthLeft, strip.BorderColor) = (18, 6, Look.Seal);
        var rule = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rule.AddThemeStyleboxOverride("panel", strip);
        sheet.AddChild(rule);
        Ui.Write(rule, s.Summary, 22).Wrap();

        HBoxContainer where = Ui.Row(sheet, 22);
        var photo = new Polaroid(new Vector2(262, 196), -1.5f, 10);
        where.AddChild(photo);
        var plan = new MapPreview();
        Ui.Full(photo.Inside, plan);
        plan.Show(s.Maps.Length == 1 ? s.Maps[0].Id : s.Map);
        GridContainer maps = Ui.Grid(where, 2, 6, 3);
        (maps.SizeFlagsHorizontal, maps.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, Control.SizeFlags.ShrinkCenter);
        IEnumerable<string> all = s.Maps.Select(m => m.Id);
        // Con un solo mapa no hay nada que sortear.
        foreach (string map in s.Maps.Length > 1 ? all.Append("") : all)
        {
            bool chosen = map == s.Map || s.Maps.Length == 1;
            Button line = Ui.Key(maps, map == "" ? "Al azar" : MapInfo.Get(map).Title, () => pickMap(map), chosen ? Look.LineChosen : Look.Line);
            (line.Alignment, line.SizeFlagsHorizontal, line.Disabled) = (HorizontalAlignment.Left, Control.SizeFlags.ExpandFill, !can);
            if (chosen) line.AddThemeColorOverride("font_disabled_color", Look.Paper);
        }
    }
}
