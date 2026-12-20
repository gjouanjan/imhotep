using Imhotep.Simulation.Core;

namespace Imhotep.Simulation.World;

/// <summary>
/// Génère le plan bloc par bloc d'une pyramide à degrés de N blocs.
/// Dans le jeu final, ce plan viendra d'une définition de monument en JSON (§18).
/// </summary>
public static class PyramidBuilder
{
    /// <summary>Plus petit côté de base (en blocs, pair) dont la pyramide contient au moins n blocs.</summary>
    public static int BaseSideFor(int n)
    {
        for (int side = 2; ; side += 2)
        {
            long total = 0;
            for (int s = side; s > 0; s -= 2) total += (long)s * s;
            if (total >= n) return side;
        }
    }

    /// <summary>
    /// Remplit le BlockStore. originBX/originBY = coin nord de la base en coordonnées bloc.
    /// Les blocs sont rangés par ordre de pose : assise par assise, du bas vers le haut.
    /// </summary>
    public static BlockStore Build(int n, int originBX, int originBY, float placedFraction, Rng rng)
    {
        int side = BaseSideFor(n);
        var store = new BlockStore(n);
        int placed = (int)(n * Math.Clamp(placedFraction, 0f, 1f));
        int i = 0;
        for (int layer = 0; i < n; layer++)
        {
            int s = side - 2 * layer;
            if (s <= 0) break;
            int off = layer;
            for (int y = 0; y < s && i < n; y++)
                for (int x = 0; x < s && i < n; x++)
                {
                    store.BX[i] = (short)(originBX + off + x);
                    store.BY[i] = (short)(originBY + off + y);
                    store.Layer[i] = (short)layer;
                    bool outer = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                    store.Stone[i] = layer < 2 && !outer && rng.Range(0, 10) == 0 ? StoneType.Granite
                        : outer ? StoneType.FineLimestone : StoneType.Limestone;
                    store.Quality[i] = (byte)rng.Range(120, 256);
                    store.WeightTons[i] = store.Stone[i] == StoneType.Granite ? 6f + rng.NextFloat() * 4f : 2f + rng.NextFloat() * 1.5f;
                    store.State[i] = i < placed ? BlockState.Placed : BlockState.Planned;
                    i++;
                }
        }
        store.NextToAssign = placed;
        store.BuildIndex();
        return store;
    }
}
