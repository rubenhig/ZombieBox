using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// La partida dibujada en 3D (--view3d). Solo lee: reglas, física y red siguen siendo las de
/// siempre, en dos dimensiones. El mundo 2D se sigue calculando pero no se enseña, salvo la
/// niebla y lo que se pinta en el suelo, que se dibujan aparte y se proyectan sobre el 3D: así
/// la vista no puede enseñar nada que el juego 2D tape.
/// </summary>
public partial class View3D : Node3D
{
    /// <summary>La que está en marcha, o null si el juego se ve en 2D.</summary>
    public static View3D Current { get; private set; }

    public const float Pitch = 60, FieldOfView = 30;
    /// <summary>
    /// Alto del suelo que entra en pantalla, en píxeles del juego, y cuánto más se ve hacia arriba.
    /// En 2D son 1080: aquí entra algo más de alto y algo menos de ancho, la misma superficie.
    /// </summary>
    private const float GazeHeight = 175, GazeReach = 1250; // alta, para que las sombras sean cortas
    private const float GroundHeight = 1150, GroundShift = 15;
    /// <summary>La niebla se lee un poco más allá de la pantalla 2D, para que el borde sea suave.</summary>
    private const float FogMargin = 80;
    // Capas de dibujo 2D que no usa nadie más: oculta, niebla y suelo.
    private const uint Hidden = 1u << 17, Fog = 1u << 18, Flat = 1u << 19;

    public SessionSystem Session { get; set; }
    public Camera3D Camera { get; private set; }
    public Actors3D Actors { get; private set; }
    public Effects3D Effects { get; private set; }
    public Props3D Props { get; private set; }
    public Objectives3D Objectives { get; private set; }
    /// <summary>Mientras está en marcha, la cámara y la luz son las suyas.</summary>
    public Replay3D Replay { get; private set; }

    /// <summary>Lo que enseñaría la pantalla en 2D. Fuera de aquí no se dibuja a nadie.</summary>
    public Rect2 Frame { get; private set; } = new(0, 0, 1920, 1080);

    private readonly HashSet<ShaderMaterial> _shared = new();
    private Rect2 _covered;
    private SubViewport _fog, _flat;
    private MeshInstance3D _flatSheet;
    private Level _level;
    private Map3D _map;
    private uint _rootMask;
    private Viewport.Msaa _rootMsaa;

