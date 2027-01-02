using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Dibuja puertas, armas en pared, ventajas y la caja, con su precio.</summary>
public partial class ShopView : Node2D
{
    private static readonly Color DoorFill = new("6b4a2f"), DoorEdge = new("c79a63"), Dark = new(0.08f, 0.09f, 0.11f, 0.85f);

    public SessionSystem Session { get; set; }
    public List<Station> Stations { get; set; } = new();
    /// <summary>Puertas y letreros van por encima de la niebla, como las paredes. Lo demás, en el suelo.</summary>
    public bool Above { get; set; }

    public override void _Ready()
    {
        if (Above) ZIndex = FogOverlay.Layer + 1;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public override void _Process(double delta) { if (View3D.Current == null) QueueRedraw(); } // en 3D no se ve

    public override void _Draw()
    {
        GameStateManager state = Session.GameState;
        foreach (Station s in Stations.Where(s => Shop.IsActive(s, state.Doors, state.BoxSpot)))
            if (Above) DrawAbove(s);
            else DrawOnFloor(s);
    }

    private void DrawAbove(Station s)
    {
        switch (s.Kind)
        {
            case StationKind.Door:
                DrawRect(s.Area, DoorFill);
                DrawRect(s.Area.Grow(-3), DoorEdge, false, 5);
                Tag(s.Center, $"{s.Price}", Colors.White);
                break;
            case StationKind.Weapon: Tag(s.Center + Below, $"{LoadoutScreen.Catalog[s.Value].DisplayName} {s.Price}", Colors.White); break;
            case StationKind.Perk: Tag(s.Center + Below, $"{PerkOf(s).Title} {s.Price}", PerkOf(s).Color); break;
            case StationKind.Box: Tag(s.Center + Below, $"Caja {s.Price}", Ui.Accent); break;
        }
    }

    private static readonly Vector2 Below = new(0, 40);
    private static PerkInfo PerkOf(Station s) => PerkInfo.All.First(p => (int)p.Perk == s.Value);

    private void DrawOnFloor(Station s)
    {
        switch (s.Kind)
        {
            case StationKind.Weapon:
                WeaponData weapon = LoadoutScreen.Catalog[s.Value];
                DrawRect(s.Area, Dark);
                DrawRect(s.Area, new Color("d9dde2"), false, 3);
                DrawRect(new Rect2(s.Center - new Vector2(16, weapon.BarrelWidth / 2 + 1), new Vector2(32, weapon.BarrelWidth + 4)), new Color("d9dde2"));
                break;
            case StationKind.Perk:
                PerkInfo perk = PerkOf(s);
                DrawCircle(s.Center, 24, Dark);
                DrawArc(s.Center, 22, 0, Mathf.Tau, 32, perk.Color, 5);
                DrawCircle(s.Center, 9, perk.Color);
                break;
            case StationKind.Box:
                float glow = 0.6f + 0.4f * Mathf.Sin(Time.GetTicksMsec() / 250f);
                DrawRect(s.Area.Grow(6), new Color(Ui.Accent, 0.25f * glow));
                DrawRect(s.Area, new Color("4a3a78"));
                DrawRect(s.Area, Ui.Accent, false, 4);
                Tag(s.Center, "?", Ui.Accent, 30);
                break;
        }
    }

    private void Tag(Vector2 center, string text, Color color, int size = 17)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 box = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        Vector2 at = center + new Vector2(-box.X / 2, box.Y / 3);
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 6, Colors.Black);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
