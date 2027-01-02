using Godot;
using System;
using System.Collections.Generic;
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

    private Studio _studio;
    private Button[] _weapons, _skins;
    private readonly Dictionary<Gadget, (Button Tile, Label Key)> _gadgets = new();
    private PanelContainer _card;
    private Button _trailButton, _badgeButton;
    private Pilot _trailLight;
    private GadgetSlots _pickedGadgets = PlayerSettings.Gadgets;
    private Loadout _picked = PlayerSettings.Loadout;
    private int _skin = PlayerSettings.Skin, _trail = PlayerSettings.Trail, _badge = PlayerSettings.Badge;
    private object _shown;

    private static WeaponData[] ReadCatalog()
    {
        var player = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
        WeaponData[] all = player.Weapons.Weapons;
        player.Free();
        return all;
    }

    public override void _Ready()
    {
        Ui.Overlay(this, "Tu jugador", "Listo", Close);
        BuildLocker();
        BuildSheet();
        _card = Ui.Put(this, new PanelContainer(), 1342, 126, 530, 930);
        Refresh();
        Explain(Catalog[_picked.First]);
    }

    /// <summary>A la izquierda, cómo es: el personaje, su título y el color de sus balas.</summary>
    private void BuildLocker()
    {
        var screen = Ui.Put(this, new Crt("Vestuario", padding: 30), 48, 126, 520, 608);
        _studio = screen.Show(new Studio(Studio.Place.Locker), dusk: 0.3f);

        VBoxContainer looks = Ui.Well(this, 48, 753, 520, 303, 10);
        GridContainer heads = Ui.Grid(looks, CharacterSkins.Count, 6, 0);
        _skins = Enumerable.Range(0, CharacterSkins.Count).Select(i =>
        {
            Button tile = Ui.Tile(heads, new Vector2(55, 62), false, () => { _skin = i; Refresh(); });
            tile.TooltipText = $"Personaje {i + 1}";
            TextureRect photo = Ui.Full(tile, Photos.Head(i));
            photo.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
            (photo.OffsetLeft, photo.OffsetTop, photo.OffsetRight, photo.OffsetBottom) = (5, 5, -5, -5);
            return tile;
        }).ToArray();
        _trailButton = Ui.Button(looks, "", () => Next(ref _trail, Trail.All.Length, i => Profile.Has(Trail.All[i].Unlock)));
        _trailButton.AddChild(_trailLight = new Pilot { Position = new Vector2(24, 24) });
        _badgeButton = Ui.Button(looks, "", () => Next(ref _badge, Achievement.All.Length + 1, i => i == 0 || Profile.Has(Achievement.All[i - 1].Id)));
        Ui.Write(looks, "Las balas y los títulos se desbloquean con logros.", 22, Tone.Quiet, HorizontalAlignment.Center);
    }

    /// <summary>En medio, lo que lleva.</summary>
    private void BuildSheet()
    {
        VBoxContainer sheet = Ui.Folder(this, "Hoja de dotación", 592, 86, 726, 970, 8);
        HBoxContainer first = Head(sheet, "Arma principal", KeyMap.Label("weapon_1"));
        Ui.Write(first, "o cambia con la rueda", 22, Tone.Quiet, HorizontalAlignment.Right).Stretch();
        _weapons = Catalog.Select((weapon, i) => weapon.Selectable ? WeaponLine(sheet, weapon, () => Pick(i)) : null).ToArray();

        HBoxContainer second = Head(sheet, "Pistola", KeyMap.Label("weapon_2"));
        Button pistol = Ui.Key(second, "Ver su ficha", () => Explain(Catalog[Loadout.Pistol]), Look.Line);
        pistol.MouseEntered += () => Explain(Catalog[Loadout.Pistol]);
        TextureRect photo = Photos.Gun(Catalog[Loadout.Pistol]);
        (photo.CustomMinimumSize, photo.SizeFlagsHorizontal) = (new Vector2(110, 52), SizeFlags.ExpandFill);
        second.AddChild(photo);
        second.AddChild(new Stamp("De serie", 24, -4) { SizeFlagsVertical = SizeFlags.ShrinkCenter });

        HBoxContainer third = Head(sheet, "Aparatos", "");
        Ui.Write(third, "elige dos", 22, Tone.Quiet).Stretch();
        HBoxContainer row = Ui.Row(sheet, 12);
        row.SizeFlagsVertical = SizeFlags.ExpandFill;
        foreach (Gadget gadget in GadgetInfo.All) _gadgets[gadget] = GadgetTile(row, gadget);
        if (Note != "") Ui.Write(sheet, Note, 22, Tone.Loud, HorizontalAlignment.Center).Wrap();
    }

    private static HBoxContainer Head(Node parent, string title, string key)
    {
        HBoxContainer row = Ui.Row(parent, 12);
        row.CustomMinimumSize = new Vector2(0, 44);
        Ui.Write(row, title, 30, Tone.Title);
        if (key != "") row.AddChild(new KeyPicture(key, 19));
        return row;
    }

    private Button WeaponLine(Node parent, WeaponData weapon, Action pressed)
    {
        Button tile = Ui.Tile(parent, new Vector2(0, 80), false, pressed);
        HBoxContainer row = Ui.Row(Ui.Full(tile, Ui.Margin(null, 20, 6)), 16);
        VBoxContainer text = Ui.Column(row, -4);
        (text.Alignment, text.SizeFlagsHorizontal) = (BoxContainer.AlignmentMode.Center, SizeFlags.ExpandFill);
        Ui.Write(text, weapon.DisplayName, 28, Tone.Title);
        Ui.Write(text, weapon.Description, 21, Tone.Quiet).Stretch();
        TextureRect photo = Photos.Gun(weapon);
        photo.CustomMinimumSize = new Vector2(170, 0);
        row.AddChild(photo);
        Watch(tile, weapon);
        return tile;
    }

    private (Button, Label) GadgetTile(Node parent, Gadget gadget)
    {
        Button tile = Ui.Tile(parent, Vector2.Zero, false, () => Pick(gadget));
        (tile.SizeFlagsHorizontal, tile.SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ExpandFill);
        VBoxContainer column = Ui.Column(Ui.Full(tile, Ui.Margin(null, 12, 10)), 2);
        TextureRect photo = Photos.Gadget(gadget);
        photo.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(photo);
        Ui.Write(column, GadgetInfo.Title(gadget), 27, Tone.Title, HorizontalAlignment.Center);
        Label key = Ui.Write(column, "", 21, Tone.Quiet, HorizontalAlignment.Center);
        Watch(tile, gadget);
        return (tile, key);
    }

    // --- La ficha ---

    /// <summary>Al señalarlo, o al llegar con el teclado, enseña su ficha.</summary>
    private void Watch(Button tile, object item)
    {
        tile.MouseEntered += () => Explain(item);
        tile.FocusEntered += () => Explain(item);
    }

    private void Explain(object item)
    {
        if (Equals(item, _shown)) return;
        _shown = item;
        Ui.Clear(_card);
        if (item is WeaponData weapon) ItemCard.Fill(_card, weapon);
        else if (item is Gadget gadget) ItemCard.Fill(_card, gadget, _pickedGadgets.First == gadget ? "gadget_1" : _pickedGadgets.Second == gadget ? "gadget_2" : "");
    }

    // --- Elegir ---

    /// <summary>El siguiente de los que ya tiene.</summary>
    private void Next(ref int index, int count, Func<int, bool> has)
    {
        do index = (index + 1) % count; while (!has(index));
        Refresh();
    }

    public void Pick(int weapon)
    {
        _picked = Loadout.WithPistol(weapon);
        Refresh();
        Explain(Catalog[weapon]);
    }

    public void Pick(Gadget gadget)
    {
        _pickedGadgets = _pickedGadgets.Pick(gadget);
        Refresh();
        _shown = null; // puede haber cambiado de tecla
        Explain(gadget);
    }

    private void Refresh()
    {
        _trailButton.Text = $"Balas: {Trail.All[_trail].Title}";
        _trailLight.Visible = Trail.All[_trail].Color != null;
        _trailLight.Color = Trail.All[_trail].Color ?? Colors.White;
        _badgeButton.Text = $"Título: {(_badge == 0 ? "ninguno" : Achievement.All[_badge - 1].Title)}";
        _studio.Dress(_skin, Catalog[_picked.First]);
        for (int i = 0; i < _skins.Length; i++) Ui.Choose(_skins[i], i == _skin);
        for (int i = 0; i < _weapons.Length; i++) if (_weapons[i] != null) Ui.Choose(_weapons[i], _picked.Has(i));
        foreach (var (gadget, (tile, key)) in _gadgets)
        {
            bool has = _pickedGadgets.Has(gadget);
            Ui.Choose(tile, has);
            key.Text = has ? $"con {KeyMap.Hint(_pickedGadgets.First == gadget ? "gadget_1" : "gadget_2")}" : "";
        }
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
