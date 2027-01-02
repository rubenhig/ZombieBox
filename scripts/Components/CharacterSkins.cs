using Godot;
using System.Collections.Generic;

/// <summary>Los personajes disponibles. Hay uno por jugador, así que nunca se repiten en una partida.</summary>
public static class CharacterSkins
{
    private const string Folder = "res://assets/sprites/characters/skins";
    // Ordenados para que los primeros, que son los que más se ven, se parezcan lo menos posible.
    private static readonly string[] Skins =
    {
        "manBlue", "womanGreen", "hitman1", "robot1",
        "manOld", "soldier1", "survivor1", "manBrown",
    };
    private static readonly Dictionary<(int, string), Texture2D> Loaded = new();

    public static int Count => Skins.Length;

    /// <summary>pose: gun, machine, reload o stand.</summary>
    public static Texture2D Get(int skin, string pose)
    {
        skin = Mathf.PosMod(skin, Count);
        if (!Loaded.TryGetValue((skin, pose), out Texture2D texture))
            Loaded[(skin, pose)] = texture = GD.Load<Texture2D>($"{Folder}/{Skins[skin]}_{pose}.png");
        return texture;
    }
}
