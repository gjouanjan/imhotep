namespace Imhotep.Simulation.Story;

/// <summary>
/// État du chantier à un instant du récit. Tout est une part de 0 à 1, sauf <see cref="Stones"/> qui compte les tranches bâties :
/// 1 = le mastaba, 2 = son élargissement au-dessus des onze puits, 3 = quatre gradins, 4 = six gradins.
/// </summary>
public readonly record struct StoryState(float Ground, float Pit, float Vault, float Rooms, float Adorned, float Band, float Shafts, float Stones, float Ramp, float Casing, float Wall)
{
    public static readonly string[] Names = { "terrain", "puits", "caveau", "galeries", "parure", "bande", "puits_est", "pierres", "rampe", "habit", "enceinte" };

    public static StoryState From(IReadOnlyList<float> v) => new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10]);

    public float[] Values => new[] { Ground, Pit, Vault, Rooms, Adorned, Band, Shafts, Stones, Ramp, Casing, Wall };

    public static StoryState Lerp(StoryState a, StoryState b, float t)
    {
        var (x, y) = (a.Values, b.Values);
        for (int k = 0; k < x.Length; k++) x[k] += (y[k] - x[k]) * t;
        return From(x);
    }
}

/// <summary>Qui travaille à l'écran pendant une étape du récit.</summary>
[Flags]
public enum StoryCast { None = 0, Sledges = 1, Quarry = 2, Boats = 4, Party = 8 }
