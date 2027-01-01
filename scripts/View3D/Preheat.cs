using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Compila al abrir el juego lo que dibuja la vista 3D. La tarjeta gráfica compila cada material la primera vez
/// que lo dibuja con esas luces: todos juntos, al empezar la primera partida, la paraban varios segundos. Aquí
/// va uno por frame, en una escena diminuta con las mismas luces, y casi siempre ya están guardados de otra vez.
/// </summary>
public partial class Preheat : CanvasLayer
{
    /// <summary>A lo que le dan las luces: cambia de sombreador con el primer fogonazo, así que va dos veces.</summary>
    private static readonly string[] Lit = { "floor", "wall", "scenery", "marking", "character", "gun", "hatch", "prop", "cloth" };
    private static readonly string[] Plain = { "behind", "flat", "curtain", "marker", "outside", "glow", "reach" };
    /// <summary>Lo que se dibuja en copias (ver Batch3D).</summary>
    private static readonly string[] Many = { "glow", "mark", "stain", "smoke", "puff", "dash" };
    /// <summary>Si tarda menos, no se enseña nada.</summary>
    private const double Patience = 0.25;

    private readonly Queue<Action> _waiting = new();
    private SubViewport _stage;
    private OmniLight3D _shot;
    private ProgressBar _bar;
    private MeshInstance3D _one;
    private MultiMeshInstance3D _many;
    private int _total;
    private double _spent;

    /// <summary>Ya está todo.</summary>
    public event Action Done;

    // Se quedan cargados: si se soltaran, habría que volver a empezar.
    private static readonly List<Material> Kept = new();

    public override void _Ready()
    {
        Layer = 100;
        AddChild(_stage = new SubViewport { Size = new Vector2I(64, 64), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, PositionalShadowAtlasSize = 256, RenderTargetUpdateMode = SubViewport.UpdateMode.Always });
        _stage.AddChild(new Camera3D { Position = new Vector3(0, 2, 4), RotationDegrees = new Vector3(-25, 0, 0), Current = true });
        OmniLight3D gaze = Stage3D.Gaze();
        gaze.Position = new Vector3(0, 5, 2);
        _stage.AddChild(gaze);
        _stage.AddChild(Stage3D.Key());
        _stage.AddChild(_shot = new OmniLight3D { OmniRange = 8, Position = new Vector3(1, 1, 1), Visible = false });
        _stage.AddChild(new WorldEnvironment { Environment = Stage3D.Air() });
        var box = new BoxMesh();
        _stage.AddChild(_one = new MeshInstance3D { Mesh = box });
        _stage.AddChild(_many = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = box, InstanceCount = 1 }, Visible = false });
        _many.Multimesh.SetInstanceTransform(0, Transform3D.Identity); // sin sitio no se dibuja

        Control root = Ui.Root(this);
        Ui.Full(root, new ColorRect { Color = Ui.Background });
        var middle = Ui.Full(root, new CenterContainer());
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        middle.AddChild(column);
        Ui.Label(column, "Preparando los gráficos…", 28, null, HorizontalAlignment.Center);
        column.AddChild(_bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 14) });
        root.Visible = false;
        _root = root;

        foreach (string name in Lit) Add(_one, Space3D.Material(name), true);
        Add(_many, Space3D.Material("prop"), true);
        Add(_one, new StandardMaterial3D(), true);
        foreach (string name in Plain) Add(_one, Space3D.Material(name));
        foreach (string name in Many) Add(_many, Space3D.Material(name));
        Add(_one, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        Add(_one, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha });
        _waiting.Enqueue(() => { }); // el último también tiene que dibujarse
        _total = _waiting.Count;
    }
    private Control _root;

    private void Add(GeometryInstance3D on, Material material, bool lit = false)
    {
        Kept.Add(material);
        _waiting.Enqueue(() => Show(on, material, false));
        if (lit) _waiting.Enqueue(() => Show(on, material, true));
    }

    private void Show(GeometryInstance3D on, Material material, bool shot)
    {
        _shot.Visible = shot;
        (_one.Visible, _many.Visible) = (on == _one, on == _many);
        on.MaterialOverride = material;
    }

    public override void _Process(double delta)
    {
        _spent += Mathf.Min(delta, 1);
        if (_spent > Patience) _root.Visible = true;
        if (_waiting.Count == 0)
        {
            QueueFree();
            Done?.Invoke();
            return;
        }
        _waiting.Dequeue()();
        _bar.Value = 100.0 * (_total - _waiting.Count) / _total;
    }
}
