namespace Imhotep.Game;

/// <summary>Cases de blocs.png, dans l'ordre où outils/sprites/assembler.py les dessine.</summary>
public static class BlockArt
{
    public const int Columns = 16, Pitch = 66;
    private const int Core = 0, RawCasing = 4, FinishedCasing = 8, Ramp = 12, RampFlat = 36;
    public const int Selection = 44;
    private const int WedgeSteps = 3;

    private static int Variant(int bx, int by, int layer) => (int)((uint)(bx * 73856093 ^ by * 19349663 ^ layer * 83492791) >> 5) & 3;

    public static int Stone(int bx, int by, int layer, bool casing, bool finished) =>
        (!casing ? Core : finished ? FinishedCasing : RawCasing) + Variant(bx, by, layer);

    /// <summary>Tronçon de rampe ; « wedge » = position dans la pente, ou -1 pour un palier ou un tronçon enfoui.</summary>
    public static int RampPiece(int column, int row, int width, int wedge, int run)
    {
        int band = row == 0 ? 0 : row == width - 1 ? 3 : row % 2 == 1 ? 1 : 2; // bordures de brique sur les côtés
        int piece = band * 2 + (column & 1);
        return wedge < 0 ? RampFlat + piece : Ramp + Math.Min(WedgeSteps - 1, wedge * WedgeSteps / run) * 8 + piece;
    }
}
