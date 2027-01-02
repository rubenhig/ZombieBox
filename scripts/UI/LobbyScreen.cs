using Godot;
using System.Collections.Generic;

/// <summary>Conectando o esperando a que haya jugadores suficientes: la portada del manual, para leer mientras.</summary>
public partial class LobbyScreen : CanvasLayer
{
    private Label _status;
    private VBoxContainer _players;

    /// <summary>Se ha elegido otro personaje u otras armas.</summary>
    public System.Action Changed { get; set; } = () => { };

    public override void _Ready()
    {
        Control root = Ui.Root(this);
        VBoxContainer side = ManualCover.Build(root);
        _status = Ui.Write(side, "Entrando en la partida…", 29, Tone.Title).Wrap();
        _players = Ui.Column(side, 4);
        _players.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        Ui.Button(side, "Personalizar", () => AddChild(new LoadoutScreen { Closed = Changed })).CustomMinimumSize = new Vector2(0, 74);
        Ui.Button(side, "Cancelar", () => GetNode<NetworkSystem>("/root/NetworkSystem").Leave()).CustomMinimumSize = new Vector2(0, 74);
    }

    public void ShowPlayers(IReadOnlyCollection<string> names, int needed)
    {
        _status.Text = $"Esperando jugadores ({names.Count} de {needed})";
        Ui.Clear(_players);
        foreach (string name in names) Ui.Write(_players, name, 27, Tone.Strong);
    }
}
