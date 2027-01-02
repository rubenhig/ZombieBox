using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Sonido, pantalla, teclas y la sesión. Lo que se cambia vale al momento.</summary>
public partial class SettingsScreen : Control
{
    /// <summary>Si se da, aparece el botón de cerrar sesión.</summary>
    public Action Logout { get; set; }

    private const string Help = "Arrastra las teclas encendidas para moverlas todas juntas. Pulsa una para cambiarla.";

    private KeyboardView _keyboard;
    private Label _message;
    private Button _mouse, _hold;
    /// <summary>La que se mantiene pulsada o, si se prefiere, se pulsa una vez para empezar y otra para dejarlo.</summary>
    private static readonly GameKey Held = KeyMap.All.First(k => k.Action == "aim");
    private readonly Dictionary<string, (Button Tile, Label Key)> _tiles = new();

    public override void _Ready()
    {
        Keyboard.Forget();
        Ui.Overlay(this, "Ajustes", "Volver", QueueFree);

        VBoxContainer left = Ui.Well(this, 48, 126, 430, 930, 20);
        Ui.Write(left, "Sonido y pantalla", 30, Tone.Title);
        Ui.VolumeSlider(left);
        Button full = Ui.Button(left, "", () => { });
        void Tell() => full.Text = PlayerSettings.Fullscreen ? "Pantalla completa: sí" : "Pantalla completa: no";
        full.Pressed += () =>
        {
            PlayerSettings.Fullscreen = !PlayerSettings.Fullscreen;
            PlayerSettings.Save();
            PlayerSettings.ApplyWindow();
            Tell();
        };
        Tell();
        if (LaunchOptions.View3D) QualityButton(left);
        Button shake = Ui.Button(left, "", () => { });
        void TellShake() => shake.Text = PlayerSettings.Shake ? "Sacudidas de cámara: sí" : "Sacudidas de cámara: no";
        shake.Pressed += () =>
        {
            PlayerSettings.Shake = !PlayerSettings.Shake;
            PlayerSettings.Save();
            TellShake();
        };
        TellShake();
        CameraOptions.Add(left);
        Ui.Spring(left);
        if (Logout != null) Ui.Button(left, "Cerrar sesión", Logout);

        // El teclado, con su pantalla: dice qué se está cambiando.
        VBoxContainer desk = Ui.Panel(Ui.Put(this, new PanelContainer(), 506, 126, 1366, 486), Look.Bezel(small: false), Surface.Desk, 12);
        var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        desk.AddChild(strip);
        _message = Ui.Write(Ui.Panel(strip, Look.Flat(Look.Glass, 8, 4), Surface.Screen), Help, 31, Tone.Normal, HorizontalAlignment.Center);
        _keyboard = new KeyboardView { Dragged = (map, done) => Use(map, done), Picked = Pick };
        desk.AddChild(_keyboard);

        HBoxContainer block = Ui.Put(this, Ui.Row(null, 14), 506, 626, 1366, 71);
        Ui.Button(block, "«", () => Use(PlayerSettings.Keys.Moved(-1))).TooltipText = "Mover todas a la izquierda";
        Ui.Button(block, "»", () => Use(PlayerSettings.Keys.Moved(1))).TooltipText = "Mover todas a la derecha";
        Ui.Button(block, "Por defecto", () => Use(KeyMap.Default));
        Ui.Button(block, "Zurdos", () => Use(KeyMap.LeftHanded));
        _mouse = Ui.Button(block, "", () =>
        {
            PlayerSettings.SwapMouse = !PlayerSettings.SwapMouse;
            Use(PlayerSettings.Keys);
        });
        _hold = Ui.Button(block, "", () =>
        {
            PlayerSettings.AimToggles = !PlayerSettings.AimToggles;
            Use(PlayerSettings.Keys);
        });
        foreach (Button option in new[] { _mouse, _hold }) option.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // También las que no salen en el dibujo, como las flechas.
        var sheet = Ui.Put(this, new PanelContainer(), 506, 712, 1366, 344);
        VBoxContainer list = Ui.Manual(sheet, "Qué hace cada tecla", 10, margin: 12);
        GridContainer grid = Ui.Grid(list, 4, 10, 6);
        grid.SizeFlagsVertical = SizeFlags.ExpandFill;
        foreach (GameKey k in KeyMap.All) _tiles[k.Action] = Tile(grid, k);
        Ui.Write(list, "El otro botón del ratón también apunta  ·  Esc es la pausa  ·  En los menús se pulsa siempre con el botón izquierdo", 20, Tone.Quiet, HorizontalAlignment.Center);
        Refresh();
    }

