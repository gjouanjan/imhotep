namespace Imhotep.Simulation.World;

/// <summary>
/// Cycle de vie d'un bloc (§5, onze opérations) :
/// extraction et taille (<see cref="Quarrying"/>) → bloc prêt à la carrière ou débarqué du bateau (<see cref="Cut"/>)
/// → chargement et transport en traîneau (<see cref="Hauling"/>) → déchargement et stockage à l'entrepôt (<see cref="Stored"/>)
/// → acheminement par la rampe (<see cref="Hauling"/>) → positionnement et ajustement (<see cref="Positioning"/>)
/// → pose (<see cref="Placed"/>) → finition du parement (<see cref="Finished"/>).
/// </summary>
public enum BlockState : byte
{
    Planned = 0,     // prévu au plan, encore dans la roche ou à bord d'un futur bateau
    Quarrying = 1,   // en cours d'extraction et de taille par un carrier
    Cut = 2,         // taillé, attend un traîneau (carrière ou quai)
    Hauling = 3,     // sur un traîneau
    Stored = 4,      // à l'entrepôt de blocs
    Positioning = 5, // déchargé à sa place, les maçons l'ajustent
    Placed = 6,      // posé
    Finished = 7,    // posé et parement dressé
}

/// <summary>Où se trouve un bloc qui n'est pas encore posé.</summary>
public enum BlockSite : byte { None = 0, Quarry = 1, Quay = 2, Yard = 3, Site = 4 }

/// <summary>
/// Tous les blocs du monument, en tableaux compacts (structure de tableaux).
/// Un bloc n'est PAS un objet de scène : c'est une ligne de données, et le rendu dessine
/// les blocs posés par lots (un lot par chunk de 8 × 8 blocs).
///
/// Coordonnées : grille « bloc » deux fois plus fine que les tuiles (4 blocs par tuile).
/// Layer = assise. Les blocs sont rangés par ordre de pose prévu.
/// </summary>
public sealed class BlockStore
{
    public const int ChunkSizeBlocks = 4;

    public readonly int Count;
    // Destination dans le monument.
    public readonly short[] BX;
    public readonly short[] BY;
    public readonly short[] Layer;
    // Caractéristiques individuelles.
    public readonly byte[] Material;   // index dans le catalogue du monument
    public readonly bool[] Casing;     // bloc de parement (anneau extérieur de l'assise)
    public readonly byte[] Quality;    // 0–255 : qualité de taille, fixée par le carrier
    public readonly float[] WeightTons;
    // État logistique.
    public readonly BlockState[] State;
    public readonly BlockSite[] Where;
    /// <summary>Emplacement occupé (carrière, quai ou entrepôt), -1 sinon.</summary>
    public readonly short[] Slot;
    /// <summary>Traîneau qui le transporte ou l'a réservé, ou ouvrier qui le travaille ; -1 sinon.</summary>
    public readonly int[] Holder;
    /// <summary>Avancement du travail en cours (taille, ajustement, finition), 0–1.</summary>
    public readonly float[] Progress;

    public int PlacedCount { get; private set; }
    public int FinishedCount { get; private set; }

    private readonly Dictionary<int, List<int>> _byChunk = new();
    private readonly HashSet<int> _dirtyChunks = new();

    public BlockStore(int count)
    {
        Count = count;
        BX = new short[count]; BY = new short[count]; Layer = new short[count];
        Material = new byte[count]; Casing = new bool[count]; Quality = new byte[count]; WeightTons = new float[count];
        State = new BlockState[count]; Where = new BlockSite[count]; Slot = new short[count];
        Holder = new int[count]; Progress = new float[count];
        Array.Fill(Slot, (short)-1);
        Array.Fill(Holder, -1);
    }

    public static int ChunkKey(int bx, int by) => (by / ChunkSizeBlocks) * 4096 + (bx / ChunkSizeBlocks);
    public static (int cx, int cy) ChunkCoords(int key) => (key % 4096, key / 4096);

    public bool IsInMonument(int id) => State[id] >= BlockState.Placed;
    public bool IsLoose(int id) => State[id] is >= BlockState.Quarrying and <= BlockState.Positioning;

    /// <summary>À appeler une fois les coordonnées remplies : construit l'index par chunk et les compteurs.</summary>
    public void BuildIndex()
    {
        _byChunk.Clear();
        PlacedCount = 0;
        FinishedCount = 0;
        for (int i = 0; i < Count; i++)
        {
            int key = ChunkKey(BX[i], BY[i]);
            if (!_byChunk.TryGetValue(key, out var list)) _byChunk[key] = list = new List<int>();
            list.Add(i);
            if (IsInMonument(i)) PlacedCount++;
            if (State[i] == BlockState.Finished) FinishedCount++;
        }
        // Ordre de dessin dans un chunk (algorithme du peintre pour des voxels isométriques).
        foreach (var list in _byChunk.Values)
            list.Sort((a, b) =>
            {
                int da = BX[a] + BY[a] + Layer[a], db = BX[b] + BY[b] + Layer[b];
                return da != db ? da.CompareTo(db) : Layer[a].CompareTo(Layer[b]);
            });
        _dirtyChunks.Clear();
        foreach (var k in _byChunk.Keys) _dirtyChunks.Add(k);
    }

    public IReadOnlyCollection<int> ChunkKeys => _byChunk.Keys;
    public IReadOnlyList<int> BlocksInChunk(int key) => _byChunk.TryGetValue(key, out var l) ? l : Array.Empty<int>();

    public void Place(int id)
    {
        if (IsInMonument(id)) return;
        State[id] = BlockState.Placed;
        Where[id] = BlockSite.None;
        Slot[id] = -1;
        Holder[id] = -1;
        PlacedCount++;
        _dirtyChunks.Add(ChunkKey(BX[id], BY[id]));
    }

    public void Finish(int id)
    {
        if (State[id] != BlockState.Placed) return;
        State[id] = BlockState.Finished;
        FinishedCount++;
        _dirtyChunks.Add(ChunkKey(BX[id], BY[id]));
    }

    /// <summary>Le rendu récupère les chunks modifiés depuis le dernier appel.</summary>
    public bool TakeDirtyChunks(List<int> into)
    {
        into.Clear();
        if (_dirtyChunks.Count == 0) return false;
        into.AddRange(_dirtyChunks);
        _dirtyChunks.Clear();
        return true;
    }

    public void MarkAllDirty()
    {
        foreach (var k in _byChunk.Keys) _dirtyChunks.Add(k);
    }

    public static string StateLabel(BlockState s) => s switch
    {
        BlockState.Planned => "prévu (encore dans la roche)",
        BlockState.Quarrying => "en extraction et taille",
        BlockState.Cut => "taillé, attend un traîneau",
        BlockState.Hauling => "en transport sur traîneau",
        BlockState.Stored => "stocké à l'entrepôt",
        BlockState.Positioning => "en positionnement et ajustement",
        BlockState.Placed => "posé",
        BlockState.Finished => "posé, parement dressé",
        _ => s.ToString(),
    };
}
