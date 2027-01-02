using Godot;
using System.Linq;

/// <summary>
/// Cómo se mezclan las animaciones: las piernas siguen el movimiento y el torso apunta. Los
/// árboles se comparten; cada personaje solo guarda sus valores.
/// </summary>
public static class CharacterMotion
{
    /// <summary>A qué parte de la velocidad normal le toca la de andar: al apuntar se va algo más deprisa.</summary>
    private const float WalkShare = 0.5f;
    private const string Skeleton = "Rig/Skeleton3D:";
    private static readonly string[] Torso =
    {
        "spine", "chest", "head", "upperarm.l", "lowerarm.l", "wrist.l", "hand.l", "handslot.l",
        "upperarm.r", "lowerarm.r", "wrist.r", "hand.r", "handslot.r",
    };
    private static readonly string[] Loops =
    {
        "Idle", "Running_A", "Running_C", "Running_Strafe_Left", "Running_Strafe_Right", "Walking_A", "Walking_Backwards",
        "Walking_D_Skeletons", "1H_Ranged_Aiming", "2H_Ranged_Aiming", "Lie_Idle", "Interact",
    };

    private static AnimationNodeBlendTree _person, _enemy;
    public static AnimationNodeBlendTree Person => _person ??= BuildPerson();
    public static AnimationNodeBlendTree Enemy => _enemy ??= BuildEnemy();

    /// <summary>El giro de cadera con el que cuentan las animaciones de apuntar (ver TorsoAim).</summary>
    public static float AimTurn { get; private set; }

    /// <summary>Las animaciones de un archivo, con las que se repiten ya marcadas.</summary>
    public static AnimationLibrary Library(string path)
    {
        if (Libraries.TryGetValue(path, out AnimationLibrary library)) return library;
        Node scene = GD.Load<PackedScene>(path).Instantiate();
        library = scene.GetNode<AnimationPlayer>("AnimationPlayer").GetAnimationLibrary("");
        foreach (string name in Loops.Where(n => library.HasAnimation(n))) library.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        if (path == CharacterModels.Animations) AimTurn = TorsoAim.Prepare(library, scene.GetNode<Skeleton3D>("Rig/Skeleton3D"), "2H_Ranged_Aiming", "Hit_A", "Throw", "Interact");
        scene.Free();
        return Libraries[path] = library;
    }
    private static readonly System.Collections.Generic.Dictionary<string, AnimationLibrary> Libraries = new();

    private static AnimationNodeAnimation Clip(string name) => new() { Animation = name };

    private static T OnlyTorso<T>(T node) where T : AnimationNode
    {
        node.FilterEnabled = true;
        foreach (string bone in Torso) node.SetFilterPath(Skeleton + bone, true);
        return node;
    }

    private static AnimationNodeOneShot Once(float fadeIn, float fadeOut) => new() { FadeInTime = fadeIn, FadeOutTime = fadeOut };

    private static AnimationNodeBlendTree BuildPerson()
    {
        // X: hacia la derecha de quien apunta. Y: hacia delante.
        var move = new AnimationNodeBlendSpace2D { Sync = true };
        move.AddBlendPoint(Clip("Idle"), Vector2.Zero);
        move.AddBlendPoint(Clip("Running_A"), Vector2.Down);
        move.AddBlendPoint(Clip("Walking_A"), Vector2.Down * WalkShare);
        move.AddBlendPoint(Clip("Walking_Backwards"), Vector2.Up);
        move.AddBlendPoint(Clip("Running_Strafe_Left"), Vector2.Left);
        move.AddBlendPoint(Clip("Running_Strafe_Right"), Vector2.Right);

        var tree = new AnimationNodeBlendTree();
        void Add(string name, AnimationNode node, params string[] inputs)
        {
            tree.AddNode(name, node);
            for (int i = 0; i < inputs.Length; i++) tree.ConnectNode(name, i, inputs[i]);
        }
        Add("move", move);
        Add("pace", new AnimationNodeTimeScale(), "move");
        Add("aim1", Clip("1H_Ranged_Aiming"));
        Add("aim2", Clip("2H_Ranged_Aiming"));
        Add("hold", new AnimationNodeBlend2(), "aim1", "aim2");
        Add("torso", OnlyTorso(new AnimationNodeBlend2()), "pace", "hold");
        Add("shoot1", Clip("1H_Ranged_Shoot"));
        Add("shoot2", Clip("2H_Ranged_Shoot"));
        Add("shot", new AnimationNodeBlend2(), "shoot1", "shoot2");
        Add("shotpace", new AnimationNodeTimeScale(), "shot");
        Add("shoot", OnlyTorso(Once(0.02f, 0.15f)), "torso", "shotpace");
        Add("load1", Clip("1H_Ranged_Reload"));
        Add("load2", Clip("2H_Ranged_Reload"));
        Add("load", new AnimationNodeBlend2(), "load1", "load2");
        Add("loadpace", new AnimationNodeTimeScale(), "load");
        Add("reload", OnlyTorso(Once(0.12f, 0.15f)), "shoot", "loadpace");
        Add("pain", Clip("Hit_A"));
        Add("hit", OnlyTorso(Once(0.04f, 0.2f)), "reload", "pain");
        Add("lob", Clip("Throw"));
        Add("lobpace", new AnimationNodeTimeScale(), "lob");
        Add("throw", OnlyTorso(Once(0.05f, 0.2f)), "hit", "lobpace");
        Add("tend", Clip("Interact"));
        Add("help", OnlyTorso(new AnimationNodeBlend2()), "throw", "tend");
        Add("lying", Clip("Lie_Idle"));
        Add("down", new AnimationNodeBlend2(), "help", "lying");
        // Caer y levantarse, encima de todo: mientras, por debajo ya ha cambiado lo demás.
        Add("drop", Clip("Lie_Down"));
        Add("droppace", new AnimationNodeTimeScale(), "drop");
        Add("fall", Once(0.08f, 0.2f), "down", "droppace");
        Add("stand", Clip("Lie_StandUp"));
        Add("standpace", new AnimationNodeTimeScale(), "stand");
        Add("rise", Once(0.1f, 0.25f), "fall", "standpace");
        tree.ConnectNode("output", 0, "rise");
        return tree;
    }

    private static AnimationNodeBlendTree BuildEnemy()
    {
        var move = new AnimationNodeBlendSpace1D { MinSpace = 0, MaxSpace = 2, Sync = true };
        move.AddBlendPoint(Clip("Idle"), 0);
        move.AddBlendPoint(Clip("Walking_D_Skeletons"), 1);
        move.AddBlendPoint(Clip("Running_C"), 2);
        var tree = new AnimationNodeBlendTree();
        tree.AddNode("move", move);
        tree.AddNode("pace", new AnimationNodeTimeScale());
        tree.ConnectNode("pace", 0, "move");
        tree.AddNode("bite", Clip("Unarmed_Melee_Attack_Punch_A"));
        tree.AddNode("bitepace", new AnimationNodeTimeScale());
        tree.ConnectNode("bitepace", 0, "bite");
        tree.AddNode("attack", OnlyTorso(Once(0.1f, 0.2f)));
        tree.ConnectNode("attack", 0, "pace");
        tree.ConnectNode("attack", 1, "bitepace");
        tree.AddNode("pain", Clip("Hit_A"));
        tree.AddNode("hit", OnlyTorso(Once(0.03f, 0.2f)));
        tree.ConnectNode("hit", 0, "attack");
        tree.ConnectNode("hit", 1, "pain");
        tree.ConnectNode("output", 0, "hit");
        return tree;
    }
}
