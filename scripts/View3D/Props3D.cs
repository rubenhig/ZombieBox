using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Lo que hay en el mapa además de paredes y gente: barricadas, bidones, puertas y la tienda de Zombies.</summary>
public partial class Props3D : Node3D
{
    private static readonly Color Wood = new("8a5a2b"), Plank = new("b98246"), Iron = new("3b434d"), Red = new("c4392f"), Violet = new("5a468f");

    private static readonly StringName Base = "base", Clarity = "clarity", Flash = "flash", Glow = "glow";

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private class Piece { public Node3D Node; public ShaderMaterial Material; }
    private readonly Dictionary<Barricade, Piece> _blocks = new();
    private readonly Dictionary<Station, Piece> _stations = new();
    private MeshInstance3D _ghost;
    private StandardMaterial3D _ghostPaint;
    private Level _level;
    private float _time;

    public override void _Ready()
    {
        ProcessPriority = 12;
        _ghostPaint = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AddChild(_ghost = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = _ghostPaint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
    }

    private Piece Make(Mesh mesh, Vector2 at, float turn = 0)
    {
        ShaderMaterial material = View.Material("prop");
        // Como en 2D, van por encima de la niebla: se sabe que están.
        material.SetShaderParameter("readable", 1);
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = Space3D.At(at), Rotation = new Vector3(0, -turn, 0) };
        AddChild(node);
        return new Piece { Node = node, Material = material };
    }

    private void Drop(Piece piece)
    {
        View.Forget(piece.Material);
        piece.Node.QueueFree();
    }

