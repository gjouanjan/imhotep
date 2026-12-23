using Imhotep.Simulation.Monuments;

namespace Imhotep.Simulation.Core;

/// <summary>Paramètres d'une partie de prototype (et des benchmarks).</summary>
public sealed record SimConfig
{
    public uint Seed { get; init; } = 1234;
    public int MapWidth { get; init; } = 128;
    public int MapHeight { get; init; } = 128;

    /// <summary>Monument à construire (lu depuis un fichier JSON de data/monuments).</summary>
    public required MonumentDefinition Monument { get; init; }

    /// <summary>Connaissances à acquérir pendant le chantier ; null = chantier sans connaissances.</summary>
    public Skills.SkillCatalogue? Skills { get; init; }

    /// <summary>Chantier avec vivres et calendrier de règne, si le monument donne ses dates.</summary>
    public bool Supplied { get; init; }

    /// <summary>Nombre total de personnages simulés.</summary>
    public int Workers { get; init; } = 220;
    /// <summary>Répartition de départ des métiers (le reste va en réserve).</summary>
    public float DiggerShare { get; init; } = 0.06f;
    public float QuarrymanShare { get; init; } = 0.12f;
    public float HaulerShare { get; init; } = 0.40f;
    public float MasonShare { get; init; } = 0.12f;
    public float RampBuilderShare { get; init; } = 0.15f;

    /// <summary>Même partie avec les effectifs voulus par le monument, s'il en propose.</summary>
    public SimConfig WithMonumentCrew() => Monument.Crew is not { } c ? this : this with
    {
        Workers = c.Workers, Sledges = c.Sledges, MapWidth = Monument.MapWidth ?? MapWidth, MapHeight = Monument.MapHeight ?? MapHeight,
        // Un demi-homme de marge : la part est ensuite arrondie vers le bas.
        DiggerShare = (c.Diggers + 0.5f) / c.Workers, QuarrymanShare = (c.Quarrymen + 0.5f) / c.Workers, HaulerShare = (c.Haulers + 0.5f) / c.Workers,
        MasonShare = (c.Masons + 0.5f) / c.Workers, RampBuilderShare = (c.RampBuilders + 0.5f) / c.Workers,
    };

    /// <summary>Nombre de traîneaux du chantier (moyens de transport disponibles, §8.5).</summary>
    public int Sledges { get; init; } = 44;
    /// <summary>Gravats au tas au démarrage.</summary>
    public int StartRubble { get; init; } = 20;

    /// <summary>Part des blocs déjà posés au démarrage (benchmarks, tests d'affichage de milliers de blocs).</summary>
    public float PrebuiltFraction { get; init; }

    /// <summary>Fréquence de la simulation logique (§17.1 : 10–20 Hz).</summary>
    public int TickRate { get; init; } = 20;
}
