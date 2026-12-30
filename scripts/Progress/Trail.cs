using Godot;
using System;

/// <summary>Color de las balas propias. Solo aspecto.</summary>
/// <param name="Unlock">Logro que lo da, o null si es de todos.</param>
/// <param name="Color">Null para el color de cada arma.</param>
public record Trail(string Title, string Unlock, Color? Color)
{
    /// <summary>Los nuevos, al final: por la red viaja su posición.</summary>
    public static readonly Trail[] All =
    {
        new("Normal", null, null),
        new("Rojo", "first_blood", new Color("ff5a4d")),
        new("Blanco", "far", new Color("ffffff")),
        new("Naranja", "barrel", new Color("ff9a2e")),
        new("Rosa", "round", new Color("ff7ad9")),
        new("Azul", "rescue", new Color("5ab8ff")),
        new("Verde", "no_potato", new Color("8dff5a")),
        new("Morado", "wave10", new Color("b98cff")),
        new("Arcoíris", "streak", new Color("ffffff")) { Rainbow = true },
    };
    public bool Rainbow { get; init; }

    public static Trail Get(int index) => All[index >= 0 && index < All.Length ? index : 0];

    /// <param name="phase">Cambia de una bala a otra, para que no vayan todas iguales.</param>
    public Color For(WeaponData weapon, float phase) => Rainbow ? Godot.Color.FromHsv(Mathf.PosMod(phase, 1), 0.65f, 1) : Color ?? weapon.BulletColor;
}
