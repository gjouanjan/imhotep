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
/// les blocs posés par lots (un lot par tranche de profondeur).
///
/// Coordonnées : grille « bloc » deux fois plus fine que les tuiles (4 blocs par tuile).
/// Layer = assise. Les blocs sont rangés par ordre de pose prévu.
/// </summary>
public sealed class BlockStore
{
    public int Count { get; private set; }
    // Destination dans le monument.
    public short[] BX { get; private set; }
    public short[] BY { get; private set; }
    public short[] Layer { get; private set; }
    /// <summary>Rang de l'assise dans l'ordre de pose (différent de Layer quand le monument est bâti en plusieurs projets).</summary>
    public short[] Course { get; private set; }
    // Caractéristiques individuelles.
    public byte[] Material { get; private set; }   // index dans le catalogue du monument
    public bool[] Casing { get; private set; }     // bloc de parement (anneau extérieur de l'assise)
    public byte[] Quality { get; private set; }    // 0–255 : qualité de taille, fixée par le carrier
    public float[] WeightTons { get; private set; }
    // État logistique.
    public BlockState[] State { get; private set; }
    public BlockSite[] Where { get; private set; }
    /// <summary>Emplacement occupé (carrière, quai ou entrepôt), -1 sinon.</summary>
    public short[] Slot { get; private set; }
    /// <summary>Traîneau qui le transporte ou l'a réservé, ou ouvrier qui le travaille ; -1 sinon.</summary>
    public int[] Holder { get; private set; }
    /// <summary>Avancement du travail en cours (taille, ajustement, finition), 0–1.</summary>
    public float[] Progress { get; private set; }

    /// <summary>Position du bloc que les maçons poussent sur l'assise, en tuiles, et position au tick précédent.</summary>
    public float[] MX { get; private set; }
    public float[] MY { get; private set; }
    public float[] PrevMX { get; private set; }
    public float[] PrevMY { get; private set; }

    public int PlacedCount { get; private set; }
    public int FinishedCount { get; private set; }

    private readonly Dictionary<int, List<int>> _bySlice = new();
    private readonly HashSet<int> _dirtySlices = new();

    public BlockStore(int count)
    {
        Count = count;
        BX = new short[count]; BY = new short[count]; Layer = new short[count]; Course = new short[count];
        Material = new byte[count]; Casing = new bool[count]; Quality = new byte[count]; WeightTons = new float[count];
        State = new BlockState[count]; Where = new BlockSite[count]; Slot = new short[count];
        Holder = new int[count]; Progress = new float[count];
        MX = new float[count]; MY = new float[count]; PrevMX = new float[count]; PrevMY = new float[count];
        Array.Fill(Slot, (short)-1);
        Array.Fill(Holder, -1);
    }

    /// <summary>Le plan a changé : les blocs à partir de « from » sont oubliés, et leur nombre devient « count ».</summary>
    internal void Resize(int from, int count)
    {
        T[] Cut<T>(T[] a) { var b = new T[count]; Array.Copy(a, b, from); return b; }
        BX = Cut(BX); BY = Cut(BY); Layer = Cut(Layer); Course = Cut(Course);
        Material = Cut(Material); Casing = Cut(Casing); Quality = Cut(Quality); WeightTons = Cut(WeightTons);
        State = Cut(State); Where = Cut(Where); Slot = Cut(Slot); Holder = Cut(Holder); Progress = Cut(Progress);
        MX = Cut(MX); MY = Cut(MY); PrevMX = Cut(PrevMX); PrevMY = Cut(PrevMY);
        Count = count;
    }

    /// <summary>
    /// Tranche de profondeur : tous les blocs de même x + y + assise. Deux blocs d'une même tranche ne se
    /// recouvrent jamais à l'écran ; dessiner les tranches dans l'ordre donne donc un tri exact, et un
    /// personnage peut s'intercaler entre deux tranches.
    /// </summary>
    public static int SliceKey(int bx, int by, int layer) => bx + by + layer;

    public bool IsInMonument(int id) => State[id] >= BlockState.Placed;
    public bool IsLoose(int id) => State[id] is >= BlockState.Quarrying and <= BlockState.Positioning;

    /// <summary>À appeler une fois les coordonnées remplies : construit l'index par tranche et les compteurs.</summary>
    public void BuildIndex()
    {
        _bySlice.Clear();
        PlacedCount = 0;
        FinishedCount = 0;
        for (int i = 0; i < Count; i++)
        {
            int key = SliceKey(BX[i], BY[i], Layer[i]);
            if (!_bySlice.TryGetValue(key, out var list)) _bySlice[key] = list = new List<int>();
            list.Add(i);
            if (IsInMonument(i)) PlacedCount++;
            if (State[i] == BlockState.Finished) FinishedCount++;
        }
        _dirtySlices.Clear();
        foreach (var k in _bySlice.Keys) _dirtySlices.Add(k);
    }

    public IReadOnlyCollection<int> SliceKeys => _bySlice.Keys;
    public IReadOnlyList<int> BlocksInSlice(int key) => _bySlice.TryGetValue(key, out var l) ? l : Array.Empty<int>();

    public void Place(int id)
    {
        if (IsInMonument(id)) return;
        State[id] = BlockState.Placed;
        Where[id] = BlockSite.None;
        Slot[id] = -1;
        Holder[id] = -1;
        PlacedCount++;
        _dirtySlices.Add(SliceKey(BX[id], BY[id], Layer[id]));
    }

    public void Finish(int id)
    {
        if (State[id] != BlockState.Placed) return;
        State[id] = BlockState.Finished;
        FinishedCount++;
        _dirtySlices.Add(SliceKey(BX[id], BY[id], Layer[id]));
    }

    /// <summary>Descelle un bloc posé : il reste sur l'assise, à la place où les maçons le reprendront.</summary>
    public void Unplace(int id)
    {
        if (!IsInMonument(id)) return;
        if (State[id] == BlockState.Finished) FinishedCount--;
        State[id] = BlockState.Positioning;
        Where[id] = BlockSite.Site;
        Holder[id] = -1;
        Progress[id] = 0f;
        (MX[id], MY[id]) = (PrevMX[id], PrevMY[id]) = ((BX[id] + 0.5f) / 2f, (BY[id] + 0.5f) / 2f);
        PlacedCount--;
        Touch(id);
    }

    /// <summary>Une pierre emportée au fil des siècles (vue « aujourd'hui », sur une copie du chantier).</summary>
    internal void Lose(int id)
    {
        if (!IsInMonument(id)) return;
        if (State[id] == BlockState.Finished) FinishedCount--;
        State[id] = BlockState.Planned;
        PlacedCount--;
        Touch(id);
    }

    /// <summary>Une pierre usée par le vent : elle perd sa taille soignée.</summary>
    internal void Wear(int id, byte quality)
    {
        if (State[id] == BlockState.Finished) FinishedCount--;
        State[id] = BlockState.Placed;
        Quality[id] = Math.Min(Quality[id], quality);
        Touch(id);
    }

    /// <summary>Signale au rendu qu'un bloc a changé d'aspect.</summary>
    public void Touch(int id) => _dirtySlices.Add(SliceKey(BX[id], BY[id], Layer[id]));

    /// <summary>Le rendu récupère les tranches modifiées depuis le dernier appel.</summary>
    public bool TakeDirtySlices(List<int> into)
    {
        into.Clear();
        if (_dirtySlices.Count == 0) return false;
        into.AddRange(_dirtySlices);
        _dirtySlices.Clear();
        return true;
    }

    public void MarkAllDirty()
    {
        foreach (var k in _bySlice.Keys) _dirtySlices.Add(k);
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
