/// <summary>
/// Las armas que lleva un jugador: una o dos, por su posición en el catálogo (WeaponHolder.Weapons). En el
/// multijugador, una principal a elegir y la pistola. Viaja como un solo número, con cuatro bits por arma.
/// </summary>
public readonly record struct Loadout(int First, int Second = -1)
{
    /// <summary>La que llevan todos, para cuando se vacía la principal.</summary>
    public const int Pistol = 0;
    public static Loadout WithPistol(int main) => new(main, Pistol);
    public static readonly Loadout Default = WithPistol(1);

    public int Count => Second < 0 ? 1 : 2;
    public int this[int slot] => slot == 0 ? First : Second;
    public bool Has(int weapon) => weapon >= 0 && (weapon == First || weapon == Second);
    public int Other(int weapon) => Second < 0 ? First : weapon == First ? Second : First;

    public int Pack() => First + 1 | Second + 1 << 4;
    public static Loadout Unpack(int packed) => new((packed & 15) - 1, (packed >> 4 & 15) - 1);

    /// <summary>Si se puede llevar a una partida. Lo comprueba el servidor: lo elige cada cliente.</summary>
    public bool IsValid(WeaponData[] catalog) => IsMain(First, catalog) && Second == Pistol;

    /// <summary>Lo guardado en este ordenador. Antes se llevaban dos a elegir: queda la primera que sea principal.</summary>
    public static Loadout FromSaved(int packed, WeaponData[] catalog)
    {
        Loadout saved = Unpack(packed);
        return IsMain(saved.First, catalog) ? WithPistol(saved.First) : IsMain(saved.Second, catalog) ? WithPistol(saved.Second) : Default;
    }

    private static bool IsMain(int weapon, WeaponData[] catalog) => weapon >= 0 && weapon < catalog.Length && catalog[weapon].Selectable;
}
