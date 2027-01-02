using Godot;
using System.Collections.Generic;

/// <summary>
/// Banderas, zonas y placas. Enseña lo mismo que ObjectiveView en 2D: se sabe dónde está lo que hay en el
/// suelo, pero una bandera que lleva alguien solo se ve si se le ve a él.
/// </summary>
public partial class Objectives3D : Node3D
{
    private const float PoleHeight = 124, ClothHigh = 46, ClothLong = 72, Seen = 0.3f;
    private const float MastLow = 40; // adonde baja el banderín de una zona sin dueño
    private static readonly Color Wood = new("8a5a2b"), Brass = new("e0b04a"), Stone = new("8d8478"), Iron = new("3b434d");

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;

    private Batch3D _poles, _cloths, _plinths, _coins, _plates, _halos;
    private readonly Mark3D[] _bases = new Mark3D[2], _fallen = new Mark3D[2], _zones = new Mark3D[DominationMode.Zones];
    private readonly MeshInstance3D[] _letters = new MeshInstance3D[DominationMode.Zones];
    private readonly Vector2[] _homes = new Vector2[2];
    private Level _level;
    private GameMode _mode;
    private float _time;
    private readonly List<(Vector2 At, float Height, string Text, Color Color)> _tags = new();

    public override void _Ready() => ProcessPriority = 12; // después de Actors3D

    /// <summary>Lo que lleva letrero: cuánto falta para que vuelva una bandera caída.</summary>
    public IReadOnlyList<(Vector2 At, float Height, string Text, Color Color)> Tags() => _tags;
    /// <summary>Las banderas que no lleva nadie, para poder señalarlas por la tela.</summary>
    public List<(Vector2 Place, float Height)> Flags { get; } = new();
    private Marks3D _marks;

    public override void _Process(double delta)
    {
        _tags.Clear();
        Flags.Clear();
        bool on = Session.Mode is ObjectiveMode && Session.Level != null && Session.GameState.CurrentState is GameState.Playing or GameState.GameOver;
        Visible = on && !View.Replay.On;
        if (!on) return;
        _time += (float)delta;
        if (_poles == null) Build();
        if (_level != Session.Level || _mode != Session.Mode)
        {
            (_level, _mode) = (Session.Level, Session.Mode);
            foreach (Mark3D mark in _bases) mark.Visible = false;
            foreach (Mark3D mark in _fallen) mark.Visible = false;
            foreach (Mark3D mark in _zones) mark.Visible = false;
            foreach (MeshInstance3D letter in _letters) letter.Visible = false;
            for (int team = 1; team <= 2; team++) _homes[team - 1] = ((ObjectiveMode)_mode).Base(team);
        }
        Batch3D[] all = { _poles, _cloths, _plinths, _coins, _plates, _halos };
        foreach (Batch3D batch in all) batch.Begin();
        _marks.Begin((float)delta);
        if (_mode is CaptureFlagMode capture) ShowFlags(capture);
        if (_mode is DominationMode domination) ShowZones(domination);
        if (_mode is KillConfirmedMode) ShowTags();
        _marks.End();
        foreach (Batch3D batch in all) batch.End();
    }

