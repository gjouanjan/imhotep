using Imhotep.Simulation.Core;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Assise à poser, en coordonnées bloc absolues : [X0, X1) × [Y0, Y1), moins ce qu'occupe déjà le projet précédent
/// à la même hauteur ([HX0, HX1) × [HY0, HY1), vide pour une assise pleine).
/// Index : rang dans l'ordre de pose ; Layer : hauteur ; Stage : projet auquel elle appartient.
/// </summary>
public readonly record struct Course(int Index, int Stage, int Layer, int Step, int X0, int Y0, int X1, int Y1, int HX0, int HY0, int HX1, int HY1)
{
    public int Width => X1 - X0;
    public int Depth => Y1 - Y0;
    public bool HasHole => HX1 > HX0 && HY1 > HY0;
    public int Count => Width * Depth - (HasHole ? (HX1 - HX0) * (HY1 - HY0) : 0);
    public bool InHole(int bx, int by) => bx >= HX0 && bx < HX1 && by >= HY0 && by < HY1;
    /// <summary>Case comprise dans le contour de l'assise, noyau existant compris.</summary>
    public bool Covers(int bx, int by) => bx >= X0 && bx < X1 && by >= Y0 && by < Y1;
    public bool Contains(int bx, int by) => Covers(bx, by) && !InHole(bx, by);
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
    /// <summary>Assises dans l'ordre de pose, projet après projet.</summary>
    public IReadOnlyList<Course> Courses { get; private set; } = Array.Empty<Course>();
    /// <summary>Pour chaque projet, ses assises de bas en haut. Le dernier est la forme finale.</summary>
    public IReadOnlyList<IReadOnlyList<Course>> Stages { get; private set; } = Array.Empty<IReadOnlyList<Course>>();
    /// <summary>Hauteur du monument achevé, en assises.</summary>
    public int Layers => Stages[^1].Count;
    /// <summary>Bloc prévu à chaque case de chaque assise de la forme finale, -1 hors du monument.</summary>
    private int[] _ids = Array.Empty<int>();
    private readonly List<(short X, short Y, short Course)> _cells = new();
    /// <summary>Première ligne (index de bloc) de chaque assise dans le BlockStore, plus une sentinelle finale.</summary>
    public int[] CourseStart { get; private set; } = Array.Empty<int>();
    /// <summary>Matériaux dans l'ordre du catalogue : l'index sert de « Material » dans le BlockStore.</summary>
    public IReadOnlyList<string> MaterialKeys { get; }
    public int CoreMaterial { get; }
    public int CasingMaterial { get; }
    public int TotalBlocks => CourseStart[^1];
    /// <summary>Rampe enroulée autour du monument, ou null. Sans aucun tronçon quand la rampe frontale s'arrête seule avant le sommet.</summary>
    public WrapRamp? Wrap { get; }
    /// <summary>Hauteur, en assises, où finit la rampe frontale.</summary>
    public int FrontalTop(int stage) => Math.Min(Stages[stage].Count - 1, Definition.Ramp.FrontalLimit);

    public MonumentPlan(MonumentDefinition def, int originBX, int originBY)
    {
        Definition = def;
        OriginBX = originBX;
        OriginBY = originBY;
        MaterialKeys = def.Materials.Keys.ToList();
        CoreMaterial = IndexOfMaterial(def.Stones.Core);
        CasingMaterial = IndexOfMaterial(def.Stones.Casing);
        Arrange();
        if (def.Ramp.Wrap != null || def.Faces != null) Wrap = new WrapRamp(this);
        Number();
    }

    /// <summary>
    /// Le coude a changé de hauteur : assises et blocs sont recalculés. Ceux d'avant la première assise différente gardent
    /// leur rang ; c'est elle que rend la méthode.
    /// </summary>
    internal int Rearrange()
    {
        var before = Courses;
        Arrange();
        Number();
        int c = 0;
        while (c < before.Count && c < Courses.Count && before[c] with { Step = 0 } == Courses[c] with { Step = 0 }) c++;
        return c;
    }

    private void Arrange()
    {
        var (def, originBX, originBY) = (Definition, OriginBX, OriginBY);
        var outlines = (def.Projects ?? new()).Select(p => MonumentDefinition.Outline(p.OffsetX, p.OffsetY, p.Base, p.Steps)).ToList();
        outlines.Add(MonumentDefinition.Outline(0, 0, def.Base, def.Steps));
        var courses = new List<Course>();
        var stages = new List<IReadOnlyList<Course>>();
        for (int g = 0; g < outlines.Count; g++)
        {
            var stage = new List<Course>();
            for (int k = 0; k < outlines[g].Count; k++)
            {
                var (step, x0, y0, x1, y1) = outlines[g][k];
                var h = g > 0 && k < outlines[g - 1].Count ? outlines[g - 1][k] : (0, 0, 0, 0, 0);
                if (def.Bedrock is { } rock && k < rock.Count)
                    h = (0, (def.Base.Width - rock[k].Width) / 2, (def.Base.Depth - rock[k].Depth) / 2, (def.Base.Width + rock[k].Width) / 2, (def.Base.Depth + rock[k].Depth) / 2);
                stage.Add(new Course(courses.Count + k, g, k, step, originBX + x0, originBY + y0, originBX + x1, originBY + y1,
                    originBX + h.Item2, originBY + h.Item3, originBX + h.Item4, originBY + h.Item5));
            }
            courses.AddRange(stage);
            stages.Add(stage);
        }
        Courses = courses;
        Stages = stages;
    }

    private void Number()
    {
        _cells.Clear();
        _ids = new int[Definition.Base.Width * Definition.Base.Depth * Layers];
        Array.Fill(_ids, -1);
        CourseStart = new int[Courses.Count + 1];
        foreach (var c in Courses)
        {
            foreach (var (x, y) in LayingOrder(c))
            {
                _ids[IdSlot(x, y, c.Layer)] = _cells.Count;
                _cells.Add(((short)x, (short)y, (short)c.Index));
            }
            CourseStart[c.Index + 1] = _cells.Count;
        }
    }

    private int IdSlot(int bx, int by, int layer) => (layer * Definition.Base.Depth + by - OriginBY) * Definition.Base.Width + bx - OriginBX;

    /// <summary>
    /// Ordre de pose : de l'est (loin de la rampe) vers l'ouest, pour que les équipes n'aient jamais à enjamber un bloc
    /// qu'elles viennent de poser. Autour d'un projet existant, on part du point le plus éloigné en suivant la bande libre.
    /// </summary>
    private IEnumerable<(int x, int y)> LayingOrder(Course c)
    {
        var cells = new List<(int x, int y)>(c.Count);
        for (int x = c.X1 - 1; x >= c.X0; x--)
            for (int y = c.Y0; y < c.Y1; y++) if (!c.InHole(x, y)) cells.Add((x, y));
        if (!c.HasHole)
            // La face par laquelle on arrive se ferme en dernier.
        {
            if (Wrap == null) return cells;
            // Dans chaque rang, on pose tour à tour aux deux bouts opposés : les équipes voisines ne se gênent pas.
            int face = Wrap.EntryFace(c.Layer), half = (face % 2 == 1 ? c.X1 - c.X0 : c.Y1 - c.Y0) / 2;
            int Turn((int x, int y) p) { int k = face % 2 == 1 ? p.x - c.X0 : p.y - c.Y0; return k < half ? 2 * k : 2 * (k - half) + 1; }
            return (face switch { 1 => cells.OrderBy(p => p.y), 2 => cells.OrderBy(p => p.x), 3 => cells.OrderByDescending(p => p.y), _ => cells.OrderByDescending(p => p.x) }).ThenBy(Turn);
        }
        float midY = OriginBY + Definition.Base.Depth / 2f - 0.5f;
        float Way((int x, int y) p) => p.x >= c.HX1 && p.y >= c.HY0 && p.y < c.HY1
            ? p.x - c.X0 + MathF.Min(midY - c.HY0 + p.y - c.HY0, c.HY1 - midY + c.HY1 - p.y) // face est : par le côté le plus court
            : p.x - c.X0 + MathF.Abs(p.y - midY);
        return cells.OrderByDescending(Way); // tri stable
    }

    private MonumentDefinition.ProjectNameDef? StageText(int stage) =>
        stage < Stages.Count - 1 ? Definition.Projects![stage] : Definition.FinalProject;
    public string StageName(int stage) => StageText(stage)?.Name ?? Definition.Name;
    public string StageAnnouncement(int stage) => StageText(stage)?.Announcement ?? "";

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

    /// <summary>Crée les blocs, rangés dans l'ordre de pose.</summary>
    public BlockStore CreateBlocks(Rng rng)
    {
        var store = new BlockStore(TotalBlocks);
        Fill(store, 0, rng);
        store.BuildIndex();
        return store;
    }

    /// <summary>Remet au plan les blocs à partir de celui-ci : aucun n'a encore été taillé.</summary>
    internal void Reshape(BlockStore store, int from, Rng rng)
    {
        store.Resize(from, TotalBlocks);
        Fill(store, from, rng);
        store.BuildIndex();
    }

    private void Fill(BlockStore store, int from, Rng rng)
    {
        for (int i = from; i < _cells.Count; i++)
        {
            var (x, y, course) = _cells[i];
            var c = Courses[course];
            // Le premier projet d'une pyramide lisse est recouvert avant d'avoir reçu son parement.
            bool ring = c.IsRing(x, y) && (!Definition.Smooth || c.Stage == Stages.Count - 1);
            int mat = ring ? Definition.Stones.LowCasing is { } low && c.Layer < low.Courses ? IndexOfMaterial(low.Material) : CasingMaterial : SpecialAt(x - OriginBX, y - OriginBY, c.Layer) ?? CoreMaterial;
            var m = Material(mat);
            store.BX[i] = x;
            store.BY[i] = y;
            store.Layer[i] = (short)c.Layer;
            store.Course[i] = course;
            store.Material[i] = (byte)mat;
            store.Casing[i] = ring;
            store.WeightTons[i] = m.WeightMin + rng.NextFloat() * (m.WeightMax - m.WeightMin);
            store.State[i] = BlockState.Planned;
            store.Holder[i] = -1;
            store.Slot[i] = -1;
        }
    }

    /// <summary>Le granit s'arrête plus bas que prévu : ce bloc de parement, encore à tailler, sera en calcaire.</summary>
    internal void Recase(BlockStore store, int b, Rng rng)
    {
        if (store.Material[b] == CasingMaterial || store.State[b] != BlockState.Planned) return;
        var m = Material(CasingMaterial);
        store.Material[b] = (byte)CasingMaterial;
        store.WeightTons[b] = m.WeightMin + rng.NextFloat() * (m.WeightMax - m.WeightMin);
    }

    /// <summary>Granit laissé avec ses bosses par cet ordre : partout, ou partout sauf au milieu des faces nord (l'entrée) et est (le temple).</summary>
    public bool LeavesRough(BlockStore store, int b, GraniteFace face)
    {
        if (Definition.Granite is not { } g || !store.Casing[b] || store.Layer[b] >= Definition.Stones.LowCasing!.Courses || face is not (GraniteFace.Zones or GraniteFace.Rough)) return false;
        if (face == GraniteFace.Rough) return true;
        var c = Courses[store.Course[b]];
        float dx = store.BX[b] + 0.5f - (OriginBX + Definition.Base.Width / 2f), dy = store.BY[b] + 0.5f - (OriginBY + Definition.Base.Depth / 2f);
        bool north = store.BY[b] == c.Y0 && MathF.Abs(dx) <= g.ZoneWidth / 2f, east = store.BX[b] == c.X1 - 1 && MathF.Abs(dy) <= g.ZoneWidth / 2f;
        return !north && !east;
    }

    /// <summary>Assises de la forme finale qui partagent le retrait de celle-ci, bornes comprises.</summary>
    public (int From, int To) StepAround(int layer)
    {
        var stage = Stages[^1];
        int from = Math.Clamp(layer, 0, stage.Count - 1), to = from;
        while (from > 0 && stage[from - 1].X0 == stage[to].X0) from--;
        while (to + 1 < stage.Count && stage[to + 1].X0 == stage[from].X0) to++;
        return (from, to);
    }

    private int? SpecialAt(int x, int y, int layer)
    {
        x -= Definition.Base.Width / 2; y -= Definition.Base.Depth / 2;
        foreach (var s in Definition.Stones.Special ?? new())
            if (layer >= s.FromCourse && layer <= s.ToCourse && x >= s.X && x < s.X + s.Width && y >= s.Y && y < s.Y + s.Depth) return IndexOfMaterial(s.Material);
        return null;
    }

    /// <summary>Hauteur de roche naturelle à une case, en assises.</summary>
    public int BedrockAt(int bx, int by)
    {
        int h = 0;
        for (int k = 0; k < Definition.Bedrock?.Count; k++) if (Stages[0][k].InHole(bx, by)) h = k + 1;
        return h;
    }

    /// <summary>Index du bloc prévu à (bx, by) à la hauteur <paramref name="layer"/>, -1 s'il n'y en a pas.</summary>
    public int BlockIdAt(int bx, int by, int layer)
    {
        if (layer < 0 || layer >= Layers || !Stages[^1][layer].Covers(bx, by)) return -1;
        return _ids[IdSlot(bx, by, layer)];
    }

    /// <summary>Hauteur (en assises) d'un projet terminé à la case bloc (bx, by) : sert de socle à sa rampe.</summary>
    public int FinishedHeightAt(int bx, int by, int stage)
    {
        int h = 0;
        foreach (var c in Stages[stage]) if (c.Covers(bx, by)) h = c.Layer + 1;
        return h;
    }
}
