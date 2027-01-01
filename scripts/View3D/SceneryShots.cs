using Godot;
using System;
using System.Linq;

/// <summary>
/// Foto fija de los decorados, sin partida: levanta cada mapa, pone a unos cuantos personajes y mira como
/// miraría quien juega. Sirve para revisar un mapa en segundos. La usa tools/scenery-view3d.sh.
/// </summary>
public partial class SceneryShots : Node3D
{
    private const float FogTexel = 8;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        string folder = args[0];
        GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-52, -38, 0), LightColor = new Color("ffeeda"), LightEnergy = 0.48f, ShadowEnabled = true, ShadowBlur = 1.2f, ShadowOpacity = 0.8f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 82, DirectionalShadowFadeStart = 1 });
        var gaze = new OmniLight3D { LightColor = new Color("fff6ea"), OmniRange = 1250 / Space3D.PixelsPerUnit, OmniAttenuation = 0.6f, LightEnergy = 0.36f, ShadowEnabled = true, ShadowOpacity = 0.75f, ShadowBlur = 1.6f };
        AddChild(gaze);
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("020203"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8f96b0"), AmbientLightEnergy = 0.62f, GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.02f, GlowHdrThreshold = 0.95f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive } });
        var camera = new Camera3D { Fov = View3D.FieldOfView, Near = 10, Far = 400, Current = true, RotationDegrees = new Vector3(-View3D.Pitch, 0, 0) };
        AddChild(camera);

        foreach (string name in args.Skip(1))
        {
            string path = MapInfo.Versus.FirstOrDefault(m => m.Id == name)?.Path ?? "res://scenes/modes/Laboratorio.tscn";
            var level = GD.Load<PackedScene>(path).Instantiate<TextLevel>();
            level.Visible = false;
            AddChild(level);
            var map = new Map3D();
            AddChild(map);
            ulong start = Time.GetTicksMsec();
            map.Build(level, name);
            GD.Print($"SCENERY {name}: {Time.GetTicksMsec() - start} ms en levantarlo, {map.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Sum(m => m.Mesh.GetFaces().Length / 3)} triángulos");

            Rect2 area = map.Area;
            // Quien mira, en el sitio libre más cercano al centro de cada mitad.
            Vector2 eyes = Free(level, area.Position + area.Size * new Vector2(0.4f, 0.42f));
            gaze.Position = Space3D.At(eyes, 175);
            for (int i = 0; i < 60; i++) map.Tops.Update(eyes, level.Visibility, _ => 1, 0.1f);
            Texture2D fog = Fog(level, area, eyes);
            RenderingServer.GlobalShaderParameterSet("view3d_fog_area", V(area));
            RenderingServer.GlobalShaderParameterSet("view3d_view_area", V(area));
            RenderingServer.GlobalShaderParameterSet("view3d_eyes", new Vector3(eyes.X, eyes.Y, 1));
            foreach (ShaderMaterial m in map.Materials) Share(m);
            var people = new Node3D();
            AddChild(people);
            var dice = new Random(3);
            for (int i = 0; i < 6; i++)
            {
                var body = new Character3D(CharacterModels.Skin(i), false);
                people.AddChild(body);
                foreach (ShaderMaterial m in body.Materials) Share(m);
                Vector2 at = i == 0 ? eyes : Free(level, eyes + new Vector2(dice.Next(-620, 620), dice.Next(-330, 330)));
                body.Pose(at, dice.Next(6), Vector2.Zero, false, 0.1f);
            }

            void Share(ShaderMaterial m)
            {
                foreach (var (slot, texture) in new[] { ("fog_mask", fog), ("lamp_light", map.LampLight), ("wall_distance", map.WallDistance), ("wall_tops", map.Tops.Texture) }) m.SetShaderParameter(slot, texture);
                m.SetShaderParameter("map_area", V(area));
            }
            foreach (var (shot, center, ground) in new[] { ("juego", eyes, 1150f), ("cerca", eyes + new Vector2(0, -40), 520f), ("mapa", area.GetCenter(), Mathf.Max(area.Size.Y, area.Size.X * 0.56f) * 1.06f) })
            {
                float far = 1 / Mathf.Tan(Mathf.DegToRad(View3D.Pitch - View3D.FieldOfView / 2)), near = 1 / Mathf.Tan(Mathf.DegToRad(View3D.Pitch + View3D.FieldOfView / 2)), height = ground / (far - near);
                camera.Position = Space3D.At(center + Vector2.Down * (ground / 2 - 15 + height * near), height);
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SaveJpg($"{folder}/{name}-{shot}.jpg", 0.9f);
            }
            map.Free();
            level.Free();
            people.Free();
        }
        GetTree().Quit();
    }

    private static Vector4 V(Rect2 r) => new(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y);

    private static Vector2 Free(Level level, Vector2 near)
    {
        for (float r = 0; r < 900; r += 16)
            for (float a = 0; a < Mathf.Tau; a += 0.5f)
                if (near + Vector2.Right.Rotated(a) * r is var p && level.Bounds.Value.Grow(-90).HasPoint(p) && level.Visibility.Walls.All(w => !w.Grow(34).HasPoint(p))) return p;
        return near;
    }

    private static ImageTexture Fog(Level level, Rect2 area, Vector2 eyes)
    {
        var image = Image.CreateEmpty((int)(area.Size.X / FogTexel), (int)(area.Size.Y / FogTexel), false, Image.Format.Rgba8);
        for (int y = 0; y < image.GetHeight(); y++)
            for (int x = 0; x < image.GetWidth(); x++)
                image.SetPixel(x, y, new Color(0, 0, 0, level.Visibility.LineOfSight(eyes, area.Position + new Vector2(x + 0.5f, y + 0.5f) * FogTexel) ? 0 : 0.72f));
        return ImageTexture.CreateFromImage(image);
    }
}
