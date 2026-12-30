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
        column.AddChild(new Logo(8) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter });
        _status = Ui.Label(column, "Entrando en la partida…", 26, null, HorizontalAlignment.Center);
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
