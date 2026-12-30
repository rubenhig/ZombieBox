using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// El fondo del menú: tu personaje vigila a oscuras con su linterna y los zombies van llegando.
/// Es solo decorado: no usa nada de la partida, salvo los dibujos y las paredes.
/// </summary>
public partial class Backdrop : CanvasLayer
{
    private const float Zoom = 1.5f, HeroSpeed = 62, ZombieSpeed = 44, Range = 330;
    private const int Zombies = 5;
    // El centro queda libre: a los lados van los paneles del menú.
    private const string Map = """
        ......................
        ...##............##...
        ...##...##..##...##...
        ........#....#........
        ......................
        ...###....##....###...
        ......................
        ......................
        ...###..#....#..###...
        ........##..##........
        ...##............##...
        ......................
        ......................
        """;
    private static readonly Vector2I[] Posts = { new(9, 4), new(12, 4), new(12, 7), new(9, 7), new(6, 6), new(15, 6) };

    private class Walker
    {
        public Sprite2D Sprite;
        public Vector2[] Path = Array.Empty<Vector2>();
        public int Step, Health;
        public double Think, Dead;
    }

    private readonly Random _random = new();
    private readonly Walker _hero = new();
    private readonly List<Walker> _zombies = new();
    private AStarGrid2D _grid;
    private TextLevel _level;
    private Node2D _world, _marks;
    private PointLight2D _flash;
    private double _reload, _wait;
    private Vector2 _shotFrom, _shotTo;
    private double _shotFor;
    private int _post;

    public Backdrop() => Layer = -1;

    public override void _Ready()
    {
        _world = new Node2D { Scale = Vector2.One * Zoom, Position = new Vector2(-96, -60) };
        AddChild(_world);
        AddChild(new CanvasModulate { Color = new Color("141b2b") });
        _world.AddChild(_level = new TextLevel { Layout = Map, Tiles = GD.Load<Texture2D>("res://assets/sprites/environment/tilesheet.png") });
        foreach (Rect2 wall in _level.Visibility.Walls)
        {
            Rect2 r = wall.Grow(-9); // que la luz alcance el borde de la pared
            Vector2 a = r.Position, b = r.End;
            _world.AddChild(new LightOccluder2D { Occluder = new OccluderPolygon2D { Polygon = new[] { a, new(b.X, a.Y), b, new(a.X, b.Y) } } });
        }

        _grid = new AStarGrid2D { Region = new Rect2I(0, 0, 22, 13), CellSize = Vector2.One * TextLevel.Cell, Offset = Vector2.One * TextLevel.Cell / 2, DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles };
        _grid.Update();
        string[] rows = Map.Split('\n').Select(r => r.Trim()).ToArray();
        for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) _grid.SetPointSolid(new Vector2I(x, y), rows[y][x] == '#');

