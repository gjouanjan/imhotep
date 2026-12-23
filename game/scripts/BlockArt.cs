namespace Imhotep.Game;

/// <summary>Cases de blocs.png, dans l'ordre où outils/sprites/assembler.py les dessine.</summary>
public static class BlockArt
{
    public const int Columns = 16, Pitch = 66;
    private const int Core = 0, RawCasing = 4, FinishedCasing = 8, Ramp = 12, RampFlat = 36;
    public const int Selection = 44;
    private const int WedgeSteps = 3;
    // Cases propres à blocs_lisse.png (outils/sprites/pyramide_lisse.py).
    private const int Bedrock = 48, Granite = 52, Slopes = 64, Wrap = 128, WrapMore = 240, Bonded = 192, BondedPerKind = 16, RampSteep = 240, RampGentle = 256;
    /// <summary>Poteau de retenue au bord nord de la rampe ; la case suivante, au bord sud.</summary>
    public const int Post = 288;
    private const int Scaffolding = 404;
    /// <summary>Échafaudage dressé sur un gradin, contre la face sud ou contre la face est.</summary>
    public static int Scaffold(bool east, int along) => Scaffolding + (east ? 2 : 0) + (along & 1);
    public const int RowsPlain = 3, RowsSmooth = 26;

    public static int Rock(int bx, int by, int layer) => Bedrock + Variant(bx, by, layer);
    public static int GraniteBeam(int bx, int by, int layer) => Granite + Variant(bx, by, layer);

    /// <summary>Parement taillé en biais. (dx, dy) : côté du gradin où il se trouve ; half : 0 pour l'assise du bas du gradin, 1 pour celle du haut.</summary>
    public static int Slope(int bx, int by, int layer, int dx, int dy, int half)
    {
        int place = (dx, dy) switch { (0, 1) => 0, (1, 1) => 1, (1, 0) => 2, (1, -1) => 3, (0, -1) => 4, (-1, -1) => 5, (-1, 0) => 6, _ => 7 };
        return Slopes + (place * 2 + half) * 4 + Variant(bx, by, layer);
    }

    private static int WrapCell(int n) => (n < 64 ? Wrap : WrapMore) + n;
    private const int WrapPerFace = 38;

    /// <summary>
    /// Rampe enroulée ; face : 0 ouest, 1 sud, 2 est, 3 nord ; lane : 0 contre la pyramide, 3 pour l'épaulement extérieur ;
    /// place : 0 à 5 dans une montée de deux assises, 6 et 7 pour un palier ; top : dessus de la rampe, ou corps enfoui.
    /// </summary>
    public static int WrapPiece(int face, int lane, int place, bool top) =>
        WrapCell(face * WrapPerFace + (top || place >= 6 ? lane * 8 + place : lane < 3 ? lane * 8 + 6 : 32 + place));
    /// <summary>Coin extérieur du virage entre une face et la suivante.</summary>
    public static int WrapCorner(int face, bool odd) => WrapCell(4 * WrapPerFace + face * 2 + (odd ? 1 : 0));
    /// <summary>Sol nu d'un virage.</summary>
    public static int WrapGround => WrapCell(4 * WrapPerFace + 8);

    private static int Variant(int bx, int by, int layer) => (int)((uint)(bx * 73856093 ^ by * 19349663 ^ layer * 83492791) >> 5) & 3;

    public static int Stone(int bx, int by, int layer, bool casing, bool finished) =>
        (!casing ? Core : finished ? FinishedCasing : RawCasing) + Variant(bx, by, layer);

    /// <summary>
    /// Bloc en vraies pierres (outils/sprites/appareil.py) : joints décalés d'un lit à l'autre. (dx, dy) : côtés libres du
    /// bloc dans son assise ; un bloc qui a deux côtés libres forme une arête et reçoit de grandes pierres d'angle taillées.
    /// </summary>
    public static int BondedStone(int bx, int by, int layer, bool casing, bool finished, int dx, int dy)
    {
        uint pick = (uint)(bx * 73856093 ^ by * 19349663 ^ layer * 83492791) >> 5;
        uint piece = (dx, dy) switch
        {
            (1, 1) => 8 + pick % 3,
            (-1, 1) => 11 + pick % 2,
            (1, -1) => 13 + pick % 2,
            (-1, -1) => 15,
            _ => pick % 8,
        };
        return Bonded + (!casing ? 0 : finished ? 2 : 1) * BondedPerKind + (int)piece;
    }

    /// <summary>Tronçon de rampe ; « wedge » = position dans la pente, ou -1 pour un palier ou un tronçon enfoui.</summary>
    /// <param name="exact">Vrai si les cases des pentes de 2 et 4 blocs par assise existent (blocs_lisse.png) ; sinon, petites marches.</param>
    public static int RampPiece(int column, int row, int width, int wedge, int run, bool exact)
    {
        int band = row == 0 ? 0 : row == width - 1 ? 3 : row % 2 == 1 ? 1 : 2; // bordures de brique sur les côtés
        int piece = band * 2 + (column & 1);
        if (wedge >= 0 && exact && run is 2 or 4) return (run == 2 ? RampSteep : RampGentle) + wedge * 8 + piece;
        return wedge < 0 ? RampFlat + piece : Ramp + Math.Min(WedgeSteps - 1, wedge * WedgeSteps / run) * 8 + piece;
    }
}
