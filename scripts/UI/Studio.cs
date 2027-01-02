using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// El personaje en 3D dentro de un monitor de los menús. Tiene su propio mundo, pequeño: se dibuja a menos
/// resolución que la pantalla, 30 veces por segundo, y nada mientras no se ve.
/// </summary>
public partial class Studio : TextureRect
{
    /// <summary>Dónde está: en la sala de espera, con un zombi al lado, o en el vestuario, solo y de cuerpo entero.</summary>
    public enum Place { Waiting, Locker }

    private const float Share = 0.72f;
    private const int MostWide = 860, StepMs = 33;

    private readonly Place _place;
    private readonly SubViewport _view = new() { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, PositionalShadowAtlasSize = 512, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true };
    private Camera3D _camera;
    private Character3D _hero, _other;
    private int _skin = -1;
    private WeaponData _weapon;
    private ulong _last;
    private float _turn, _time;
    /// <summary>Cuántas imágenes ha dibujado, para comprobar que se para.</summary>
    public int Drawn { get; private set; }

    public Studio() : this(Place.Waiting) { }
    public Studio(Place place)
    {
        _place = place;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; // aquí nadie se mueve con la física
    }

    public override void _Ready()
    {
        AddChild(_view);
        Texture = _view.GetTexture();
        Resized += Fit;
        Fit();
        // Más oscuro que la partida: encima se escribe.
        DirectionalLight3D key = Stage3D.Key();
        key.LightEnergy *= 0.7f;
        _view.AddChild(key);
        OmniLight3D near = Stage3D.Gaze();
        near.Position = new Vector3(-2.5f, 5, 5);
        near.LightEnergy *= 0.7f;
        _view.AddChild(near);
        Godot.Environment air = Stage3D.Air();
        air.AmbientLightEnergy *= 0.7f;
        air.GlowEnabled = false;
        _view.AddChild(new WorldEnvironment { Environment = air });
        if (_place == Place.Waiting) BuildRoom(); else BuildLocker();
        Dress(PlayerSettings.Skin, LoadoutScreen.Catalog[PlayerSettings.Loadout.First]);
    }

    private void Fit()
    {
        float share = Mathf.Min(Share, MostWide / Mathf.Max(1, Size.X));
        _view.Size = (Vector2I)(Size * share).Max(Vector2.One * 16);
    }

    /// <summary>Qué personaje es y qué lleva.</summary>
    public void Dress(int skin, WeaponData weapon)
    {
        if (!IsNodeReady() && _camera == null) return;
        if (skin != _skin)
        {
            _hero?.QueueFree();
            _view.AddChild(_hero = new Character3D(CharacterModels.Skin(skin), false));
            (_skin, _weapon) = (skin, null);
            _turn = 1;
        }
        if (weapon != _weapon) _turn = 1;
        _hero.Hold(_weapon = weapon);
    }

    public override void _Process(double delta)
    {
        // Parado si no se ve, si la ventana está oculta o si aún no toca.
        ulong now = Time.GetTicksMsec();
        if (!IsVisibleInTree() || !DisplayServer.WindowCanDraw() || now - _last < StepMs) return;
        float passed = Mathf.Min((now - _last) / 1000f, 0.1f);
        _last = now;
        _time += passed;
        _turn = Mathf.MoveToward(_turn, 0, passed * 1.6f);
        (Vector2 at, float facing) = _place == Place.Waiting ? (new Vector2(-52, 6), 1.02f) : (Vector2.Zero, 1.0f);
        // Al cambiar algo se gira para enseñarlo.
        float spin = Mathf.Ease(_turn, 2.4f) * Mathf.Tau + 0.05f * Mathf.Sin(_time * 0.6f);
        _hero.Pose(at, facing + spin, Vector2.Zero, false, passed);
        _hero.Shade(1, false, passed);
        if (_other != null)
        {
            _other.Pose(new Vector2(66, -6), 2.25f + 0.12f * Mathf.Sin(_time * 0.9f), Vector2.Zero, false, passed);
            _other.Shade(1, false, passed);
        }
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        Drawn++;
    }

