using Imhotep.Simulation.Construction;

namespace Imhotep.Simulation.Decisions;

/// <summary>
/// Projet de rampe que le joueur règle avant de bâtir : ce qu'il coûtera et ce qu'il risque, avec les règles de halage du
/// chantier. Calcul pur : rien ici ne touche à la simulation.
/// </summary>
/// <param name="Run">Blocs parcourus à l'horizontale pour monter d'une assise (« rampe.pente »).</param>
/// <param name="Width">Largeur en blocs, paire (« rampe.largeur »).</param>
/// <param name="Courses">Assises à gravir ; la première se pose au sol.</param>
/// <param name="BlockMeters">Côté d'un bloc, en mètres (« bloc_m »).</param>
public readonly record struct RampDesign(int Run, int Width, int Courses, float BlockMeters)
{
    /// <summary>Hauteur d'une assise pour un bloc de côté 1.</summary>
    public const float CourseRatio = 0.6365f;
    /// <summary>Choix offerts au joueur, de la plus raide à la plus douce : 32, 21, 16 et 13 %. Plus douce encore, la rampe grossit sans épargner un seul haleur.</summary>
    public static readonly int[] Runs = { 2, 3, 4, 5 };
    /// <summary>Une voie ou deux.</summary>
    public static readonly int[] Widths = { 2, 4 };

    /// <summary>Mètres montés par mètre parcouru.</summary>
    public float Slope => CourseRatio / Run;
    public float LengthMeters => Run * Courses * BlockMeters;
    /// <summary>Cases de rampe à remblayer, puis à démonter : la colonne qui sert l'assise h en compte h de haut.</summary>
    public int FillCells => Run * Width * Courses * (Courses + 1) / 2;
    public float FillCubicMeters => FillCells * CourseRatio * BlockMeters * BlockMeters * BlockMeters;
    /// <summary>Montants et descendants se croisent sans s'attendre.</summary>
    public bool TwoLanes => Width >= 4;

    /// <summary>Haleurs pour monter une pierre de ce poids.</summary>
    public int Haulers(float tons, bool wet) => Hauling.TeamSize(tons, Slope, wet);

    /// <summary>
    /// Un traîneau lâché dévale-t-il ? Oui dès que le poids renvoyé par la pente dépasse le frottement. Le sable mouillé,
    /// qui épargne des bras, rend donc la même rampe plus dangereuse.
    /// </summary>
    public bool RunsAway(bool wet) => Hauling.HaulersPerTon(Slope, wet) > 2f * Hauling.HaulersPerTon(0f, wet);
}