    public override void _EnterTree() => Current = this;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; // cada pieza ya reparte el movimiento entre dos ticks
        ProcessPriority = 10; // después de la niebla y de la sesión
        ProcessPhysicsPriority = 102;
        HideFlatWorld();
        BuildStage();
        AddChild(Effects = new Effects3D { Name = "Effects", View = this });
        AddChild(Actors = new Actors3D { Name = "Actors", View = this });
        AddChild(Props = new Props3D { Name = "Props", View = this });
        AddChild(Objectives = new Objectives3D { Name = "Objectives", View = this });
        AddChild(new ClosingBox3D { Name = "ClosingBox", View = this });
        AddChild(new Events3D { Name = "Events", View = this });
        AddChild(Replay = new Replay3D { Name = "Replay", View = this });
        AddChild(new Gadgets3D { Name = "Gadgets", View = this });
        AddChild(_labels = new CanvasLayer { Name = "Labels", Layer = 0 });
        _labels.AddChild(new Labels3D { View = this });
        AddChild(Quality = new Quality { Name = "Quality", View = this });
        AddChild(_warmup = new Warmup { Name = "Warmup", View = this });
        AddChild(new StatusLine { Name = "Status", View = this });
    }
    private CanvasLayer _labels;
    private Warmup _warmup;
    public Quality Quality { get; private set; }

    /// <summary>F3 pasa de 3D a 2D y vuelta sin dejar de jugar, para comparar.</summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F3 }) return;
        ShowFlat(Current == this);
    }

    /// <summary>Lo que cambia con la calidad. La resolución la pone ella.</summary>
    public void Apply(Quality.Level level)
    {
        GetViewport().Msaa3D = level.Smooth;
        RenderingServer.DirectionalShadowAtlasSetSize(level.Shadow, true);
        GetViewport().PositionalShadowAtlasSize = level.GazeShadow ? 2048 : 0;
        _gaze.ShadowEnabled = level.GazeShadow;
        _air.GlowEnabled = level.Glow;
        _sheets = level.Sheets;
        _flat.Size = (Vector2I)(SheetSize * _sheets);
        _fog.Size = (Vector2I)(SheetSize * _sheets * 0.5f);
    }
    private float _sheets = 1;
    private static Vector2 SheetSize => new Vector2(1920, 1080) + Vector2.One * FogMargin * 2;

    /// <summary>Lo que tarda la tarjeta gráfica en un frame. Solo se mide mientras se mira.</summary>
    public void Measure(bool on)
    {
        _measuring = on;
        foreach (Viewport v in new[] { GetViewport(), _fog, _flat }) RenderingServer.ViewportSetMeasureRenderTime(v.GetViewportRid(), on);
    }
    private bool _measuring;
    public float GpuMilliseconds => !_measuring ? 0 : GpuParts().Sum();
    /// <summary>Por separado: el 3D, la niebla y lo pintado en el suelo.</summary>
    public float[] GpuParts() => new[] { GetViewport(), _fog, _flat }.Select(v => (float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(v.GetViewportRid())).ToArray();
    /// <summary>Lo que ha tardado en levantarse el último mapa.</summary>
    public double LoadSeconds { get; private set; }

    private DirectionalLight3D _key;
    private OmniLight3D _gaze; // sale de quien mira
    private Godot.Environment _air;

    public void ShowFlat(bool flat)
    {
        Current = flat ? null : this;
        GetViewport().CanvasCullMask = flat ? _rootMask : _rootMask & ~(Hidden | Fog | Flat);
        GetViewport().Disable3D = flat;
        _labels.Visible = !flat;
        if (_level != null) _level.SelfModulate = flat ? Colors.White : Colors.Transparent;
        _fog.RenderTargetUpdateMode = _flat.RenderTargetUpdateMode = flat ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;
    }

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
        (GetViewport().CanvasCullMask, GetViewport().Msaa3D, GetViewport().Disable3D, GetViewport().Scaling3DScale) = (_rootMask, _rootMsaa, false, 1);
    }

    /// <summary>Aparta el dibujo 2D a capas que la pantalla no enseña.</summary>
    private void HideFlatWorld()
    {
        _rootMask = GetViewport().CanvasCullMask;
        GetViewport().CanvasCullMask = _rootMask & ~(Hidden | Fog | Flat);
        var world = Session.GetNode<Node2D>("World");
        world.VisibilityLayer = Hidden | Fog | Flat;
        foreach (Node child in world.GetChildren())
            if (child is CanvasItem item) item.VisibilityLayer = Hidden;
        world.GetNode<CanvasItem>("Level").VisibilityLayer = Flat;
        Session.Fog.VisibilityLayer = Fog;
        world.GetNode<CanvasItem>("Box").VisibilityLayer = Hidden; // la dibuja ClosingBox3D
    }

    private SubViewport Sheet(string name, uint layer, float scale)
    {
        var sheet = new SubViewport
        {
            Name = name, World2D = GetViewport().World2D, CanvasCullMask = layer, TransparentBg = true, Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Size = (Vector2I)((new Vector2(1920, 1080) + Vector2.One * FogMargin * 2) * scale),
        };
        AddChild(sheet);
        return sheet;
    }

    private void BuildStage()
    {
        _fog = Sheet("Fog", Fog, 0.5f);
        _flat = Sheet("Flat", Flat, 1);

        ShaderMaterial picture = Space3D.Material("flat");
        picture.SetShaderParameter("picture", _flat.GetTexture());
        AddChild(_flatSheet = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = picture, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        _rootMsaa = GetViewport().Msaa3D;
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftMedium);

        AddChild(Camera = new Camera3D { Fov = FieldOfView, Near = 30, Far = 110, Current = true });
        AddChild(_gaze = new OmniLight3D
        {
            LightColor = new Color("fff6ea"), OmniRange = GazeReach / Space3D.PixelsPerUnit, OmniAttenuation = 0.6f, LightEnergy = 0.36f, ShadowEnabled = true, ShadowOpacity = 0.75f, ShadowBlur = 1.6f, LightSize = 0.3f,
            OmniShadowMode = OmniLight3D.ShadowMode.Cube, ShadowCasterMask = ~Character3D.Crowd, Visible = false,
        });
        AddChild(_key = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-52, -38, 0), LightColor = new Color("ffeeda"), LightEnergy = 0.48f, ShadowEnabled = true, ShadowBlur = 1.2f, ShadowOpacity = 0.8f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 82, DirectionalShadowFadeStart = 1,
        });
        AddChild(new WorldEnvironment
        {
            Environment = _air = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("020203"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8f96b0"), AmbientLightEnergy = 0.62f,
                TonemapMode = Godot.Environment.ToneMapper.Linear, TonemapExposure = 1f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 0.95f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            },
        });
    }

    /// <summary>Da a un material la niebla y la luz del mapa, ahora y en cada frame.</summary>
    public void Share(ShaderMaterial material)
    {
        _shared.Add(material);
        material.SetShaderParameter("fog_mask", _fog.GetTexture());
        if (_map == null) return;
        material.SetShaderParameter("lamp_light", _map.LampLight);
        material.SetShaderParameter("wall_distance", _map.WallDistance);
        material.SetShaderParameter("wall_tops", _map.Tops.Texture);
        material.SetShaderParameter("map_area", AsVector(_map.Area));
    }

    public IEnumerable<ShaderMaterial> MapMaterials => _map?.Materials ?? Enumerable.Empty<ShaderMaterial>();

    public void Forget(ShaderMaterial material) => _shared.Remove(material);

    /// <summary>Un material que ya conoce la niebla y la luz.</summary>
    public ShaderMaterial Material(string shader)
    {
        ShaderMaterial material = Space3D.Material(shader);
        Share(material);
        return material;
    }

    private static Vector4 AsVector(Rect2 r) => new(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y);

    /// <summary>De 0 a 1, si ese sitio entra en la pantalla 2D. Quien juega en 3D no ve más lejos.</summary>
    public float InFrame(Vector2 at) => 1 - Mathf.SmoothStep(15, 50, at.DistanceTo(at.Clamp(Frame.Position, Frame.End)));

    /// <summary>A qué punto del juego señala el ratón: donde su rayo corta el plano por el que vuelan las balas.</summary>
    public Vector2 Cursor() => Under(Mouse, Space3D.GunHeight);

    /// <summary>El ratón en la pantalla. Una vez por frame: hay sistemas en que preguntarlo tarda.</summary>
    public Vector2 Mouse
    {
        get
        {
            if (Engine.GetProcessFrames() is var frame && frame != _asked) (_asked, _mouse) = (frame, GetViewport().GetMousePosition());
            return _mouse;
        }
    }
    private ulong _asked;
    private Vector2 _mouse;

    public Vector2 Under(Vector2 screen, float height)
    {
        Vector3 from = Camera.ProjectRayOrigin(screen), way = Camera.ProjectRayNormal(screen);
        return Space3D.Flat(from + way * ((height / Space3D.PixelsPerUnit - from.Y) / way.Y));
    }

    public Vector2 OnScreen(Vector2 at, float height) => Camera.UnprojectPosition(Space3D.At(at, height));

    public override void _Process(double delta)
    {
        if (Session.Level is not { } level) return;
        if (level != _level) LoadMap(level);
        _viewed = Session.Viewed;
        Follow();
        bool watching = _viewed != null || Replay.On;
        FogOverlay fog = Replay.On ? Replay.Fog : Session.Fog;
        VisibilityMap walls = Replay.On ? Replay.Map : level.Visibility;
        Vector2 eyes = fog.Eyes;
        _flatSheet.Visible = !Replay.On;
        _gaze.Visible = watching;
        _gaze.Position = Space3D.At(eyes, GazeHeight);
        // La misma cuenta que Sight, humo incluido, sin volver a buscar a quien mira en cada tramo de pared.
        var looking = new Eyes(eyes, fog.Facing, _viewed != null ? Session.Mode.SightOf(_viewed) : 0);
        float tick = Session.Netcode.ViewTick;
        bool dark = walls.HasWalls;
        _map.Tops.Update(eyes, walls, at => !watching ? 0 : InFrame(at) * (Replay.On ? dark ? Replay.Clarity(at) : 1 : Session.Netcode.Sight.Clarity(tick, looking, at, null)), (float)delta);
        // Iguales para todos los materiales: se ponen una vez.
        RenderingServer.GlobalShaderParameterSet(FogArea, AsVector(_covered));
        RenderingServer.GlobalShaderParameterSet(ViewArea, AsVector(Frame));
        RenderingServer.GlobalShaderParameterSet(Eyes, new Vector3(eyes.X, eyes.Y, watching ? 1 : 0));
    }
    private static readonly StringName FogArea = "view3d_fog_area", ViewArea = "view3d_view_area", Eyes = "view3d_eyes";

    private void LoadMap(Level level)
    {
        ulong began = Time.GetTicksUsec();
        _level = level;
        level.VisibilityLayer = Flat | Hidden;
        level.SelfModulate = Current == this ? Colors.Transparent : Colors.White; // el suelo 2D
        foreach (Node child in level.GetChildren())
            if (child is CanvasItem item) item.VisibilityLayer = child is RescueView ? Flat : Hidden;
        if (_map != null)
        {
            _shared.ExceptWith(_map.Materials);
            _map.QueueFree();
        }
        _map = new Map3D { Name = "Map" };
        AddChild(_map);
        _map.Build(level, Session.Setup.Map);
        foreach (ShaderMaterial material in _map.Materials) _shared.Add(material);
        foreach (ShaderMaterial material in new List<ShaderMaterial>(_shared)) Share(material);
        Quality.Restart();
        _warmup.Start();
        LoadSeconds = (Time.GetTicksUsec() - began) / 1e6;
    }

    private Player _viewed, _shaken;
    private Camera2D _shake; // la de 2D, que lleva las sacudidas
    private static readonly NodePath CameraPath = "Camera";

    private void Lay(SubViewport sheet, float scale) => sheet.CanvasTransform = new Transform2D(0, Vector2.One * scale, 0, -_covered.Position * scale);

    /// <summary>
    /// Junto al borde del mapa, la cámara se pasa de él lo justo para que quien juega no quede bajo lo escrito en
    /// pantalla. Por ese lado solo aparece lo de fuera, y nadie se dibuja más allá de Frame: no se ve más que antes.
    /// </summary>
    private void StepAside()
    {
        Vector2 eyes = Session.Fog.Eyes, screen = GetViewport().GetVisibleRect().Size;
        Vector2 at = OnScreen(eyes, Space3D.GunHeight), free = at.Clamp(HudTopLeft, screen - HudBottomRight);
        if (at != free) Camera.Position += Space3D.At(eyes - Under(free, Space3D.GunHeight), 0);
    }
    /// <summary>Lo que ocupa lo escrito en cada lado: la lista de bajas a la derecha, la vida y los aparatos abajo.</summary>
    private static readonly Vector2 HudTopLeft = new(150, 250), HudBottomRight = new(420, 260);

    /// <summary>La cámara mira a donde miraría la de 2D, con sus mismos límites y sacudidas.</summary>
    private void Follow()
    {
        float zoom = GameSettings.Current.CameraZoom * (Replay.On ? Replay.Zoom : 1);
        // De los dos rayos de arriba y abajo de la pantalla salen la altura y la distancia.
        float far = 1 / Mathf.Tan(Mathf.DegToRad(Pitch - FieldOfView / 2)), near = 1 / Mathf.Tan(Mathf.DegToRad(Pitch + FieldOfView / 2));
        float ground = GroundHeight / zoom, height = ground / (far - near);

        Vector2 size = new Vector2(1920, 1080) / zoom, eyes = Replay.On ? Replay.Center : _viewed == null ? size / 2 : Session.Fog.Eyes, center = size / 2;
        if (_level.Bounds is { } bounds)
        {
            Vector2 Within(Vector2 view)
            {
                Vector2 room = (bounds.Size - view).Max(Vector2.Zero) / 2;
                return eyes.Clamp(bounds.GetCenter() - room, bounds.GetCenter() + room);
            }
            Frame = new Rect2(Within(size) - size / 2, size);
            // Con la cámara inclinada, abajo cabe menos ancho: se arrima más al borde del mapa para no dejar fuera a nadie.
            float narrow = 2 * height / Mathf.Sin(Mathf.DegToRad(Pitch + FieldOfView / 2)) * Mathf.Sin(Mathf.DegToRad(FieldOfView / 2)) * size.Aspect();
            center = new Vector2(Within(new Vector2(narrow - 20, size.Y)).X, Within(size).Y);
        }
        else Frame = new Rect2(Vector2.Zero, size);
        _covered = Frame.Grow(FogMargin / zoom);
        if (_viewed != null && (_shaken != _viewed || !IsInstanceValid(_shake))) (_shaken, _shake) = (_viewed, _viewed.GetNodeOrNull<Camera2D>(CameraPath));
        if (_viewed != null && !Replay.On && IsInstanceValid(_shake)) center += _shake.Offset;

        Camera.Position = Space3D.At(center + Vector2.Down * (ground / 2 - GroundShift + height * near), height);
        Camera.Rotation = new Vector3(-Mathf.DegToRad(Pitch), 0, 0);
        if (_viewed != null && !Replay.On) StepAside();

        Lay(_fog, _sheets * 0.5f * zoom);
        Lay(_flat, _sheets * zoom);
        _flatSheet.Position = Space3D.At(_covered.GetCenter(), 1);
        _flatSheet.Scale = new Vector3(_covered.Size.X, 1, _covered.Size.Y) / Space3D.PixelsPerUnit;
    }
}