    // --- Decorados ---

    private void Aim(Vector3 from, Vector3 to, float view)
    {
        _view.AddChild(_camera = new Camera3D { Fov = view, Near = 0.5f, Far = 60, Current = true });
        _camera.LookAtFromPosition(from, to);
    }

    private static StandardMaterial3D Stone(string texture, Color tint, float scale) => new()
    {
        AlbedoTexture = GD.Load<Texture2D>($"res://assets/textures/surfaces/{texture}_color.jpg"), AlbedoColor = tint, Uv1Triplanar = true, Uv1Scale = Vector3.One * scale, Roughness = 0.9f,
    };

    private void Box(Vector3 center, Vector3 size, Material material, float turn = 0) =>
        _view.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = center, RotationDegrees = new Vector3(0, turn, 0) });

    /// <summary>Una caja de madera: tablas dentro de un marco.</summary>
    private void Crate(Vector3 floor, float side, float turn)
    {
        var builder = new BoxBuilder();
        Color plank = new("7d5832"), frame = new("94703f");
        float half = side / 2, bar = side * 0.13f;
        for (int i = 0; i < 5; i++)
        {
            float y = bar + (side - bar * 2) * (i + 0.5f) / 5;
            builder.Add(new Vector3(0, y, 0), new Vector3(side * 0.94f, (side - bar * 2) / 5 * 0.9f, side * 0.94f), plank.Darkened(i % 2 * 0.1f));
        }
        builder.Add(new Vector3(0, half, 0), new Vector3(side * 0.9f, side * 0.96f, side * 0.9f), plank.Darkened(0.55f));
        foreach (float y in new[] { bar / 2, side - bar / 2 })
            foreach (int s in new[] { -1, 1 })
            {
                builder.Add(new Vector3(0, y, s * (half - bar / 2)), new Vector3(side, bar, bar), frame);
                builder.Add(new Vector3(s * (half - bar / 2), y, 0), new Vector3(bar, bar, side), frame);
            }
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) builder.Add(new Vector3(x * (half - bar / 2), half, z * (half - bar / 2)), new Vector3(bar, side, bar), frame.Darkened(0.06f));
        _view.AddChild(new MeshInstance3D { Mesh = builder.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f }, Position = floor, RotationDegrees = new Vector3(0, turn, 0) });
    }

    private void BuildRoom()
    {
        Box(new Vector3(0, -0.1f, 0), new Vector3(24, 0.2f, 16), Stone("tiles", new Color("7a5038"), 0.28f));
        Box(new Vector3(0, 3, -4.2f), new Vector3(24, 6, 0.4f), Stone("concrete", new Color("8a4a34"), 0.3f));
        // Las juntas de los ladrillos.
        var joints = new BoxBuilder();
        for (int row = 0; row < 12; row++)
        {
            joints.Add(new Vector3(0, row * 0.42f, -3.99f), new Vector3(24, 0.035f, 0.03f), new Color("5d2c1d"));
            for (float x = -9 + row % 2 * 0.45f; x < 9; x += 0.9f) joints.Add(new Vector3(x, row * 0.42f + 0.21f, -3.99f), new Vector3(0.035f, 0.42f, 0.03f), new Color("5d2c1d"));
        }
        _view.AddChild(new MeshInstance3D { Mesh = joints.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true } });
        Crate(new Vector3(-4.5f, 0, -2.3f), 1.9f, 6);
        Crate(new Vector3(-2.5f, 0, -2.7f), 1.9f, -3);
        Crate(new Vector3(4.9f, 0, -1.9f), 1.9f, -14);
        var lamp = new OmniLight3D { Position = new Vector3(0.3f, 4.2f, -2.6f), LightColor = new Color("ff9a4a"), LightEnergy = 0.7f, OmniRange = 8 };
        _view.AddChild(lamp);
        _view.AddChild(_other = new Character3D(CharacterModels.Enemy(EnemyKind.All[EnemyKind.Walker]), true));
        Aim(new Vector3(0, 2.3f, 8.4f), new Vector3(0, 1.15f, 0), 30);
    }

    private void BuildLocker()
    {
        Box(new Vector3(0, -0.1f, 0), new Vector3(20, 0.2f, 12), Stone("wood", new Color("8a5a38"), 0.3f));
        Box(new Vector3(0, 4, -2.2f), new Vector3(20, 8, 0.4f), Stone("plaster", new Color("b8733f"), 0.25f));
        // Las rayas de medir a la gente, sin números: nadie sabe cuánto mide un sujeto.
        for (int i = 1; i < 12; i++) Box(new Vector3(0, i * 0.34f, -1.99f), new Vector3(20, i % 2 == 0 ? 0.035f : 0.018f, 0.02f), new StandardMaterial3D { AlbedoColor = new Color("e9b67c") });
        Aim(new Vector3(0, 1.9f, 9.4f), new Vector3(0, 1.32f, 0), 25);
    }
}