    private void Build()
    {
        ShaderMaterial solid = View.Material("prop");
        solid.SetShaderParameter("readable", 1);
        AddChild(_marks = new Marks3D { Name = "Marks", View = View });
        Batch3D Batch(Mesh mesh, Material material, int capacity, bool shadow = true)
        {
            var batch = new Batch3D(mesh, material, capacity) { CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(batch);
            return batch;
        }
        _poles = Batch(PoleMesh(), solid, 4);
        _plinths = Batch(PlinthMesh(), solid, 4);
        _coins = Batch(CoinMesh(), solid, 32);
        _plates = Batch(PlateMesh(), solid, 32);
        _cloths = Batch(new QuadMesh { Size = new Vector2(ClothLong, ClothHigh) / Space3D.PixelsPerUnit, SubdivideWidth = 11, SubdivideDepth = 2, CenterOffset = Units(ClothLong / 2, 0, 0) }, View.Material("cloth"), 4);
        ShaderMaterial glow = View.Material("glow");
        glow.SetShaderParameter("shape", 1);
        _halos = Batch(new PlaneMesh { Size = Vector2.One }, glow, 64, shadow: false);
        for (int i = 0; i < 2; i++)
        {
            AddChild(_bases[i] = new Mark3D(View, ObjectiveMode.Touch, 0, 20));
            AddChild(_fallen[i] = new Mark3D(View, 40, 8, 0, 0.2f));
        }
        for (int i = 0; i < _zones.Length; i++)
        {
            AddChild(_zones[i] = new Mark3D(View, DominationMode.Radius, 11, 26));
            AddChild(_letters[i] = new MeshInstance3D
            {
                Mesh = new TextMesh { Text = DominationMode.Names[i], FontSize = 96, PixelSize = 0.018f, Depth = 0.02f },
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha },
                RotationDegrees = new Vector3(-90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private int KindOf(int team) => TeamLook.Kind(team, Session.LocalPlayer);

    // --- Banderas ---

    private void ShowFlags(CaptureFlagMode mode)
    {
        GameStateManager state = Session.GameState;
        // Quien la lleva demasiado se delata, solo por casillas. Lo ve aquel a quien se la han quitado.
        if (Session.LocalPlayer is { Team: > 0 } me && mode.Holder(me.Team) != null && mode.Seen(me.Team) is { } seen)
        {
            const float cell = CaptureFlagMode.SeenCell;
            _marks.Show(new Mark(MarkShape.Lane, seen - new Vector2(cell / 2, 0), Vector2.One * cell, TeamLook.Paint(TeamLook.Rival), Fill: 0.16f, Edge: 5, Hatched: true));
            _tags.Add((seen, 0, "Tu bandera, por aquí", Ui.Rival));
        }
        for (int team = 1; team <= 2; team++)
        {
            int i = team - 1, kind = KindOf(team);
            Color paint = TeamLook.Paint(kind);
            _bases[i].Show(_homes[i], kind, paint);
            _plinths.Add(Basis.Identity, Space3D.At(_homes[i]), Colors.White);
            _fallen[i].Visible = false;
            Vector2 at = mode.Spot(team);
            if (state.FlagHolders[i] == 0) Flags.Add((at, at == _homes[i] ? PoleHeight : ClothHigh));
            if (state.FlagHolders[i] != 0)
            {
                // Quien no se ve no se dibuja: su posición ni siquiera ha llegado.
                if (mode.Holder(team) is not { IsAlive: true, Visible: true } holder || holder != Session.Viewed && View.Actors.ClarityOf(holder) <= Seen) continue;
                // A la espalda, echada hacia atrás.
                float facing = View.Actors.AngleOf(holder);
                Vector3 back = -Space3D.Direction(facing);
                var lean = new Basis(back.Cross(Vector3.Down).Normalized(), 0.3f);
                PlaceFlag(lean, Space3D.At(View.Actors.PlaceOf(holder) - Vector2.FromAngle(facing) * 15, 26), kind, paint, 0.9f, team);
            }
            else if (at == _homes[i]) PlaceFlag(new Basis(Vector3.Right, -0.14f), Space3D.At(at, 6), kind, paint, 1, team);
            else
            {
                int left = state.FlagReturns[i];
                _fallen[i].Show(at, kind, paint, left * 60f / CaptureFlagMode.ReturnTicks, TeamLook.Paint(TeamLook.Nobody));
                // Vencida hacia un lado, clavada de mala manera.
                PlaceFlag(new Basis(Vector3.Right, -0.25f) * new Basis(Vector3.Back, 0.95f), Space3D.At(at, -4), kind, paint, 0.9f, team);
                if (left > 0) _tags.Add((at + new Vector2(0, 62), 0, $"{left}", Colors.White));
            }
        }
    }

    private void PlaceFlag(Basis turn, Vector3 foot, int kind, Color paint, float size, float seed)
    {
        Basis basis = turn.Scaled(Vector3.One * size);
        _poles.Add(basis, foot, Colors.White);
        // La tela va siempre con el mismo viento, tirando a la derecha de la pantalla.
        _cloths.Add(basis, foot + basis * Units(2, PoleHeight - 6 - ClothHigh / 2, 0), paint, kind, seed * 0.37f);
    }

    // --- Zonas ---

    private void ShowZones(DominationMode mode)
    {
        for (int z = 0; z < _zones.Length; z++)
        {
            Vector2 at = mode.Spots[z];
            int owner = mode.Owner(z), kind = KindOf(owner), progress = Session.GameState.ZoneProgress[z];
            int taker = progress == 0 ? 0 : progress > 0 ? 1 : 2, takerKind = KindOf(taker);
            float share = Mathf.Abs(progress) / 20f;
            Color paint = TeamLook.Paint(kind);
            _zones[z].Show(at, kind, paint, share < 1 ? share : 0, TeamLook.Paint(takerKind));
            _letters[z].Visible = true;
            _letters[z].Position = Space3D.At(at + new Vector2(0, 58), 1.6f);
            ((StandardMaterial3D)_letters[z].MaterialOverride).AlbedoColor = new Color(paint, 0.9f);

            // El banderín sube por el mástil a medida que se toma.
            Vector3 foot = Space3D.At(at, 6);
            var lean = new Basis(Vector3.Right, -0.14f);
            _plinths.Add(Basis.Identity, Space3D.At(at), Colors.White);
            _poles.Add(lean * Basis.FromScale(new Vector3(1, 0.9f, 1)), foot, Colors.White);
            if (taker == 0) continue;
            float high = Mathf.Lerp(MastLow, PoleHeight * 0.9f - 6 - ClothHigh * 0.4f, share);
            _cloths.Add(lean.Scaled(Vector3.One * 0.8f), foot + lean * Units(2, high, 0), TeamLook.Paint(takerKind), takerKind, z * 0.31f);
        }
    }

    // --- Placas ---

    private void ShowTags()
    {
        Vector3[] tags = Session.GameState.Tags;
        for (int i = 0; i < tags.Length; i++)
        {
            var at = new Vector2(tags[i].X, tags[i].Y);
            if (View.InFrame(at) <= 0) continue;
            int kind = KindOf((int)tags[i].Z);
            Color paint = TeamLook.Paint(kind);
            float phase = _time + at.X * 0.013f;
            // De pie pero vuelta hacia la cámara, para que nunca se quede de canto.
            var turn = new Basis(Vector3.Right, -0.7f) * new Basis(Vector3.Up, Mathf.Sin(phase * 2.2f) * 0.95f);
            (kind == TeamLook.Own ? _plates : _coins).Add(turn, Space3D.At(at, 30 + 4 * Mathf.Sin(phase * 3)), paint);
            _halos.Add(Space3D.Flat(0, Vector3.One * 92), Space3D.At(at, 1.4f), new Color(paint, 0.55f));
        }
    }

    // --- Mallas ---

    private static Vector3 Units(float x, float y, float z) => new Vector3(x, y, z) / Space3D.PixelsPerUnit;

    /// <summary>Una pieza redonda a base de cajas giradas.</summary>
    private static void Round(BoxBuilder box, float low, float high, float across, Color color)
    {
        for (int i = 0; i < 4; i++) box.Add(Units(0, (low + high) / 2, 0), Units(across, high - low + i * 0.04f, across * 0.414f), color, new Basis(Vector3.Up, i * Mathf.Pi / 4));
    }

    private static Mesh PoleMesh()
    {
        var box = new BoxBuilder();
        Round(box, 0, PoleHeight, 5, Wood.Lightened(0.15f));
        foreach (float y in new[] { 20f, PoleHeight - 54, PoleHeight - 5 }) Round(box, y, y + 4, 7.5f, Iron);
        box.Add(Units(0, PoleHeight + 3, 0), Units(8, 8, 8), Brass, new Basis(new Vector3(1, 0, 1).Normalized(), Mathf.Pi / 4));
        return box.Commit();
    }

    private static Mesh PlinthMesh()
    {
        var box = new BoxBuilder();
        Round(box, 0, 5, 40, Stone.Darkened(0.25f));
        Round(box, 5, 10, 28, Stone);
        Round(box, 10, 15, 12, Iron);
        return box.Commit();
    }

    /// <summary>La de un rival: una moneda de ocho lados con una estrella de cuatro puntas.</summary>
    private static Mesh CoinMesh()
    {
        var box = new BoxBuilder();
        Color dark = new("3a3230"), rim = Colors.White;
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Back, i * Mathf.Pi / 4);
            box.Add(Vector3.Zero, Units(42, 17.4f, 6 + i * 0.05f), rim, turn);
            box.Add(Vector3.Zero, Units(33, 13.7f, 7.5f + i * 0.05f), dark, turn);
        }
        foreach (float angle in new[] { Mathf.Pi / 4, -Mathf.Pi / 4 }) box.Add(Vector3.Zero, Units(24, 7, 10 + angle), rim, new Basis(Vector3.Back, angle));
        return box.Commit();
    }

    /// <summary>La de un compañero: una chapa alargada con su anilla y una cruz.</summary>
    private static Mesh PlateMesh()
    {
        var box = new BoxBuilder();
        Color dark = new("2c3440"), rim = Colors.White;
        box.Add(Vector3.Zero, Units(28, 46, 6), rim).Add(Vector3.Zero, Units(34, 38, 5.9f), rim);
        box.Add(Vector3.Zero, Units(27, 36, 7.5f), dark);
        box.Add(Vector3.Zero, Units(20, 6.5f, 10), rim).Add(Vector3.Zero, Units(6.5f, 20, 10.1f), rim);
        foreach (float x in new[] { -7f, 7f }) box.Add(Units(x, 28, 0), Units(3.5f, 12, 4), Brass);
        box.Add(Units(0, 34, 0), Units(17, 3.5f, 4), Brass);
        return box.Commit();
    }
}
