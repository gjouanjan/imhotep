namespace Imhotep.Simulation.Excavation;

/// <summary>Un monolithe dressé devant la porte : colosse debout, colosse assis ou obélisque.</summary>
public enum MonolithKind : byte { Standing = 0, Seated = 1, Obelisk = 2 }

/// <summary>Un monolithe à sa place définitive, en mètres depuis le milieu de la porte.</summary>
/// <param name="Weight">Part du travail qu'il représente. Un obélisque pesait environ deux cent vingt tonnes.</param>
public readonly record struct Monolith(MonolithKind Kind, float X, float Y, int Weight);

/// <summary>
/// Plan de l'entrée du temple de Louxor, celle de Ramsès II, en mètres depuis le pied du pylône, au milieu de sa porte : x vers l'ouest et le
/// Nil, y vers le nord et Karnak. Longueur et hauteur du pylône, dimensions de la cour, compte des colosses et des obélisques : publiés.
/// Écarts entre les statues, rampe et voies : supposés. Les mêmes nombres servent aux images (outils/louxor).
/// </summary>
public static class GateShape
{
    /// <summary>Seize tranches de pylône, huit par tour, puis les deux moitiés du mur de la cour qui regarde le Nil.</summary>
    public const int Rows = 16, Bands = 18;
    public const float Half = 33, Deep = 10, GateHalf = 3, Tower = 30;
    /// <summary>Assises d'un mètre du pylône, corniche comprise, et du mur de la cour.</summary>
    public const int High = 24, WallHigh = 11;
    /// <summary>Le mur extérieur de la cour, du pylône à la vieille colonnade d'Aménophis III.</summary>
    public const float CourtHalf = 25.5f, WallOut = 27, CourtEnd = -67;
    /// <summary>La rampe monte du côté des terres, le long du pylône : le chemin du fleuve reste libre pour les colosses.</summary>
    public const float RampFoot = -100;
    public const int Slices = Rows;
    public const float SliceWide = (-Half - RampFoot) / Slices;
    /// <summary>Voie des traîneaux sur la rampe et sur le pylône, et voie du fleuve à la rampe.</summary>
    public const float LaneY = -2.4f, RoadY = 24;
    /// <summary>Voies des monolithes : devant les obélisques pour les colosses, dans leur axe pour les obélisques.</summary>
    public const float StatueLane = 21, ObeliskY = 14;
    public const float ObeliskHigh = 23, ObeliskBase = 1.4f;
    /// <summary>
    /// La rampe d'un obélisque, comptée depuis son socle : le pied de la montée côté Nil, l'arête où il bascule, le fond de la fosse, puis le bas
    /// de la seconde rampe, que descendent les cordes. Hauteur : un peu plus que la distance du pied au centre de gravité, comme chez Engelbach.
    /// Longueur : raccourcie, faute de place entre les deux socles ; elle est supposée.
    /// </summary>
    public const float HoistHigh = 11, HoistFoot = 35, HoistCrest = 1.3f, HoistPit = -10.5f, HoistEnd = -25;
    /// <summary>Distance du pied de l'obélisque au point où il bascule.</summary>
    public const float ObeliskBalance = 10;

    /// <summary>Retrait du mur par mètre de hauteur : une façade de pylône penche en arrière.</summary>
    public const float Lean = 0.075f;
    /// <summary>Là où les deux obélisques attendent, couchés, le pied vers le temple.</summary>
    public const float StockX = 58;
    public static float StockY(int monolith) => monolith == 6 ? ObeliskY : ObeliskY - 5;

    /// <summary>Dans l'ordre où on les dresse, du plus loin du fleuve au plus proche ; les obélisques viennent en dernier.</summary>
    public static readonly Monolith[] Monoliths =
    {
        new(MonolithKind.Standing, -26, 4.2f, 45), new(MonolithKind.Standing, -17.5f, 4.2f, 45), new(MonolithKind.Seated, -8, 6, 90),
        new(MonolithKind.Seated, 8, 6, 90), new(MonolithKind.Standing, 17.5f, 4.2f, 45), new(MonolithKind.Standing, 26, 4.2f, 45),
        new(MonolithKind.Obelisk, -13.5f, ObeliskY, 160), new(MonolithKind.Obelisk, 13.5f, ObeliskY, 160),
    };
    public static readonly int MonolithWeight = Monoliths.Sum(m => m.Weight);

    /// <summary>Milieu d'une tranche de pylône, de l'est à l'ouest.</summary>
    public static float BandX(int band) => band >= Rows ? WallOut : band < Rows / 2 ? -Half + Tower / 8 * (band + 0.5f) : GateHalf + Tower / 8 * (band - Rows / 2 + 0.5f);
    public static bool Wall(int band) => band >= Rows;
    /// <summary>Milieu d'une moitié du mur de la cour.</summary>
    public static float WallY(int band) => -Deep + (CourtEnd + Deep) * (band - Rows + 0.5f) / 2;
    public static int TopOf(int band) => Wall(band) ? WallHigh : High;

    /// <summary>Hauteur de la rampe achevée au milieu d'une de ses tranches, comptées depuis le pylône.</summary>
    public static int SliceTop(int slice) => (int)MathF.Ceiling((High - 1) * (1 - slice / (float)Slices));
    public static float SliceX(int slice) => -Half - SliceWide * (slice + 0.5f);

    public static bool Pylon(float x, float y) => MathF.Abs(x) < Half && y < 0 && y > -Deep;
    public static bool Ramp(float x, float y) => x <= -Half && x > RampFoot && y < 0 && y > -Deep;
    /// <summary>Le pied des murs et des flancs, où l'on ne passe pas : la marche serait de plusieurs mètres.</summary>
    public static bool Barred(float x, float y) => !Pylon(x, y) && !Ramp(x, y) && x > RampFoot - 0.01f && x < Half + 1 && y > -Deep - 1 && y < 1 && !(MathF.Abs(x) < GateHalf && y > 0);
}