/// <summary>
/// Fotos en 3D de personajes, armas y aparatos, para fichas y botones. Se hacen la primera vez que se piden, de
/// una en una, y quedan guardadas: después son una imagen como cualquier otra.
/// </summary>
public partial class Photos : Node
{
    private static readonly Dictionary<string, Texture2D> Taken = new();
    private static readonly Queue<(string Name, Vector2I Size, Func<Node3D> Build, bool Face)> Waiting = new();
    private static readonly Dictionary<string, List<TextureRect>> Wanting = new();
    private static Photos _camera;

    private SubViewport _view;
    private Camera3D _lens;
    private Node3D _model;
    private int _frames;

    /// <summary>La cabeza de un personaje, mirando hacia un lado.</summary>
    /// <param name="left">Mira hacia la izquierda.</param>
    public static TextureRect Head(int skin, bool left = false) => Ask($"head{skin}{left}", new Vector2I(360, 300), () => Person(skin, left ? 2.2f : 0.94f), face: true);

    public static TextureRect Gun(WeaponData weapon) => Ask($"gun{weapon.Id}", new Vector2I(760, 330), () =>
    {
        Guns3D.Gun gun = Guns3D.For(weapon);
        return Thing(gun.Mesh, "gun", new Vector3(0, 90, 0), 2);
    });

    public static TextureRect Gadget(Gadget gadget) => Ask($"gadget{gadget}", new Vector2I(360, 360), () => Thing(Guns3D.Thrown(gadget), "prop", new Vector3(0, gadget == global::Gadget.Camera ? 40 : 25, 0), 1.75f));

    /// <summary>Las va haciendo mientras se está en el menú, para que al abrir «Personalizar» ya estén.</summary>
    public static void Prepare()
    {
        var all = new List<TextureRect>();
        foreach (WeaponData weapon in LoadoutScreen.Catalog.Where((w, i) => w.Selectable || i == Loadout.Pistol)) all.Add(Gun(weapon));
        foreach (Gadget gadget in GadgetInfo.All) all.Add(Gadget(gadget));
        for (int i = 0; i < CharacterSkins.Count; i++) all.Add(Head(i));
        foreach (TextureRect picture in all) picture.Free(); // aquí solo se piden
    }

    private static Node3D Person(int skin, float facing)
    {
        var body = new Character3D(CharacterModels.Skin(skin), false) { Paced = true };
        body.Ready += () =>
        {
            body.Hold(LoadoutScreen.Catalog[Loadout.Default.First]);
            for (int i = 0; i < 4; i++) body.Pose(Vector2.Zero, facing, Vector2.Zero, false, 0.1f);
            body.Shade(1, false, 0);
        };
        return body;
    }

