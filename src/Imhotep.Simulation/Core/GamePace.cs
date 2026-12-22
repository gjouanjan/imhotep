namespace Imhotep.Simulation.Core;

/// <summary>
/// Rythme du jeu, commun à tous les chantiers et aux tombes. À l'échelle réelle, ×1 est le temps réel : on marche à 5 km/h.
/// Le joueur accélère par paliers. La simulation garde ses pas ; c'est leur cadence qui change.
/// </summary>
public static class GamePace
{
    /// <summary>Allure d'un marcheur, 5 km/h.</summary>
    public const float WalkMetersPerSecond = 1.39f;

    /// <summary>Paliers quand ×1 est le temps réel ; ×14 correspond à l'ancienne allure du chantier.</summary>
    public static readonly int[] RealTimeLevels = { 1, 5, 14, 30, 70, 140, 280 };
    /// <summary>Paliers d'un monument sans échelle, avec ses grands personnages.</summary>
    public static readonly int[] PlainLevels = { 1, 2, 3, 5, 10, 20 };

    /// <summary>Combien de fois trop vite va une simulation où l'on parcourt « metersPerSecond » par seconde de simulation.</summary>
    public static float RealTimeRatio(float metersPerSecond) => metersPerSecond / WalkMetersPerSecond;

    /// <summary>Nombre maximal de pas par image : au-delà, la machine ne suit plus et on lâche du retard.</summary>
    public static int MaxSteps(float pace) => 4 * Math.Max(1, (int)MathF.Ceiling(pace));
}
