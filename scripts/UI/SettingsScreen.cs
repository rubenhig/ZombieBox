using Godot;
using System;

/// <summary>Sonido, pantalla, controles y la sesión.</summary>
public partial class SettingsScreen : Control
{
    /// <summary>Si se da, aparece el botón de cerrar sesión.</summary>
    public Action Logout { get; set; }

    private static readonly (string Key, string What)[] Controls =
    {
        ("W A S D", "Moverse"), ("Shift", "Andar sin hacer ruido"), ("Ratón", "Apuntar"), ("Clic", "Disparar"), ("R", "Recargar"),
        ("Q", "Cambiar de arma"), ("1 y 2", "Colocar tus objetos"), ("E", "Usar, comprar o reanimar"), ("Tab", "Marcador"), ("Esc", "Pausa"),
    };

    public override void _Ready()
    {
        VBoxContainer page = Ui.Overlay(this, "Ajustes", "Volver", QueueFree);
        HBoxContainer columns = Ui.Row(page, 28);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer left = Ui.Card(columns, "Sonido y pantalla");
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
        Ui.Spring(left);
        if (Logout != null) Ui.Button(left, "Cerrar sesión", Logout);

        VBoxContainer right = Ui.Card(columns, "Controles");
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 28);
        grid.AddThemeConstantOverride("v_separation", 14);
        right.AddChild(grid);
        foreach (var (key, what) in Controls)
        {
            var cap = new PanelContainer { CustomMinimumSize = new Vector2(150, 0) };
            cap.AddThemeStyleboxOverride("panel", Ui.Framed(Ui.Raised, Ui.Line, 8));
            grid.AddChild(cap);
            Ui.Label(cap, key, 20, Ui.Accent, HorizontalAlignment.Center);
            Ui.Label(grid, what, 24).SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }
}
