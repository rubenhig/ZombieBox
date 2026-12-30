using Godot;
using System.Linq;

/// <summary>Los logros, lo que dan y algunos números.</summary>
public partial class AchievementsScreen : Control
{
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = Ui.Theme;
        VBoxContainer column = Ui.Dialog(this, Ui.Background, 1080);
        Ui.Label(column, $"Logros  {Profile.Count} / {Achievement.All.Length}", 40, Ui.Accent, HorizontalAlignment.Center);

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        column.AddChild(grid);
        foreach (Achievement a in Achievement.All)
        {
            bool has = Profile.Has(a.Id);
            var card = new PanelContainer { CustomMinimumSize = new Vector2(346, 76) };
            StyleBoxFlat box = Ui.Box(new Color(has ? "3d4a5c" : "1a2029"), 8, 8);
            box.BorderColor = Ui.Accent;
            box.SetBorderWidthAll(has ? 2 : 0);
            card.AddThemeStyleboxOverride("panel", box);
            grid.AddChild(card);
            var text = new VBoxContainer();
            text.AddThemeConstantOverride("separation", 0);
            card.AddChild(text);
            string trail = Trail.All.FirstOrDefault(t => t.Unlock == a.Id)?.Title;
            Ui.Label(text, a.Title + (trail == null ? "" : $"  ·  balas: {trail.ToLower()}"), 18, has ? Ui.Accent : Ui.Muted);
            Label what = Ui.Label(text, a.Description, 15, has ? null : Ui.Muted);
            what.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        Ui.Label(column, $"Partidas {Profile.Get("matches")}   ·   Ganadas {Profile.Get("wins")}   ·   Bajas {Profile.Get("kills")}   ·   Zombies {Profile.Get("zombies")}   ·   Mejor oleada {Profile.Get("wave")}", 20, null, HorizontalAlignment.Center);
        foreach (var (name, n) in Profile.Mates.OrderByDescending(m => m.Value.X + m.Value.Y).Take(2))
            Ui.Label(column, $"{name} te ha reanimado {Times(n.Y)}. Tú a {name}, {Times(n.X)}.", 18, Ui.Muted, HorizontalAlignment.Center);
        Ui.Button(column, "Volver", QueueFree, primary: true);
    }

    private static string Times(int n) => n == 1 ? "1 vez" : $"{n} veces";
}
