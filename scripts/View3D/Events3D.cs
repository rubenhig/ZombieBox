using Godot;

/// <summary>Lo que traen los eventos de Zombies: la zona de sacrificio, la patata caliente, el imán y la luz de A oscuras.</summary>
public partial class Events3D : Node3D
{
    private static readonly Color Gold = new("ffb53a"), Toxic = new("8fe04a"), Magnet = new("ff4a3d"), Lamp = new("ffe09a"), Iron = new("3b434d");

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private Mark3D _zone, _held, _spot;
    private MeshInstance3D _bomb, _magnet, _lantern;
    private Batch3D _glows;
    private OmniLight3D _light;
    private float _time;

    public override void _Ready() => ProcessPriority = 12;

    private void Build()
    {
        AddChild(_zone = new Mark3D(View, SacrificeZone.Radius, 14, 34, 0.14f));
        AddChild(_held = new Mark3D(View, 40, 9, 0, 0));
        AddChild(_spot = new Mark3D(View, WaveEvent.PickUp * 0.7f, 0, 18));
        ShaderMaterial solid = View.Material("prop");
        solid.SetShaderParameter("readable", 1);
        MeshInstance3D Piece(Mesh mesh)
        {
            var piece = new MeshInstance3D { Mesh = mesh, MaterialOverride = solid };
            AddChild(piece);
            return piece;
        }
        (_bomb, _magnet, _lantern) = (Piece(BombMesh()), Piece(MagnetMesh()), Piece(LanternMesh()));
        ShaderMaterial glow = View.Material("glow");
        glow.SetShaderParameter("shape", 1);
        AddChild(_glows = new Batch3D(new PlaneMesh { Size = Vector2.One }, glow, 8));
        AddChild(_light = new OmniLight3D { LightColor = Lamp, OmniRange = 9, LightEnergy = 1.1f, ShadowEnabled = false });
    }

    public override void _Process(double delta)
    {
        WaveEvent now = Session.Mode is ZombiesMode mode && Session.GameState.CurrentState == GameState.Playing ? mode.Event : null;
        Visible = now is SacrificeZone or HotPotato or ZombieMagnet or Darkness;
        if (!Visible) return;
        if (_zone == null) Build();
        _time += (float)delta;
        foreach (Node3D piece in new Node3D[] { _zone, _held, _spot, _bomb, _magnet, _lantern, _light }) piece.Visible = false;
        _glows.Begin();

        GameStateManager state = Session.GameState;
        Player holder = state.EventHolder == 0 ? null : Session.FindPlayer(state.EventHolder);
        bool carried = holder is { IsAlive: true };
        Vector2 at = carried ? View.Actors.PlaceOf(holder) : state.EventSpot;
        float beat = 0.5f + 0.5f * Mathf.Sin(_time * 5);
        switch (now)
        {
            case SacrificeZone:
                _zone.Show(at, TeamLook.Own, Gold, state.EventValue / 100f, new Color("fff0c0"));
                Glow(at, 300, Gold, 0.16f + 0.1f * beat);
                break;
            case HotPotato when carried:
                bool hurry = state.EventValue <= 3;
                _held.Show(at, TeamLook.Own, hurry ? Magnet : Toxic, state.EventValue / (float)HotPotato.FuseSeconds);
                Put(_bomb, at, 116 + 4 * beat, 1 + (hurry ? 0.25f : 0.08f) * beat);
                Glow(at, 130, hurry ? Magnet : Toxic, 0.3f + 0.4f * beat);
                break;
            case ZombieMagnet when carried:
                _held.Show(at, TeamLook.Own, Magnet, state.EventValue / (float)ZombieMagnet.Seconds);
                Put(_magnet, at, 112 + 4 * beat, 0.9f);
                break;
            case ZombieMagnet when state.EventHolder == 0:
                _spot.Show(at, TeamLook.Own, Magnet);
                Put(_magnet, at, 26 + 5 * beat, 1.2f);
                Glow(at, 150, Magnet, 0.5f);
                break;
            case Darkness:
                if (!carried) _spot.Show(at, TeamLook.Own, Lamp);
                Put(_lantern, at, carried ? 104 : 4, carried ? 0.9f : 1.2f);
                Glow(at, 384, Lamp, 0.28f + 0.04f * beat);
                _light.Visible = true;
                _light.Position = Space3D.At(at, 90);
                break;
        }
        _glows.End();
    }

