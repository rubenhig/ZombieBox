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
        Ui.Page(this);
        Photos.Prepare();
        (Studio studio, Label subject) = HomePage.MainMonitor(this, 48, 36, 1150, 860);
        subject.Text = "SIN CONEXIÓN\nEL OTRO NO LO NOTA";
        void Dressed() => studio.Dress(PlayerSettings.Skin, LoadoutScreen.Catalog[PlayerSettings.Loadout.First]);
        Ui.Put(this, Ui.Button(null, "Entrar con mi cuenta", () => Back()), 48, 945, 340, 72);
        Ui.Put(this, Ui.Button(null, "Salir", () => GetTree().Quit()), 998, 945, 200, 72);

        float y = 36;
        void Key(string title, string what, Action pressed, float height, int size, bool primary = false)
        {
            Ui.Put(this, Ui.BigKey(null, title, what, pressed, size, primary).Key, 1238, y, 634, height);
            y += height + 26;
        }
        Key("Practicar con bots", "Cualquier modo y mapa, sin conexión", () => AddChild(new PracticeScreen { Start = Practice }), 220, 56, primary: true);
        Key("Zombies en solitario", "Aguanta todas las oleadas que puedas", () => SinglePlayer(), 164, 42);
        Key("Personalizar", "Tu personaje, tu arma y tus aparatos", () => AddChild(new LoadoutScreen { Closed = Dressed }), 164, 42);
        Key("Logros", $"{Profile.Count} de {Achievement.All.Length}", () => AddChild(new AchievementsScreen()), 164, 42);
        Key("Ajustes", "Sonido, pantalla y controles", () => AddChild(new SettingsScreen()), 164, 42);
    }
}
