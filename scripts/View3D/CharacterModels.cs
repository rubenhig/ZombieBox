using Godot;
using System.Collections.Generic;

/// <summary>Un personaje en 3D: de qué archivo sale y cómo se viste. Cualquier modelo con el esqueleto de KayKit vale.</summary>
/// <param name="Path">GLB. Si no trae animaciones, usa las de CharacterModels.Animations.</param>
public record CharacterModel(string Path)
{
    /// <summary>Mallas que no se enseñan.</summary>
    public string[] Hidden { get; init; } = System.Array.Empty<string>();
    /// <summary>Tono de la ropa, de 0 a 1, o -1 para dejar la suya; cuánto se satura y cuánto se aclara.</summary>
    public float Hue { get; init; } = -1;
    public Vector2 Garment { get; init; } = Vector2.One;
    /// <summary>Tinte de lo gris: armaduras, huesos.</summary>
    public Color Metal { get; init; } = Colors.White;
    public Color Tint { get; init; } = Colors.White;
    public Color Eyes { get; init; } = new("ffb030");
    public float Scale { get; init; } = 1.18f;
    /// <summary>Su color visto desde arriba, en la mezcla. Negro, el que ya lleva.</summary>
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
    /// <summary>De dónde salen las animaciones de los que no las traen.</summary>
    public const string Animations = Folder + "Rogue_Hooded.glb", EnemyAnimations = Folder + "Skeleton_Minion.glb";

    /// <summary>En el mismo orden que CharacterSkins.</summary>
    private static readonly CharacterModel[] Skins =
    {
        new(Folder + "Rogue_Hooded.glb") { Hue = 0.58f, Garment = new(0.8f, 1.1f) },
        new(Folder + "Rogue.glb"),
        new(Folder + "Rogue_Hooded.glb") { Hue = 0.985f, Garment = new(0.85f, 0.95f) },
        new(Folder + "Knight.glb"),
        new(Folder + "Mage.glb") { Trim = ("Mage_Hat", 0.72f) },
        new(Folder + "Knight.glb") { Hidden = new[] { "Knight_Helmet" }, Metal = new("e2b24a"), Hue = 0.09f },
        new(Folder + "Mage.glb") { Hidden = new[] { "Mage_Hat" }, Hue = 0.49f, Garment = new(1.1f, 0.85f) },
        new(Folder + "Barbarian.glb"),
    };

    /// <summary>En el mismo orden que EnemyKind.All.</summary>
    private static readonly CharacterModel[] Enemies =
    {
        new(Folder + "Skeleton_Minion.glb") { Tint = new("8fb86a") },
        new(Folder + "Skeleton_Rogue.glb") { Tint = new("e0b04e"), Hue = 0.11f, Garment = new(0.85f, 0.95f), Eyes = new("ffe14d") },
        new(Folder + "Skeleton_Warrior.glb") { Tint = new("93a9d8"), Eyes = new("59b4ff"), Trim = ("Skeleton_Warrior_Helmet", 0.9f) },
        new(Folder + "Skeleton_Mage.glb") { Tint = new("e07a6c"), Eyes = new("ff3a2a"), Trim = ("Skeleton_Mage_Hat", 0.85f) },
        new(Folder + "Skeleton_Minion.glb") { Tint = new("74e06a"), Eyes = new("b6ff3a") },
    };

    public static CharacterModel Skin(int skin) => Skins[Mathf.PosMod(skin, Skins.Length)];
    public static CharacterModel Enemy(EnemyKind kind) => Enemies[Mathf.Clamp(System.Array.IndexOf(EnemyKind.All, kind), 0, Enemies.Length - 1)];
    public static IEnumerable<CharacterModel> All { get { foreach (var s in Skins) yield return s; foreach (var e in Enemies) yield return e; } }
}
