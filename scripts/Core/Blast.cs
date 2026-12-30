using Godot;

/// <summary>Daño de una explosión: todo cerca del centro y cada vez menos hacia el borde.</summary>
public static class Blast
{
    private const float FullShare = 0.35f, EdgeShare = 0.25f;

    /// <summary>
    /// El bidón, como si fuera un arma, para que conste quién mató con él. No se guarda en una
    /// variable estática: un recurso creado desde C# seguiría vivo al apagarse el motor.
    /// </summary>
    public static WeaponData Barrel => GD.Load<WeaponData>("res://resources/weapons/barrel.tres");

    public static int Damage(WeaponData weapon, float distance)
    {
        if (distance > weapon.BlastRadius) return 0;
        float t = Mathf.Clamp((distance / weapon.BlastRadius - FullShare) / (1 - FullShare), 0, 1);
        return Mathf.RoundToInt(weapon.Damage * Mathf.Lerp(1, EdgeShare, t));
    }
}
