using Godot;
using System.Collections.Generic;
using System.Linq;

public enum StationKind { Door, Weapon, Perk, Box }

/// <summary>Un sitio del mapa donde se gasta. Sale del mapa, así que es igual en todas partes.</summary>
/// <param name="Value">El bit de la puerta, el arma del catálogo, la ventaja o el número de sitio de la caja.</param>
public record Station(StationKind Kind, Rect2 Area, int Value, int Price)
{
    public Vector2 Center => Area.GetCenter();
    public float DistanceTo(Vector2 from) => from.DistanceTo(from.Clamp(Area.Position, Area.End));
}

/// <summary>Lo que se puede hacer en una estación y por qué no, si no se puede.</summary>
public readonly record struct Offer(string Text, int Price, bool Allowed);

/// <summary>
/// Qué se vende y a quién. Son reglas sin efectos: el servidor las usa para cobrar y los clientes
/// para enseñar el precio.
/// </summary>
public static class Shop
{
    public const float Reach = 70;
    public const int BoxPrice = 600;

    /// <summary>Armas en pared: su letra en el mapa, su puesto en el catálogo y lo que cuestan.</summary>
    private static readonly (char Mark, int Weapon, int Price)[] Walls = { ('e', 2, 600), ('m', 1, 700), ('r', 3, 900) };
    /// <summary>Lo que cuesta cada puerta, por su número en el mapa.</summary>
    private static readonly int[] DoorPrices = { 750, 750, 1000, 500, 500 };
    /// <summary>Lo que puede tocar en la caja y cuánto pesa. El lanzacohetes y el lanzagranadas solo salen aquí.</summary>
    public static readonly (int Weapon, int Weight)[] BoxWeapons = { (1, 3), (2, 3), (3, 3), (5, 3), (8, 3) };

    public static List<Station> Stations(Level level)
    {
        var all = new List<Station>();
        Rect2 Around(Vector2 center) => new Rect2(center, Vector2.Zero).Grow(24);
        for (int door = 0; door < DoorPrices.Length; door++)
            if (level.DoorArea(door) is { } area) all.Add(new Station(StationKind.Door, area, 1 << door, DoorPrices[door]));
        foreach (var (mark, weapon, price) in Walls) all.AddRange(level.Marks(mark).Select(p => new Station(StationKind.Weapon, Around(p), weapon, price)));
        foreach (PerkInfo perk in PerkInfo.All) all.AddRange(level.Marks(perk.Mark).Select(p => new Station(StationKind.Perk, Around(p), (int)perk.Perk, perk.Price)));
        all.AddRange(level.Marks('B').Select((p, i) => new Station(StationKind.Box, Around(p), i, BoxPrice)));
        return all;
    }

    /// <summary>Si ahora hay algo que comprar ahí: la puerta sigue cerrada, la caja está en ese sitio.</summary>
    public static bool IsActive(Station s, int openDoors, int boxSpot) => s.Kind switch
    {
        StationKind.Door => (openDoors & s.Value) == 0,
        StationKind.Box => boxSpot == s.Value,
        _ => true,
    };

    /// <summary>Cómo se llama al señalarla.</summary>
    public static string NameOf(Station s) => s.Kind switch
    {
        StationKind.Door => "puerta",
        StationKind.Box => "caja misteriosa",
        StationKind.Weapon => LoadoutScreen.Catalog[s.Value].DisplayName,
        _ => PerkInfo.All.First(p => (int)p.Perk == s.Value).Title,
    };

    public static Offer For(Station s, Player player)
    {
        Loadout carried = player.Weapons.Carried;
        var perks = (Perk)player.Perks;
        (string text, string no) = s.Kind switch
        {
            StationKind.Door => ("Abrir la puerta", null),
            StationKind.Box => ("Caja misteriosa: un arma al azar", null),
            StationKind.Weapon => (player.Weapons.Weapons[s.Value].DisplayName + (carried.Count == 2 && !carried.Has(s.Value) ? $" en lugar de {player.Weapons.Current.DisplayName}" : ""), carried.Has(s.Value) ? "ya la llevas" : null),
            _ => PerkInfo.All.First(p => (int)p.Perk == s.Value) is var info && perks.HasFlag(info.Perk) ? (info.Title, "ya la tienes")
                : ($"{info.Title}: {info.Description}", PerkInfo.Count(perks) >= PerkInfo.Limit ? $"no caben más de {PerkInfo.Limit}" : null),
        };
        if (no != null) return new Offer($"{text} ({no})", s.Price, false);
        return player.Points >= s.Price ? new Offer($"{KeyMap.Hint("interact")} {text} · {s.Price}", s.Price, true) : new Offer($"{text} · {s.Price} (te faltan {s.Price - player.Points})", s.Price, false);
    }

    /// <summary>La nueva, en la mano. La otra se conserva: si llevaba dos, deja la que estaba usando.</summary>
    public static Loadout With(Loadout carried, int current, int weapon) => new(weapon, carried.Count == 1 ? carried.First : carried.Other(current));
}
