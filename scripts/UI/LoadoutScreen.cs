using Godot;
using System;
using System.Linq;

/// <summary>Personalizar al jugador: personaje, arma principal y aparatos que lleva. La pistola va siempre. Se guarda en su ordenador.</summary>
public partial class LoadoutScreen : Control
{
    private static WeaponData[] _catalog;
    /// <summary>Todas las armas del juego.</summary>
    public static WeaponData[] Catalog => _catalog ??= ReadCatalog();

    /// <summary>Se cierra, haya cambios o no.</summary>
    public Action Closed { get; set; } = () => { };
    /// <summary>Cuándo se aplica lo que se elija.</summary>
    public string Note { get; set; } = "";

    private TextureRect _portrait;
    private Button[] _weapons;
    private (Button Tile, Label Title)[] _gadgets;
    private GadgetSlots _pickedGadgets = PlayerSettings.Gadgets;
    private Loadout _picked = PlayerSettings.Loadout;
    private int _skin = PlayerSettings.Skin, _trail = PlayerSettings.Trail, _badge = PlayerSettings.Badge;
    private Button _trailButton, _badgeButton;

    private static WeaponData[] ReadCatalog()
    {
        var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
        WeaponData[] all = player.Weapons.Weapons;
        player.Free();
        return all;
    }

