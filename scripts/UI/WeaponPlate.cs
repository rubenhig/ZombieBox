using Godot;

/// <summary>El arma: su foto, su nombre y las balas en grande. Recargar se ve en la barra de abajo, y acabar, en un golpe del número.</summary>
public partial class WeaponPlate : VBoxContainer
{
    private readonly Label _name, _ammo, _full, _other, _key;
    private readonly PanelContainer _plate;
    private readonly Control _picture, _swap;
    private readonly ColorRect _reload;
    /// <summary>Casi todas son oscuras, como la placa.</summary>
    public static readonly Color Bright = new(1.7f, 1.62f, 1.55f);
    private WeaponData _shown;
    private int _had;
    private bool _reloading, _low;
    private float _pop, _beat;

    public WeaponPlate()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 8);
        HBoxContainer swap = Ui.Row(this, 8);
        _swap = swap;
        swap.Alignment = AlignmentMode.End;
        _key = Plates.KeyTag(swap, "", size: 22);
        _other = Ui.Write(swap, "", 24, Tone.Strong).Outlined();

        HBoxContainer row = Plates.Plate(this, separation: 10);
        _plate = row.GetParent<PanelContainer>();
        _plate.CustomMinimumSize = new Vector2(370, 108);
        VBoxContainer left = Ui.Column(row, 0);
        left.Alignment = AlignmentMode.Center;
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddChild(_picture = new Control { CustomMinimumSize = new Vector2(126, 52), MouseFilter = MouseFilterEnum.Ignore });
        _name = Ui.Write(left, "", 24, Tone.Strong).Stretch();
        HBoxContainer count = Ui.Row(row, 6);
        _ammo = Plates.Number(count, "", 76);
        _full = Ui.Write(count, "", 34, Tone.Quiet);
        _full.SizeFlagsVertical = SizeFlags.ShrinkEnd;

        // Sobre el borde de abajo, para que la placa no cambie de tamaño.
        var line = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _plate.AddChild(line);
        line.AddChild(_reload = new ColorRect { Color = Look.Phosphor, MouseFilter = MouseFilterEnum.Ignore });
        _reload.SetAnchorsPreset(LayoutPreset.BottomLeft);
        (_reload.OffsetTop, _reload.OffsetBottom) = (4, 11);
    }

    public void Show(WeaponHolder guns, int tick, double delta)
    {
        WeaponData gun = guns.Current;
        if (gun != _shown)
        {
            _shown = gun;
            _name.Text = gun.DisplayName;
            _full.Text = $"/ {gun.MagazineSize}";
            Ui.Clear(_picture);
            Ui.Full(_picture, Photos.Gun(gun)).Modulate = Bright;
            (_had, _reloading) = (guns.Ammo, guns.Reloading);
        }
        bool two = guns.Carried.Count == 2;
        _swap.Visible = two;
        if (two)
        {
            _key.Text = KeyMap.Label($"weapon_{(guns.Index == guns.Carried.First ? 2 : 1)}");
            _other.Text = guns.Weapons[guns.Carried.Other(guns.Index)].DisplayName;
        }
        if (_reloading && !guns.Reloading && guns.Ammo > _had) _pop = 1;
        (_had, _reloading) = (guns.Ammo, guns.Reloading);
        _pop = Mathf.MoveToward(_pop, 0, (float)delta * 5);

        bool low = !guns.Reloading && guns.Ammo <= gun.MagazineSize / 4;
        _beat = low || guns.Reloading ? _beat + (float)delta : 0;
        _ammo.Text = guns.Ammo.ToString();
        _ammo.PivotOffset = _ammo.Size / 2;
        _ammo.Scale = Vector2.One * (1 + 0.28f * _pop * _pop);
        _ammo.Modulate = guns.Reloading ? new Color(1, 1, 1, 0.45f) : low ? Ui.Danger.Lerp(Colors.White, 0.25f + 0.25f * Mathf.Cos(_beat * 8)) : Colors.White.Lerp(Look.Phosphor, _pop);
        if (low != _low)
        {
            StyleBoxFlat box = Look.Plate();
            if (low) box.BorderColor = Ui.Danger;
            _plate.AddThemeStyleboxOverride("panel", box);
            _low = low;
        }
        _reload.Visible = guns.Reloading;
        _reload.AnchorRight = guns.ReloadProgress(tick);
        string name = guns.Reloading ? "Recargando" : gun.DisplayName;
        if (_name.Text != name) _name.Text = name;
    }
}
