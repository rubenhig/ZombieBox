using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// Cuánto tarda de verdad cada arma en eliminar a alguien que va de lado a lado, con su cadencia, su cargador,
/// su dispersión y lo que tarda en llegar la bala. Sirve para comparar armas: quien dispara no falla por
/// pulso, solo por la dispersión y porque el otro cambia de sentido. Lo usan tools/weapons-measure.sh y las pruebas.
/// </summary>
public class TimeToKill
{
    public const int MaxTicks = 15 * 60;
    /// <summary>Lo que se tarda en notar que el otro ha cambiado de sentido.</summary>
    private const int ReactionTicks = 12;
    /// <summary>Cada cuánto cambia de sentido.</summary>
    private const int ShortestRun = 30, LongestRun = 120;

    private readonly Random _random;
    public TimeToKill(int seed) => _random = new Random(seed);

    /// <summary>Segundos de media, contando como 15 los intentos que no lo consiguen.</summary>
    public double Seconds(WeaponHolder weapons, int weapon, float distance, bool moving, int tries, bool aiming = false) =>
        Enumerable.Range(0, tries).Average(_ => Once(weapons, weapon, distance, moving, aiming)) / 60.0;

    /// <summary>
    /// De 0 a 1, cuántas veces gana quien apunta contra otro con la misma arma que no, los dos andando de lado. Cuenta
    /// las dos caras: dispersa menos, pero va más despacio y es más fácil darle. Los empates, a medias.
    /// </summary>
    public double WinsAiming(WeaponHolder weapons, int weapon, float distance, int tries) => Enumerable.Range(0, tries).Average(_ =>
        Once(weapons, weapon, distance, moving: true, aiming: true).CompareTo(Once(weapons, weapon, distance, moving: true, aiming: false, GameSettings.Current.AimSpeedShare)) switch { < 0 => 1, 0 => 0.5, _ => 0 });

    private int _tick;

    private int Once(WeaponHolder weapons, int weapon, float distance, bool moving, bool aiming, float targetSpeed = 1)
    {
        weapons.Carried = new Loadout(weapon);
        weapons.Refill();
        Vector2 move = moving ? Vector2.Right : Vector2.Zero;
        // Los ticks no se repiten entre intentos: de ellos sale la dispersión.
        for (int i = 0; i < Math.Max(RecentMovement.Ticks, Steadiness.MaxTicks); i++) weapons.Track(new PlayerCommand { Tick = ++_tick, Move = move, Aiming = aiming });
        weapons.WantsToFire(_tick, default); // suelta el gatillo del intento anterior

        WeaponData data = weapons.Current;
        float speed = GameSettings.Current.PlayerSpeed * targetSpeed / 60, step = data.BulletSpeed / 60;
        var bullets = new List<(Vector2 At, Vector2 Direction, int Age)>();
        var directions = new Queue<int>();
        int direction = _random.Next(2) * 2 - 1, run = _random.Next(ShortestRun, LongestRun), health = Player.MaxHealth, start = _tick;
        float side = 0;
        for (int i = 0; i < ReactionTicks; i++) directions.Enqueue(direction);

        while (_tick - start < MaxTicks)
        {
            _tick++;
            if (run-- <= 0) (direction, run) = (-direction, _random.Next(ShortestRun, LongestRun));
            directions.Enqueue(direction);
            side += direction * speed;
            var target = new Vector2(distance, side);

            // Apunta a donde estará si sigue como se le vio.
            float velocity = directions.Dequeue() * speed;
            float flight = target.Length() / step;
            Vector2 aim = target + new Vector2(0, velocity * flight);
            var controls = new ControlState { Aim = aim, Fire = data.Automatic || weapons.CanFire(_tick) };
            var command = new PlayerCommand { Tick = _tick, Aim = aim.Angle(), Aiming = aiming, Move = move, Weapon = weapon };
            weapons.Track(command);
            command.Fire = weapons.WantsToFire(_tick, controls);
            command.Reload = weapons.Reloading;
            if (weapons.Apply(command))
                for (int p = 0; p < data.Pellets; p++) bullets.Add((Vector2.Zero, Vector2.FromAngle(weapons.SpreadAngle(command, 1, p)), 0));

            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                (Vector2 from, Vector2 ahead, int age) = bullets[i];
                Vector2 to = from + ahead * step;
                bool hit = Geometry2D.GetClosestPointToSegment(target, from, to).DistanceTo(target) <= ProjectileSystem.PlayerRadius;
                if (hit) health -= data.Damage;
                if (hit || age + 1 >= data.LifetimeTicks) bullets.RemoveAt(i);
                else bullets[i] = (to, ahead, age + 1);
            }
            if (health <= 0) return _tick - start;
        }
        return MaxTicks;
    }
}
