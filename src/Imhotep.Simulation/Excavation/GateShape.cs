namespace Imhotep.Simulation.Excavation;

/// <summary>Un monolithe dressé devant ou derrière la porte : colosse debout, colosse assis, obélisque, ou le colosse de mille tonnes du Ramesséum.</summary>
public enum MonolithKind : byte { Standing = 0, Seated = 1, Obelisk = 2, Giant = 3 }

/// <summary>Un monolithe à sa place définitive, en mètres depuis le milieu de la porte.</summary>
/// <param name="Weight">Part du travail qu'il représente. Un obélisque pesait environ deux cent vingt tonnes.</param>
public readonly record struct Monolith(MonolithKind Kind, float X, float Y, int Weight);

/// <summary>Un magasin de brique crue sous sa voûte, long dans le sens x : coin nord-ouest (le plus petit x, le plus petit y) et dimensions, en mètres.</summary>
public readonly record struct Magazine(float X, float Y, float Long, float Wide);

/// <summary>
/// Plan d'un ouvrage dont l'entrée est un pylône, en mètres depuis le pied de ce pylône, au milieu de sa porte ; y va vers le spectateur.
/// Louxor : x vers l'ouest et le Nil, y vers le nord et Karnak. Ramesséum : x vers le nord, y vers l'est et le Nil.
/// Les mêmes nombres servent aux images (outils/louxor, outils/ramesseum). Ce qui est publié et ce qui est supposé : docs/conception.
/// </summary>
public sealed class GateShape
{
    /// <summary>
    /// L'entrée de Ramsès II à Louxor. Longueur et hauteur du pylône, dimensions de la cour, compte des colosses et des obélisques : publiés.
    /// Écarts entre les statues, rampe et voies : supposés.
    /// </summary>
    public static readonly GateShape Louxor = new()
    {
        Half = 33, Tower = 30, High = 24, WallHigh = 11, CourtHalf = 25.5f, WallOut = 27, CourtEnd = -67, WallBands = 2, RampFoot = -100, TrenchEnd = -45, RoadEnd = -105, DepotX = 82,
        // Dans l'ordre où on les dresse, du plus loin du fleuve au plus proche ; les obélisques viennent en dernier.
        Monoliths = new Monolith[]
        {
            new(MonolithKind.Standing, -26, 4.2f, 45), new(MonolithKind.Standing, -17.5f, 4.2f, 45), new(MonolithKind.Seated, -8, 6, 90),
            new(MonolithKind.Seated, 8, 6, 90), new(MonolithKind.Standing, 17.5f, 4.2f, 45), new(MonolithKind.Standing, 26, 4.2f, 45),
            new(MonolithKind.Obelisk, -13.5f, ObeliskY, 160), new(MonolithKind.Obelisk, 13.5f, ObeliskY, 160),
        },
    };

    /// <summary>
    /// Le Ramesséum en entier. Pylône de 69,38 m sur 22, cours de 53 et 53,8 m sur 43, salle à colonnes de 39,6 m sur 29,65, colosse de seize
    /// mètres : C. Leblanc et G. Lecuyot. Épaisseurs des pylônes, hauteur du second, place exacte des colosses, nombre et dessin des magasins,
    /// rampe et chaussées : supposés.
    /// </summary>
    public static readonly GateShape Ramesseum = new()
    {
        Half = 34.7f, Tower = 31.7f, High = 22, WallHigh = 11, CourtHalf = 26.5f, WallOut = 29, CourtEnd = -53, WallBands = 6, WallEnd = -133, RampFoot = -98, TrenchEnd = -168, RoadEnd = -103, DepotX = 96,
        InnerBands = 4, InnerHigh = 16, InnerDeep = 5,
        Monoliths = new Monolith[] { new(MonolithKind.Giant, -13, -43.5f, 330), new(MonolithKind.Seated, 10, -46, 70), new(MonolithKind.Seated, -7.5f, -92, 60), new(MonolithKind.Seated, 7.5f, -92, 60) },
        Magazines = Line(StreetEnd, -56, 26, 25).Concat(Line(-StreetEnd - 25, -56, 26, 25)).ToArray(),
    };

    private static IEnumerable<Magazine> Line(float x, float from, int count, float length)
    {
        // Par groupes de quatre : une ruelle entre deux groupes, assez large pour deux ânes.
        for (int k = 0; k < count; k++)
            if (from - MagazinePitch * (k + 1) - 3 * (k / 4) is var y and > -178) yield return new(x, y, length, MagazinePitch);
    }

    /// <summary>Le Ramesséum est joué en entier, avec sa cour, ses salles et ses magasins ; à Louxor, seule l'entrée l'est.</summary>
    public bool IsDomain => Magazines.Length > 0;

