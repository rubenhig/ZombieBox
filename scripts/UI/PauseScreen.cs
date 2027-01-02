using Godot;
using System;
using System.Linq;

/// <summary>La pausa: la partida no se para, así que detrás se sigue viendo.</summary>
public partial class PauseScreen : Control
{
    public Func<SessionSystem> Session { get; set; }
    public Action LoadoutChanged { get; set; } = () => { };
    public Action Leave { get; set; } = () => { };
    /// <summary>Si se ha venido de una sala, se vuelve a ella.</summary>
    public bool InRoom { get; set; }

    private Button _change;
    private VBoxContainer _mutes;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
        VBoxContainer sheet = Ui.Dialog(this, new Color(Look.Deep, 0.55f), 520, Surface.Paper);
        Ui.Write(sheet, "Pausa", 54, Tone.Title, HorizontalAlignment.Center);
        Ui.Write(sheet, "La partida sigue en marcha", 24, Tone.Alert, HorizontalAlignment.Center);
        Ui.Button(sheet, "Seguir jugando", () => Visible = false, primary: true).CustomMinimumSize = new Vector2(0, 84);
        _change = Ui.Button(sheet, "Cambiar de arma", () => AddChild(new LoadoutScreen { Note = "El arma cambia en tu próxima vida; el personaje, al volver a entrar.", Closed = () => LoadoutChanged() }));
        Ui.Button(sheet, "Ajustes", () => AddChild(new SettingsScreen()));
        Ui.VolumeSlider(sheet);
        _mutes = Ui.Column(sheet, 8);
        Ui.Button(sheet, InRoom ? "Volver a la sala" : "Salir al menú", Leave);
        VisibilityChanged += () =>
        {
            if (!Visible) return;
            _change.Visible = Session()?.Mode?.FixedLoadout == null;
            FillMutes();
        };
    }

    /// <summary>Un botón por compañero que marca, para dejar de ver y oír sus marcas. Los bots, con número negativo, no marcan.</summary>
    private void FillMutes()
    {
        Ui.Clear(_mutes);
        if (Session() is not { LocalPlayer: { Team: not 0 } me } session) return;
        foreach (Player mate in session.Players.Where(p => p != me && p.IsMate(me) && p.PeerId > 0))
        {
            (int id, string name) = (mate.PeerId, mate.DisplayName);
            string Text() => session.Marks.IsMuted(id) ? $"Volver a ver las marcas de {name}" : $"Silenciar las marcas de {name}";
            Button button = null;
            button = Ui.Small(_mutes, Text(), () =>
            {
                session.Marks.Mute(id, !session.Marks.IsMuted(id));
                button.Text = Text();
            });
        }
    }
}
