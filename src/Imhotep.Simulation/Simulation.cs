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
/// - Simulation.Digging.cs : creusement des galeries souterraines ;
/// - Simulation.Groundwork.cs : terrain dégagé et nivelé, puis puits et caveau, avant la première pierre ;
/// - Simulation.Demands.cs : demandes du roi, hommes prêtés et temple ;
/// - Simulation.Supply.cs : pain, bière et calendrier de règne.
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
    /// <summary>Copie du chantier achevé, montrée telle que le monument est de nos jours (voir Today/Weathering.cs).</summary>
    public bool Today { get; internal set; }

    /// <summary>Vitesse de jeu : 0 = pause, 1, 2, 3, 5 (§19.1).</summary>
    public int Speed { get; set; } = 1;
    /// <summary>Secondes réelles racontées par une seconde de simulation : 1, ou 14 environ à l'échelle réelle.</summary>
    public float RealTimeRatio => Config.Monument.BlockMeters is { } side ? GamePace.RealTimeRatio(WalkTiles * 2f * side) : 1f;
    private const float WalkTiles = 1.9f;        // marche moyenne, en tuiles par seconde
    /// <summary>Secondes de simulation par seconde réelle, à la vitesse choisie.</summary>
    public float Pace => Speed / RealTimeRatio;
    /// <summary>Paliers de vitesse proposés au joueur.</summary>
    public int[] SpeedLevels => Config.Monument.BlockMeters.HasValue ? GamePace.RealTimeLevels : GamePace.PlainLevels;
    /// <summary>Durée du chantier telle que le joueur la lit : du temps réel à l'échelle réelle.</summary>
    public double SiteSeconds => GameSeconds * RealTimeRatio;

    public float TickSeconds => 1f / Config.TickRate;
    public float GameSeconds => Tick * TickSeconds;

    // Lieux du souterrain.
    public int ShaftX { get; private set; }
    public int ShaftY { get; private set; }
    /// <summary>Le chantier a quelque chose à creuser sous terre.</summary>
    public bool HasShaft { get; private set; }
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
        // Le joueur peut changer la pente en route : le chantier travaille sur sa propre copie du plan.
        if (config.Monument.Faces != null) config = config with { Monument = config.Monument.Copy() };
        Config = config;
        Rng = new Rng(config.Seed);
        Grid = new Grid(config.MapWidth, config.MapHeight, 2);
        Plan = CreatePlan(config);
        Site = new ConstructionSite(Plan, config.MapWidth, config.MapHeight, NileX0For(Plan, config));
        Blocks = Plan.CreateBlocks(Rng);
        BuildMap();
        Workers = new WorkerStore(config.Workers);
        Sledges = new SledgeStore(config.Sledges, config.Monument.Techniques.SledgeCrew);
        Body = BodyFor(config.Monument);
        _astar = new AStar(Grid);
        _pathQueued = new bool[config.Workers];
        Site.Rubble = config.StartRubble;
        Site.BoatTimer = 5f;
        Prebuild(config.PrebuiltFraction);
        if (config.Skills != null) AttachSkills(config.Skills);
        SpawnWorkers();
        if (config.Supplied) AttachSupply();
        StartPhyles();
        StartFlood();
        StartDemands();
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
        Body = BodyFor(config.Monument);
        _astar = new AStar(Grid);
        _pathQueued = new bool[config.Workers];
        StartDemands();
    }

    /// <summary>Fin du chargement : reconstruit tout ce qui se déduit de l'état sauvegardé.</summary>
    internal void AfterLoad(bool pathsRestored, bool reroute = false)
    {
        Blocks.BuildIndex();
        Site.RebuildFromBlocks(Blocks);
        Grid.LevelVersion[0]++; Grid.LevelVersion[1]++;
        RebuildDerivedState();
        if (reroute) RestartTraffic();
        // Avant la version 3, les chemins A* n'étaient pas sauvegardés : on les recalcule tout de suite.
        for (int i = 0; i < Workers.Count && !pathsRestored; i++)
            if (Workers.Role[i] == Role.Digger && Workers.State[i] is WorkerState.ToFace or WorkerState.ToDump) RequestPath(i);
        if (!pathsRestored) ProcessPathRequests(int.MaxValue);
        RefreshDiagnostics();
    }

    private static MonumentPlan CreatePlan(SimConfig config)
    {
        var def = config.Monument;
        int w = config.MapWidth, h = config.MapHeight;
        int tileW = def.Base.Width / 2, tileD = def.Base.Depth / 2;
        // Le monument est placé juste assez loin de la carrière (x ≤ 18) pour loger l'entrepôt et la rampe.
        int maxH = Math.Min(def.Steps.Sum(s => s.Courses) - 1, def.Ramp.FrontalLimit);
        int x0 = Math.Clamp(34 + (def.Ramp.LongestRun * maxH + 1) / 2, 30, w - 40 - tileW);
        int y0 = Math.Clamp(h / 2 - tileD / 2, 4, h - 4 - tileD);
        return new MonumentPlan(def, x0 * 2, y0 * 2);
    }

    /// <summary>Le Nil coule à l'est, à « distance_nil » cases du monument : docs/conception/nil.md donne les mesures.</summary>
    private static int NileX0For(MonumentPlan plan, SimConfig config) => Math.Min(plan.TileX0 + plan.TileW + plan.Definition.RiverGap, config.MapWidth - 12);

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
        DigBasin();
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
        var below = Config.Monument.Substructure;
        ShaftX = hp.X0 - 3; ShaftY = hp.Y0 - 6;
        if (below != null) (ShaftX, ShaftY) = (Plan.TileX0 + Plan.TileW / 2 + below.Entrance.X, Plan.TileY0 - below.Entrance.North);
        var dig = Config.Monument.Profile?.Dig;
        if (dig != null) (ShaftX, ShaftY) = (Plan.TileX0 + Plan.TileW / 2 + dig.X, Plan.TileY0 - dig.North);
        // Une pyramide dont toutes les salles sont bâties dans la maçonnerie n'a pas de puits.
        HasShaft = below != null || dig != null || Config.Monument.Profile == null;
        if (HasShaft)
        {
            Grid.Set(ShaftX, ShaftY, Grid.Surface, Terrain.Shaft);
            Grid.Set(ShaftX, ShaftY, Grid.Underground, Terrain.Shaft);
            Grid.AddLink(Grid.Index(ShaftX, ShaftY, Grid.Surface), Grid.Index(ShaftX, ShaftY, Grid.Underground));
        }
        DigPlan.Clear();
        if (below != null) PlanSubstructure(below);
        if (dig != null)
        {
            // Descenderie d'une pyramide : un boyau vers le sud, puis la chambre souterraine.
            for (int k = 1; k <= dig.Length; k++) DigPlan.Add(Grid.Index(ShaftX, ShaftY + k, Grid.Underground));
            for (int j = 1; j <= dig.RoomDepth; j++)
                for (int k = 0; k < dig.RoomWidth; k++) // du couloir vers l'ouest, puis en serpentin
                    DigPlan.Add(Grid.Index(ShaftX - (j % 2 == 1 ? k : dig.RoomWidth - 1 - k), ShaftY + dig.Length + j, Grid.Underground));
            if (dig.First) PitCells = DigPlan.Count;
        }
        bool gallery = HasShaft && below == null && dig == null;
        for (int x = ShaftX + 1; x <= ShaftX + 16 && gallery; x++) DigPlan.Add(Grid.Index(x, ShaftY, Grid.Underground));
        int cx0 = ShaftX + 17;
        for (int row = 0; row < 7 && gallery; row++)
            for (int k = 0; k < 9; k++)
            {
                int x = row % 2 == 0 ? cx0 + k : cx0 + 8 - k; // serpentin
                DigPlan.Add(Grid.Index(x, ShaftY + RowY(row), Grid.Underground));
            }

        PlanGroundwork();
        CutTerrace();
        LayRoads();
        PlaceCamp();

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
        MapSupply();
    }

    /// <summary>Port de Dahchour : l'eau du bassin et, tout autour sauf vers le fleuve, des murs qu'on ne franchit que par la porte.</summary>
    private void DigBasin()
    {
        if (Site.BasinTiles is not { } b || Site.Causeway is not { } c || Site.LowerEnclosure is not { } e) return;
        int wall = Site.BasinWallX;
        Grid.Fill(b.X0, b.Y0, b.X1, b.Y1, Grid.Surface, Terrain.Water);
        Grid.Fill(wall, b.Y0 - 1, b.X1, b.Y0 - 1, Grid.Surface, Terrain.Building);
        Grid.Fill(wall, b.Y1 + 1, b.X1, b.Y1 + 1, Grid.Surface, Terrain.Building);
        Grid.Fill(wall, b.Y0, wall, b.Y1, Grid.Surface, Terrain.Building);
        Grid.Fill(wall, Site.BasinGate.First, wall, Site.BasinGate.Last, Grid.Surface, Terrain.Sand);
        Grid.Fill(c.X0, c.Y, c.X1, c.Y, Grid.Surface, Terrain.Building);
        Grid.Fill(e.X0, e.Y0, e.X1, e.Y1, Grid.Surface, Terrain.Building);
        Grid.Fill(c.X0 - 3, c.Y - 1, c.X0 - 1, c.Y + 1, Grid.Surface, Terrain.Building);
        for (int k = 1; k < Site.UpperCauseway.Count; k++)
        {
            var (a, z) = (Site.UpperCauseway[k - 1], Site.UpperCauseway[k]);
            float length = MathF.Sqrt((z.X - a.X) * (z.X - a.X) + (z.Y - a.Y) * (z.Y - a.Y)), nx = -(z.Y - a.Y) / length * 0.4f, ny = (z.X - a.X) / length * 0.4f;
            for (float d = 0; d <= length; d += 0.25f)
                for (int side = -1; side <= 1; side++)
                    Grid.Set((int)(a.X + (z.X - a.X) * d / length + nx * side), (int)(a.Y + (z.Y - a.Y) * d / length + ny * side), Grid.Surface, Terrain.Building);
        }
    }

    /// <summary>Piste de traverses : front de carrière → entrepôt → pied de rampe, gravats et quai.</summary>
    private void LayRoads()
    {
        int h = Config.MapHeight, ex = Site.EntryX, ey = Site.EntryY;
        var yd = Site.YardTiles; var hp = Site.HeapTiles; var q = Site.QuayTiles;
        void Lay(int x0, int y0, int x1, int y1)
        {
            for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++)
                for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++)
                    if (Grid.InBounds(x, y) && Grid.Get(x, y, Grid.Surface) == Terrain.Sand) Grid.Set(x, y, Grid.Surface, Terrain.Road);
        }
        int yardY = ey + 6;
        Lay(20, h / 2 - 18, 20, h / 2 + 18);          // le long du front de carrière
        Lay(20, yardY, yd.X0 - 1, yardY);             // vers l'entrepôt
        Lay(yd.X1 + 1, yardY, ex, yardY);             // de l'entrepôt au pied de rampe
        Lay(ex, yardY, ex, ey - 7);
        Lay(hp.X1 + 1, ey - 7, ex, ey - 7);           // tas de gravats
        int quayY = Math.Max(yardY, Plan.TileY0 + Plan.TileD + 2);
        Lay(ex, yardY, ex, quayY);                    // quai, en contournant le monument par le sud
        Lay(ex, quayY, q.X0 - 2, quayY);
        Lay(q.X0 - 2, quayY, q.X0 - 2, Site.PortY);
        Lay(q.X0 - 2, Site.PortY, q.X0 - 1, Site.PortY);
    }

    /// <summary>Bâtiments du camp et annexes du monument : emprise au sol en tuiles (coin nord), image choisie par le rendu.</summary>
    public readonly record struct CampBuilding(string Kind, int X, int Y, int Width, int Depth);
    public readonly List<CampBuilding> Camp = new();

    /// <summary>
    /// Ateliers au nord de l'entrepôt, village des ouvriers au sud, annexes funéraires autour du monument.
    /// Un bâtiment ne se pose que sur du sable libre : une carte plus petite en a simplement moins.
    /// </summary>
    private void PlaceCamp()
    {
        Camp.Clear();
        int ex = Site.EntryX, ey = Site.EntryY;
        void Put(string kind, int x, int y, int w, int d)
        {
            for (int j = y; j < y + d; j++)
                for (int i = x; i < x + w; i++)
                    if (!Grid.InBounds(i, j) || Grid.Get(i, j, Grid.Surface) != Terrain.Sand) return;
            Grid.Fill(x, y, x + w - 1, y + d - 1, Grid.Surface, Terrain.Building);
            Camp.Add(new CampBuilding(kind, x, y, w, d));
        }
        // Ateliers.
        Put("carpentry", ex - 12, ey - 15, 2, 2);
        Put("ropewalk", ex - 8, ey - 14, 3, 1);
        Put("stone_workshop", ex - 14, ey - 5, 2, 2);
        Put("scribes_office", ex + 3, ey - 9, 2, 2);
        Put("rest_shelter", ex - 1, ey - 13, 2, 2);
        Put("physician_tent", ex + 3, ey - 14, 2, 2);
        // Village des ouvriers.
        int vx = ex - 11, vy = Site.YardTiles.Y1 + 13;
        Put("house2_1", vx, vy, 2, 2); Put("house1_1", vx + 3, vy, 1, 1); Put("house1_2", vx + 5, vy, 1, 1);
        Put("house2_2", vx + 7, vy, 2, 2); Put("bakery", vx + 11, vy, 2, 2); Put("granary", vx + 15, vy + 1, 1, 1);
        Put("house1_3", vx + 3, vy + 2, 1, 1); Put("house1_4", vx + 5, vy + 2, 1, 1);
        Put("house1_2", vx, vy + 4, 1, 1); Put("house1_4", vx + 2, vy + 5, 1, 1); Put("house2_3", vx + 4, vy + 5, 2, 2);
        Put("brewery", vx + 8, vy + 5, 1, 1); Put("kitchen", vx + 11, vy + 4, 1, 1); Put("house1_1", vx + 14, vy + 4, 1, 1);
        Put("house3", vx + 17, vy + 4, 2, 2); Put("house1_3", vx + 1, vy + 8, 1, 1); Put("house1_1", vx + 7, vy + 8, 1, 1);
        // Annexes funéraires, sur les bords du monument.
        int mx = Plan.TileX0, my = Plan.TileY0, mw = Plan.TileW, md = Plan.TileD;
        if (Config.Monument.Annexes is { } annexes)
        {
            foreach (var a in annexes) Put(a.Kind, mx + a.X, my + a.Y, a.Width, a.Depth);
            return;
        }
        Put("temple_north", mx + mw / 2 - 1, my - 3, 2, 2);
        Put("serdab", mx + mw / 2 + 2, my - 2, 1, 1);
        Put("south_tomb", mx + mw / 2 - 1, my + md + 4, 2, 1);
        Put("hebsed_chapels", mx + mw + 2, my + 1, 1, 1);
        Put("hebsed_chapels", mx + mw + 2, my + 3, 1, 1);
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
            Blocks.Quality[i] = (byte)(185 + (uint)i * 2654435761u % 71); // comme un bloc livré
            if ((!Config.Monument.Smooth || n == Blocks.Count) && Blocks.Casing[i] && Plan.Material(Blocks.Material[i]).NeedsFinish) Blocks.Finish(i);
            Site.OnPlaced(Blocks.BX[i], Blocks.BY[i], Blocks.Layer[i], Blocks.Course[i]);
        }
        SkipSlope();
        SkipEdges();
        SkipGranite();
        if (n > 0) SkipGroundwork(Blocks.Course[n - 1]);
        if (Site.CurrentStage != Site.RampStage) Site.SetRampStage(Site.CurrentStage);
        int h = Site.AllPlaced ? 0 : Plan.Courses[Site.CurrentCourse].Layer;
        for (int c = 0; c < Site.RampColumns; c++) Site.RampTop[c] = (short)Site.RampProfile(Math.Min(h, Plan.FrontalTop(Site.RampStage)), Site.RampMinX + c);
        if (Plan.Wrap is { } wrap)
            for (int c = 0; c < wrap.Columns.Count && !Site.AllPlaced && wrap.Columns[c].Reach <= h; c++) Site.WrapLoad[c] = (short)wrap.Columns[c].Need;
        // Les éclats des blocs déjà taillés, moins ce que la rampe a pris.
        if (Config.Monument.Ramp.Choices != null)
        {
            int left = -Site.RampFillUnits() * Site.RampLoads;
            for (int i = 0; i < n; i++) if (!IsBoatMaterial(i)) left += Config.Monument.Ramp.RubblePerBlock;
            Site.Rubble += Math.Max(0, left);
        }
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

        var taken = new HashSet<(int, int)>();
        for (int i = 0; i < n; i++)
        {
            // Chacun attend près de son travail, à l'écart des pistes, une personne par tuile.
            var (x0, y0, x1, y1) = roles[i] switch
            {
                Role.Quarryman => (13, Config.MapHeight / 2 - 18, 17, Config.MapHeight / 2 + 18),
                Role.RampBuilder or Role.Digger => (Site.EntryX - 13, Site.EntryY - 13, Site.EntryX - 1, Site.EntryY - 5),
                Role.Mason => (Site.EntryX + 2, Site.EntryY - 13, Site.EntryX + 14, Site.EntryY - 4),
                _ => (Site.EntryX - 13, Site.YardTiles.Y1 + 11, Site.EntryX + 8, Site.YardTiles.Y1 + 23),
            };
            int x, y, tries = 0;
            do
            {
                bool lost = tries++ > 200; // carte trop petite : n'importe où sur le chantier
                x = lost ? Rng.Range(Site.EntryX - 22, Site.EntryX - 1) : Rng.Range(x0, x1 + 1);
                y = lost ? Rng.Range(Site.EntryY - 16, Site.EntryY + 16) : Rng.Range(y0, y1 + 1);
            } while (!Grid.Walkable(x, y, Grid.Surface) || tries < 200 && !taken.Add((x, y)));
            w.Teleport(i, x + 0.5f, y + 0.5f);
            w.Speed[i] = 1.6f + Rng.NextFloat() * 0.6f; // tuiles par seconde
            w.Role[i] = roles[i];
            w.PendingRole[i] = NoPendingRole;
            w.State[i] = WorkerState.Idle;
            if (w.Role[i] == Role.Digger) StartDigTask(i);
        }
    }

    private void SpawnSledges()
    {
        var s = Sledges;
        for (int k = 0; k < s.Count; k++)
        {
            var (x, y) = ParkSpot(k);
            s.Teleport(k, x, y);
            s.Speed[k] = 1.5f;
            s.DirX[k] = 0; s.DirY[k] = 1;
            s.Straighten(k, RopeLength(k));
        }
    }

    // ------------------------------------------------------------------ temps

    /// <summary>
    /// Avance la simulation selon le temps réel écoulé et la vitesse de jeu.
    /// Retourne le facteur d'interpolation (0–1) pour le rendu.
    /// </summary>
    public float Advance(double realDeltaSeconds, double budgetMs = double.PositiveInfinity)
    {
        if (Speed <= 0) return 1f;
        _accumulator += realDeltaSeconds * Pace;
        int steps = 0;
        int maxSteps = GamePace.MaxSteps(Pace);
        long start = Stopwatch.GetTimestamp();
        bool late = false;
        while (_accumulator >= TickSeconds && steps < maxSteps)
        {
            // Budget dépassé : le reste passe aux images suivantes, au lieu d'en figer une.
            if (steps > 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds >= budgetMs) { late = true; break; }
            Step();
            _accumulator -= TickSeconds;
            steps++;
        }
        if (late) _accumulator = Math.Min(_accumulator, TickSeconds * maxSteps); // un quart de seconde de retard au plus
        else if (_accumulator > TickSeconds * 4) _accumulator = 0; // machine trop lente : on lâche du retard
        return (float)Math.Min(1, _accumulator / TickSeconds);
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

        Site.CourseDelivered = CourseDelivered();
        UpdateRampFate();
        UpdatePhyles(dt);
        UpdateFlaws();
        UpdateSlope();
        UpdateEdges();
        UpdateGranite();
        UpdateDemands();
        Dispatch();
        float work = Vigorous(dt);
        UpdateHoist(work);
        UpdateSledges(work);
        for (int i = 0; i < w.Count; i++)
        {
            float own = work * PhylePace(PhyleOf(i));
            if (UpdateDescent(i, own)) continue;
            switch (w.Role[i])
            {
                case Role.Digger: UpdateDigger(i, own); break;
                case Role.Quarryman: UpdateQuarryman(i, own); break;
                case Role.Hauler: UpdateHauler(i, own); break;
                case Role.Mason: UpdateMason(i, own); break;
                case Role.RampBuilder: UpdateRampBuilder(i, own); break;
                case Role.Baker: UpdateBaker(i, work); break;
                case Role.Boatman: UpdateBoatman(i, work); break;
                case Role.Envoy: UpdateEnvoy(i, work); break;
                default: UpdateReserve(i, work); break;
            }
        }
        UpdateFlood();
        UpdateBoat(dt);
        UpdateSkills(dt);
        UpdateSupply(dt);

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
            foreach (int c in DigPlan) if (Grid.Cells[c] is Terrain.Gallery or Terrain.Adorned) n++;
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
