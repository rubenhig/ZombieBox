using Godot;

/// <summary>Un daño y su origen. Attacker es null si no lo causó un jugador. Cause, lo que se sabe ya al hacerlo. Shot, si fue una bala.</summary>
public readonly record struct DamageInfo(int Amount, Player Attacker, Vector2 Position, WeaponData Weapon = null, DeathCause Cause = DeathCause.None, ShotInfo? Shot = null);

/// <summary>El disparo de una bala que ha dado: desde dónde y cuándo salió, dónde veía a la víctima quien disparó y con cuántos ticks de retraso.</summary>
public readonly record struct ShotInfo(Vector2 Origin, Vector2 SeenAt, int Tick, int Rewind);
