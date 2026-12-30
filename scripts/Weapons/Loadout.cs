/// <summary>
/// Las armas que lleva un jugador: una o dos, por su posición en el catálogo (WeaponHolder.Weapons).
/// Viaja como un solo número, con cuatro bits por arma.
/// </summary>
public readonly record struct Loadout(int First, int Second = -1)
{
    public static readonly Loadout Default = new(0, 1);

    public int Count => Second < 0 ? 1 : 2;
    public int this[int slot] => slot == 0 ? First : Second;
    public bool Has(int weapon) => weapon >= 0 && (weapon == First || weapon == Second);
    public int Other(int weapon) => Second < 0 ? First : weapon == First ? Second : First;

    public int Pack() => First + 1 | Second + 1 << 4;
    public static Loadout Unpack(int packed) => new((packed & 15) - 1, (packed >> 4 & 15) - 1);

    /// <summary>Si se puede llevar a una partida. Lo comprueba el servidor: lo elige cada cliente.</summary>
    public bool IsValid(WeaponData[] catalog) =>
        First != Second && First >= 0 && First < catalog.Length && Second >= 0 && Second < catalog.Length && catalog[First].Selectable && catalog[Second].Selectable;
}
