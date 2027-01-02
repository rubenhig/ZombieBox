using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un personaje en pantalla: modelo, arma y animaciones. No sabe a quién representa.</summary>
public partial class Character3D : Node3D
{
    private const float RunSpeed = 240;
    /// <summary>A los zombis se les mueve 30 veces por segundo: con cuarenta a la vez es lo que más cuesta, y no se nota.</summary>
    private const float EnemyStep = 1 / 31f;
    private static readonly Color Hurt = new(1f, 0.28f, 0.16f);

    /// <summary>Capa de dibujo de los enemigos: la luz de la mirada no saca sombra de ellos, que costaría otro tanto.</summary>
    public const uint Crowd = 1u << 1;

    public CharacterModel Model { get; }
    /// <summary>Tamaño respecto al del modelo.</summary>
    public float Size { get; set; } = 1;
    /// <summary>Se anima al ritmo del delta que recibe Pose: la repetición va más despacio al final.</summary>
    public bool Paced { get; init; }
    /// <summary>Dónde está la boca del arma, en el mundo.</summary>
    /// <summary>Hacia dónde apunta el cañón, en el suelo. Para comprobar que es hacia donde salen las balas.</summary>
    public float Aim => Space3D.Flat(_gun.GlobalBasis.Z).Angle();
    public Vector3 Muzzle => _gun.GlobalTransform * new Vector3(0, 0.1f, _muzzle);

    private readonly bool _enemy;
    private readonly List<ShaderMaterial> _materials = new();
    private readonly List<MeshInstance3D> _meshes = new();
    private AnimationPlayer _clips;
    private AnimationTree _tree;
    private Node3D _body, _gunSlot;
    private MeshInstance3D _gun;
    private ShaderMaterial _gunMaterial;
    private WeaponData _weapon;
    private Vector2 _stride;
    private Mesh _carried;
    private float _muzzle, _flash, _kick, _down, _help, _busy, _waited, _shown = -1, _fogged = -1, _flashed = -1;
    private bool _dead, _wasDown, _placed, _shadow = true;

    public Character3D() { }
    public Character3D(CharacterModel model, bool enemy) => (Model, _enemy) = (model, enemy);

    public IEnumerable<ShaderMaterial> Materials => _materials;

    public override void _Ready()
    {
        _body = GD.Load<PackedScene>(Model.Path).Instantiate<Node3D>();
        AddChild(_body);
        foreach (string name in Model.Hidden) if (_body.FindChild(name, true, false) is Node3D part) part.Visible = false;
        if (Model.Head != null) foreach (Node3D head in _body.FindChildren("Cabeza_*", "Node3D", true, false).Cast<Node3D>()) head.Visible = head.Name == "Cabeza_" + Model.Head;
        if (Model.Trim is { } trim && _body.FindChild(trim.Mesh, true, false) is Node3D big) big.Scale *= trim.Scale;
        CharacterMeshes.Join(Model, _body);
        foreach (MeshInstance3D mesh in _body.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) Dress(mesh);
        if (!_enemy) AddGun();

        _clips = _body.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
        if (_clips == null)
        {
            _body.AddChild(_clips = new AnimationPlayer { Name = "AnimationPlayer" });
            _clips.AddAnimationLibrary("", CharacterMotion.Library(_enemy ? CharacterModels.EnemyAnimations : CharacterModels.Animations));
        }
        else CharacterMotion.Library(Model.Path); // marca las que se repiten
        _tree = new AnimationTree { TreeRoot = _enemy ? CharacterMotion.Enemy : CharacterMotion.Person, AnimPlayer = "../AnimationPlayer" };
        _body.AddChild(_tree);
        if (_enemy)
        {
            _tree.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
            _waited = GD.Randf() * EnemyStep; // que no les toque a todos en el mismo frame
        }
        else
        {
            Set("torso/blend_amount", 1);
            Set("lobpace/scale", 2.4f);
            Set("droppace/scale", 2.6f);
            Set("standpace/scale", 2f);
            if (Paced) _tree.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
            var skeleton = _body.GetNode<Skeleton3D>("Rig/Skeleton3D");
            skeleton.AddChild(_aim = new TorsoAim { Meant = CharacterMotion.AimTurn });
        }
        Revive();
    }

    private TorsoAim _aim;
    /// <summary>Está apuntando: se planta de lado y se echa sobre el arma.</summary>
    public bool Aims { get; set; }

