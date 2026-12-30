/// <summary>
/// Objetos que se colocan. Todos con el mismo gesto: una tecla para elegirlo y un clic. Interact no
/// es un objeto: es usar lo que se tiene delante, que viaja en el mismo hueco del comando.
/// </summary>
public enum Item { None, Barricade, Decoy, Barrel, Alarm, Interact = 7 }

/// <summary>Lo que hay que saber de cada objeto para elegirlo.</summary>
public static class ItemInfo
{
    public static readonly Item[] All = { Item.Barricade, Item.Decoy, Item.Barrel, Item.Alarm };

    public static string Title(Item item) => item switch
    {
        Item.Barricade => "Barricada", Item.Decoy => "Señuelo", Item.Barrel => "Bidón", Item.Alarm => "Alarma", _ => "",
    };

    public static string Description(Item item) => item switch
    {
        Item.Barricade => "Tapa la vista y las balas hasta que la rompen",
        Item.Decoy => "Suena como alguien que camina y dispara",
        Item.Barrel => "Cubre de las balas, pero explota si le disparan",
        Item.Alarm => "Te avisa si alguien pasa cerca",
        _ => "",
    };

    /// <summary>Cuántos se llevan por ronda.</summary>
    public static int PerRound(Item item) => item == Item.Barricade ? 2 : item == Item.None ? 0 : 1;

    /// <summary>Si ocupa sitio en el suelo y hay que comprobar que cabe.</summary>
    public static bool IsSolid(Item item) => item is Item.Barricade or Item.Barrel;
}

/// <summary>Los dos objetos de un jugador y cuántos le quedan. Viaja como un solo número.</summary>
public readonly record struct Pockets(Item First, int FirstLeft, Item Second, int SecondLeft)
{
    public static readonly Pockets Default = Full(Item.Barricade, Item.Decoy);

    public static Pockets Full(Item first, Item second, int times = 1) =>
        new(first, ItemInfo.PerRound(first) * times, second, ItemInfo.PerRound(second) * times);
    public Pockets Refilled(int times) => Full(First, Second, times);

    public Item this[int slot] => slot == 0 ? First : Second;
    public bool Has(Item item) => item != Item.None && (item == First || item == Second);
    public int Left(Item item) => item == Item.None ? 0 : item == First ? FirstLeft : item == Second ? SecondLeft : 0;
    public Pockets Spend(Item item) => item == First ? this with { FirstLeft = FirstLeft - 1 } : item == Second ? this with { SecondLeft = SecondLeft - 1 } : this;

    public int Pack() => (int)First | FirstLeft << 4 | (int)Second << 8 | SecondLeft << 12;
    public static Pockets Unpack(int packed) => new((Item)(packed & 15), packed >> 4 & 15, (Item)(packed >> 8 & 15), packed >> 12 & 15);

    /// <summary>Si se puede llevar a una partida. Lo comprueba el servidor: lo elige cada cliente.</summary>
    public bool IsValid => First != Second && System.Array.IndexOf(ItemInfo.All, First) >= 0 && System.Array.IndexOf(ItemInfo.All, Second) >= 0;
}
