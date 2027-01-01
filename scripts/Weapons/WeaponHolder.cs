using Godot;
using System;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Armas de un jugador: cuáles lleva, cadencia, cargador y recarga. Se ejecuta igual en el servidor, que
/// decide, y en el cliente dueño, que así muestra su disparo sin esperar.
/// </summary>
public partial class WeaponHolder : Node
{
    /// <summary>Una pulsación algo temprana se guarda hasta que el arma esté lista.</summary>
    private const int TriggerBufferTicks = 8;
    /// <summary>Si se pierde el aviso de recarga, el servidor empieza algo después: no se castiga.</summary>
    private const int ReloadToleranceTicks = 6;

    /// <summary>Todas las del juego. Las que lleva están en Carried.</summary>
    [Export] public WeaponData[] Weapons { get; set; } = Array.Empty<WeaponData>();

    public int Index { get; private set; }
    public WeaponData Current => Weapons[Index];
    public int Ammo => _ammo[Index];
    public bool Reloading => _reloadEndTick >= 0;

    /// <summary>Lo que tarda en recargar respecto a lo normal.</summary>
    public float ReloadShare { get; set; } = 1;
    private int ReloadTicks => Mathf.RoundToInt(Current.ReloadTicks * ReloadShare);

    private int[] _ammo = Array.Empty<int>();
    private int _readyTick, _triggerUntilTick = -1, _reloadEndTick = -1;
    private bool _wasFiring;

    private Loadout _carried = Loadout.Default;
    /// <summary>Las que lleva encima. Lo decide el servidor.</summary>
    public Loadout Carried
    {
        get => _carried;
        set
        {
            // Al comprar una, se pone la primera: es la que se quiere en la mano.
            bool renewed = value.First != _carried.First;
            _carried = value;
            if (renewed || !value.Has(Index)) Select(value.First);
        }
    }

    public override void _Ready() => Refill();

    /// <summary>Al empezar partida o reaparecer: cargadores llenos y nada pendiente.</summary>
    public void Refill()
    {
        _ammo = Weapons.Select(w => w.MagazineSize).ToArray();
        _readyTick = 0;
        _triggerUntilTick = _reloadEndTick = -1;
    }

    public void Reset()
    {
        Index = _carried.First;
        Refill();
    }

    public void Select(int index)
    {
        if (index < 0 || index >= Weapons.Length) return;
        if (index != Index) _reloadEndTick = -1; // cambiar de arma cancela la recarga
        Index = index;
    }

    /// <summary>
    /// Dueño: convierte los controles en un arma, una recarga y un "disparo en este tick".
    /// Decidirlo aquí evita que un paquete perdido desfase al servidor del cliente.
    /// </summary>
    public bool WantsToFire(int tick, ControlState controls)
    {
        if (controls.SwitchWeapon) Select(Carried.Other(Index));
        if (controls.Weapon is 1 or 2) Select(Carried[controls.Weapon - 1]);
        if (Reloading && tick >= _reloadEndTick) FinishReload();
        if (controls.Reload || Ammo == 0) StartReload(tick);

        if (controls.Fire && !_wasFiring) _triggerUntilTick = tick + TriggerBufferTicks;
        _wasFiring = controls.Fire;
        return (Current.Automatic && controls.Fire || tick <= _triggerUntilTick) && CanFire(tick);
    }

    /// <summary>Aplica lo que pide el comando si el arma lo permite. Es lo que valida el servidor.</summary>
    public bool Apply(PlayerCommand command)
    {
        if (Carried.Has(command.Weapon)) Select(command.Weapon);

        if (command.Reload) StartReload(command.Tick);
        int tolerance = command.Reload ? 0 : ReloadToleranceTicks;
        if (Reloading && command.Tick >= _reloadEndTick - tolerance) FinishReload();

        if (!command.Fire || !CanFire(command.Tick)) return false;

        _ammo[Index]--;
        _triggerUntilTick = -1;
        // La espera la fija el arma que disparó: cambiar de arma no se la salta.
        _readyTick = command.Tick + Current.CooldownTicks;
        return true;
    }

    /// <summary>De 0 a 1, o 0 si no está recargando.</summary>
    public float ReloadProgress(int tick) =>
        Reloading ? Mathf.Clamp(1 - (_reloadEndTick - tick) / (float)Math.Max(1, ReloadTicks), 0, 1) : 0;

    private bool CanFire(int tick) => !Reloading && Ammo > 0 && tick >= _readyTick;

    private void StartReload(int tick)
    {
        if (!Reloading && Ammo < Current.MagazineSize) _reloadEndTick = tick + ReloadTicks;
    }

    private void FinishReload()
    {
        _ammo[Index] = Current.MagazineSize;
        _reloadEndTick = -1;
    }

    private readonly RecentMovement _movement = new();

    /// <summary>Apunta cuánto se mueve en este tick. Hay que llamarlo en todos, también sin disparar.</summary>
    public void Track(PlayerCommand command) => _movement.Add(command.Tick, command.Move.LimitLength(1).Length());

    /// <summary>Dispersión de ahora mismo, en grados a cada lado. Pararse la cierra en 200 ms.</summary>
    public float Spread => Current.SpreadDegrees + Current.MovingSpreadDegrees * _movement.Average;

    /// <summary>
    /// Dirección con la dispersión del arma, mayor en movimiento. Sale del jugador y del tick,
    /// no de un sorteo, para que cliente y servidor obtengan la misma sin enviársela. Si son varios
    /// proyectiles, cada uno cae en su parte del abanico.
    /// </summary>
    public float SpreadAngle(PlayerCommand command, int playerId, int pellet = 0)
    {
        float spread = Spread;
        if (spread == 0) return command.Aim;
        uint h = (uint)command.Tick * 2654435761u ^ (uint)playerId * 2246822519u ^ (uint)pellet * 3266489917u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
        float random = (pellet + h / (float)uint.MaxValue) / Current.Pellets * 2 - 1;
        return command.Aim + Mathf.DegToRad(spread) * random;
    }
}
