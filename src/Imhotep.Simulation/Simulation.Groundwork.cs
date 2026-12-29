using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>Endroit à préparer : une case de terrain, ou un puits secondaire. (X, Y) en tuiles : où se tient l'ouvrier.</summary>
public readonly record struct GroundSpot(int Stage, bool Shaft, int TileX, int TileY, float X, float Y, int Baskets, bool Paved = false);

/// <summary>
/// Ce qui précède la première pierre (§5.1). Les remblayeurs dégagent le sable de l'emprise, les maçons nivellent la roche ;
/// les terrassiers creusent alors le grand puits et y bâtissent le caveau, que le monument recouvre. Chaque agrandissement
/// demande de préparer la bande neuve, et celui qui les recouvre de creuser d'abord ses puits secondaires.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Pierres du caveau posées par case qu'il occupe.</summary>
    private const int StonesPerVaultCell = 6;
    /// <summary>Remblayeurs au même endroit, au plus.</summary>
    private const int ClearersPerSpot = 3;

    public readonly List<GroundSpot> GroundSpots = new();
    /// <summary>Paniers sortis de chaque endroit.</summary>
    public int[] GroundBaskets { get; private set; } = Array.Empty<int>();
    /// <summary>Cases nivelées ; sans objet pour un puits.</summary>
    public bool[] GroundLevel { get; private set; } = Array.Empty<bool>();
    /// <summary>Cases dont le dallage est posé.</summary>
    public bool[] GroundPaved { get; private set; } = Array.Empty<bool>();
    /// <summary>Incrémenté à chaque changement d'aspect du terrain.</summary>
    public int GroundVersion { get; private set; }
    private int[] _clearers = Array.Empty<int>();
    private bool[] _leveled = Array.Empty<bool>(); // un maçon s'en occupe, ou c'est fait
    private int _paving = -1; // projet dont les dalles se posent
    private int[] _groundLeft = Array.Empty<int>(); // endroits inachevés, par projet

    /// <summary>Cases de la descenderie et du puits, en tête du plan de creusement, à ouvrir avant la première pierre ; 0 = sans objet.</summary>
    public int PitCells { get; private set; }
    public int VaultStones { get; private set; }
    public int VaultNext { get; private set; }
    public int VaultBuilt { get; private set; }

    /// <summary>La descenderie et le grand puits sont ouverts jusqu'au fond.</summary>
    public bool PitDug
    {
        get
        {
            for (int k = PitCells - 1; k >= 0; k--) if (Grid.Cells[DigPlan[k]] == Terrain.Rock) return false;
            return true;
        }
    }
    public bool PitReady => PitCells == 0 || VaultBuilt >= VaultStones && (VaultStones > 0 || PitDug);
    /// <summary>Le terrain de ce projet est nivelé, et ses puits secondaires creusés.</summary>
    public bool GroundReady(int stage) => stage >= _groundLeft.Length || _groundLeft[stage] == 0;
    /// <summary>Rien ne s'oppose plus à la première pierre du projet en cours.</summary>
    public bool FoundationsReady => GroundReady(Site.CurrentStage) && PitReady;

    /// <summary>Avancement du terrain d'un projet, sans ses puits secondaires, de 0 à 1.</summary>
    public float GroundProgress(int stage) => Progress(stage, false);
    /// <summary>Avancement des puits secondaires d'un projet, de 0 à 1 ; 1 s'il n'en a pas.</summary>
    public float ShaftProgress(int stage) => Progress(stage, true);
    /// <summary>Avancement du puits et de son caveau, de 0 à 1.</summary>
    public float PitProgress
    {
        get
        {
            if (PitCells == 0) return 1f;
            if (HasPitGang) return (Math.Min(PitLoads, PitLoadsTotal) / (float)LoadsPerCell + VaultBuilt) / (PitCells + VaultStones);
            int dug = 0;
            for (int k = 0; k < PitCells; k++) if (Grid.Cells[DigPlan[k]] != Terrain.Rock) dug++;
            return (dug + VaultBuilt) / (float)(PitCells + VaultStones);
        }
    }

    private float Progress(int stage, bool shafts)
    {
        float done = 0;
        int n = 0;
        for (int g = 0; g < GroundSpots.Count; g++)
        {
            if (GroundSpots[g].Stage != stage || GroundSpots[g].Shaft != shafts) continue;
            n++;
            float cleared = GroundBaskets[g] / (float)GroundSpots[g].Baskets;
            done += shafts ? cleared : GroundSpots[g].Paved ? cleared * 0.4f + (GroundLevel[g] ? 0.3f : 0f) + (GroundPaved[g] ? 0.3f : 0f) : cleared * 0.6f + (GroundLevel[g] ? 0.4f : 0f);
        }
        return n == 0 ? 1f : done / n;
    }

    private void PlanGroundwork()
    {
        GroundSpots.Clear();
        if (Config.Monument.Groundwork is not { } def) return;
        var taken = new HashSet<(int, int)>();
        for (int s = 0; s < Plan.Stages.Count; s++)
        {
            var c = Plan.Stages[s][0];
            int m = s == 0 ? def.Margin : 0;
            int bx0 = Math.Max(Plan.OriginBX, c.X0 - m), by0 = Math.Max(Plan.OriginBY, c.Y0 - m);
            int bx1 = Math.Min(Plan.OriginBX + Config.Monument.Base.Width, c.X1 + m), by1 = Math.Min(Plan.OriginBY + Config.Monument.Base.Depth, c.Y1 + m);
            for (int ty = by0 / 2; ty <= (by1 - 1) / 2; ty++)
                for (int tx = bx0 / 2; tx <= (bx1 - 1) / 2; tx++)
                {
                    // On se tient au milieu de ce qui n'est pas déjà bâti.
                    float x = 0, y = 0;
                    int free = 0;
                    for (int k = 0; k < 4; k++)
                        if (!c.InHole(tx * 2 + k % 2, ty * 2 + k / 2)) { x += tx + 0.25f + k % 2 * 0.5f; y += ty + 0.25f + k / 2 * 0.5f; free++; }
                    if (free == 0 || !taken.Add((tx, ty))) continue;
                    int edge = Math.Min(Math.Min(tx * 2 - c.X0, c.X1 - 1 - tx * 2), Math.Min(ty * 2 - c.Y0, c.Y1 - 1 - ty * 2)); // blocs jusqu'au bord
                    GroundSpots.Add(new GroundSpot(s, false, tx, ty, x / free, y / free, def.Baskets, def.Pavement is { } p0 && edge < p0.Width));
                }
            if (def.Shafts is not { } p || p.Stage != s) continue;
            for (int k = 0; k < p.Count; k++)
            {
                float x = (Plan.OriginBX + p.X) / 2f, y = (Plan.OriginBY + p.Y + p.Length * (k + 0.5f) / p.Count) / 2f;
                GroundSpots.Add(new GroundSpot(s, true, (int)x, (int)y, x, y, p.Baskets));
            }
        }
        GroundBaskets = new int[GroundSpots.Count];
        GroundLevel = new bool[GroundSpots.Count];
        GroundPaved = new bool[GroundSpots.Count];
        _clearers = new int[GroundSpots.Count];
        _leveled = new bool[GroundSpots.Count];
        CountGroundLeft();
    }

    private bool SpotDone(int g) => GroundBaskets[g] >= GroundSpots[g].Baskets && (GroundSpots[g].Shaft || GroundLevel[g] && (GroundPaved[g] || !GroundSpots[g].Paved));

    private void CountGroundLeft()
    {
        _groundLeft = new int[Plan.Stages.Count];
        for (int g = 0; g < GroundSpots.Count; g++) if (!SpotDone(g)) _groundLeft[GroundSpots[g].Stage]++;
        GroundVersion++;
    }

    /// <summary>Monument déjà en partie bâti (mesures, captures) : ce que ses pierres recouvrent est fait.</summary>
    private void SkipGroundwork(int course)
    {
        for (int g = 0; g < GroundSpots.Count; g++)
        {
            if (GroundSpots[g].Stage > Plan.Courses[course].Stage) continue;
            GroundBaskets[g] = GroundSpots[g].Baskets;
            GroundLevel[g] = _leveled[g] = !GroundSpots[g].Shaft;
            GroundPaved[g] = GroundSpots[g].Paved;
        }
        CountGroundLeft();
        FinishPit();
    }

    /// <summary>Puits ouvert et caveau bâti d'un coup (monument commencé d'avance, captures).</summary>
    public void FinishPit()
    {
        for (int k = 0; k < PitCells; k++) Grid.Cells[DigPlan[k]] = Terrain.Gallery;
        DigPlanNext = Math.Max(DigPlanNext, PitCells);
        VaultNext = VaultBuilt = VaultStones;
        if (HasPitGang) PitLoads = PitLoadsTotal;
        Grid.LevelVersion[Grid.Underground]++;
    }

    // ------------------------------------------------------------------ dégagement (remblayeurs)

    private bool StartClearing(int i)
    {
        int stage = Site.CurrentStage;
        if (Site.AllPlaced || GroundReady(stage)) return false;
        bool shafts = true; // les puits s'ouvrent dans la roche nivelée
        for (int g = 0; g < GroundSpots.Count && shafts; g++) shafts = GroundSpots[g].Stage != stage || GroundSpots[g].Shaft || SpotDone(g);
        int best = -1;
        float bestD = float.MaxValue;
        for (int g = 0; g < GroundSpots.Count; g++)
        {
            var s = GroundSpots[g];
            if (s.Stage != stage || s.Shaft != shafts || _clearers[g] >= Math.Min(ClearersPerSpot, s.Baskets - GroundBaskets[g])) continue;
            // Les cases avancent ensemble, par rangs, à partir du pied de la rampe.
            float d = Distance(Site.EntryCenterX, Site.EntryCenterY, s.X, s.Y) + _clearers[g] * 3f;
            if (d < bestD) { bestD = d; best = g; }
        }
        if (best < 0) return false;
        _clearers[best]++;
        Workers.Task[i] = best;
        Workers.State[i] = WorkerState.ToGround;
        var (x, y) = SpotPlace(best, i);
        GoTo(Workers, i, x, y, Station.None);
        return true;
    }

    /// <summary>Place d'un ouvrier sur la case, ou au bord du puits : chacun la sienne.</summary>
    private (float x, float y) SpotPlace(int g, int i)
    {
        var s = GroundSpots[g];
        if (s.Shaft) return (s.X + 0.16f - i % 3 * 0.02f, s.Y - 0.12f + i % 3 * 0.12f);
        return (s.X - 0.2f + i % 3 * 0.2f, s.Y - 0.2f + i / 3 % 3 * 0.2f);
    }

    private void UpdateClearing(int i, float speed, float dt)
    {
        var w = Workers;
        int g = w.Task[i];
        if (w.State[i] == WorkerState.ToGround)
        {
            if (Move(w, i, speed, dt)) { w.State[i] = WorkerState.Clearing; w.Timer[i] = Config.Monument.Groundwork!.BasketSeconds; }
            return;
        }
        UpdateHeight(w, i, dt);
        if ((w.Timer[i] -= dt) > 0) return;
        _clearers[g]--;
        GroundBaskets[g]++;
        GroundVersion++;
        if (SpotDone(g)) _groundLeft[GroundSpots[g].Stage]--;
        w.Task[i] = -1;
        w.Carry[i] = -2;
        w.State[i] = WorkerState.ToHeapReturn; // la pierraille servira à la rampe
        GoTo(w, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
    }

    // ------------------------------------------------------------------ nivellement (maçons)

    private void DispatchLevelers(List<int> pool)
    {
        int stage = Site.CurrentStage;
        if (Site.RampRemoval || GroundReady(stage)) return;
        bool level = true; // les dalles attendent que toute la roche soit de niveau
        for (int g = 0; g < GroundSpots.Count && level; g++) level = GroundSpots[g].Stage != stage || GroundSpots[g].Shaft || GroundLevel[g];
        if (level && _paving != stage) { _paving = stage; for (int g = 0; g < _leveled.Length; g++) if (GroundSpots[g].Stage == stage) _leveled[g] = GroundPaved[g] || !GroundSpots[g].Paved || IsBeingPaved(g); }
        for (int g = 0; g < GroundSpots.Count && pool.Count > 0; g++)
        {
            var s = GroundSpots[g];
            if (s.Stage != stage || s.Shaft || _leveled[g] || GroundBaskets[g] < s.Baskets) continue;
            int i = TakeNearest(pool, s.X, s.Y);
            _leveled[g] = true;
            Workers.Task[i] = g;
            Workers.State[i] = WorkerState.ToLevel;
            GoTo(Workers, i, s.X, s.Y, Station.None);
        }
    }

    private bool IsBeingPaved(int g)
    {
        for (int i = 0; i < Workers.Count; i++) if (Workers.Task[i] == g && Workers.State[i] is (WorkerState.ToLevel or WorkerState.Leveling)) return true;
        return false;
    }

    private void UpdateLeveler(int i, float dt)
    {
        var w = Workers;
        int g = w.Task[i];
        if (w.State[i] == WorkerState.ToLevel)
        {
            if (Move(w, i, w.Speed[i], dt)) { w.State[i] = WorkerState.Leveling; w.Timer[i] = GroundLevel[g] ? Config.Monument.Groundwork!.Pavement!.Seconds : Config.Monument.Groundwork!.LevelSeconds; }
            return;
        }
        UpdateHeight(w, i, dt);
        if ((w.Timer[i] -= dt) > 0) return;
        if (GroundLevel[g]) GroundPaved[g] = true; else GroundLevel[g] = true;
        GroundVersion++;
        if (SpotDone(g)) _groundLeft[GroundSpots[g].Stage]--;
        BecomeIdle(i);
        if (w.State[i] != WorkerState.Idle || w.Role[i] != Role.Mason) return;
        // La roche nivelée reste libre : on attend au sud de l'emprise, chacun à sa place.
        var c = Plan.Stages[GroundSpots[g].Stage][0];
        w.State[i] = WorkerState.Walking;
        GoTo(w, i, c.X0 / 2f + (c.X1 - c.X0) / 2f * (i * 0.618f % 1f), c.Y1 / 2f + 1.3f + i * 0.414f % 1f * 1.2f, Station.None);
    }

    // ------------------------------------------------------------------ caveau (terrassiers)

    private bool IsVaultTask(int k) => k >= DigPlan.Count + FinishPlan.Count;

    /// <summary>Case du puits d'où poser une pierre du caveau : on tourne autour.</summary>
    private int VaultSpot(int k)
    {
        var (x, y, l) = Grid.Coords(VaultCells[0]);
        int n = (k - DigPlan.Count - FinishPlan.Count) * 5 % 12; // les douze cases qui entourent le carré de 2 × 2
        var (dx, dy) = n < 4 ? (n - 1, -1) : n < 8 ? (n - 5, 2) : n < 10 ? (-1, n - 8) : (2, n - 10);
        return Grid.Index(x + dx, y + dy, l);
    }

    // ------------------------------------------------------------------ état

    private void DiagnoseGroundwork(List<string> d)
    {
        int stage = Site.CurrentStage;
        if (!GroundReady(stage))
        {
            bool shafts = GroundProgress(stage) >= 1f;
            bool paving = Config.Monument.Groundwork!.Pavement != null && !shafts && !GroundSpots.Where((s, g) => s.Stage == stage && !s.Shaft && !GroundLevel[g]).Any();
            d.Add(paving ? $"{Config.Monument.Groundwork.Pavement!.Work} : {GroundSpots.Where((s, g) => s.Stage == stage && GroundPaved[g]).Count() * 100 / Math.Max(1, GroundSpots.Count(s => s.Stage == stage && s.Paved))} %. La première assise attend."
                : shafts ? $"Les puits de l'est se creusent avant d'être recouverts : {ShaftProgress(stage) * 100:F0} %."
                : stage == 0 ? $"Le terrain se prépare : sable dégagé, puis roche nivelée ({GroundProgress(stage) * 100:F0} %). La première pierre attend."
                : $"La bande neuve se prépare avant l'agrandissement : {GroundProgress(stage) * 100:F0} %.");
            if (CountRole(Role.RampBuilder) == 0) d.Add("Aucun remblayeur : le terrain ne se dégage plus.");
            if (!shafts && CountRole(Role.Mason) == 0) d.Add("Aucun maçon : la roche n'est pas nivelée.");
            return;
        }
        d.Add(PitDug ? $"Le caveau de granit se bâtit au fond du puits : {VaultBuilt * 100 / Math.Max(1, VaultStones)} %. La première pierre attend."
            : Config.Monument.Profile?.Dig?.Name is { } pit ? $"{char.ToUpper(pit[0])}{pit[1..]} se creuse avant la première pierre : {PitProgress * 100:F0} %."
            : PitDepth >= 1f ? "Le grand puits est au fond : la descenderie s'ouvre pour le granit du caveau. La première pierre attend."
            : $"Le grand puits descend : {PitMeters:F0} m sur {PitMetersTotal:F0}. La première pierre attend.");
        if (CountRole(Role.Digger) == 0) d.Add("Aucun terrassier : le puits n'avance plus.");
    }

    /// <summary>Qui travaille où se déduit de l'état des ouvriers.</summary>
    private void RebuildGroundwork()
    {
        Array.Clear(_clearers);
        _paving = -1; // le tour des dalles se redéduit au prochain pas
        for (int g = 0; g < _leveled.Length; g++) _leveled[g] = GroundLevel[g];
        for (int i = 0; i < Workers.Count; i++)
        {
            if (Workers.State[i] is WorkerState.ToGround or WorkerState.Clearing) _clearers[Workers.Task[i]]++;
            if (Workers.State[i] is WorkerState.ToLevel or WorkerState.Leveling) _leveled[Workers.Task[i]] = true;
        }
        CountGroundLeft();
    }

    internal void WriteGroundwork(BinaryWriter w)
    {
        w.Write(GroundSpots.Count);
        for (int g = 0; g < GroundSpots.Count; g++) { w.Write(GroundBaskets[g]); w.Write(GroundLevel[g]); w.Write(GroundPaved[g]); }
        w.Write(VaultNext); w.Write(VaultBuilt);
        WritePit(w); // version 17
    }

    internal void ReadGroundwork(BinaryReader r, int version)
    {
        if (r.ReadInt32() != GroundSpots.Count) throw new Save.SaveCorruptedException("Terrain incohérent avec le plan du monument.");
        for (int g = 0; g < GroundSpots.Count; g++) { GroundBaskets[g] = r.ReadInt32(); GroundLevel[g] = r.ReadBoolean(); GroundPaved[g] = r.ReadBoolean(); }
        VaultNext = r.ReadInt32(); VaultBuilt = r.ReadInt32();
        if (version >= 17) ReadPit(r); else AdoptPitGang();
    }
}