        _marks = new Node2D();
        _marks.Draw += DrawShot;
        _hero.Sprite = Sprite(CharacterSkins.Get(PlayerSettings.Skin, "gun"), Center(Posts[0]));
        _hero.Sprite.AddChild(new PointLight2D { Texture = Beam(), TextureScale = 2.6f, Energy = 1.5f, Color = new Color("ffe9c4"), ShadowEnabled = true, ShadowFilter = Light2D.ShadowFilterEnum.Pcf5, ShadowColor = new Color(0, 0, 0, 0.95f) });
        _hero.Sprite.AddChild(new PointLight2D { Texture = Glow(), TextureScale = 1.5f, Energy = 0.75f, Color = new Color("9db8e8") });
        _hero.Sprite.AddChild(_flash = new PointLight2D { Texture = Glow(), TextureScale = 2.4f, Energy = 0, Color = Ui.Accent, Position = new Vector2(34, 8) });
        // Las luces solo alumbran, si no se dice otra cosa, la capa 0: la de los paneles.
        foreach (Node node in _hero.Sprite.GetChildren()) if (node is PointLight2D light) (light.RangeLayerMin, light.RangeLayerMax) = (Layer, Layer);
        for (int i = 0; i < Zombies; i++)
        {
            var z = new Walker { Sprite = Sprite(GD.Load<Texture2D>("res://assets/sprites/characters/enemy/zoimbie1_hold.png"), Vector2.Zero) };
            _zombies.Add(z);
            Arrive(z);
        }
        _world.AddChild(_marks);
        AddChild(Scrim());
    }

    /// <summary>El personaje elegido puede cambiar sin salir del menú.</summary>
    public void Dress() => _hero.Sprite.Texture = CharacterSkins.Get(PlayerSettings.Skin, "gun");

    public override void _Process(double delta)
    {
        delta = Math.Min(delta, 0.1);
        Walker target = _zombies.Where(z => z.Dead <= 0 && Distance(z) < Range && _level.Visibility.LineOfSight(_hero.Sprite.Position, z.Sprite.Position)).MinBy(Distance);
        _reload -= delta;
        _shotFor -= delta;
        _flash.Energy = _shotFor > 0 ? 1.6f : 0;
        _marks.QueueRedraw();
        if (target != null) Fight(target, delta);
        else if ((_wait -= delta) <= 0 && Walk(_hero, HeroSpeed, 3.5f, delta))
        {
            _post = (_post + _random.Next(1, Posts.Length)) % Posts.Length;
            _hero.Path = _grid.GetPointPath(Cell(_hero), Posts[_post]);
            _hero.Step = 0;
            _wait = 1.5;
        }

        foreach (Walker z in _zombies)
        {
            if (z.Dead > 0)
            {
                z.Sprite.Modulate = new Color(0.7f, 0.25f, 0.2f, (float)Math.Min(1, z.Dead / 2));
                if ((z.Dead -= delta) <= 0) Arrive(z);
                continue;
            }
            if ((z.Think -= delta) <= 0)
            {
                z.Think = 1;
                z.Path = _grid.GetPointPath(Cell(z), Cell(_hero));
                z.Step = Math.Min(1, z.Path.Length);
            }
            if (Distance(z) > 46) Walk(z, ZombieSpeed, 5, delta);
        }
    }

    private void Fight(Walker target, double delta)
    {
        Vector2 to = target.Sprite.Position - _hero.Sprite.Position;
        _hero.Sprite.Rotation = Mathf.RotateToward(_hero.Sprite.Rotation, to.Angle(), (float)delta * 4.5f);
        if (_reload > 0 || Mathf.Abs(Mathf.AngleDifference(_hero.Sprite.Rotation, to.Angle())) > 0.05f) return;
        _reload = 0.42;
        _shotFor = 0.07;
        _shotFrom = _hero.Sprite.Position + new Vector2(34, 8).Rotated(_hero.Sprite.Rotation);
        _shotTo = target.Sprite.Position;
        target.Sprite.Position += to.Normalized() * 7;
        if (--target.Health <= 0) target.Dead = 4;
    }

    private void DrawShot()
    {
        if (_shotFor > 0) _marks.DrawLine(_shotFrom, _shotTo, new Color(Ui.Accent, 0.9f) * 3, 3);
    }

    /// <summary>True si ya ha llegado.</summary>
    private static bool Walk(Walker w, float speed, float turn, double delta)
    {
        if (w.Step >= w.Path.Length) return true;
        Vector2 to = w.Path[w.Step] - w.Sprite.Position;
        if (to.Length() < 6) w.Step++;
        else
        {
            w.Sprite.Position += to.Normalized() * speed * (float)delta;
            w.Sprite.Rotation = Mathf.RotateToward(w.Sprite.Rotation, to.Angle(), turn * (float)delta);
        }
        return false;
    }

    /// <summary>Entra por un borde, fuera de la vista.</summary>
    private void Arrive(Walker z)
    {
        bool side = _random.Next(2) == 0;
        z.Sprite.Position = Center(side ? new Vector2I(_random.Next(2) * 21, _random.Next(13)) : new Vector2I(_random.Next(22), _random.Next(2) * 12));
        z.Sprite.Modulate = Colors.White;
        (z.Health, z.Dead, z.Think) = (3, 0, _random.NextDouble());
    }

    private float Distance(Walker z) => z.Sprite.Position.DistanceTo(_hero.Sprite.Position);
    private static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One / 2) * TextLevel.Cell;
    private static Vector2I Cell(Walker w) => ((Vector2I)(w.Sprite.Position / TextLevel.Cell)).Clamp(Vector2I.Zero, new Vector2I(21, 12));

    private Sprite2D Sprite(Texture2D texture, Vector2 position)
    {
        var sprite = new Sprite2D { Texture = texture, Position = position };
        _world.AddChild(sprite);
        return sprite;
    }

    private static Texture2D Glow() => new GradientTexture2D
    {
        Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f),
        Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0) } },
    };

    private static Texture2D _beam;
    /// <summary>El haz de la linterna, hacia la derecha.</summary>
    private static Texture2D Beam()
    {
        if (_beam != null) return _beam;
        const int size = 384;
        var data = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x - size / 2f, y - size / 2f) / (size / 2f);
                float edge = 1 - Mathf.SmoothStep(0.34f, 0.56f, Mathf.Abs(p.Angle())), far = 1 - Mathf.SmoothStep(0.15f, 1, p.Length());
                int i = (y * size + x) * 4;
                data[i] = data[i + 1] = data[i + 2] = 255;
                data[i + 3] = (byte)(255 * edge * far);
            }
        return _beam = ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgba8, data));
    }

    /// <summary>Oscurece los lados, donde se lee.</summary>
    private static Control Scrim()
    {
        var rect = new ColorRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = new Shader { Code = """
                shader_type canvas_item;
                render_mode unshaded;
                void fragment() {
                    float side = smoothstep(0.12, 0.5, abs(UV.x - 0.5));
                    float ends = smoothstep(0.3, 0.52, abs(UV.y - 0.5));
                    COLOR = vec4(0.03, 0.04, 0.06, max(side * 0.75, ends * 0.7));
                }
                """ } },
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }
}
