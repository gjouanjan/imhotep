namespace Imhotep.Simulation.Core;

/// <summary>Paramètres d'une partie de prototype (et des benchmarks).</summary>
public sealed record SimConfig
{
    public uint Seed { get; init; } = 1234;
    public int MapWidth { get; init; } = 128;
    public int MapHeight { get; init; } = 128;
    /// <summary>Nombre total de personnages simulés.</summary>
    public int Workers { get; init; } = 200;
    /// <summary>Part des personnages affectés au creusement souterrain.</summary>
    public float DiggerRatio { get; init; } = 0.1f;
    /// <summary>Nombre de blocs individualisés du monument.</summary>
    public int Blocks { get; init; } = 1000;
    /// <summary>Part des blocs déjà posés au démarrage (pour tester l'affichage de milliers de blocs).</summary>
    public float PlacedFraction { get; init; } = 0.5f;
    /// <summary>Fréquence de la simulation logique (§17.1 : 10–20 Hz).</summary>
    public int TickRate { get; init; } = 20;
}
