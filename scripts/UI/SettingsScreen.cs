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
    private Button _mouse, _aim;
    private readonly Dictionary<string, (Button Tile, Label Key)> _tiles = new();

    public override void _Ready()
    {
        Keyboard.Forget();
        VBoxContainer page = Ui.Overlay(this, "Ajustes", "Volver", QueueFree);
        HBoxContainer columns = Ui.Row(page, 28);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer left = Ui.Card(columns, "Sonido y pantalla", 440);
        left.AddThemeConstantOverride("separation", 24);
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

        VBoxContainer right = Ui.Card(columns, "Controles");
        right.AddThemeConstantOverride("separation", 16);
        _keyboard = new KeyboardView { Dragged = (map, done) => Use(map, done), Picked = Pick };
        right.AddChild(_keyboard);
        _message = Ui.Label(right, Help, 20, Ui.Muted, HorizontalAlignment.Center);

        HBoxContainer block = Ui.Row(right);
        Ui.Button(block, "«", () => Use(PlayerSettings.Keys.Moved(-1)));
        Ui.Button(block, "»", () => Use(PlayerSettings.Keys.Moved(1)));
        Ui.Button(block, "Por defecto", () => Use(KeyMap.Default));
        Ui.Button(block, "Zurdos", () => Use(KeyMap.LeftHanded));
        _mouse = Ui.Button(block, "", () =>
        {
            PlayerSettings.SwapMouse = !PlayerSettings.SwapMouse;
            Use(PlayerSettings.Keys);
        });
        _aim = Ui.Button(block, "", () =>
        {
            PlayerSettings.AimToggles = !PlayerSettings.AimToggles;
            Use(PlayerSettings.Keys);
        });
        foreach (Button option in new[] { _mouse, _aim }) option.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // También las que no salen en el dibujo, como las flechas.
        var grid = new GridContainer { Columns = 4, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        right.AddChild(grid);
        foreach (GameKey k in KeyMap.All) _tiles[k.Action] = Tile(grid, k);
        Ui.Label(right, "El otro botón del ratón también apunta  ·  Esc es la pausa  ·  En los menús se pulsa siempre con el botón izquierdo", 18, Ui.Muted, HorizontalAlignment.Center);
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
        Ui.Label(parent, "F3 cambia entre 3D y 2D, y F4 enseña los fps", 18, Ui.Muted).AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    private (Button, Label) Tile(Node parent, GameKey k)
    {
        Button tile = Ui.Tile(parent, new Vector2(0, 54), false, () => Pick(k.Action));
        tile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var margin = Ui.Full(tile, new MarginContainer { MouseFilter = MouseFilterEnum.Ignore });
        foreach (string side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 14);
        HBoxContainer row = Ui.Row(margin);
        row.MouseFilter = MouseFilterEnum.Ignore;
        Label key = Ui.Label(row, "", 20, Ui.Accent);
        key.CustomMinimumSize = new Vector2(66, 0);
        Label title = Ui.Label(row, k.Title, 18);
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
        _message.AddThemeColorOverride("font_color", important ? Ui.Accent : Ui.Muted);
    }

    private void Refresh()
    {
        _keyboard.Map = PlayerSettings.Keys;
        _keyboard.QueueRedraw();
        _mouse.Text = PlayerSettings.SwapMouse ? "Disparar: botón derecho" : "Disparar: botón izquierdo";
        _aim.Text = PlayerSettings.AimToggles ? "Apuntar: alternar" : "Apuntar: mantener";
        foreach (var (action, (tile, key)) in _tiles)
        {
            key.Text = KeyMap.Label(action);
            Ui.Choose(tile, action == _keyboard.Chosen);
        }
    }
}
