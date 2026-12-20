namespace Imhotep.Simulation.Core;

/// <summary>
/// Générateur pseudo-aléatoire xorshift32 à état sérialisable.
/// Une même graine donne toujours la même partie : indispensable pour
/// rejouer un bug et pour les tests de non-régression.
/// </summary>
public sealed class Rng
{
    public uint State;

    public Rng(uint seed) => State = seed == 0 ? 0x9E3779B9u : seed;

    public uint NextUInt()
    {
        uint x = State;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        State = x;
        return x;
    }

    /// <summary>Entier dans [min, max).</summary>
    public int Range(int min, int max) => min + (int)(NextUInt() % (uint)(max - min));

    /// <summary>Flottant dans [0, 1).</summary>
    public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);
}
