using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un mapa en pequeño. Sin mapa, un interrogante: saldrá al azar.</summary>
public partial class MapPreview : Control
{
    private record Plan(Rect2 Bounds, Rect2[] Walls, Vector2[] Spawns);
    private static readonly Dictionary<string, Plan> Plans = new();

    private Plan _plan;

    public MapPreview() => MouseFilter = MouseFilterEnum.Ignore;

    public void Show(string map)
    {
        _plan = string.IsNullOrEmpty(map) ? null : Read(map);
        QueueRedraw();
    }

    private static Plan Read(string map)
    {
        if (Plans.TryGetValue(map, out Plan known)) return known;
        var level = GD.Load<PackedScene>(MapInfo.Get(map).Path).Instantiate<Level>();
        Plan plan = level.Bounds is { } bounds ? new Plan(bounds, level.Visibility.Walls.ToArray(), level.PlayerSpawns.ToArray()) : null;
        level.Free();
        return Plans[map] = plan;
    }

    public override void _Draw()
    {
        if (_plan == null)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color("070a0e"));
            int size = (int)(Size.Y * 0.6f);
            DrawString(Ui.Heavy, new Vector2(0, Size.Y / 2 + size * 0.36f), "?", HorizontalAlignment.Center, Size.X, size, Ui.Muted);
            return;
        }
        float scale = Mathf.Min(Size.X / _plan.Bounds.Size.X, Size.Y / _plan.Bounds.Size.Y);
        Vector2 origin = (Size - _plan.Bounds.Size * scale) / 2;
        DrawRect(new Rect2(origin, _plan.Bounds.Size * scale), new Color("6f5439"));
        foreach (Rect2 wall in _plan.Walls) DrawRect(new Rect2(origin + wall.Position * scale, wall.Size * scale), new Color("1d242e"));
        foreach (Vector2 spawn in _plan.Spawns) DrawCircle(origin + spawn * scale, Mathf.Max(1.5f, Size.Y / 60), Ui.Accent);
    }
}
