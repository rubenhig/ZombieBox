using Godot;

/// <summary>Aviso, una sola vez, a quien ya jugaba con las teclas de antes: una hoja de instrucciones.</summary>
public partial class KeysNotice : Control
{
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        this.On(Surface.Desk);
        Ui.Full(this, new ColorRect { Color = new Color(Look.Deep, 0.85f) });
        AddChild(new TabStart { Page = this });
        var sheet = new PanelContainer { CustomMinimumSize = new Vector2(1000, 0) };
        Ui.Full(this, new CenterContainer()).AddChild(sheet);
        VBoxContainer page = Ui.Manual(sheet, "Han cambiado las teclas", 18, margin: 34);
        Ui.Write(page, "Las barricadas, los señuelos y las alarmas ya no están. Ahora hay aparatos y puedes llevar dos: humo, cegadora o cámara.", 25).Wrap();

        GridContainer table = Ui.Grid(page, 2, 28, 12);
        void Line(string what, params string[] keys)
        {
            HBoxContainer row = Ui.Row(table, 8);
            row.Alignment = BoxContainer.AlignmentMode.End;
            foreach (string key in keys) row.AddChild(new KeyPicture(key));
            Label said = Ui.Write(table, what, 25, Tone.Strong);
            said.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
        Line("Tus aparatos: un toque los lanza al cursor; mantén para ver antes dónde caen", KeyMap.Label("gadget_1"), KeyMap.Label("gadget_2"));
        Line("Tus armas. También con la rueda", KeyMap.Label("weapon_1"), KeyMap.Label("weapon_2"));
        Line("Disparar. Ya no se dispara con el teclado", KeyMap.ShootClick);
        Line("Apuntar el arma. Con un aparato en la mano, guardarlo sin gastarlo", KeyMap.CancelClick);
        Line("Usar, comprar y reanimar, como siempre", KeyMap.Label("interact"));

        Ui.Write(page, "Puedes cambiarlas en Ajustes.", 23, Tone.Quiet);
        Ui.Button(page, "Entendido", () =>
        {
            PlayerSettings.KeysChanged = false;
            PlayerSettings.Save();
            QueueFree();
        }, primary: true).CustomMinimumSize = new Vector2(0, 80);
    }
}
