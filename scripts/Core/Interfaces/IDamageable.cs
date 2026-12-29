using System;

public interface IDamageable
{
    /// <summary>Aplica un daño ya validado por el modo de juego. Solo servidor.</summary>
    void TakeDamage(DamageInfo damage);
}
