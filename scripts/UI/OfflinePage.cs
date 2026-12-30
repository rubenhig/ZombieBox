using Godot;
using System;

/// <summary>Lo que se puede hacer sin cuenta.</summary>
public partial class OfflinePage : Control
{
    public Action<string> Say { get; set; }
    public Action SinglePlayer { get; set; }
    public Action Direct { get; set; }
    public Action Back { get; set; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer column = Ui.Card(Ui.Full(this, new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }), "", 560);
        Ui.Label(column, "ZombieBox", 72, Ui.Accent, HorizontalAlignment.Center);
        Ui.Button(column, "Un jugador (Zombies)", () => SinglePlayer(), primary: true);
        Ui.Button(column, "Conexión directa", () => Direct());
        Ui.Button(column, "Personalizar", () => AddChild(new LoadoutScreen()));
        Ui.Button(column, $"Logros ({Profile.Count} de {Achievement.All.Length})", () => AddChild(new AchievementsScreen()));
        Ui.VolumeSlider(column);
        Ui.Button(column, "Entrar con mi cuenta", () => Back());
        Ui.Button(column, "Salir", () => GetTree().Quit());
    }
}
