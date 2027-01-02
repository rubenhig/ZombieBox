using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>El plano de un mapa, con los sitios donde se empieza. Sin mapa, un interrogante: saldrá al azar.</summary>
public partial class MapPreview : Control
{
    private record Plan(Rect2 Bounds, Rect2[] Walls, Vector2[] Spawns);
    private static readonly Dictionary<string, Plan> Plans = new();

    private readonly bool _screen;
    private Plan _plan;

    public MapPreview() : this(screen: false) { }
    /// <param name="screen">En un monitor, con la luz del tubo; si no, impreso en papel.</param>
    public MapPreview(bool screen) => (_screen, MouseFilter) = (screen, MouseFilterEnum.Ignore);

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
        (Color floor, Color wall, Color start) = _screen ? (new Color(Look.Phosphor, 0.1f), Look.PhosphorDim, new Color("d8ff6a")) : (Look.Photo, Look.Ink, Look.Seal);
        if (_plan == null)
        {
            int size = (int)(Size.Y * 0.6f);
            Font font = _screen ? Look.Terminal : Look.Bold;
            DrawString(font, new Vector2(0, Size.Y / 2 + size * 0.34f), "?", HorizontalAlignment.Center, Size.X, size, wall);
            return;
        }
        float scale = Mathf.Min(Size.X / _plan.Bounds.Size.X, Size.Y / _plan.Bounds.Size.Y);
        Vector2 origin = (Size - _plan.Bounds.Size * scale) / 2;
        DrawRect(new Rect2(origin, _plan.Bounds.Size * scale), floor);
        foreach (Rect2 w in _plan.Walls) DrawRect(new Rect2(origin + w.Position * scale, w.Size * scale), wall);
        foreach (Vector2 spawn in _plan.Spawns) DrawCircle(origin + spawn * scale, Mathf.Max(2.5f, Size.Y / 50), start, true, -1, true);
    }
}
