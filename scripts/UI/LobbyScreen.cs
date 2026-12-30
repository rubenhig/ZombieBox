using Godot;
using System.Collections.Generic;

/// <summary>Sala: conectando o esperando a que haya jugadores suficientes.</summary>
public partial class LobbyScreen : CanvasLayer
{
    private Label _status;
    private VBoxContainer _players;

    /// <summary>Se ha elegido otro personaje u otras armas.</summary>
    public System.Action Changed { get; set; } = () => { };

    public override void _Ready()
    {
        VBoxContainer column = Ui.Dialog(Ui.Root(this), Ui.Background, 560);
        Ui.Label(column, "ZombieBox", 48, Ui.Accent, HorizontalAlignment.Center);
        _status = Ui.Label(column, $"Conectando a {GetNode<NetworkSystem>("/root/NetworkSystem").Address}…", 26, null, HorizontalAlignment.Center);
        _players = new VBoxContainer();
        column.AddChild(_players);
        Ui.Button(column, "Personalizar", () => AddChild(new LoadoutScreen { Closed = Changed }));
        Ui.Button(column, "Cancelar", () => GetNode<NetworkSystem>("/root/NetworkSystem").Leave());
    }

    public void ShowPlayers(IReadOnlyCollection<string> names, int needed)
    {
        _status.Text = $"Esperando jugadores ({names.Count} de {needed})";
        Ui.Clear(_players);
        foreach (string name in names) Ui.Label(_players, name, 24, Ui.Muted, HorizontalAlignment.Center);
    }
}
