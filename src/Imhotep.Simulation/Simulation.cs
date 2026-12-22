using System.Diagnostics;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Cœur de la simulation : tick fixe (20 Hz par défaut), totalement indépendant du rendu (§17.1).
/// Le rendu lit l'état et interpole entre deux ticks ; il ne fait jamais avancer la logique.
///
/// Fichiers partiels :
/// - Simulation.cs : carte, temps, boucle principale ;
/// - Simulation.Navigation.cs : itinéraires (champs de flux, rampe, plateforme) et hauteur des personnages ;
/// - Simulation.Construction.cs : construction pierre par pierre (carrière, bateau, traîneaux, maçons, rampe) ;
/// - Simulation.Digging.cs : creusement des galeries souterraines.
/// </summary>
public sealed partial class Simulation
{
    public SimConfig Config { get; }
    public Grid Grid { get; }
    public MonumentPlan Plan { get; }
    public ConstructionSite Site { get; }
    public BlockStore Blocks { get; }
    public WorkerStore Workers { get; }
    public SledgeStore Sledges { get; }
    public Rng Rng { get; }
    public long Tick { get; internal set; }

    /// <summary>Vitesse de jeu : 0 = pause, 1, 2, 3, 5 (§19.1).</summary>
    public int Speed { get; set; } = 1;

    public float TickSeconds => 1f / Config.TickRate;
    public float GameSeconds => Tick * TickSeconds;

    // Lieux du souterrain.
    public int ShaftX { get; private set; }
    public int ShaftY { get; private set; }
    public int DumpCell { get; private set; }
    public readonly List<int> DigPlan = new();
    public int DigPlanNext;

    private readonly Dictionary<Station, FlowField> _flows = new();
    private readonly AStar _astar;
    private readonly Queue<int> _pathRequests = new();
    private readonly bool[] _pathQueued;

    /// <summary>Nombre max de calculs A* par tick : le surplus attend le tick suivant.</summary>
    public int PathBudgetPerTick { get; set; } = 24;

    // Mesures (§17.2).
    public readonly SimStats Stats = new();
    private double _accumulator;

    public Simulation(SimConfig config)
    {
        Config = config;
        Rng = new Rng(config.Seed);
        Grid = new Grid(config.MapWidth, config.MapHeight, 2);
        Plan = CreatePlan(config);
        Site = new ConstructionSite(Plan, config.MapWidth, config.MapHeight, NileX0For(Plan, config));
        Blocks = Plan.CreateBlocks(Rng);
        BuildMap();
        Workers = new WorkerStore(config.Workers);
        Sledges = new SledgeStore(config.Sledges, config.Monument.Techniques.SledgeCrew);
        _astar = new AStar(Grid);
        _pathQueued = new bool[config.Workers];
        Site.Rubble = config.StartRubble;
        Site.BoatTimer = 5f;
        Prebuild(config.PrebuiltFraction);
        SpawnWorkers();
        SpawnSledges();
        RefreshDiagnostics();
    }

    /// <summary>Constructeur utilisé par le chargement d'une sauvegarde : l'état est ensuite rempli par le SaveSystem.</summary>
    internal Simulation(SimConfig config, Rng rng, long tick)
    {
        Config = config;
        Rng = rng;
        Tick = tick;
        Grid = new Grid(config.MapWidth, config.MapHeight, 2);
        Plan = CreatePlan(config);
        Site = new ConstructionSite(Plan, config.MapWidth, config.MapHeight, NileX0For(Plan, config));
        Blocks = Plan.CreateBlocks(new Rng(1)); // géométrie ; poids, qualité et états viennent de la sauvegarde
        BuildMap();
        Workers = new WorkerStore(config.Workers);
        Sledges = new SledgeStore(config.Sledges, config.Monument.Techniques.SledgeCrew);
        _astar = new AStar(Grid);
        _pathQueued = new bool[config.Workers];
    }

