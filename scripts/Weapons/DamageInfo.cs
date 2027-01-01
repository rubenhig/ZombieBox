using Godot;

/// <summary>Un daño y su origen. Attacker es null si no lo causó un jugador. Cause, lo que se sabe ya al hacerlo.</summary>
public readonly record struct DamageInfo(int Amount, Player Attacker, Vector2 Position, WeaponData Weapon = null, DeathCause Cause = DeathCause.None);
