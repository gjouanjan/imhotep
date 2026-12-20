namespace Imhotep.Simulation.World;

public enum BlockState : byte
{
    Planned = 0,   // prévu dans le plan du monument, encore à la carrière
    Reserved = 1,  // attribué à un porteur
    Carried = 2,   // en transport
    Placed = 3,    // posé sur le monument
}

public enum StoneType : byte
{
    Limestone = 0,      // calcaire local
    FineLimestone = 1,  // calcaire fin de Tourah (parement)
    Granite = 2,        // granit d'Assouan (chambres)
}

/// <summary>
/// Tous les blocs du monument, stockés en tableaux compacts (structure de tableaux).
/// Un bloc n'est PAS un objet de scène : c'est une ligne de données.
/// 15 000 blocs ≈ 150 Ko, et le rendu les dessine par lots (un lot par chunk).
///
/// Coordonnées : grille « bloc » deux fois plus fine que la grille des tuiles
/// (4 blocs par tuile de 128 × 64 px). Layer = assise (hauteur).
/// </summary>
public sealed class BlockStore
{
    /// <summary>Taille d'un chunk de rendu, en blocs (8 blocs = 4 tuiles) : assez fin pour un tri en Y correct avec les personnages.</summary>
    public const int ChunkSizeBlocks = 8;

    public readonly int Count;
    public readonly short[] BX;
    public readonly short[] BY;
    public readonly short[] Layer;
    public readonly BlockState[] State;
    public readonly StoneType[] Stone;
    public readonly byte[] Quality;   // 0–255 : qualité de taille
    public readonly float[] WeightTons;

    /// <summary>Index du prochain bloc à attribuer (les blocs sont triés par ordre de pose).</summary>
    public int NextToAssign;
    public int PlacedCount { get; private set; }

    private readonly Dictionary<int, List<int>> _byChunk = new();
    private readonly HashSet<int> _dirtyChunks = new();

    public BlockStore(int count)
    {
        Count = count;
        BX = new short[count];
        BY = new short[count];
        Layer = new short[count];
        State = new BlockState[count];
        Stone = new StoneType[count];
        Quality = new byte[count];
        WeightTons = new float[count];
    }

    public static int ChunkKey(int bx, int by) => (by / ChunkSizeBlocks) * 4096 + (bx / ChunkSizeBlocks);
    public static (int cx, int cy) ChunkCoords(int key) => (key % 4096, key / 4096);

    /// <summary>À appeler une fois les coordonnées remplies : construit l'index par chunk.</summary>
    public void BuildIndex()
    {
        _byChunk.Clear();
        PlacedCount = 0;
        for (int i = 0; i < Count; i++)
        {
            int key = ChunkKey(BX[i], BY[i]);
            if (!_byChunk.TryGetValue(key, out var list)) _byChunk[key] = list = new List<int>();
            list.Add(i);
            if (State[i] == BlockState.Placed) PlacedCount++;
        }
        // Ordre de dessin dans un chunk (algorithme du peintre pour des voxels isométriques) :
        // x + y + assise croissant, puis assise croissante en cas d'égalité.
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

    /// <summary>Attribue le prochain bloc à poser ; -1 si tout est attribué.</summary>
    public int ReserveNext()
    {
        while (NextToAssign < Count && State[NextToAssign] != BlockState.Planned) NextToAssign++;
        if (NextToAssign >= Count) return -1;
        State[NextToAssign] = BlockState.Reserved;
        return NextToAssign++;
    }

    public void MarkCarried(int id) => State[id] = BlockState.Carried;

    public void Place(int id)
    {
        if (State[id] == BlockState.Placed) return;
        State[id] = BlockState.Placed;
        PlacedCount++;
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
}
