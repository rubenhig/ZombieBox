using Godot;
using System;
using System.Linq;

/// <summary>Personalizar al jugador: personaje y las dos armas que lleva. Se guarda en su ordenador.</summary>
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
    private Loadout _picked = PlayerSettings.Loadout;
    private int _skin = PlayerSettings.Skin;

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
        VBoxContainer column = Ui.Dialog(this, Ui.Background, 760);
        Ui.Label(column, "Tu jugador", 44, Ui.Accent, HorizontalAlignment.Center);

        var who = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        who.AddThemeConstantOverride("separation", 28);
        column.AddChild(who);
        Ui.Button(who, "  ‹  ", () => Turn(-1));
        _portrait = new TextureRect { CustomMinimumSize = new Vector2(150, 130), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        who.AddChild(_portrait);
        Ui.Button(who, "  ›  ", () => Turn(1));

        Ui.Label(column, "Elige dos armas. En la partida se cambia de una a otra con Q.", 20, Ui.Muted, HorizontalAlignment.Center);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        column.AddChild(grid);
        _weapons = Catalog.Select((weapon, i) =>
        {
            if (!weapon.Selectable) return null;
            Button button = Ui.Button(grid, $"{weapon.DisplayName}\n{weapon.Description}", () => Pick(i));
            button.CustomMinimumSize = new Vector2(360, 108);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.AddThemeFontSizeOverride("font_size", 20);
            return button;
        }).ToArray();

        if (Note != "") Ui.Label(column, Note, 20, Ui.Muted, HorizontalAlignment.Center);
        Ui.Button(column, "Listo", Close, primary: true);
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

    private void Refresh()
    {
        _portrait.Texture = CharacterSkins.Get(_skin, Catalog[_picked.First].Pose);
        for (int i = 0; i < _weapons.Length; i++)
        {
            if (_weapons[i] == null) continue;
            StyleBoxFlat box = Ui.Box(new Color(_picked.Has(i) ? "3d4a5c" : "232b36"), 8, 12);
            box.BorderColor = Ui.Accent;
            box.SetBorderWidthAll(_picked.Has(i) ? 3 : 0);
            foreach (string state in new[] { "normal", "hover", "pressed" }) _weapons[i].AddThemeStyleboxOverride(state, box);
        }
    }

    public void Close()
    {
        (PlayerSettings.Loadout, PlayerSettings.Skin) = (_picked, _skin);
        PlayerSettings.Save();
        Closed();
        QueueFree();
    }
}