    /// <summary>Seize tranches de pylône, huit par tour, puis les murs latéraux et, s'il y en a un, la façade du second pylône.</summary>
    public const int Rows = 16;
    public const float Deep = 10, GateHalf = 3;
    public int WallBands { get; private init; }
    public int InnerBands { get; private init; }
    public int Bands => Rows + WallBands + InnerBands;
    public float Half { get; private init; }
    public float Tower { get; private init; }
    /// <summary>Assises d'un mètre du pylône, corniche comprise, et des murs latéraux.</summary>
    public int High { get; private init; }
    public int WallHigh { get; private init; }
    /// <summary>Le mur extérieur de la cour, et la fin de celle-ci : la vieille colonnade d'Aménophis III, ou le second pylône.</summary>
    public float CourtHalf { get; private init; }
    public float WallOut { get; private init; }
    public float CourtEnd { get; private init; }
    /// <summary>Le second pylône : hauteur et épaisseur.</summary>
    public int InnerHigh { get; private init; }
    public float InnerDeep { get; private init; }
    private readonly float _wallEnd;
    /// <summary>Là où s'arrête le mur latéral que l'on sculpte.</summary>
    public float WallEnd { get => _wallEnd == 0 ? CourtEnd : _wallEnd; private init => _wallEnd = value; }
    /// <summary>La rampe monte du côté des terres, le long du pylône : le chemin du fleuve reste libre pour les colosses.</summary>
    public float RampFoot { get; private init; }
    /// <summary>Fin de la tranchée de fondation de l'allée, et là où la route tourne vers la rampe.</summary>
    public float TrenchEnd { get; private init; }
    public float RoadEnd { get; private init; }
    /// <summary>Place du premier traîneau ; les autres sont rangés à sa suite.</summary>
    public float DepotX { get; private init; }
    public Magazine[] Magazines { get; private init; } = Array.Empty<Magazine>();
    public const float MagazinePitch = 4.7f, MagazineWall = 2.6f, MagazineHigh = 4.9f;
    /// <summary>La chaussée du nord, entre le temple et les magasins : son milieu, où passent les charges, et son bord.</summary>
    public const float StreetX = 36, StreetEnd = 44;
    /// <summary>L'ouverture laissée dans le mur du nord pour les colosses ; une porte latérale y reste.</summary>
    public const float GapY = -43.5f, GapHalf = 8;

    public const int Slices = Rows;
    public float SliceWide => (-Half - RampFoot) / Slices;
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

    public Monolith[] Monoliths { get; private init; } = Array.Empty<Monolith>();
    public int MonolithWeight => Monoliths.Sum(m => m.Weight);

    /// <summary>
    /// Le chemin d'un colosse du Ramesséum : du quai à la chaussée du nord, puis par l'ouverture du mur jusque dans sa cour. Le dernier point est
    /// devant sa place ; le reste se fait au levier.
    /// </summary>
    public (float X, float Y)[] HaulTo(int monolith)
    {
        var m = Monoliths[Math.Min(monolith, Monoliths.Length - 1)];
        float gap = m.Y > CourtEnd ? GapY : m.Y + 7;
        return new[] { (88f, 33f), (60f, 27f), (StreetX, 14f), (StreetX, gap + 9), (27f, gap), (m.Kind == MonolithKind.Giant ? 4f : Math.Max(m.X, 0), gap) };
    }

    /// <summary>Milieu d'une tranche de pylône, de gauche à droite. Au second pylône, on se tient entre les deux portiques.</summary>
    public float BandX(int band) =>
        Inner(band) ? InnerX(band - Rows - WallBands - InnerBands / 2) :
        band >= Rows ? WallOut : band < Rows / 2 ? -Half + Tower / 8 * (band + 0.5f) : GateHalf + Tower / 8 * (band - Rows / 2 + 0.5f);
    private static float InnerX(int k) => 6.8f * (k < 0 ? k : k + 1) + (k < 0 ? 0.2f : -0.2f);
    /// <summary>Un morceau du mur latéral.</summary>
    public bool Wall(int band) => band >= Rows && band < Rows + WallBands;
    /// <summary>Un morceau de la façade du second pylône, au fond de la première cour.</summary>
    public bool Inner(int band) => band >= Rows + WallBands;
    /// <summary>Milieu d'un morceau du mur de la cour, et sa longueur.</summary>
    public float WallY(int band) => -Deep + (WallEnd + Deep) * (band - Rows + 0.5f) / WallBands;
    public float WallLong => (-Deep - WallEnd) / WallBands;
    public int TopOf(int band) => Wall(band) ? WallHigh : Inner(band) ? InnerHigh : High;

    /// <summary>Hauteur de la rampe achevée au milieu d'une de ses tranches, comptées depuis le pylône.</summary>
    public int SliceTop(int slice) => slice >= Slices ? 0 : (int)MathF.Ceiling((High - 1) * (1 - slice / (float)Slices));
    public float SliceX(int slice) => -Half - SliceWide * (slice + 0.5f);

    public bool Pylon(float x, float y) => MathF.Abs(x) < Half && y < 0 && y > -Deep;
    public bool Ramp(float x, float y) => x <= -Half && x > RampFoot && y < 0 && y > -Deep;
    /// <summary>Le pied des murs et des flancs, où l'on ne passe pas : la marche serait de plusieurs mètres.</summary>
    public bool Barred(float x, float y) => !Pylon(x, y) && !Ramp(x, y) && x > RampFoot - 0.01f && x < Half + 1 && y > -Deep - 1 && y < 1 && !(MathF.Abs(x) < GateHalf && y > 0);
    /// <summary>Sous un magasin : on y bâtit depuis les ruelles et depuis le haut des murs.</summary>
    public bool InMagazine(float x, float y) => Magazines.Any(m => x > m.X && x < m.X + m.Long && y > m.Y && y < m.Y + m.Wide);
}