    /// <summary>La de la vista 3D: automática o una fija.</summary>
    private static void QualityButton(Node parent)
    {
        Button button = Ui.Button(parent, "", () => { });
        void Tell() => button.Text = "Calidad: " + (PlayerSettings.Quality < 0 ? "automática" : Quality.All[PlayerSettings.Quality].Name);
        button.Pressed += () =>
        {
            PlayerSettings.Quality = PlayerSettings.Quality == Quality.All.Length - 1 ? -1 : PlayerSettings.Quality + 1;
            PlayerSettings.Save();
            View3D.Current?.Quality.Choose();
            Tell();
        };
        Tell();
        Ui.Write(parent, "F3 cambia entre 3D y 2D, y F4 enseña los fps", 22, Tone.Quiet).Wrap();
    }

    private (Button, Label) Tile(Node parent, GameKey k)
    {
        Button tile = Ui.Tile(parent, new Vector2(0, 50), false, () => Pick(k.Action));
        tile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        HBoxContainer row = Ui.Row(Ui.Full(tile, Ui.Margin(null, 14, 0)));
        Label key = Ui.Write(row, "", 22, Tone.Loud);
        key.CustomMinimumSize = new Vector2(70, 0);
        Label title = Ui.Write(row, k.Title, 20);
        foreach (Label label in new[] { key, title }) label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return (tile, key);
    }

    /// <summary>Espera la tecla nueva de esa acción. Pulsarla otra vez lo deja.</summary>
    private void Pick(string action)
    {
        _keyboard.Chosen = _keyboard.Chosen == action ? null : action;
        Say(_keyboard.Chosen == null ? Help : $"Pulsa la tecla nueva para «{Title(action)}»  ·  Esc para dejarla como está", _keyboard.Chosen != null);
        Refresh();
    }

    private static string Title(string action) => KeyMap.All.First(k => k.Action == action).Title;

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (_keyboard.Chosen is { } action)
        {
            GetViewport().SetInputAsHandled();
            _keyboard.Chosen = null;
            if (key.PhysicalKeycode == Key.Escape) { Say(Help); Refresh(); return; }
            string name = Keyboard.Label(key.PhysicalKeycode);
            if (!KeyMap.CanUse(key.PhysicalKeycode)) { Say($"{name} no se puede usar", true); Refresh(); return; }
            Use(PlayerSettings.Keys.With(action, key.PhysicalKeycode, out GameKey other));
            Say(other == null ? $"«{Title(action)}» es ahora {name}"
                : $"{name} era de «{other.Title}»: se han cambiado, y ahora es {KeyMap.Label(other.Action)}", true);
        }
        else if (key.PhysicalKeycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled(); // que no cierre también la pausa
            QueueFree();
        }
    }

    private void Use(KeyMap map, bool save = true)
    {
        PlayerSettings.Keys = map;
        map.Apply();
        if (save) PlayerSettings.Save();
        _keyboard.Chosen = null;
        Say(Help);
        Refresh();
    }

    private void Say(string text, bool important = false)
    {
        _message.Text = text;
        _message.ThemeTypeVariation = important ? Tone.Loud : Tone.Normal;
    }

    private void Refresh()
    {
        _keyboard.Map = PlayerSettings.Keys;
        _keyboard.QueueRedraw();
        _mouse.Text = PlayerSettings.SwapMouse ? "Disparar: botón derecho" : "Disparar: botón izquierdo";
        _hold.Text = $"{Held.Short}: {(PlayerSettings.AimToggles ? "alternar" : "mantener")}";
        foreach (var (action, (tile, key)) in _tiles)
        {
            key.Text = KeyMap.Label(action);
            Ui.Choose(tile, action == _keyboard.Chosen);
        }
    }
}
