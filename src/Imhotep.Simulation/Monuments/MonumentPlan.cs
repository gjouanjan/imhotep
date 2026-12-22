using Imhotep.Simulation.Core;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Monuments;

/// <summary>Emprise d'une assise, en coordonnées bloc absolues : [X0, X1) × [Y0, Y1).</summary>
public readonly record struct Course(int Index, int Step, int X0, int Y0, int X1, int Y1)
{
    public int Width => X1 - X0;
    public int Depth => Y1 - Y0;
    public int Count => Width * Depth;
    public bool Contains(int bx, int by) => bx >= X0 && bx < X1 && by >= Y0 && by < Y1;
    public bool IsRing(int bx, int by) => bx == X0 || by == Y0 || bx == X1 - 1 || by == Y1 - 1;
}

/// <summary>
/// Géométrie concrète d'un monument posé sur la carte : assises, ordre de pose et matériaux des blocs.
/// Calculée une fois à partir de la <see cref="MonumentDefinition"/> ; aucune règle propre à Djéser ici.
/// </summary>
public sealed class MonumentPlan
{
    public MonumentDefinition Definition { get; }
    public int OriginBX { get; }
    public int OriginBY { get; }
    public IReadOnlyList<Course> Courses { get; }
    /// <summary>Première ligne (index de bloc) de chaque assise dans le BlockStore, plus une sentinelle finale.</summary>
    public int[] CourseStart { get; }
    /// <summary>Matériaux dans l'ordre du catalogue : l'index sert de « Material » dans le BlockStore.</summary>
    public IReadOnlyList<string> MaterialKeys { get; }
    public int CoreMaterial { get; }
    public int CasingMaterial { get; }
    public int TotalBlocks => CourseStart[^1];

    public MonumentPlan(MonumentDefinition def, int originBX, int originBY)
    {
        Definition = def;
        OriginBX = originBX;
        OriginBY = originBY;
        MaterialKeys = def.Materials.Keys.ToList();
        CoreMaterial = IndexOfMaterial(def.Stones.Core);
        CasingMaterial = IndexOfMaterial(def.Stones.Casing);

        var courses = new List<Course>();
        int off = 0;
        for (int s = 0; s < def.Steps.Count; s++)
        {
            off += def.Steps[s].Setback;
            for (int c = 0; c < def.Steps[s].Courses; c++)
                courses.Add(new Course(courses.Count, s, originBX + off, originBY + off,
                    originBX + def.Base.Width - off, originBY + def.Base.Depth - off));
        }
        Courses = courses;
        CourseStart = new int[courses.Count + 1];
        for (int k = 0; k < courses.Count; k++) CourseStart[k + 1] = CourseStart[k] + courses[k].Count;
    }

    public int IndexOfMaterial(string key)
    {
        for (int i = 0; i < MaterialKeys.Count; i++) if (MaterialKeys[i] == key) return i;
        return -1;
    }

    public MonumentDefinition.MaterialDef Material(int index) => Definition.Materials[MaterialKeys[index]];

    public int TileX0 => OriginBX / 2;
    public int TileY0 => OriginBY / 2;
    public int TileW => Definition.Base.Width / 2;
    public int TileD => Definition.Base.Depth / 2;

    /// <summary>
    /// Crée les blocs, rangés par assise puis par ordre de pose : de l'est (loin de la rampe) vers l'ouest,
    /// pour que les équipes n'aient jamais à enjamber un bloc qu'elles viennent de poser.
    /// </summary>
    public BlockStore CreateBlocks(Rng rng)
    {
        var store = new BlockStore(TotalBlocks);
        int i = 0;
        foreach (var c in Courses)
            for (int x = c.X1 - 1; x >= c.X0; x--)
                for (int y = c.Y0; y < c.Y1; y++)
                {
                    bool ring = c.IsRing(x, y);
                    int mat = ring ? CasingMaterial : CoreMaterial;
                    var m = Material(mat);
                    store.BX[i] = (short)x;
                    store.BY[i] = (short)y;
                    store.Layer[i] = (short)c.Index;
                    store.Material[i] = (byte)mat;
                    store.Casing[i] = ring;
                    store.WeightTons[i] = m.WeightMin + rng.NextFloat() * (m.WeightMax - m.WeightMin);
                    store.State[i] = BlockState.Planned;
                    store.Holder[i] = -1;
                    store.Slot[i] = -1;
                    i++;
                }
        store.BuildIndex();
        return store;
    }

    /// <summary>Index du bloc prévu à (bx, by) dans l'assise <paramref name="layer"/>, -1 s'il n'y en a pas.</summary>
    public int BlockIdAt(int bx, int by, int layer)
    {
        if (layer < 0 || layer >= Courses.Count) return -1;
        var c = Courses[layer];
        if (!c.Contains(bx, by)) return -1;
        return CourseStart[layer] + (c.X1 - 1 - bx) * c.Depth + (by - c.Y0);
    }

    /// <summary>Hauteur (en assises) du monument terminé à la case bloc (bx, by) : sert de socle à la rampe.</summary>
    public int FinishedHeightAt(int bx, int by)
    {
        int h = 0;
        foreach (var c in Courses) if (c.Contains(bx, by)) h = c.Index + 1;
        return h;
    }
}
