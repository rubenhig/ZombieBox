using Godot;

/// <summary>Aviso, una sola vez, a quien ya jugaba con las teclas de antes.</summary>
public partial class KeysNotice : Control
{
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = Ui.Theme;
        VBoxContainer column = Ui.Dialog(this, new Color(Ui.Background, 0.85f), 760);
        Ui.Title(column, "Han cambiado las teclas", 38, Ui.Accent, HorizontalAlignment.Center);
        Ui.Label(column, "Las barricadas, los señuelos y las alarmas ya no están.\nAhora hay aparatos y puedes llevar dos: humo, cegadora o cámara.", 22, null, HorizontalAlignment.Center);

        var table = new GridContainer { Columns = 2 };
        table.AddThemeConstantOverride("h_separation", 28);
        table.AddThemeConstantOverride("v_separation", 14);
        column.AddChild(table);
        void Line(string key, string what)
        {
            Label keys = Ui.Title(table, key, 24, Ui.Accent, HorizontalAlignment.Right);
            (keys.Uppercase, keys.CustomMinimumSize) = (false, new Vector2(200, 0)); // «Q Y F» parecerían tres
            Ui.Label(table, what, 22);
        }
        Line($"{KeyMap.Label("gadget_1")} y {KeyMap.Label("gadget_2")}", "Tus aparatos: un toque los lanza al cursor; mantén para ver antes dónde caen");
        Line($"{KeyMap.Label("weapon_1")}, {KeyMap.Label("weapon_2")} o la rueda", "Tus armas");
        Line(KeyMap.ShootClick, "Disparar. Ya no se dispara con el teclado");
        Line(KeyMap.CancelClick, "Apuntar el arma. Con un aparato en la mano, guardarlo sin gastarlo");
        Line(KeyMap.Label("interact"), "Usar, comprar y reanimar, como siempre");

        Ui.Label(column, "Puedes cambiarlas en Ajustes.", 20, Ui.Muted, HorizontalAlignment.Center);
        Ui.Button(column, "Entendido", () =>
        {
            PlayerSettings.KeysChanged = false;
            PlayerSettings.Save();
            QueueFree();
        }, primary: true);
    }
}
