using Godot;

namespace Imhotep.Game;

/// <summary>
/// Projection isométrique 2:1 de la fiche de calibration : tuile 128 × 64 px,
/// un bloc = ½ tuile et 28 px par assise : les douze assises de Djéser donnent la vraie silhouette (62 m pour 121 m de base).
/// La simulation travaille en coordonnées cartésiennes de tuiles ; seule cette classe projette.
/// </summary>
public static class Iso
{
    public const int TileW = 128;
    public const int TileH = 64;
    public const int BlockW = 64;
    public const int BlockTopH = 32;
    /// <summary>Hauteur d'une assise à l'écran : 28 px, ou 25 px (3,19 m) à l'échelle réelle et pour une pyramide lisse.</summary>
    public static int BlockLayerH { get; private set; } = 28;
    /// <summary>À régler avant de construire la scène d'un monument.</summary>
    public static void UseMonument(bool smooth, float? blockMeters = null)
    {
        BlockLayerH = smooth || blockMeters != null ? 25 : 28;
        UseScale(blockMeters is { } m ? BlockW * 0.7071f * 0.866f / m : null);
    }

    /// <summary>
    /// Échelle d'une scène, à régler avant de créer ses sprites : pixels par mètre de hauteur (7,8 pour les pyramides ;
    /// 78,4 pour une tombe dont la case vaut 1 m). Sans valeur, les personnages sont dessinés au pixel près.
    /// </summary>
    public static void UseScale(float? pxPerMeter)
    {
        PxPerMeter = pxPerMeter;
        Figure = pxPerMeter is { } px ? ManMeters * px / ManPx : 1f;
    }

    /// <summary>
    /// Exécute une action avec des personnages au pixel près. Les appartements souterrains sont dessinés ainsi, puis
    /// leur nœud entier est réduit : une case y mesure un peu moins de 2 m, et non 10 comme sur le chantier.
    /// </summary>
    public static void DrawnToPixel(Action draw)
    {
        var (px, figure) = (PxPerMeter, Figure);
        (PxPerMeter, Figure) = (null, 1f);
        try { draw(); } finally { (PxPerMeter, Figure) = (px, figure); }
    }

    private const float ManMeters = 1.7f, ManPx = 71f;
    /// <summary>Pixels par mètre de hauteur ; null pour un monument sans échelle réelle.</summary>
    public static float? PxPerMeter { get; private set; }
    /// <summary>Taille d'un personnage par rapport à son dessin : 1 au pixel près, moins quand l'ouvrier mesure 1,70 m à côté du monument.</summary>
    public static float Figure { get; private set; } = 1f;
    /// <summary>Taille d'un dessin dont on connaît la vraie hauteur en mètres.</summary>
    public static float Sized(float meters, float drawnPx) => PxPerMeter is { } px ? meters * px / drawnPx : 1f;
    public const int BlockSpriteH = 64; // case de blocs.png ; les derniers pixels sont vides

    /// <summary>Point continu de la grille (en tuiles) → pixels écran. Le centre de la case (x, y) est (x + 0,5 ; y + 0,5).</summary>
    public static Vector2 ToScreen(float tx, float ty) => new((tx - ty) * (TileW / 2f), (tx + ty) * (TileH / 2f));

    /// <summary>Pixels écran → point continu de la grille (au sol).</summary>
    public static Vector2 ToGrid(Vector2 screen)
    {
        float a = screen.X / (TileW / 2f), b = screen.Y / (TileH / 2f);
        return new Vector2((a + b) / 2f, (b - a) / 2f);
    }

    /// <summary>Centre au sol d'un bloc (coordonnées de la grille bloc, 2 × plus fine que les tuiles).</summary>
    public static Vector2 BlockGround(int bx, int by) => ToScreen((bx + 0.5f) / 2f, (by + 0.5f) / 2f);

    /// <summary>Coin haut-gauche du sprite d'un bloc posé à l'assise <paramref name="layer"/>.</summary>
    public static Vector2 BlockSpriteTopLeft(int bx, int by, int layer)
        => BlockGround(bx, by) - new Vector2(BlockW / 2f, BlockTopH / 2f + BlockLayerH) - new Vector2(0, BlockLayerH * layer);
}
