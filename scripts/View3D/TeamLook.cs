using Godot;

/// <summary>
/// Cómo se distingue en 3D lo propio de lo rival: por el color y también por la forma. Lo propio es
/// redondo y entero; lo rival, con puntas y partido.
/// </summary>
public static class TeamLook
{
    public const int Own = 0, Rival = 1, Nobody = 2;

    /// <summary>Más vivos que los de los textos, que van sobre negro.</summary>
    private static readonly Color OwnPaint = new("3d9bff"), RivalPaint = new("ff5a43"), NobodyPaint = new("f1e6cf");

    /// <summary>De quién es, para quien juega. Con 0, de nadie.</summary>
    public static int Kind(int team, Player me) => team == 0 ? Nobody : me != null && me.Team == team ? Own : Rival;
    public static Color Paint(int kind) => kind == Own ? OwnPaint : kind == Rival ? RivalPaint : NobodyPaint;

    /// <summary>
    /// El traje entero de cada uno por equipos: los compañeros, de azul y los rivales, de naranja. Con cada cual
    /// con su color, un rival de azul parecía un compañero. Con false, cada uno el suyo.
    /// </summary>
    public static bool Suits { get; } = !LaunchOptions.OwnSuits;
    public static int Suit(int kind) => !Suits || kind == Nobody ? 0 : kind == Own ? 1 : 5;

    private static readonly Texture2D[] Rings = new Texture2D[3];

    /// <summary>La marca bajo los pies: un aro para los compañeros, un rombo abierto para los rivales y un aro doble para uno mismo.</summary>
    public static Texture2D Ring(int kind) => Rings[kind] ??= DrawRing(kind);

    private static Texture2D DrawRing(int kind)
    {
        const int size = 192;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = (new Vector2(x + 0.5f, y + 0.5f) / size * 2 - Vector2.One).Abs();
                float away; // del centro del trazo
                if (kind == Rival)
                {
                    // Cuatro puntas sueltas: no se confunde con un aro ni de reojo.
                    away = Mathf.Abs((p.X + p.Y - 0.9f) / Mathf.Sqrt2);
                    away = Mathf.Max(away, 0.13f - Mathf.Abs(p.X - p.Y) / Mathf.Sqrt2 + 0.07f);
                }
                else
                {
                    away = Mathf.Abs(p.Length() - 0.78f);
                    if (kind == Nobody) away = Mathf.Min(away, Mathf.Abs(p.Length() - 0.58f) + 0.035f);
                }
                float paint = 1 - Mathf.SmoothStep(0.055f, 0.08f, away), rim = 1 - Mathf.SmoothStep(0.1f, 0.15f, away);
                // El canto oscuro hace que se lea también sobre el suelo iluminado.
                image.SetPixel(x, y, new Color(new Color(0.1f, 0.06f, 0.03f).Lerp(Colors.White, paint), Mathf.Max(paint, rim * 0.6f)));
            }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