    private void Dress(MeshInstance3D mesh)
    {
        if (CharacterMeshes.IsMark(mesh))
        {
            mesh.Visible = false;
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            if (mesh.Name == "Equipo_companero") _mate = mesh; else _rival = mesh;
        }
        else _meshes.Add(mesh);
        mesh.LodBias = _enemy ? 0.12f : 0.5f; // se ven pequeños, y los enemigos son muchos
        if (_enemy) mesh.Layers = Crowd;
        if (CharacterMeshes.Glows(mesh))
        {
            // Los ojos no dan sombra: la da la cabeza.
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _meshes.Remove(mesh);
        }
        for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            var source = mesh.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D;
            bool glows = source is { EmissionEnabled: true };
            mesh.SetSurfaceOverrideMaterial(i, glows ? _eyes ??= Cloth(source, glows) : _cloth ??= Cloth(source, glows));
        }
    }

    /// <summary>Uno por personaje, y otro si le brillan los ojos: el resto de sus mallas comparten textura.</summary>
    private ShaderMaterial Cloth(BaseMaterial3D source, bool glows)
    {
        ShaderMaterial material = Space3D.Material("character");
        material.SetShaderParameter("skin", Model.Paint is { } paint && !glows ? GD.Load<Texture2D>(paint) : source?.AlbedoTexture);
        material.SetShaderParameter("garment_hue", Model.Hue);
        material.SetShaderParameter("garment", Model.Garment);
        material.SetShaderParameter("metal", Model.Metal);
        material.SetShaderParameter("tint", Model.Tint);
        material.SetShaderParameter("mark", Model.Mark);
        if (glows) material.SetShaderParameter("glow", Model.Eyes * 2.5f);
        _materials.Add(material);
        if (_enemy || glows) return material; // los zombis son demasiados para dibujarlos dos veces
        ShaderMaterial behind = Space3D.Material("behind");
        behind.SetShaderParameter("skin", material.GetShaderParameter("skin"));
        material.NextPass = behind;
        _materials.Add(behind);
        return material;
    }
    private ShaderMaterial _cloth, _eyes;

    private void AddGun()
    {
        var skeleton = _body.GetNode<Skeleton3D>("Rig/Skeleton3D");
        var hand = new BoneAttachment3D { BoneName = "handslot.r" };
        skeleton.AddChild(hand);
        // El hueso mira de lado: con este giro el cañón sale hacia delante.
        hand.AddChild(_gunSlot = new Node3D { Transform = new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Zero) });
        _gunMaterial = Space3D.Material("gun");
        _gunSlot.Scale = Vector3.One * 1.25f; // algo grande: desde arriba tiene que reconocerse
        _gunSlot.AddChild(_gun = new MeshInstance3D { MaterialOverride = _gunMaterial });
        _meshes.Add(_gun);
        _materials.Add(_gunMaterial);
    }

    // Cada frame: se guardan ya hechos, que crear nombres da trabajo al recolector y eso son tirones.
    private static readonly StringName Move = "parameters/move/blend_position", Pace = "parameters/pace/scale", Down = "parameters/down/blend_amount", Help = "parameters/help/blend_amount";
    private static readonly StringName ClarityName = "clarity", UnderFog = "under_fog", FlashName = "flash", GlowName = "glow", SkinName = "skin";

    private void Set(string parameter, Variant value) => _tree.Set("parameters/" + parameter, value);
    private void Fire(string shot) => Set(shot + "/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);

    // --- Lo que le pasa ---

    /// <summary>La marca que lleva puesta: de compañero, de rival o ninguna.</summary>
    public void Mark(bool mate, bool rival)
    {
        if (_mate != null && _mate.Visible != mate) _mate.Visible = mate;
        if (_rival != null && _rival.Visible != rival) _rival.Visible = rival;
    }
    private MeshInstance3D _mate, _rival;

    /// <summary>El traje de su equipo, o 0 para el suyo. La cabeza no cambia: sigue diciendo quién es.</summary>
    public void Wear(int suit)
    {
        if (suit == _suit || Model.Paint == null || _cloth == null) return;
        _suit = suit;
        Texture2D paint = GD.Load<Texture2D>(suit == 0 ? Model.Paint : CharacterModels.Suit(suit));
        _cloth.SetShaderParameter(SkinName, paint);
        ((ShaderMaterial)_cloth.NextPass)?.SetShaderParameter(SkinName, paint);
    }
    private int _suit;

    /// <summary>Lo que lleva en la mano en vez del arma, o null.</summary>
    public void Carry(Mesh thing)
    {
        if (thing == _carried) return;
        _carried = thing;
        _gun.Mesh = thing ?? Guns3D.For(_weapon).Mesh;
        Set("hold/blend_amount", thing == null && Guns3D.For(_weapon).TwoHands ? 1 : 0);
    }

    /// <summary>Lanza algo: el brazo va y vuelve, con la mano ya vacía.</summary>
    public void Throw()
    {
        _busy = 0.42f;
        Fire("throw");
    }

    /// <summary>La mecha del que explota, de 0 a 1: se le encienden los bultos, se pone al rojo y se hincha.</summary>
    /// <param name="threat">De 0 a 1, lo cerca que está de estallar.</param>
    public void Fuse(float beat, float threat)
    {
        _eyes?.SetShaderParameter(GlowName, Model.Eyes * Mathf.Lerp(0.15f, 2.5f, beat));
        _fuse = beat * threat;
    }
    private float _fuse;

    public void Hold(WeaponData weapon)
    {
        if (weapon == _weapon) return;
        _weapon = weapon;
        Guns3D.Gun gun = Guns3D.For(weapon);
        (_gun.Mesh, _muzzle, _carried) = (gun.Mesh, gun.Muzzle, null);
        foreach (string blend in new[] { "hold", "shot", "load" }) Set(blend + "/blend_amount", gun.TwoHands ? 1 : 0);
        Set("shotpace/scale", 1.6f);
    }

    public void Shoot()
    {
        _kick = 1;
        Fire("shoot");
    }

    /// <summary>El arma da un tirón más al rematar a alguien.</summary>
    public void Flourish() => _kick = 2.4f;

    /// <summary>Empieza o deja de recargar. Dura lo que tarda el arma.</summary>
    public void Reload(bool on)
    {
        if (on == _reloading) return;
        _reloading = on;
        if (on)
        {
            Set("loadpace/scale", (Guns3D.For(_weapon).TwoHands ? 1.6f : 1.17f) / _weapon.ReloadSeconds);
            Fire("reload");
        }
        else Set("reload/request", (int)AnimationNodeOneShot.OneShotRequest.FadeOut);
    }
    private bool _reloading;

    private void Fallen(float on) { foreach (ShaderMaterial material in _materials) material.SetShaderParameter("fallen", on); }

    public void TakeHit()
    {
        _flash = 1;
        Fire("hit");
    }

    public void Attack()
    {
        Set("bitepace/scale", 2.2f);
        Fire("attack");
    }

    public void Die()
    {
        if (_aim != null) _aim.Share = 0;
        Fallen(1);
        _dead = true;
        _flash = 0.7f;
        _tree.Active = false;
        if (_gun != null) _gun.Visible = false;
        _clips.Play(_enemy && _clips.HasAnimation("Death_C_Skeletons") && GD.Randf() < 0.6f ? "Death_C_Skeletons" : "Death_A", 0.1);
    }

    /// <summary>Como nuevo, para volver a usarlo.</summary>
    public void Revive()
    {
        Fallen(0);
        _dead = false;
        _fuse = 0;
        (_flash, _kick, _down, _help, _busy, _reloading, _placed, _stride) = (0, 0, 0, 0, 0, false, false, Vector2.Zero);
        _clips.Stop();
        _tree.Active = true;
        _body.Position = Vector3.Zero;
        if (!_enemy) (_lean, _body.Basis) = (0, Basis.Identity);
        if (_gun != null) _gun.Visible = true;
        Aims = false;
        if (_aim != null) _aim.Brace = 0;
    }

    // --- Cada frame ---

    /// <param name="velocity">En píxeles por segundo, en el mundo.</param>
    /// <param name="helping">Está reanimando a alguien.</param>
    public void Pose(Vector2 at, float angle, Vector2 velocity, bool downed, float delta, bool helping = false)
    {
        Position = Space3D.At(at);
        Rotation = new Vector3(0, Space3D.Yaw(angle), 0);
        Scale = Vector3.One * Model.Scale * Size * (1 + 0.1f * _fuse);
        float speed = velocity.Length();
        if (_enemy)
        {
            _waited += delta;
            if (_waited < EnemyStep || !_tree.Active) return;
            _stride.X = Mathf.MoveToward(_stride.X, speed < 8 ? 0 : speed < 160 ? 1 : 2, _waited * 6);
            _tree.Set(Move, _stride.X);
            _tree.Set(Pace, speed < 8 ? 1 : speed < 160 ? Mathf.Clamp(speed / 62, 0.8f, 2.6f) : speed / 200);
            _tree.Advance(_waited);
            _waited = 0;
        }
        else
        {
            // Respecto a donde apunta: hacia delante, hacia atrás o de lado.
            Vector2 local = (velocity / RunSpeed).LimitLength(1).Rotated(-angle);
            _stride = _stride.Lerp(new Vector2(local.Y, local.X), 1 - Mathf.Exp(-14 * delta));
            _tree.Set(Move, _stride);
            _tree.Set(Pace, speed < 8 ? 1 : 1.15f + 0.45f * Mathf.Max(0, -_stride.Y));
            // A quien se encuentra ya caído no se le ve caer.
            if (_placed && downed != _wasDown)
            {
                Fire(downed ? "fall" : "rise");
                if (!downed) _busy = 0.9f;
            }
            else if (!_placed && downed) _down = 1;
            (_placed, _wasDown) = (true, downed);
            _down = Mathf.MoveToward(_down, downed ? 1 : 0, delta * 4);
            _tree.Set(Down, _down);
            _help = Mathf.MoveToward(_help, helping ? 1 : 0, delta * 6);
            _tree.Set(Help, _help);
            _busy -= delta;
            _aim.Share = 1 - _down;
            _aim.Brace = Mathf.MoveToward(_aim.Brace, Aims && !downed && !helping ? 1 : 0, delta * 7);
            _kick = Mathf.MoveToward(_kick, 0, delta * 9);
            _gun.Position = new Vector3(0, 0, 0.1f * _aim.Brace - 0.16f * _kick);
            _gun.Visible = !downed && !helping && _busy <= 0;
            if (Paced && _tree.Active) _tree.Advance(delta);
        }
    }

    /// <summary>Se echa hacia donde salta, o se endereza si es null. Después de Pose.</summary>
    /// <param name="angle">Hacia dónde mira.</param>
    public void Lean(float? way, float angle, float delta)
    {
        if (way is { } to) _leanWay = Basis.FromEuler(new Vector3(0, Space3D.Yaw(angle), 0)).Inverse() * Space3D.Direction(to);
        _lean = Mathf.MoveToward(_lean, way != null ? 1 : 0, delta * (way != null ? 20 : 6)); // entra de golpe y se levanta más despacio
        _body.Basis = _lean <= 0 ? Basis.Identity : new Basis(Vector3.Up.Cross(_leanWay).Normalized(), _lean * 0.6f);
    }
    private float _lean;
    private Vector3 _leanWay = Vector3.Back;

    /// <summary>Sube del suelo o se hunde en él, en unidades.</summary>
    public void Sink(float depth) => _body.Position = Vector3.Down * depth;

    /// <param name="clarity">De 0 a 1, cuánto se distingue.</param>
    /// <param name="fogged">Si la niebla lo oscurece.</param>
    public void Shade(float clarity, bool fogged, float delta)
    {
        _flash = Mathf.MoveToward(_flash, 0, delta * 5);
        Visible = clarity > 0.02f;
        // Lo que no se ve no se mueve: cuesta bastante con muchos zombis.
        if (!_dead && _tree.Active != Visible) _tree.Active = Visible;
        if (!Visible) return;
        bool shadow = clarity > 0.6f;
        if (shadow != _shadow)
        {
            _shadow = shadow;
            foreach (MeshInstance3D mesh in _meshes) mesh.CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        }
        float fog = fogged ? 1 : 0;
        float heat = Mathf.Max(_flash * 0.75f, _fuse * 0.6f);
        if (clarity == _shown && fog == _fogged && heat == _flashed) return;
        (_shown, _fogged, _flashed) = (clarity, fog, heat);
        foreach (ShaderMaterial material in _materials)
        {
            material.SetShaderParameter(ClarityName, clarity >= 1 ? 2 : clarity);
            material.SetShaderParameter(UnderFog, fog);
            material.SetShaderParameter(FlashName, new Color(Hurt, heat));
        }
    }
}