    /// <summary>Un objeto centrado y del tamaño de la foto.</summary>
    private static Node3D Thing(Mesh mesh, string material, Vector3 turn, float wide)
    {
        ShaderMaterial paint = Space3D.Material(material);
        paint.SetShaderParameter("under_fog", 0);
        Aabb box = mesh.GetAabb();
        var holder = new Node3D { RotationDegrees = turn, Scale = Vector3.One * wide / Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z)) };
        holder.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = paint, Position = -box.GetCenter() });
        holder.SetMeta("size", (holder.Transform * new Aabb(-box.Size / 2, box.Size)).Size);
        return holder;
    }

    private static TextureRect Ask(string name, Vector2I size, Func<Node3D> build, bool face = false)
    {
        var picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (Taken.TryGetValue(name, out Texture2D ready)) { picture.Texture = ready; return picture; }
        if (DisplayServer.GetName() == "headless") return picture;
        if (!Wanting.TryGetValue(name, out List<TextureRect> list))
        {
            Wanting[name] = list = new List<TextureRect>();
            Waiting.Enqueue((name, size, build, face));
        }
        list.Add(picture);
        if (!IsInstanceValid(_camera)) ((SceneTree)Engine.GetMainLoop()).Root.CallDeferred(Node.MethodName.AddChild, _camera = new Photos { Name = "Photos" });
        return picture;
    }

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        // También en ella: no lo hereda, y la cámara saldría a medio camino.
        AddChild(_view = new SubViewport { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, PositionalShadowAtlasSize = 512, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true });
        DirectionalLight3D key = Stage3D.Key();
        key.LightEnergy *= 0.8f;
        _view.AddChild(key);
        OmniLight3D near = Stage3D.Gaze();
        near.Position = new Vector3(-2, 4, 5);
        near.LightEnergy *= 0.7f;
        _view.AddChild(near);
        Godot.Environment air = Stage3D.Air();
        (air.BackgroundMode, air.GlowEnabled) = (Godot.Environment.BGMode.ClearColor, false);
        _view.AddChild(new WorldEnvironment { Environment = air });
    }

    public override void _Process(double delta)
    {
        if (Waiting.Count == 0) return;
        var (name, size, build, face) = Waiting.Peek();
        if (_model == null)
        {
            _view.Size = size;
            _view.AddChild(_model = build());
            // Que llene la foto, sea larga o alta. De una persona, solo la cabeza.
            (Vector3 from, Vector3 to, float view) = (new Vector3(0, 2.4f, 6.1f), new Vector3(0, 1.97f, 0), 13.5f);
            if (!face)
            {
                (from, to) = (new Vector3(0, 1.1f, 6.1f), Vector3.Zero);
                Vector3 thing = _model.GetMeta("size").AsVector3();
                view = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Max(thing.Y + thing.Z * 0.2f, thing.X * size.Y / size.X) * 0.64f / from.Length()));
            }
            // Una cámara para cada foto: al cambiar el ángulo de la misma, Godot tarda unos frames en llegar a él.
            _lens?.QueueFree();
            _view.AddChild(_lens = new Camera3D { Fov = view, Near = 0.3f, Far = 40 });
            _lens.LookAtFromPosition(from, to);
            _lens.MakeCurrent();
            _frames = 0;
            return;
        }
        // Un frame para que se coloque la cámara, otro para dibujarla y otro para leerla.
        if (++_frames == 2) _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        if (_frames < 3) return;
        Waiting.Dequeue();
        Texture2D picture = Taken[name] = ImageTexture.CreateFromImage(_view.GetTexture().GetImage());
        foreach (TextureRect rect in Wanting[name]) if (IsInstanceValid(rect)) rect.Texture = picture;
        Wanting.Remove(name);
        _model.QueueFree();
        _model = null;
    }
}
