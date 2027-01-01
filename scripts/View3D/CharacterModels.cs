using Godot;
using System.Collections.Generic;

/// <summary>Un personaje en 3D: de qué archivo sale y cómo se viste. Cualquier modelo con el esqueleto de KayKit vale.</summary>
/// <param name="Path">GLB. Si no trae animaciones, usa las de CharacterModels.Animations.</param>
public record CharacterModel(string Path)
{
    /// <summary>Imagen con sus colores, o null para la que lleva el archivo. Así un modelo sirve para muchos.</summary>
    public string Paint { get; init; }
    /// <summary>Mallas que no se enseñan.</summary>
    public string[] Hidden { get; init; } = System.Array.Empty<string>();
    /// <summary>De las mallas que empiezan por Cabeza_, la única que se enseña.</summary>
    public string Head { get; init; }
    /// <summary>Tono de la ropa, de 0 a 1, o -1 para dejar la suya; cuánto se satura y cuánto se aclara.</summary>
    public float Hue { get; init; } = -1;
    public Vector2 Garment { get; init; } = Vector2.One;
    /// <summary>Tinte de lo gris: armaduras, huesos.</summary>
    public Color Metal { get; init; } = Colors.White;
    public Color Tint { get; init; } = Colors.White;
    public Color Eyes { get; init; } = new("ffb030");
    public float Scale { get; init; } = 1.18f;
    /// <summary>Su color visto desde arriba. Negro, el que ya lleva.</summary>
    public Color Mark { get; init; } = Colors.Black;
    /// <summary>Adornos demasiado grandes: malla y tamaño.</summary>
    public (string Mesh, float Scale)? Trim { get; init; }
}

/// <summary>
/// Qué modelo lleva cada aspecto y cada enemigo. Es el único sitio que hay que tocar para
/// poner otros personajes: mismo esqueleto y mismos nombres de animación.
/// </summary>
public static class CharacterModels
{
    private const string Folder = "res://assets/models/characters/";
    private const string Survivor = Folder + "survivor.glb", Zombie = Folder + "zombie.glb";
    /// <summary>De dónde salen las animaciones de los que no las traen.</summary>
    public const string Animations = Survivor, EnemyAnimations = Zombie;

    private static CharacterModel Person(int color, string head) =>
        new(Survivor) { Paint = Suit(color), Head = head, Tint = new("dedede") }; // algo menos: la luz de la mirada los quemaba

    /// <summary>Los colores de un traje, del 1 al 8.</summary>
    public static string Suit(int color) => Folder + $"survivor_color_{color}.jpg";

    /// <summary>En el mismo orden que CharacterSkins.</summary>
    private static readonly CharacterModel[] Skins =
    {
        Person(1, "casco"), Person(2, "coleta"), Person(3, "electrodos"), Person(4, "cubo"),
        Person(5, "visera"), Person(6, "ala"), Person(7, "ala"), Person(8, "casco"),
    };

    private static CharacterModel Rotten(string file) => new(Folder + file) { Tint = new("e2e2e2") };

    /// <summary>En el mismo orden que EnemyKind.All.</summary>
    private static readonly CharacterModel[] Enemies =
    {
        Rotten("zombie.glb"),
        Rotten("zombie_corredor.glb") with { Eyes = new("ffe14d") },
        Rotten("zombie_tanque.glb") with { Eyes = new("59b4ff") },
        Rotten("zombie_demonio.glb") with { Eyes = new("ff3a2a") },
        Rotten("zombie_explosivo.glb") with { Eyes = new("b6ff3a") },
    };

    public static CharacterModel Skin(int skin) => Skins[Mathf.PosMod(skin, Skins.Length)];
    public static CharacterModel Enemy(EnemyKind kind) => Enemies[Mathf.Clamp(System.Array.IndexOf(EnemyKind.All, kind), 0, Enemies.Length - 1)];
    public static IReadOnlyList<CharacterModel> People => Skins;
    public static IReadOnlyList<CharacterModel> Monsters => Enemies;
}
