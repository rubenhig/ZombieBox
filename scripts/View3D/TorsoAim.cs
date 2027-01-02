using Godot;

/// <summary>
/// Endereza el torso para que el cañón mire a donde van las balas. Las piernas llevan su animación y el torso la
/// suya, que cuenta con su propio giro de cadera: sin esto se sumaría el de las piernas, y andando de lado se
/// apuntaría a otra parte.
/// </summary>
public partial class TorsoAim : SkeletonModifier3D
{
    /// <summary>De 0, tumbado o con las manos ocupadas, a 1, apuntando.</summary>
    public float Share { get; set; } = 1;
    /// <summary>El giro de cadera con el que están hechas las animaciones de apuntar.</summary>
    public float Meant { get; set; }
    /// <summary>De 0 a 1, lo plantado que está: la cadera de lado, el cuerpo bajo y el torso echado sobre el arma.</summary>
    public float Brace { get; set; }
    private const float BraceTurn = 0.7f, BraceLean = 0.3f, BraceDrop = 0.1f;

    private Skeleton3D _skeleton;
    private int _hips, _spine;
    private Basis _straight;

    public override void _Ready()
    {
        _skeleton = GetSkeleton();
        (_hips, _spine) = (_skeleton.FindBone("hips"), _skeleton.FindBone("spine"));
        _straight = _skeleton.GetBoneGlobalRest(_hips).Basis.Inverse();
    }

    public override void _ProcessModification()
    {
        if (Share <= 0) return;
        if (Brace > 0)
        {
            Transform3D hips = _skeleton.GetBoneGlobalPose(_hips);
            _skeleton.SetBoneGlobalPose(_hips, new Transform3D(new Basis(Vector3.Up, BraceTurn * Brace) * hips.Basis, hips.Origin + Vector3.Down * BraceDrop * Brace));
        }
        float off = Mathf.Wrap(TurnOf(_skeleton.GetBoneGlobalPose(_hips).Basis * _straight) - Meant, -Mathf.Pi, Mathf.Pi);
        Transform3D spine = _skeleton.GetBoneGlobalPose(_spine);
        spine.Basis = new Basis(Vector3.Right, BraceLean * Brace * Share) * new Basis(Vector3.Up, -off * Share) * spine.Basis;
        _skeleton.SetBoneGlobalPose(_spine, spine);
    }

    /// <summary>
    /// Prepara las animaciones del torso: las que cuentan con otro giro de cadera (un golpe, lanzar) pasan al de
    /// apuntar, así que al mezclarlas no se tuerce. Devuelve ese giro.
    /// </summary>
    public static float Prepare(AnimationLibrary library, Skeleton3D skeleton, string aiming, params string[] others)
    {
        float meant = HipsIn(library.GetAnimation(aiming), skeleton, 0);
        foreach (string name in others)
        {
            Animation clip = library.GetAnimation(name);
            int track = TrackOf(clip, "spine");
            if (track < 0) continue;
            for (int k = 0; k < clip.TrackGetKeyCount(track); k++)
            {
                float turn = HipsIn(clip, skeleton, clip.TrackGetKeyTime(track, k)) - meant;
                clip.TrackSetKeyValue(track, k, new Quaternion(Vector3.Up, turn) * clip.TrackGetKeyValue(track, k).AsQuaternion());
            }
        }
        return meant;
    }

    /// <summary>El giro de la cadera en un instante de una animación, contando los huesos de los que cuelga.</summary>
    private static float HipsIn(Animation clip, Skeleton3D skeleton, double time)
    {
        int hips = skeleton.FindBone("hips");
        Basis turn = Basis.Identity;
        for (int bone = hips; bone >= 0; bone = skeleton.GetBoneParent(bone))
        {
            int track = TrackOf(clip, skeleton.GetBoneName(bone));
            turn = (track < 0 ? skeleton.GetBoneRest(bone).Basis : new Basis(clip.RotationTrackInterpolate(track, time))) * turn;
        }
        return TurnOf(turn * skeleton.GetBoneGlobalRest(hips).Basis.Inverse());
    }

    private static int TrackOf(Animation clip, string bone)
    {
        for (int i = 0; i < clip.GetTrackCount(); i++)
            if (clip.TrackGetType(i) == Animation.TrackType.Rotation3D && clip.TrackGetPath(i).GetConcatenatedSubNames() == bone) return i;
        return -1;
    }

    private static float TurnOf(Basis basis) => Mathf.Atan2(basis.Z.X, basis.Z.Z);
}
