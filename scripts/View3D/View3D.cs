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
    private const float GazeHeight = 175; // alta, para que las sombras sean cortas
    private const float GroundHeight = 1150, GroundShift = 15, NearPlane = 30;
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

    /// <summary>Lo que se ve ahora de ese trozo, con el zoom de quien juega.</summary>
    public Rect2 Shown { get; private set; } = new(0, 0, 1920, 1080);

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
        System.Func<Vector2, Vector2> flat = Session.Cameras.ToScreen;
        Session.Cameras.ToScreen = at => Current == this ? Edge(at) : flat(at);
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
        AddChild(new Wild3D { Name = "Wild", View = this });
        AddChild(new Dash3D { Name = "Dash", View = this });
        AddChild(_labels = new CanvasLayer { Name = "Labels", Layer = 0 });
        _labels.AddChild(new Blind3D { Name = "Blind", View = this });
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

    /// <summary>Lo que tarda la tarjeta gráfica en un frame. Solo se mide mientras se mira, o mientras la calidad es automática.</summary>
    public void Measure(bool on)
    {
        _watched = on;
        _measuring = on || Quality.Automatic;
        foreach (Viewport v in new[] { GetViewport(), _fog, _flat }) RenderingServer.ViewportSetMeasureRenderTime(v.GetViewportRid(), _measuring);
    }
    /// <summary>Ha cambiado la calidad: puede que haya que empezar a medir, o dejarlo.</summary>
    public void MeasureAgain() => Measure(_watched);
    private bool _measuring, _watched;
    public float GpuMilliseconds => !_measuring ? 0 : GpuOf(GetViewport()) + GpuOf(_fog) + GpuOf(_flat);
    private static float GpuOf(Viewport v) => (float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(v.GetViewportRid());
    /// <summary>Por separado: el 3D, la niebla y lo pintado en el suelo.</summary>
    public float[] GpuParts() => new[] { GetViewport(), _fog, _flat }.Select(GpuOf).ToArray();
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

        AddChild(Camera = new Camera3D { Fov = FieldOfView, Near = NearPlane, Far = 110, Current = true });
        AddChild(_gaze = Stage3D.Gaze());
        AddChild(_key = Stage3D.Key());
        AddChild(new WorldEnvironment { Environment = _air = Stage3D.Air() });
        _gaze.Visible = false;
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

    /// <summary>A qué punto del juego apunta el ratón: donde su rayo corta el plano por el que vuelan las balas o, sobre alguien, a él (ver Silhouette).</summary>
    public Vector2 Cursor() => AimAt(Mouse);
    public Vector2 AimAt(Vector2 screen) => Silhouette.Aim(Under(screen, 0), Under(screen, Space3D.GunHeight), Actors.Silhouettes());

    /// <summary>
    /// El ratón en la pantalla: el último sitio que ha dicho el sistema. Preguntárselo en cada frame obliga en
    /// algunos a esperar la respuesta. Fuera de la ventana no avisa, y ahí sí se pregunta.
    /// </summary>
    public Vector2 Mouse => _mouse ?? GetViewport().GetMousePosition();
    private Vector2? _mouse;

    public override void _Input(InputEvent @event) { if (@event is InputEventMouse mouse) _mouse = mouse.Position; }
    public override void _Notification(int what) { if (what == NotificationWMMouseExit || what == NotificationWMWindowFocusOut) _mouse = null; }

    public Vector2 Under(Vector2 screen, float height)
    {
        Vector3 from = Camera.ProjectRayOrigin(screen), way = Camera.ProjectRayNormal(screen);
        return Space3D.Flat(from + way * ((height / Space3D.PixelsPerUnit - from.Y) / way.Y));
    }

    /// <summary>
    /// Qué se señala al marcar: el suelo o, si el ratón está sobre alguien o sobre una bandera, a la altura en que
    /// su rayo pasa más cerca. Apuntando a la cabeza, el suelo que hay detrás queda a dos pasos.
    /// </summary>
    public Vector2 Pointed(Vector2 screen)
    {
        Vector2 floor = Under(screen, 0), best = floor;
        float nearest = PointRoom;
        foreach (var (place, height) in Actors.Tall().Concat(Objectives.Flags))
        {
            Vector2 near = Geometry2D.GetClosestPointToSegment(place, floor, Under(screen, height));
            if (near.DistanceTo(place) is var far && far < nearest) (best, nearest) = (near, far);
        }
        return best;
    }
    /// <summary>Lo ancho de alguien y algo más. Menos que lo que perdona el servidor, que lo busca donde estaba en un tick entero.</summary>
    private const float PointRoom = 32;

    /// <summary>Dónde cae en la pantalla. Lo que no se dibuja por estar más allá de Frame, siempre fuera de ella: así sale su flecha.</summary>
    private Vector2 Edge(Vector2 at)
    {
        Vector2 half = GetViewport().GetVisibleRect().Size / 2, way = OnScreen(Near(at), Space3D.GunHeight) - half;
        float out_ = Mathf.Max(Mathf.Abs(way.X) / half.X, Mathf.Abs(way.Y) / half.Y);
        return InFrame(at) > 0.5f || out_ >= 1 || out_ <= 0 ? half + way : half + way / out_ * 1.01f;
    }

    /// <summary>Muy por detrás de la cámara saldría del revés.</summary>
    private Vector2 Near(Vector2 at) => at.Clamp(Frame.Position - Frame.Size, Frame.End + Frame.Size);

    /// <summary>Dónde cae un sitio del suelo, aunque quede fuera de la pantalla.</summary>
    public Vector2 Ground(Vector2 at) => OnScreen(Near(at), 0);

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
        Quality.Rest();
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
    /// <param name="lead">De -1 a 1, cuánto se adelanta la cámara. Entonces se deja arrimarse más: dentro del mapa, apartarla enseñaría sitio donde no se dibuja a nadie.</param>
    private void StepAside(Vector2 lead)
    {
        Vector2 eyes = Session.Fog.Eyes, screen = GetViewport().GetVisibleRect().Size;
        Vector2 at = OnScreen(eyes, Space3D.GunHeight), free = at.Clamp(HudTopLeft - new Vector2(0, LeadRoom * Mathf.Max(0, lead.Y)), screen - HudBottomRight + new Vector2(LeadRoom * Mathf.Max(0, -lead.X), 0));
        if (at != free) Camera.Position += Space3D.At(eyes - Under(free, Space3D.GunHeight), 0);
    }
    /// <summary>Lo que ocupa lo escrito en cada lado: la lista de bajas a la derecha, la vida y los aparatos abajo.</summary>
    private static readonly Vector2 HudTopLeft = new(150, 250), HudBottomRight = new(420, 260);
    private const float LeadRoom = 90;

    /// <summary>Dónde queda en la pantalla quien mira cuando la cámara no se adelanta hacia el cursor. Con la manual, donde se ha dejado.</summary>
    public Vector2 Home { get; private set; } = new(960, 540);
    /// <summary>Del personaje al cursor, en el mapa, con la cámara ahí. Con la cámara inclinada no es lo mismo que en la pantalla.</summary>
    public Vector2 FromHome { get; private set; }
    /// <summary>A dónde mira la cámara al pedirle ese sitio, sin salirse del mapa.</summary>
    public Vector2 CenterOf(Vector2 at) => _level?.Bounds is { } bounds ? ViewFrame.Within(at, bounds, _close) : _level == null ? at : new Vector2(960, 540);
    private Vector2 _close = new(1920, 1080);

    /// <summary>La cámara mira a donde miraría la de 2D, con sus mismos límites y sacudidas.</summary>
    private void Follow()
    {
        float zoom = GameSettings.Current.CameraZoom * (Replay.On ? Replay.Zoom : 1);
        // De los dos rayos de arriba y abajo de la pantalla salen la altura y la distancia.
        float far = 1 / Mathf.Tan(Mathf.DegToRad(Pitch - FieldOfView / 2)), near = 1 / Mathf.Tan(Mathf.DegToRad(Pitch + FieldOfView / 2));
        // Lo que acerca quien juega no cambia Frame: a quién se dibuja es lo mismo para todos.
        float closer = Replay.On ? 1 : Session.PlayerCamera.Zoom, ground = GroundHeight / zoom / closer, height = ground / (far - near);

        Vector2 size = new Vector2(1920, 1080) / zoom, eyes = Replay.On ? Replay.Center : _viewed == null ? size / 2 : Session.Fog.Eyes, center = size / 2;
        bool leads = _viewed != null && !Replay.On;
        Vector2 home = eyes;
        if (leads) eyes += Session.PlayerCamera.Lead;
        if (_level.Bounds is { } bounds)
        {
            Vector2 Within(Vector2 view) => ViewFrame.Within(eyes, bounds, view);
            Frame = new Rect2(Within(size) - size / 2, size);
            // Con la cámara inclinada, abajo cabe menos ancho: se arrima más al borde del mapa para no dejar fuera a nadie.
            float narrow = 2 * height / Mathf.Sin(Mathf.DegToRad(Pitch + FieldOfView / 2)) * Mathf.Sin(Mathf.DegToRad(FieldOfView / 2)) * size.Aspect();
            Vector2 close = size / closer;
            _close = new Vector2(narrow - 20 / closer, close.Y);
            center = CenterOf(eyes);
            _covered = new Rect2(Within(close) - close / 2, close);
        }
        else _covered = Frame = new Rect2(Vector2.Zero, size);
        zoom *= closer;
        Shown = _covered;
        _covered = _covered.Grow(FogMargin / zoom);
        if (_viewed != null && (_shaken != _viewed || !IsInstanceValid(_shake))) (_shaken, _shake) = (_viewed, _viewed.GetNodeOrNull<Camera2D>(CameraPath));
        if (_viewed != null && !Replay.On && IsInstanceValid(_shake)) center += _shake.Offset / closer;

        Camera.Rotation = new Vector3(-Mathf.DegToRad(Pitch), 0, 0);
        void Look(Vector2 at) => Camera.Position = Space3D.At(at + Vector2.Down * (ground / 2 - GroundShift / closer + height * near), height);
        if (leads)
        {
            Look(CenterOf(home + Session.PlayerCamera.Placed));
            StepAside(Session.PlayerCamera.Placed / CameraRules.MaxLead(closer));
            (Home, FromHome) = (OnScreen(home, Space3D.GunHeight), Under(Mouse, Space3D.GunHeight) - home);
        }
        Look(center);
        Camera.Near = NearPlane / closer;
        if (leads) StepAside(Session.PlayerCamera.Lead / CameraRules.MaxLead(closer));

        Lay(_fog, _sheets * 0.5f * zoom);
        Lay(_flat, _sheets * zoom);
        _flatSheet.Position = Space3D.At(_covered.GetCenter(), 1);
        _flatSheet.Scale = new Vector3(_covered.Size.X, 1, _covered.Size.Y) / Space3D.PixelsPerUnit;
    }
}