    private static Vector3 Units(float x, float y, float z) => new Vector3(x, y, z) / Space3D.PixelsPerUnit;

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (Session.Level != _level)
        {
            _level = Session.Level;
            foreach (Piece p in _stations.Values) Drop(p);
            _stations.Clear();
            if (Session.Mode is ZombiesMode) foreach (Station s in Shop.Stations(_level)) _stations[s] = Make(Shop3D.Build(s), s.Center);
        }
        ShowBlocks();
        ShowStations();
        ShowGhost();
    }

    // --- Barricadas y bidones ---

    private void ShowBlocks()
    {
        int tick = Session.Netcode.Tick;
        foreach (Barricade gone in _blocks.Keys.Where(b => tick >= b.GoneTick || !Session.Barricades.All.Contains(b)).ToList())
        {
            Drop(_blocks[gone]);
            _blocks.Remove(gone);
        }
        foreach (Barricade b in Session.Barricades.All.Where(b => tick < b.GoneTick))
        {
            if (!_blocks.TryGetValue(b, out Piece piece))
            {
                bool tall = b.Rect.Size.Y > b.Rect.Size.X;
                _blocks[b] = piece = Make(b.Kind == Item.Barrel ? BarrelMesh() : BarricadeMesh(), b.Rect.GetCenter(), tall ? Mathf.Pi / 2 : 0);
            }
            float built = Mathf.Clamp(1 - (b.ReadyTick - tick) / (float)BarricadeSystem.BuildTicks, 0.06f, 1);
            float standing = b.Broken ? Mathf.Clamp((b.GoneTick - tick) / (float)BarricadeSystem.CrumbleTicks, 0.05f, 1) : 1;
            piece.Node.Scale = new Vector3(1, b.Kind == Item.Barrel ? built : Mathf.Min(built, standing), 1);
            float damage = 1 - b.Health / (float)b.MaxHealth;
            piece.Material.SetShaderParameter(Base, Colors.White.Darkened(damage * 0.5f));
            piece.Material.SetShaderParameter(Clarity, b.Broken && b.Kind != Item.Barrel ? standing : 2);
            piece.Material.SetShaderParameter(Flash, new Color(1, 0.9f, 0.7f, b.Kind == Item.Barrel && b.Broken && tick / 3 % 2 == 0 ? 0.9f : 0));
        }
    }

    private static Mesh _barricade, _barrel;

    private static Mesh BarricadeMesh()
    {
        if (_barricade != null) return _barricade;
        var box = new BoxBuilder();
        const float length = BarricadeRules.Length, thick = BarricadeRules.Thickness;
        for (int i = 0; i < 3; i++) box.Add(Units(0, 9 + i * 15, (i - 1) * 2), Units(length, 12, thick * 0.55f), i == 1 ? Plank.Lightened(0.08f) : Plank);
        foreach (float x in new[] { -0.42f, 0, 0.42f }) box.Add(Units(x * length, 24, 0), Units(10, 48, thick), Wood);
        return _barricade = box.Commit();
    }

    private static Mesh BarrelMesh()
    {
        if (_barrel != null) return _barrel;
        // Un cilindro de ocho caras a base de cajas giradas, con sus aros.
        var box = new BoxBuilder();
        float side = BarricadeRules.BarrelSize;
        foreach (var (height, low, size, color) in new[] { (46f, 0f, 0.92f, Red), (5f, 12f, 1f, Red.Darkened(0.35f)), (5f, 29f, 1f, Red.Darkened(0.35f)), (4f, 44f, 0.7f, Iron) })
            for (int i = 0; i < 4; i++)
                box.Add(Units(0, low + height / 2, 0), Units(side * size, height + i * 0.05f, side * size * 0.414f), color, new Basis(Vector3.Up, i * Mathf.Pi / 4));
        box.Add(Units(0, 49, 0), Units(14, 1.5f, 14), Ui.Accent, new Basis(Vector3.Up, Mathf.Pi / 4));
        return _barrel = box.Commit();
    }

    private void ShowGhost()
    {
        _ghost.Visible = Session.Barricades.Preview() is { };
        if (Session.Barricades.Preview() is not { } preview) return;
        _ghost.Position = Space3D.At(preview.Rect.GetCenter(), 23);
        _ghost.Scale = Units(preview.Rect.Size.X, 46, preview.Rect.Size.Y);
        _ghostPaint.AlbedoColor = new Color(preview.Fits ? Ui.Good : Ui.Danger, 0.4f);
    }

    // --- Zombies ---

    private void ShowStations()
    {
        GameStateManager state = Session.GameState;
        float beat = 0.5f + 0.5f * Mathf.Sin(_time * 4);
        foreach (var (s, piece) in _stations)
        {
            bool active = Shop.IsActive(s, state.Doors, state.BoxSpot);
            piece.Node.Visible = active;
            if (!active) continue;
            if (s.Kind == StationKind.Perk) piece.Material.SetShaderParameter(Glow, PerkInfo.All.First(p => (int)p.Perk == s.Value).Color.Darkened(0.55f));
            if (s.Kind == StationKind.Box) piece.Material.SetShaderParameter(Glow, Violet.Darkened(0.75f - 0.35f * beat));
            if (s.Kind is not (StationKind.Weapon or StationKind.Box)) continue;
            bool gun = s.Kind == StationKind.Weapon;
            if (piece.Node.GetChildCount() == 0) piece.Node.AddChild(new MeshInstance3D { Mesh = gun ? Guns3D.For(LoadoutScreen.Catalog[s.Value]).Mesh : Shop3D.Question(), MaterialOverride = piece.Material });
            piece.Node.GetChild<Node3D>(0).Transform = gun ? Shop3D.OnRack(2 * beat)
                : new Transform3D(new Basis(Vector3.Right, -0.5f) * new Basis(Vector3.Up, Mathf.Sin(_time * 1.5f) * 0.8f), Units(0, 46 + 5 * beat, 4));
        }
    }

    /// <summary>Lo que cuesta cada cosa, para el letrero: dónde, a qué altura, qué y de qué color.</summary>
    public IEnumerable<(Vector2 At, float Height, string Text, Color Color)> Tags()
    {
        foreach (var (s, piece) in _stations)
        {
            if (!piece.Node.Visible) continue;
            yield return s.Kind switch
            {
                StationKind.Door => (s.Center, 70, $"{s.Price}", Colors.White),
                StationKind.Weapon => (s.Center, 72, $"{LoadoutScreen.Catalog[s.Value].DisplayName} {s.Price}", Colors.White),
                StationKind.Perk => (s.Center, 112, $"{PerkInfo.All.First(p => (int)p.Perk == s.Value).Title} {s.Price}", PerkInfo.All.First(p => (int)p.Perk == s.Value).Color),
                _ => (s.Center, 104, $"Caja {s.Price}", Ui.Accent),
            };
        }
    }
}
