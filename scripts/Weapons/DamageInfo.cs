using Godot;

/// <summary>Un daño y su origen. Attacker es null si no lo causó un jugador.</summary>
public readonly record struct DamageInfo(int Amount, Player Attacker, Vector2 Position, WeaponData Weapon = null);
