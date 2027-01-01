using Godot;
using System;

/// <summary>Lo que se puede hacer sin cuenta.</summary>
public partial class OfflinePage : Control
{
    public Action SinglePlayer { get; set; }
    public Action<RoomSettings> Practice { get; set; }
    public Action Back { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer page = Ui.Screen(this, 36);
        Ui.Spring(page);
        page.AddChild(new Logo(13));
        VBoxContainer column = Ui.Column(page, 14);
        column.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        HomePage.Play(column, new ModeIcon(GameMode.LastStanding), "Practicar con bots", "Cualquier modo y mapa, sin conexión", () => AddChild(new PracticeScreen { Start = Practice }), primary: true);
        HomePage.Play(column, new ModeIcon(GameMode.Zombies), "Zombies en solitario", "Aguanta todas las oleadas que puedas", () => SinglePlayer());
        HomePage.Play(column, null, "Personalizar", "Tu personaje, tus armas y tus aparatos", () => AddChild(new LoadoutScreen()));
        HomePage.Play(column, null, "Logros", $"{Profile.Count} de {Achievement.All.Length}", () => AddChild(new AchievementsScreen()));
        HomePage.Play(column, null, "Ajustes", "Sonido, pantalla y controles", () => AddChild(new SettingsScreen()));
        Ui.Spring(page);
        HBoxContainer bottom = Ui.Row(page, 16);
        Ui.Small(bottom, "Entrar con mi cuenta", () => Back());
        Ui.Small(bottom, "Salir", () => GetTree().Quit());
        Ui.Spring(bottom);
    }
}
