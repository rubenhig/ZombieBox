/// <summary>Con qué ha dado uno a alguien. Cada cosa se ve y suena distinta (ver HitMarks).</summary>
public enum HitKind : byte
{
    /// <summary>Una bala que da.</summary>
    Bullet,
    /// <summary>Ha eliminado a un zombi. La baja de otro jugador la cuenta MomentSystem.</summary>
    Kill,
    /// <summary>Su cegadora ha cegado a alguien.</summary>
    Blind,
    /// <summary>Le ha dado una explosión suya: un bidón, una granada o un muñeco.</summary>
    Blast,
}

public static class HitKindInfo
{
    public static string Sound(HitKind kind) => kind switch { HitKind.Kill => "kill_light", HitKind.Blind => "hit_blind", HitKind.Blast => "hit_blast", _ => "hit_marker" };
    /// <summary>Segundos que tiene que pasar para que vuelva a sonar. Los perdigones de un cartucho dan todos a la vez, y las explosiones van en cadena.</summary>
    public static double Quiet(HitKind kind) => kind switch { HitKind.Blast => 0.15, HitKind.Kill => 0.1, _ => 0.05 };
}
