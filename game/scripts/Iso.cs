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
    /// <summary>Hauteur d'une assise à l'écran : 28 px, ou 25 px pour une pyramide lisse (deux assises par bloc de retrait, soit 51,8°).</summary>
    public static int BlockLayerH { get; private set; } = 28;
    /// <summary>À régler avant de construire la scène d'un monument.</summary>
    public static void UseMonument(bool smooth) => BlockLayerH = smooth ? 25 : 28;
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