    public override void _Ready()
    {
        VBoxContainer page = Ui.Overlay(this, "Tu jugador", "Listo", Close);
        HBoxContainer columns = Ui.Row(page, 28);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer who = Ui.Card(columns, "Aspecto", 520);
        _portrait = new TextureRect { SizeFlagsVertical = SizeFlags.ExpandFill, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        who.AddChild(_portrait);
        HBoxContainer turn = Ui.Row(who);
        foreach (var (text, step) in new[] { ("‹", -1), ("›", 1) }) Ui.Button(turn, text, () => Turn(step)).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _trailButton = Ui.Button(who, "", () => Next(ref _trail, Trail.All.Length, i => Profile.Has(Trail.All[i].Unlock)));
        _badgeButton = Ui.Button(who, "", () => Next(ref _badge, Achievement.All.Length + 1, i => i == 0 || Profile.Has(Achievement.All[i - 1].Id)));
        Ui.Label(who, "Las balas y los títulos se desbloquean con logros.", 18, Ui.Muted, HorizontalAlignment.Center);

        VBoxContainer right = Ui.Column(columns, 20);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        VBoxContainer guns = Ui.Card(right, $"Arma principal  ·  se cambia a la pistola con {KeyMap.Label("weapon_1")} y {KeyMap.Label("weapon_2")}, o la rueda");
        ((Control)guns.GetParent()).SizeFlagsStretchRatio = 2.8f;
        GridContainer grid = Grid(guns);
        _weapons = Catalog.Select((weapon, i) => weapon.Selectable ? Choice(grid, weapon, () => Pick(i)) : null).ToArray();
        Choice(grid, Catalog[Loadout.Pistol], () => { }, always: true);
        VBoxContainer gadgets = Ui.Card(right, "Dos aparatos  ·  un toque a su tecla los lanza al cursor; mantenla para ver antes dónde caen");
        HBoxContainer row = Ui.Row(gadgets, 14);
        row.SizeFlagsVertical = SizeFlags.ExpandFill;
        _gadgets = GadgetInfo.All.Select(gadget => GadgetTile(row, gadget, () => Pick(gadget))).ToArray();

        if (Note != "") Ui.Label(page, Note, 20, Ui.Muted, HorizontalAlignment.Center);
        Refresh();
    }

    private static GridContainer Grid(Node parent)
    {
        var grid = new GridContainer { Columns = 3, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        parent.AddChild(grid);
        return grid;
    }

    private static (Button, Label) GadgetTile(Node parent, Gadget gadget, Action pressed)
    {
        Button tile = Ui.Tile(parent, Vector2.Zero, false, pressed);
        (tile.SizeFlagsHorizontal, tile.SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ExpandFill);
        var margin = Ui.Full(tile, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 16);
        HBoxContainer row = Ui.Row(margin, 14);
        row.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(new GadgetIcon { Gadget = gadget, CustomMinimumSize = new Vector2(64, 64), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        VBoxContainer text = Ui.Column(row, 4);
        (text.Alignment, text.MouseFilter, text.SizeFlagsHorizontal) = (BoxContainer.AlignmentMode.Center, MouseFilterEnum.Ignore, SizeFlags.ExpandFill);
        Label title = Ui.Title(text, GadgetInfo.Title(gadget), 24);
        Ui.Label(text, GadgetInfo.Description(gadget), 18, Ui.Muted).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return (tile, title);
    }

    private static Button Choice(Node parent, WeaponData weapon, Action pressed, bool always = false)
    {
        Button tile = Ui.Tile(parent, new Vector2(0, 250), false, pressed);
        (tile.SizeFlagsHorizontal, tile.SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ExpandFill);
        var margin = Ui.Full(tile, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 18);
        tile.Disabled = always;
        VBoxContainer column = Ui.Column(margin, 4);
        column.Alignment = BoxContainer.AlignmentMode.Center;
        HBoxContainer top = Ui.Row(column);
        top.MouseFilter = MouseFilterEnum.Ignore;
        Ui.Title(top, weapon.DisplayName, 24).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (always) Ui.Label(top, "Siempre contigo", 16, Ui.Accent);
        Line(column, "+", weapon.Description, Ui.Good);
        Line(column, "–", weapon.Weakness, Ui.Danger);
        Bar(column, "Daño", weapon.Damage * weapon.Pellets, 110);
        Bar(column, "Cadencia", weapon.ShotsPerSecond, 9);
        Bar(column, "Alcance", weapon.BulletSpeed * weapon.RangeSeconds, 2550);
        Bar(column, "Cargador", weapon.MagazineSize, 60);
        return tile;
    }

    /// <summary>Para qué es buena o su punto débil. El signo lo dice también sin el color.</summary>
    private static void Line(Node parent, string sign, string text, Color color)
    {
        HBoxContainer row = Ui.Row(parent, 8);
        row.MouseFilter = MouseFilterEnum.Ignore;
        Ui.Label(row, sign, 20, color).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        Label label = Ui.Label(row, text, 18);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    private static void Bar(Node parent, string name, float value, float most)
    {
        HBoxContainer row = Ui.Row(parent, 12);
        row.MouseFilter = MouseFilterEnum.Ignore;
        Ui.Label(row, name, 16, Ui.Muted).CustomMinimumSize = new Vector2(86, 0);
        var bar = new ProgressBar { MaxValue = most, Step = 0.01, Value = value, ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 8), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        bar.AddThemeStyleboxOverride("fill", Ui.Box(Ui.Accent, 3, 0));
        row.AddChild(bar);
    }

    /// <summary>El siguiente de los que ya tiene.</summary>
    private void Next(ref int index, int count, Func<int, bool> has)
    {
        do index = (index + 1) % count; while (!has(index));
        Refresh();
    }

    private void Turn(int step)
    {
        _skin = Mathf.PosMod(_skin + step, CharacterSkins.Count);
        Refresh();
    }

    public void Pick(int weapon)
    {
        _picked = Loadout.WithPistol(weapon);
        Refresh();
    }

    public void Pick(Gadget gadget)
    {
        _pickedGadgets = _pickedGadgets.Pick(gadget);
        Refresh();
    }

    private void Refresh()
    {
        _trailButton.Text = $"Balas: {Trail.All[_trail].Title}";
        _trailButton.AddThemeColorOverride("font_color", Trail.All[_trail].Color ?? Ui.Text);
        _badgeButton.Text = $"Título: {(_badge == 0 ? "ninguno" : Achievement.All[_badge - 1].Title)}";
        _portrait.Texture = CharacterSkins.Portrait(_skin, Catalog[_picked.First].Pose);
        for (int i = 0; i < _weapons.Length; i++) Mark(_weapons[i], _picked.Has(i));
        for (int i = 0; i < _gadgets.Length; i++)
        {
            Gadget gadget = GadgetInfo.All[i];
            Mark(_gadgets[i].Tile, _pickedGadgets.Has(gadget));
            _gadgets[i].Title.Text = (_pickedGadgets.Has(gadget) ? KeyMap.Hint($"gadget_{(_pickedGadgets.First == gadget ? 1 : 2)}") + " " : "") + GadgetInfo.Title(gadget);
        }
    }

    private static void Mark(Button button, bool chosen)
    {
        if (button != null) Ui.Choose(button, chosen);
    }

    public void Close()
    {
        (PlayerSettings.Loadout, PlayerSettings.Gadgets, PlayerSettings.Skin) = (_picked, _pickedGadgets, _skin);
        (PlayerSettings.Trail, PlayerSettings.Badge) = (_trail, _badge);
        PlayerSettings.Save();
        Closed();
        QueueFree();
    }
}
