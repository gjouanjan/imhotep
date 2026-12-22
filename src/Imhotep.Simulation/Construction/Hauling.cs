namespace Imhotep.Simulation.Construction;

/// <summary>
/// Combien d'hommes pour tirer une pierre ? La force à fournir est la somme du frottement, qui dépend du sol, et du poids
/// que la pente renvoie vers l'arrière. Un haleur fournit la même force partout.
///
/// Repères : 18 hommes pour 2,5 t sur une pente de 1 pour 4 (essai de l'équipe d'Obayashi), 172 haleurs pour la statue
/// d'environ 60 t peinte dans la tombe de Djéhoutihotep, à plat sur sol mouillé ; mouiller juste assez le sable divise le
/// frottement par deux (Fall et al., 2014).
/// </summary>
public static class Hauling
{
    /// <summary>Hommes par tonne pour vaincre le frottement, à plat.</summary>
    public const float WetFriction = 3f, DryFriction = 6f;
    /// <summary>Hommes par tonne en plus, pour chaque mètre gagné par mètre parcouru.</summary>
    private const float Climb = 16f;

    public static float HaulersPerTon(float slope, bool wet) => (wet ? WetFriction : DryFriction) + Climb * MathF.Max(0f, slope);

    /// <summary>Effectif d'une équipe, toujours pair : on tire par deux, de part et d'autre de la corde.</summary>
    public static int TeamSize(float tons, float slope, bool wet)
    {
        int n = (int)MathF.Ceiling(tons * HaulersPerTon(slope, wet) - 0.01f);
        return Math.Max(2, n + n % 2);
    }

    /// <summary>Part de l'allure normale que tient une équipe : trop peu nombreuse, elle ralentit.</summary>
    public static float Pace(int crew, float tons, float slope, bool wet) =>
        Math.Clamp(crew / MathF.Max(0.1f, tons * HaulersPerTon(slope, wet)), 0.1f, 1f);
}
