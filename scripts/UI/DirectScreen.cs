using Godot;
using System;

/// <summary>Entrar en un servidor suelto por su dirección, por ejemplo en la red de casa.</summary>
public partial class DirectScreen : Control
{
    public Action<string, string, string> Connect { get; set; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = Ui.Theme;
        VBoxContainer column = Ui.Dialog(this, new Color(0, 0, 0, 0.7f), 620);
        Ui.Label(column, "Conexión directa", 40, Ui.Accent, HorizontalAlignment.Center);
        Label note = Ui.Label(column, "Aquí no cuentan ni las estadísticas ni los logros de tu cuenta.", 20, Ui.Muted, HorizontalAlignment.Center);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        LineEdit name = Ui.Field(column, "Tu nombre", PlayerSettings.Name, "Jugador", 16);
        HBoxContainer server = Ui.Row(column, 16);
        LineEdit address = Ui.Field(server, "Dirección del servidor", PlayerSettings.Address, "127.0.0.1", 253);
        LineEdit port = Ui.Field(server, "Puerto", PlayerSettings.Port.ToString(), "7777", 5);
        ((Control)port.GetParent()).SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        port.CustomMinimumSize = new Vector2(130, 54);
        void Go() => Connect(name.Text, address.Text, port.Text);
        foreach (LineEdit field in new[] { name, address, port }) field.TextSubmitted += _ => Go();
        Ui.Button(column, "Conectar", Go, primary: true);
        Ui.Button(column, "Volver", QueueFree);
    }
}