    private void Put(Node3D piece, Vector2 at, float height, float size)
    {
        piece.Visible = true;
        piece.Position = Space3D.At(at, height);
        piece.Basis = new Basis(Vector3.Right, -0.35f) * new Basis(Vector3.Up, Mathf.Sin(_time * 1.6f) * 0.7f) * Basis.FromScale(Vector3.One * size);
    }

    private void Glow(Vector2 at, float across, Color color, float power) => _glows.Add(Space3D.Flat(0, Vector3.One * across), Space3D.At(at, 1.5f), new Color(color, power));

    private static Vector3 Units(float x, float y, float z) => new Vector3(x, y, z) / Space3D.PixelsPerUnit;

    private static Mesh BombMesh()
    {
        var box = new BoxBuilder();
        Color skin = new("7a9a3a"), spot = new("c9f25a");
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Up, i * Mathf.Pi / 4);
            box.Add(Units(0, 15, 0), Units(28, 18 + i * 0.1f, 11.6f), skin, turn).Add(Units(0, 15, 0), Units(20, 29 + i * 0.1f, 8.3f), skin.Darkened(0.12f), turn);
        }
        foreach (var (x, y, z) in new[] { (7f, 20f, 11f), (-8f, 12f, 11f), (12f, 11f, 4f), (-12f, 20f, 3f) }) box.Add(Units(x, y, z), Units(6, 6, 6), spot);
        box.Add(Units(0, 31, 0), Units(8, 5, 8), Iron).Add(Units(2, 37, 0), Units(3, 10, 3), new Color("d8b070"), new Basis(Vector3.Back, -0.4f)).Add(Units(4, 43, 0), Units(7, 7, 7), new Color("ffcf4a"), new Basis(Vector3.Back, 0.7f));
        return box.Commit();
    }

    /// <summary>De herradura, con las puntas hacia arriba.</summary>
    private static Mesh MagnetMesh()
    {
        var box = new BoxBuilder();
        Color red = new("d8352b"), steel = new("dfe4ea");
        foreach (float side in new[] { -1f, 1f })
            box.Add(Units(side * 13, 24, 0), Units(10, 20, 10), red).Add(Units(side * 13, 38, 0), Units(10.5f, 9, 10.5f), steel).Add(Units(side * 9, 11, 0), Units(10, 16, 9.9f), red, new Basis(Vector3.Back, side * 0.75f));
        box.Add(Units(0, 6, 0), Units(16, 10, 10), red);
        return box.Commit();
    }

    private static Mesh LanternMesh()
    {
        var box = new BoxBuilder();
        Color brass = new("b98a3a");
        box.Add(Units(0, 3, 0), Units(22, 6, 22), brass).Add(Units(0, 17, 0), Units(14, 22, 14), new Color("fff2b8")).Add(Units(0, 31, 0), Units(22, 5, 22), brass).Add(Units(0, 36, 0), Units(12, 5, 12), brass.Darkened(0.2f));
        foreach (float x in new[] { -9f, 9f }) foreach (float z in new[] { -9f, 9f }) box.Add(Units(x, 17, z), Units(2.5f, 24, 2.5f), Iron);
        foreach (float x in new[] { -8f, 8f }) box.Add(Units(x, 42, 0), Units(2, 10, 2), Iron);
        box.Add(Units(0, 47, 0), Units(18, 2, 2), Iron);
        return box.Commit();
    }
}