    /// <summary>Fin du chargement : reconstruit tout ce qui se déduit de l'état sauvegardé.</summary>
    internal void AfterLoad()
    {
        Blocks.BuildIndex();
        Site.RebuildFromBlocks(Blocks);
        Grid.LevelVersion[0]++; Grid.LevelVersion[1]++;
        RebuildDerivedState();
        // Les chemins A* ne sont pas sauvegardés : on les recalcule tout de suite.
        for (int i = 0; i < Workers.Count; i++)
            if (Workers.Role[i] == Role.Digger && Workers.State[i] is WorkerState.ToFace or WorkerState.ToDump) RequestPath(i);
        ProcessPathRequests(int.MaxValue);
        RefreshDiagnostics();
    }

    private static MonumentPlan CreatePlan(SimConfig config)
    {
        var def = config.Monument;
        int w = config.MapWidth, h = config.MapHeight;
        int tileW = def.Base.Width / 2, tileD = def.Base.Depth / 2;
        // Le monument est placé juste assez loin de la carrière (x ≤ 18) pour loger l'entrepôt et la rampe.
        int maxH = def.Steps.Sum(s => s.Courses) - 1;
        int x0 = Math.Clamp(34 + (def.Ramp.Run * maxH + 1) / 2, 30, w - 40 - tileW);
        int y0 = Math.Clamp(h / 2 - tileD / 2, 4, h - 4 - tileD);
        return new MonumentPlan(def, x0 * 2, y0 * 2);
    }

    /// <summary>Le Nil coule à l'est, à 14 tuiles du monument : le quai de Tourah est tout proche du chantier.</summary>
    private static int NileX0For(MonumentPlan plan, SimConfig config) => Math.Min(plan.TileX0 + plan.TileW + 14, config.MapWidth - 12);

    // ------------------------------------------------------------------ carte

    private void BuildMap()
    {
        int w = Config.MapWidth, h = Config.MapHeight;
        Grid.Fill(0, 0, w - 1, h - 1, Grid.Surface, Terrain.Sand);
        Grid.Fill(0, 0, w - 1, h - 1, Grid.Underground, Terrain.Rock);

        // Le Nil à l'est, avec le quai où accostent les bateaux de Tourah.
        Grid.Fill(Site.NileX0, 0, Site.NileX0 + 9, h - 1, Grid.Surface, Terrain.Water);
        var q = Site.QuayTiles;
        Grid.Fill(q.X0, q.Y0, q.X1, q.Y1, Grid.Surface, Terrain.Quay);
        // Carrière à l'ouest.
        Grid.Fill(6, h / 2 - 24, 18, h / 2 + 24, Grid.Surface, Terrain.Quarry);
        // Monument, couloir de rampe, entrepôt et tas de gravats.
        Grid.Fill(Plan.TileX0, Plan.TileY0, Plan.TileX0 + Plan.TileW - 1, Plan.TileY0 + Plan.TileD - 1, Grid.Surface, Terrain.Monument);
        var c = Site.CorridorTiles;
        Grid.Fill(c.X0, c.Y0, c.X1, c.Y1, Grid.Surface, Terrain.RampZone);
        var y = Site.YardTiles;
        Grid.Fill(y.X0, y.Y0, y.X1, y.Y1, Grid.Surface, Terrain.Yard);
        var hp = Site.HeapTiles;
        Grid.Fill(hp.X0, hp.Y0, hp.X1, hp.Y1, Grid.Surface, Terrain.Dump);
        DumpCell = Grid.Index((hp.X0 + hp.X1) / 2, (hp.Y0 + hp.Y1) / 2, Grid.Surface);

        // Puits vers le souterrain et plan de creusement (couloir puis chambre).
        ShaftX = hp.X0 - 3; ShaftY = hp.Y0 - 6;
        Grid.Set(ShaftX, ShaftY, Grid.Surface, Terrain.Shaft);
        Grid.Set(ShaftX, ShaftY, Grid.Underground, Terrain.Shaft);
        Grid.AddLink(Grid.Index(ShaftX, ShaftY, Grid.Surface), Grid.Index(ShaftX, ShaftY, Grid.Underground));
        DigPlan.Clear();
        for (int x = ShaftX + 1; x <= ShaftX + 16; x++) DigPlan.Add(Grid.Index(x, ShaftY, Grid.Underground));
        int cx0 = ShaftX + 17;
        for (int row = 0; row < 7; row++)
            for (int k = 0; k < 9; k++)
            {
                int x = row % 2 == 0 ? cx0 + k : cx0 + 8 - k; // serpentin
                DigPlan.Add(Grid.Index(x, ShaftY + RowY(row), Grid.Underground));
            }

        // Champs de flux partagés par tous les ouvriers de surface.
        var quarry = new List<int>();
        var yard = new List<int>();
        var heap = new List<int>();
        var quay = new List<int>();
        for (int ty = 0; ty < h; ty++)
            for (int tx = 0; tx < w; tx++)
            {
                var t = Grid.Get(tx, ty, Grid.Surface);
                int idx = ty * w + tx;
                if (t == Terrain.Quarry && tx == 18) quarry.Add(idx); // front de carrière
                if (t == Terrain.Yard) yard.Add(idx);
                if (t == Terrain.Dump) heap.Add(idx);
                if (t == Terrain.Quay) quay.Add(idx);
            }
        _flows[Station.Quarry] = new FlowField(Grid, Grid.Surface, quarry, "carrière");
        _flows[Station.Yard] = new FlowField(Grid, Grid.Surface, yard, "entrepôt");
        _flows[Station.Heap] = new FlowField(Grid, Grid.Surface, heap, "gravats");
        _flows[Station.Quay] = new FlowField(Grid, Grid.Surface, quay, "quai");
        _flows[Station.RampFoot] = new FlowField(Grid, Grid.Surface, new[] { Site.EntryY * w + Site.EntryX }, "pied de rampe");
    }

