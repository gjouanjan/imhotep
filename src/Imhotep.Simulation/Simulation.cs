using System.Diagnostics;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Cœur de la simulation : tick fixe (20 Hz par défaut), totalement indépendant du rendu (§17.1).
/// Le rendu lit l'état et interpole entre deux ticks ; il ne fait jamais avancer la logique.
/// </summary>
public sealed class Simulation
{
    public SimConfig Config { get; }
    public Grid Grid { get; }
    public BlockStore Blocks { get; private set; } = null!;
    public WorkerStore Workers { get; }
    public Rng Rng { get; }
    public long Tick { get; internal set; }

    /// <summary>Vitesse de jeu : 0 = pause, 1, 2, 3 (§19.1).</summary>
    public int Speed { get; set; } = 1;

    public float TickSeconds => 1f / Config.TickRate;

    // Lieux de la carte du prototype.
    public int ShaftX { get; private set; }
    public int ShaftY { get; private set; }
    public int DumpCell { get; private set; }
    public readonly List<int> DigPlan = new();
    public int DigPlanNext;
    public int MonumentTileX0 { get; private set; }
    public int MonumentTileY0 { get; private set; }
    public int MonumentTileSide { get; private set; }

    private FlowField _toQuarry = null!;
    private FlowField _toSite = null!;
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
        BuildMap();
        Workers = new WorkerStore(config.Workers);
        _astar = new AStar(Grid);
        _pathQueued = new bool[config.Workers];
        SpawnWorkers();
    }

    /// <summary>Constructeur utilisé par le chargement d'une sauvegarde.</summary>
    internal Simulation(SimConfig config, Grid grid, BlockStore blocks, WorkerStore workers, Rng rng, long tick, int digPlanNext)
    {
        Config = config;
        Rng = rng;
        Blocks = blocks; // avant BuildMap : le plan des blocs vient de la sauvegarde, pas du générateur
        Grid = new Grid(config.MapWidth, config.MapHeight, 2);
        BuildMap(); // reconstruit les lieux, flux et plans ; la grille est ensuite écrasée par la sauvegarde
        Array.Copy(grid.Cells, Grid.Cells, grid.Cells.Length);
        Grid.LevelVersion[0]++; Grid.LevelVersion[1]++;
        Workers = workers;
        Tick = tick;
        DigPlanNext = digPlanNext;
        _astar = new AStar(Grid);
        _pathQueued = new bool[workers.Count];
        // Les chemins A* ne sont pas sauvegardés : on les recalcule tout de suite.
        for (int i = 0; i < workers.Count; i++)
            if (workers.Kind[i] == WorkerKind.Digger && workers.IsMoving(i)) RequestPath(i);
        ProcessPathRequests(int.MaxValue);
    }

    // ------------------------------------------------------------------ carte

    private void BuildMap()
    {
        int w = Config.MapWidth, h = Config.MapHeight;
        Grid.Fill(0, 0, w - 1, h - 1, Grid.Surface, Terrain.Sand);
        Grid.Fill(0, 0, w - 1, h - 1, Grid.Underground, Terrain.Rock);

        // Le Nil à l'est.
        Grid.Fill(w - 10, 0, w - 1, h - 1, Grid.Surface, Terrain.Water);
        // Carrière à l'ouest.
        Grid.Fill(6, h / 2 - 24, 18, h / 2 + 24, Grid.Surface, Terrain.Quarry);
        // Zone de déblais près du puits.
        Grid.Fill(22, 8, 26, 12, Grid.Surface, Terrain.Dump);
        DumpCell = Grid.Index(24, 10, Grid.Surface);

        // Monument : emprise calculée à partir du nombre de blocs (4 blocs par tuile).
        int sideBlocks = PyramidBuilder.BaseSideFor(Math.Max(1, Config.Blocks));
        MonumentTileSide = sideBlocks / 2;
        MonumentTileX0 = Math.Clamp(w / 2 + 4 - MonumentTileSide / 2, 22, w - 12 - MonumentTileSide);
        MonumentTileY0 = Math.Clamp(h / 2 - MonumentTileSide / 2, 2, h - 2 - MonumentTileSide);
        Grid.Fill(MonumentTileX0, MonumentTileY0, MonumentTileX0 + MonumentTileSide - 1, MonumentTileY0 + MonumentTileSide - 1,
            Grid.Surface, Terrain.Monument);
        if (Blocks is null) Blocks = PyramidBuilder.Build(Config.Blocks, MonumentTileX0 * 2, MonumentTileY0 * 2, Config.PlacedFraction, Rng);

        // Puits vers le souterrain et plan de creusement (couloir puis chambre).
        ShaftX = 30; ShaftY = 20;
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

        // Champs de flux partagés par tous les porteurs.
        var quarryTargets = new List<int>();
        var siteTargets = new List<int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var t = Grid.Get(x, y, Grid.Surface);
                if (t == Terrain.Quarry && x == 18) quarryTargets.Add(y * w + x); // front de carrière
                if (t.IsWalkable() && TouchesMonument(x, y)) siteTargets.Add(y * w + x);
            }
        _toQuarry = new FlowField(Grid, Grid.Surface, quarryTargets, "carrière");
        _toSite = new FlowField(Grid, Grid.Surface, siteTargets, "chantier");
    }

    /// <summary>Lignes de la chambre : 0, +1, -1, +2, -2, +3, -3 autour de l'axe du couloir.</summary>
    private static int RowY(int row) => row == 0 ? 0 : (row % 2 == 1 ? (row + 1) / 2 : -(row / 2));

    private bool TouchesMonument(int x, int y)
    {
        for (int d = 0; d < 4; d++)
        {
            int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
            if (Grid.InBounds(nx, ny) && Grid.Get(nx, ny, Grid.Surface) == Terrain.Monument) return true;
        }
        return false;
    }

    private void SpawnWorkers()
    {
        int diggers = (int)(Workers.Count * Config.DiggerRatio);
        for (int i = 0; i < Workers.Count; i++)
        {
            int x, y;
            do
            {
                x = Rng.Range(20, Config.MapWidth / 2);
                y = Rng.Range(10, Config.MapHeight - 10);
            } while (!Grid.Walkable(x, y, Grid.Surface));
            Workers.X[i] = Workers.PrevX[i] = x + 0.5f;
            Workers.Y[i] = Workers.PrevY[i] = y + 0.5f;
            Workers.Speed[i] = 1.6f + Rng.NextFloat() * 0.6f; // tuiles par seconde
            if (i < diggers)
            {
                Workers.Kind[i] = WorkerKind.Digger;
                StartDigTask(i);
            }
            else
            {
                Workers.Kind[i] = WorkerKind.Porter;
                Workers.State[i] = WorkerState.ToQuarry;
            }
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
        while (_accumulator >= TickSeconds && steps < 8)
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

        for (int i = 0; i < w.Count; i++)
        {
            w.PrevX[i] = w.X[i];
            w.PrevY[i] = w.Y[i];
            w.PrevLevel[i] = w.Level[i];
            if (w.Kind[i] == WorkerKind.Porter) UpdatePorter(i, dt);
            else UpdateDigger(i, dt);
        }

        ProcessPathRequests(PathBudgetPerTick);
        Tick++;
        if (Tick % Config.TickRate == 0) FlushRetries();
        Stats.RecordTick(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
    }

    // ------------------------------------------------------------------ porteurs

    private void UpdatePorter(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.ToQuarry:
                if (FollowFlow(i, _toQuarry, dt)) { w.State[i] = WorkerState.Loading; w.Timer[i] = 1.0f + Rng.NextFloat() * 0.5f; }
                break;
            case WorkerState.Loading:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    int id = Blocks.ReserveNext();
                    if (id < 0) { w.State[i] = WorkerState.Idle; break; }
                    Blocks.MarkCarried(id);
                    w.Carry[i] = id;
                    w.State[i] = WorkerState.ToSite;
                }
                break;
            case WorkerState.ToSite:
                if (FollowFlow(i, _toSite, dt)) { w.State[i] = WorkerState.Placing; w.Timer[i] = 0.8f; }
                break;
            case WorkerState.Placing:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (w.Carry[i] >= 0) Blocks.Place(w.Carry[i]);
                    w.Carry[i] = -1;
                    w.State[i] = WorkerState.ToQuarry;
                }
                break;
            case WorkerState.Idle:
                if (Blocks.NextToAssign < Blocks.Count && Rng.Range(0, 40) == 0) w.State[i] = WorkerState.ToQuarry;
                break;
        }
    }

    /// <summary>Avance d'un pas le long d'un champ de flux. Retourne true à l'arrivée.</summary>
    private bool FollowFlow(int i, FlowField field, float dt)
    {
        var w = Workers;
        if (w.StepTarget[i] < 0)
        {
            int cx = (int)w.X[i], cy = (int)w.Y[i];
            if (!field.Next(cx, cy, out int nx, out int ny))
            {
                if (field.Distance(cx, cy) == 0) return true;
                w.State[i] = WorkerState.Idle; // coincé : attend que la carte change
                return false;
            }
            w.StepTarget[i] = Grid.Index(nx, ny, w.Level[i]);
        }
        MoveTowardStep(i, dt);
        return false;
    }

    /// <summary>Avance vers la case StepTarget ; true quand elle est atteinte.</summary>
    private bool MoveTowardStep(int i, float dt)
    {
        var w = Workers;
        var (tx, ty, tl) = Grid.Coords(w.StepTarget[i]);
        if (tl != w.Level[i])
        {
            // Passage par un lien vertical (puits) : changement de niveau.
            w.Level[i] = (byte)tl;
            w.X[i] = tx + 0.5f; w.Y[i] = ty + 0.5f;
            w.StepTarget[i] = -1;
            return true;
        }
        float gx = tx + 0.5f, gy = ty + 0.5f;
        float dx = gx - w.X[i], dy = gy - w.Y[i];
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float step = w.Speed[i] * dt;
        // Orientation écran : l'axe x de la grille va vers la droite-bas, l'axe y vers la gauche-bas.
        float screenDx = dx - dy;
        if (MathF.Abs(screenDx) > 0.01f) w.Facing[i] = (sbyte)(screenDx > 0 ? 1 : -1);
        if (dist <= step)
        {
            w.X[i] = gx; w.Y[i] = gy;
            w.StepTarget[i] = -1;
            return true;
        }
        w.X[i] += dx / dist * step;
        w.Y[i] += dy / dist * step;
        return false;
    }

    // ------------------------------------------------------------------ creuseurs

    private void StartDigTask(int i)
    {
        var w = Workers;
        if (DigPlanNext >= DigPlan.Count) { w.State[i] = WorkerState.Idle; w.DigTask[i] = -1; return; }
        w.DigTask[i] = DigPlanNext++;
        w.State[i] = WorkerState.ToFace;
        RequestPath(i);
    }

    /// <summary>Case praticable voisine de la case à creuser ; -1 si aucune (il faut attendre).</summary>
    private int StandCellFor(int k)
    {
        var (x, y, l) = Grid.Coords(DigPlan[k]);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx | dy) == 0) continue;
                if (Grid.Walkable(x + dx, y + dy, l)) return Grid.Index(x + dx, y + dy, l);
            }
        return -1;
    }

    private void UpdateDigger(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.ToFace:
            case WorkerState.ToDump:
                if (w.NeedsPath[i]) break; // en attente d'un calcul A*
                if (FollowPath(i, dt))
                {
                    if (w.State[i] == WorkerState.ToDump) { w.State[i] = WorkerState.Dumping; w.Timer[i] = 0.8f; }
                    else if (IsNextTo(i, DigPlan[w.DigTask[i]])) { w.State[i] = WorkerState.Digging; w.Timer[i] = 2.5f; }
                    else { w.State[i] = WorkerState.Idle; w.Timer[i] = 1f; } // front pas encore accessible : attente au puits
                }
                break;
            case WorkerState.Digging:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    var (x, y, l) = Grid.Coords(DigPlan[w.DigTask[i]]);
                    if (Grid.Get(x, y, l) == Terrain.Rock) Grid.Set(x, y, l, Terrain.Gallery);
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.ToDump;
                    RequestPath(i);
                }
                break;
            case WorkerState.Dumping:
                if ((w.Timer[i] -= dt) <= 0) { w.Carry[i] = -1; StartDigTask(i); }
                break;
            case WorkerState.Idle:
                if (w.DigTask[i] >= 0 && (w.Timer[i] -= dt) <= 0) { w.State[i] = WorkerState.ToFace; RequestPath(i); }
                break;
        }
    }

    private bool IsNextTo(int i, int cell)
    {
        var (x, y, l) = Grid.Coords(cell);
        var w = Workers;
        return w.Level[i] == l && Math.Abs((int)w.X[i] - x) <= 1 && Math.Abs((int)w.Y[i] - y) <= 1;
    }

    private bool FollowPath(int i, float dt)
    {
        var w = Workers;
        if (w.StepTarget[i] < 0)
        {
            if (w.PathPos[i] >= w.Path[i].Count) return true;
            w.StepTarget[i] = w.Path[i][w.PathPos[i]++];
        }
        MoveTowardStep(i, dt);
        return w.StepTarget[i] < 0 && w.PathPos[i] >= w.Path[i].Count;
    }

    private void RequestPath(int i)
    {
        Workers.NeedsPath[i] = true;
        if (_pathQueued[i]) return;
        _pathQueued[i] = true;
        _pathRequests.Enqueue(i);
    }

    private void ProcessPathRequests(int budget)
    {
        long t0 = Stopwatch.GetTimestamp();
        int done = 0;
        while (budget-- > 0 && _pathRequests.Count > 0)
        {
            int i = _pathRequests.Dequeue();
            _pathQueued[i] = false;
            var w = Workers;
            // Le personnage peut être entre deux cases : on part de la case visée.
            int start = w.StepTarget[i] >= 0 ? w.StepTarget[i] : Grid.Index((int)w.X[i], (int)w.Y[i], w.Level[i]);
            int goal = w.State[i] == WorkerState.ToDump ? DumpCell : StandCellFor(w.DigTask[i]);
            // Front pas encore accessible : on attend au pied du puits plutôt qu'en surface.
            if (goal < 0) goal = Grid.Index(ShaftX, ShaftY, Grid.Underground);
            if (goal >= 0 && _astar.FindPath(start, goal, w.Path[i]))
            {
                w.PathPos[i] = 0;
                w.NeedsPath[i] = false;
            }
            else
            {
                // Case pas encore creusée (file d'attente au front) : on réessaiera plus tard.
                w.Path[i].Clear();
                RequestPathLater(i);
            }
            Stats.PathExpanded += _astar.LastExpanded;
            done++;
        }
        Stats.RecordPaths(done, Stopwatch.GetElapsedTime(t0).TotalMilliseconds, _pathRequests.Count);
    }

    private readonly List<int> _retry = new();
    private void RequestPathLater(int i) => _retry.Add(i);

    /// <summary>Remet en file les demandes échouées (appelé une fois par seconde de jeu).</summary>
    private void FlushRetries()
    {
        foreach (int i in _retry) RequestPath(i);
        _retry.Clear();
    }

    // ------------------------------------------------------------------ outils

    public int PorterCount => Workers.Count - (int)(Workers.Count * Config.DiggerRatio);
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
