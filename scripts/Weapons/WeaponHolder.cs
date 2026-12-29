using Godot;
using ZombieBox.Netcode;

/// <summary>
/// Armas de un jugador y cuándo pueden disparar. Se ejecuta igual en el servidor, que decide,
/// y en el cliente dueño, que así muestra su disparo sin esperar.
/// </summary>
public partial class WeaponHolder : Node
{
    /// <summary>Una pulsación algo temprana se guarda hasta que el arma esté lista.</summary>
    private const int TriggerBufferTicks = 8;

    [Export] public WeaponData[] Weapons { get; set; } = System.Array.Empty<WeaponData>();

    public int Index { get; private set; }
    public WeaponData Current => Weapons[Index];

    private int _readyTick, _triggerUntilTick = -1;
    private bool _wasFiring;

    public void Select(int index) => Index = Mathf.PosMod(index, Weapons.Length);

    public void Reset()
    {
        Index = 0;
        ReleaseTrigger();
    }

    /// <summary>Al reaparecer: el tiempo de recarga y las pulsaciones pendientes no se heredan.</summary>
    public void ReleaseTrigger()
    {
        _readyTick = 0;
        _triggerUntilTick = -1;
    }

    /// <summary>
    /// Dueño: convierte los controles en un arma y un "disparo en este tick". Decidirlo aquí
    /// evita que un paquete perdido desfase al servidor del cliente mientras se dispara.
    /// </summary>
    public bool WantsToFire(int tick, bool trigger, bool switchWeapon)
    {
        if (switchWeapon) Select(Index + 1);
        if (trigger && !_wasFiring) _triggerUntilTick = tick + TriggerBufferTicks;
        _wasFiring = trigger;
        return (Current.Automatic && trigger || tick <= _triggerUntilTick) && tick >= _readyTick;
    }

    /// <summary>Usa el arma indicada y dispara si la cadencia lo permite. Es lo que valida el servidor.</summary>
    public bool Apply(PlayerCommand command)
    {
        if (command.Weapon < Weapons.Length) Index = command.Weapon;
        // La recarga la fija el arma que disparó: cambiar de arma no se la salta.
        if (!command.Fire || command.Tick < _readyTick) return false;

        _triggerUntilTick = -1;
        _readyTick = command.Tick + Current.CooldownTicks;
        return true;
    }

    /// <summary>
    /// Dirección con la dispersión del arma. Sale del jugador y del tick, no de un sorteo,
    /// para que cliente y servidor obtengan la misma sin enviársela.
    /// </summary>
    public float SpreadAngle(PlayerCommand command, int playerId)
    {
        if (Current.SpreadDegrees == 0) return command.Aim;
        uint h = (uint)command.Tick * 2654435761u ^ (uint)playerId * 2246822519u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
        float random = h / (float)uint.MaxValue * 2 - 1;
        return command.Aim + Mathf.DegToRad(Current.SpreadDegrees) * random;
    }
}
