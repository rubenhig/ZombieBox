using Godot;
using System;
using System.Linq;

/// <summary>Personalizar al jugador: personaje, y las dos armas y los dos objetos que lleva. Se guarda en su ordenador.</summary>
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
    private Button[] _weapons, _items;
    private Loadout _picked = PlayerSettings.Loadout;
    private Pockets _pockets = PlayerSettings.Items;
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
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = Ui.Theme;
        VBoxContainer column = Ui.Dialog(this, Ui.Background, 860);
        Ui.Label(column, "Tu jugador", 44, Ui.Accent, HorizontalAlignment.Center);

        var who = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        who.AddThemeConstantOverride("separation", 28);
        column.AddChild(who);
        Ui.Button(who, "  ‹  ", () => Turn(-1));
        _portrait = new TextureRect { CustomMinimumSize = new Vector2(150, 130), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        who.AddChild(_portrait);
        Ui.Button(who, "  ›  ", () => Turn(1));

        var looks = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        looks.AddThemeConstantOverride("separation", 12);
        column.AddChild(looks);
        _trailButton = Ui.Button(looks, "", () => Next(ref _trail, Trail.All.Length, i => Profile.Has(Trail.All[i].Unlock)));
        _badgeButton = Ui.Button(looks, "", () => Next(ref _badge, Achievement.All.Length + 1, i => i == 0 || Profile.Has(Achievement.All[i - 1].Id)));
        foreach (Button b in new[] { _trailButton, _badgeButton }) (b.CustomMinimumSize, b.TooltipText) = (new Vector2(400, 48), "Se desbloquean con logros");

        Ui.Label(column, "Elige dos armas. En la partida se cambia de una a otra con Q.", 20, Ui.Muted, HorizontalAlignment.Center);
        GridContainer grid = Grid(column);
        _weapons = Catalog.Select((weapon, i) =>
        {
            if (!weapon.Selectable) return null;
            return Choice(grid, weapon.DisplayName, weapon.Description, () => Pick(i));
        }).ToArray();

        Ui.Label(column, "Y dos objetos, para los modos que los usan. Se colocan con 1 y 2.", 20, Ui.Muted, HorizontalAlignment.Center);
        grid = Grid(column);
        _items = ItemInfo.All.Select(item => Choice(grid, ItemInfo.Title(item), ItemInfo.Description(item), () => Pick(item))).ToArray();

        if (Note != "") Ui.Label(column, Note, 20, Ui.Muted, HorizontalAlignment.Center);
        Ui.Button(column, "Listo", Close, primary: true);
        Refresh();
    }

    private static GridContainer Grid(Node parent)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        parent.AddChild(grid);
        return grid;
    }

    private static Button Choice(Node parent, string title, string description, Action pressed)
    {
        Button button = Ui.Button(parent, $"{title}\n{description}", pressed);
        button.CustomMinimumSize = new Vector2(400, 84);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.AddThemeFontSizeOverride("font_size", 18);
        return button;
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

    /// <summary>La nueva sustituye a la que se eligió hace más tiempo.</summary>
    public void Pick(int weapon)
    {
        if (!_picked.Has(weapon)) _picked = new Loadout(_picked.Second, weapon);
        Refresh();
    }

    public void Pick(Item item)
    {
        if (!_pockets.Has(item)) _pockets = Pockets.Full(_pockets.Second, item);
        Refresh();
    }

    private void Refresh()
    {
        _trailButton.Text = $"Balas: {Trail.All[_trail].Title}";
        _trailButton.AddThemeColorOverride("font_color", Trail.All[_trail].Color ?? Ui.Text);
        _badgeButton.Text = $"Título: {(_badge == 0 ? "ninguno" : Achievement.All[_badge - 1].Title)}";
        _portrait.Texture = CharacterSkins.Get(_skin, Catalog[_picked.First].Pose);
        for (int i = 0; i < _weapons.Length; i++) Mark(_weapons[i], _picked.Has(i));
        for (int i = 0; i < _items.Length; i++) Mark(_items[i], _pockets.Has(ItemInfo.All[i]));
    }

    private static void Mark(Button button, bool chosen)
    {
        StyleBoxFlat box = Ui.Box(new Color(chosen ? "3d4a5c" : "232b36"), 8, 10);
        box.BorderColor = Ui.Accent;
        box.SetBorderWidthAll(chosen ? 3 : 0);
        foreach (string state in new[] { "normal", "hover", "pressed" }) button?.AddThemeStyleboxOverride(state, box);
    }

    public void Close()
    {
        (PlayerSettings.Loadout, PlayerSettings.Items, PlayerSettings.Skin) = (_picked, _pockets, _skin);
        (PlayerSettings.Trail, PlayerSettings.Badge) = (_trail, _badge);
        PlayerSettings.Save();
        Closed();
        QueueFree();
    }
}
