using Godot;
using System;
using System.Linq;

/// <summary>Ventajas que se compran en la partida. Viajan juntas en un solo número.</summary>
[Flags]
public enum Perk { None = 0, Armor = 1, Hands = 2, Boots = 4, Heavy = 8, Medic = 16 }

/// <param name="Mark">Letra con la que se pone en un mapa.</param>
public record PerkInfo(Perk Perk, char Mark, string Title, string Description, int Price, Color Color)
{
    /// <summary>Las que caben a la vez: hay que elegir.</summary>
    public const int Limit = 3;

    public const int ArmorHealth = 2 * ZombiesMode.Heart;
    public const float ReloadShare = 0.55f, SpeedShare = 1.15f, DamageShare = 1.5f;

    public static readonly PerkInfo[] All =
    {
        new(Perk.Armor, 'a', "Blindaje", "Dos corazones más", 1500, new Color("5fa8ff")),
        new(Perk.Hands, 'h', "Manos rápidas", "Recargas en la mitad de tiempo", 1000, new Color("7fd98a")),
        new(Perk.Boots, 'v', "Zapatillas", "Corres un 15 % más", 1000, new Color("ffd35c")),
        new(Perk.Heavy, 'd', "Munición pesada", "Tus balas hacen un 50 % más de daño", 1500, new Color("ff7a6b")),
        new(Perk.Medic, 'k', "Botiquín", "Reanimas el doble de rápido y sin perder un corazón", 800, new Color("e59cff")),
    };

    public static int Count(Perk perks) => All.Count(p => perks.HasFlag(p.Perk));
}