    /// <summary>Lignes de la chambre : 0, +1, -1, +2, -2, +3, -3 autour de l'axe du couloir.</summary>
    private static int RowY(int row) => row == 0 ? 0 : (row % 2 == 1 ? (row + 1) / 2 : -(row / 2));

    /// <summary>Pose instantanément une partie du monument (benchmarks) et monte la rampe en conséquence.</summary>
    private void Prebuild(float fraction)
    {
        int n = (int)(Blocks.Count * Math.Clamp(fraction, 0f, 1f));
        for (int i = 0; i < n; i++)
        {
            Blocks.Place(i);
            if (Blocks.Casing[i] && Plan.Material(Blocks.Material[i]).NeedsFinish) Blocks.Finish(i);
            Site.OnPlaced(Blocks.BX[i], Blocks.BY[i], Blocks.Layer[i]);
        }
        int h = Site.AllPlaced ? 0 : Site.CurrentCourse;
        for (int c = 0; c < Site.RampColumns; c++) Site.RampTop[c] = (short)Site.RampProfile(h, Site.RampMinX + c);
        Site.RampVersion++;
        _nextQuarryBlock = _nextBoatBlock = 0;
    }

    private void SpawnWorkers()
    {
        var w = Workers;
        int n = w.Count;
        var roles = new List<Role>();
        void Add(Role r, float share) { for (int k = 0; k < (int)(n * share); k++) roles.Add(r); }
        Add(Role.Digger, Config.DiggerShare);
        Add(Role.Quarryman, Config.QuarrymanShare);
        Add(Role.Hauler, Config.HaulerShare);
        Add(Role.Mason, Config.MasonShare);
        Add(Role.RampBuilder, Config.RampBuilderShare);
        while (roles.Count < n) roles.Add(Role.Reserve);

        for (int i = 0; i < n; i++)
        {
            int x, y;
            do
            {
                x = Rng.Range(Site.EntryX - 22, Site.EntryX - 1);
                y = Rng.Range(Site.EntryY - 16, Site.EntryY + 16);
            } while (!Grid.Walkable(x, y, Grid.Surface));
            w.Teleport(i, x + 0.5f, y + 0.5f);
            w.Speed[i] = 1.6f + Rng.NextFloat() * 0.6f; // tuiles par seconde
            w.Role[i] = roles[i];
            w.PendingRole[i] = NoPendingRole;
            w.State[i] = WorkerState.Idle;
            if (w.Role[i] == Role.Digger) StartDigTask(i);
        }
    }

