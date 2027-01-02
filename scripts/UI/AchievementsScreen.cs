using Godot;
using System.Linq;

/// <summary>Los logros, lo que dan y algunos números.</summary>
public partial class AchievementsScreen : Control
{
    public override void _Ready()
    {
        Ui.Overlay(this, "Logros", "Volver", QueueFree);

        VBoxContainer file = Ui.Folder(this, "Expediente", 48, 106, 420, 950, 14);
        Ui.Write(file, $"{Profile.Count} / {Achievement.All.Length}", 84, Tone.Title, HorizontalAlignment.Center);
        Ui.Write(file, "logros conseguidos", 25, Tone.Quiet, HorizontalAlignment.Center);
        foreach (var (counter, what) in new[] { ("matches", "Partidas"), ("wins", "Ganadas"), ("kills", "Bajas"), ("zombies", "Zombies"), ("wave", "Mejor oleada") })
            HomePage.Entry(file, what).Text = $"{Profile.Get(counter)}";
        Ui.Spring(file);
        foreach (var (name, n) in Profile.Mates.OrderByDescending(m => m.Value.X + m.Value.Y).Take(2))
            Ui.Write(file, $"{name} te ha reanimado {Times(n.Y)}. Tú a {name}, {Times(n.X)}.", 23).Wrap();

        GridContainer grid = Ui.Put(this, Ui.Grid(null, 3, 14, 14), 494, 146, 1378, 910);
        foreach (Achievement a in Achievement.All) Card(grid, a, Profile.Has(a.Id));
    }

    /// <summary>Conseguido, un papel con su sello; si no, un hueco. Lo dice también escrito.</summary>
    private static void Card(Node grid, Achievement a, bool has)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        StyleBoxFlat box = has ? Look.PaperSheet() : Look.Hollow();
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (20, 16, 10, 10);
        grid.AddChild(card);
        VBoxContainer text = Ui.Panel(card, box, has ? Surface.Paper : Surface.Desk, 2);
        HBoxContainer top = Ui.Row(text, 8);
        Ui.Write(top, a.Title, 28, has ? Tone.Title : Tone.Strong).Stretch();
        if (has) top.AddChild(new Stamp("Hecho", 19, 5) { SizeFlagsVertical = SizeFlags.ShrinkCenter });
        Label what = Ui.Write(text, a.Description, 23, has ? Tone.Normal : Tone.Quiet).Wrap();
        what.SizeFlagsVertical = SizeFlags.ExpandFill;
        if (Trail.All.FirstOrDefault(t => t.Unlock == a.Id) is not { } trail) return;
        HBoxContainer prize = Ui.Row(text, 8);
        if (trail.Color is { } color) prize.AddChild(new Pilot { Color = color });
        Ui.Write(prize, $"Balas: {trail.Title.ToLower()}", 22, Tone.Strong);
    }

    private static string Times(int n) => n == 1 ? "1 vez" : $"{n} veces";
}
