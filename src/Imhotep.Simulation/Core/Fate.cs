namespace Imhotep.Simulation.Core;

/// <summary>Sort attaché à une chose du chantier : toujours le même pour une même graine, quel que soit le moment où on le regarde.</summary>
public static class Fate
{
    /// <summary>Nombre de 0 (compris) à 1 (exclu), fixé par la graine, la chose et ce qu'on lui demande.</summary>
    public static float Of(uint seed, int thing, uint kind)
    {
        uint x = seed;
        foreach (uint v in stackalloc[] { (uint)thing, kind })
        {
            x = (x ^ v) * 2654435761u + 0x9E3779B9u;
            x = (x ^ x >> 16) * 2246822507u;
            x = (x ^ x >> 13) * 3266489909u;
            x ^= x >> 16;
        }
        return (x >> 8) * (1f / 16777216f);
    }
}