    /// <summary>Place de stationnement d'un traîneau : en rangs au sud de l'entrepôt.</summary>
    private (float x, float y) ParkSpot(int k) => (Site.YardTiles.X0 + 0.5f + k % 10, Site.YardTiles.Y1 + 1.6f + k / 10 * 0.9f);

    private void SpawnSledges()
    {
        var s = Sledges;
        for (int k = 0; k < s.Count; k++)
        {
            var (x, y) = ParkSpot(k);
            s.Teleport(k, x, y);
            s.Speed[k] = 1.5f;
            s.DirX[k] = -1; s.DirY[k] = 0;
        }
    }

    // ------------------------------------------------------------------ temps

    /// <summary>
    /// Avance la simulation selon le temps réel écoulé et la vitesse de jeu.
    /// Retourne le facteur d'interpolation (0–1) pour le rendu.
    /// </summary>
    public float Advance(double realDeltaSeconds)
    {
        if (Speed <= 0) return 1f;
        _accumulator += realDeltaSeconds * Speed;
        int steps = 0;
        int maxSteps = 4 * Math.Max(1, Speed);
        while (_accumulator >= TickSeconds && steps < maxSteps)
        {
            Step();
            _accumulator -= TickSeconds;
            steps++;
        }
        if (_accumulator > TickSeconds * 4) _accumulator = 0; // machine trop lente : on lâche du retard
        return (float)(_accumulator / TickSeconds);
    }

    /// <summary>Un tick logique.</summary>
    public void Step()
    {
        long t0 = Stopwatch.GetTimestamp();
        float dt = TickSeconds;
        var w = Workers;

        for (int i = 0; i < w.Count; i++) w.SavePrev(i);
        for (int s = 0; s < Sledges.Count; s++) Sledges.SavePrev(s);
        Site.PrevBoatX = Site.BoatX; Site.PrevBoatY = Site.BoatY;

        Dispatch();
        UpdateSledges(dt);
        for (int i = 0; i < w.Count; i++)
        {
            if (UpdateDescent(i, dt)) continue;
            switch (w.Role[i])
            {
                case Role.Digger: UpdateDigger(i, dt); break;
                case Role.Quarryman: UpdateQuarryman(i, dt); break;
                case Role.Hauler: UpdateHauler(i, dt); break;
                case Role.Mason: UpdateMason(i, dt); break;
                case Role.RampBuilder: UpdateRampBuilder(i, dt); break;
                default: UpdateReserve(i, dt); break;
            }
        }
        UpdateBoat(dt);

        ProcessPathRequests(PathBudgetPerTick);
        Tick++;
        if (Tick % Config.TickRate == 0)
        {
            FlushRetries();
            RefreshDiagnostics();
        }
        Stats.RecordTick(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
    }

    // ------------------------------------------------------------------ outils

    public int CountRole(Role r)
    {
        int n = 0;
        for (int i = 0; i < Workers.Count; i++) if (Workers.Role[i] == r) n++;
        return n;
    }

    public int DugCells
    {
        get
        {
            int n = 0;
            foreach (int c in DigPlan) if (Grid.Cells[c] == Terrain.Gallery) n++;
            return n;
        }
    }
}

/// <summary>Mesures de la simulation (moyennes glissantes) pour le HUD et les rapports.</summary>
public sealed class SimStats
{
    public double LastTickMs;
    public double AvgTickMs;
    public double MaxTickMs;
    public long TicksMeasured;
    public double LastPathMs;
    public int LastPathCount;
    public int PendingPaths;
    public long PathsTotal;
    public long PathExpanded;

    public void RecordTick(double ms)
    {
        LastTickMs = ms;
        AvgTickMs = TicksMeasured == 0 ? ms : AvgTickMs * 0.95 + ms * 0.05;
        if (ms > MaxTickMs) MaxTickMs = ms;
        TicksMeasured++;
    }

    public void RecordPaths(int count, double ms, int pending)
    {
        LastPathCount = count;
        LastPathMs = ms;
        PendingPaths = pending;
        PathsTotal += count;
    }

    public void ResetMax() => MaxTickMs = 0;
}
