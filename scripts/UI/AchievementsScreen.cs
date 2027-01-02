using Godot;
using System.Linq;

/// <summary>Los logros, lo que dan y algunos números.</summary>
public partial class AchievementsScreen : Control
{
    public override void _Ready()
    {
        VBoxContainer column = Ui.Overlay(this, $"Logros  {Profile.Count} / {Achievement.All.Length}", "Volver", QueueFree);
        HBoxContainer numbers = Ui.Row(column, 60);
        foreach (var (counter, what) in new[] { ("matches", "partidas"), ("wins", "ganadas"), ("kills", "bajas"), ("zombies", "zombies"), ("wave", "mejor oleada") })
        {
            VBoxContainer one = Ui.Column(numbers, 0);
            Ui.Title(one, $"{Profile.Get(counter)}", 40);
            Ui.Label(one, what, 18, Ui.Muted);
        }

        var grid = new GridContainer { Columns = 3, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        column.AddChild(grid);
        foreach (Achievement a in Achievement.All)
        {
            bool has = Profile.Has(a.Id);
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
            StyleBoxFlat box = Ui.Framed(has ? new Color("3a3320") : Ui.Surface_, has ? Ui.Accent : Ui.Line, 16);
            card.AddThemeStyleboxOverride("panel", box);
            grid.AddChild(card);
            VBoxContainer text = Ui.Column(card, 2);
            text.Alignment = BoxContainer.AlignmentMode.Center;
            string trail = Trail.All.FirstOrDefault(t => t.Unlock == a.Id)?.Title;
            Ui.Label(text, a.Title + (trail == null ? "" : $"  ·  balas: {trail.ToLower()}"), 23, has ? Ui.Accent : Ui.Muted);
            Label what = Ui.Label(text, a.Description, 19, has ? null : Ui.Muted);
            what.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        foreach (var (name, n) in Profile.Mates.OrderByDescending(m => m.Value.X + m.Value.Y).Take(2))
            Ui.Label(column, $"{name} te ha reanimado {Times(n.Y)}. Tú a {name}, {Times(n.X)}.", 18, Ui.Muted, HorizontalAlignment.Center);
    }

    private static string Times(int n) => n == 1 ? "1 vez" : $"{n} veces";
}
