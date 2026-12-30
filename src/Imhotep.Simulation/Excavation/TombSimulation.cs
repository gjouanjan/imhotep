using System.Diagnostics;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>État d'une case de roche. Chaque étape est un travail distinct, visible à l'écran.</summary>
public enum CellStage : byte
{
    Rock = 0,      // roche en place
    Cut = 1,       // creusée, parois brutes
    Dressed = 2,   // parois et plafond dressés
    Plastered = 3, // enduites
    Drafted = 4,   // quadrillage et dessin rouge
    Painted = 5,   // peintes
}

public sealed record TombConfig
{
    public required TombDefinition Tomb { get; init; }
    public uint Seed { get; init; } = 1234;
    /// <summary>Ouvriers de l'équipe ; 0 = selon la taille de la tombe.</summary>
    public int Workers { get; init; }
    public int TickRate { get; init; } = 20;
}

/// <summary>
/// Chantier d'une tombe creusée dans la roche (§6). Même principes que <see cref="Simulation"/> (tick fixe,
/// graine, grille, A*, personnages en tableaux), mais l'unité de travail est la case de roche au lieu du bloc :
/// abattre, évacuer, dresser, enduire, dessiner, peindre. Les métiers avancent en même temps à des endroits
/// différents : on décore l'entrée pendant que le front de taille progresse, comme dans la vallée.
/// </summary>
public sealed partial class TombSimulation
{
    public const int ProcessionCrew = 8;
    /// <summary>Marche d'un ouvrier, en mètres (donc en cases) par seconde : 5 km/h en moyenne, chacun à son pas.</summary>
    internal const float WalkSpread = 0.28f, WalkMin = GamePace.WalkMetersPerSecond - WalkSpread / 2f;
    /// <summary>Le sarcophage avance au pas lent des haleurs, en mètres par seconde.</summary>
    private const float HaulSpeed = 0.7f;
    private const int SuppliesPerTrip = 5;
    /// <summary>Paniers tolérés au pied du front avant que les terrassiers ne s'arrêtent.</summary>
    private const int RubbleLimit = 5;
    public const float DeliveryPeriod = 40f;
    public const float StockMax = 120f;

    public static readonly Role[] Crew = { Role.Digger, Role.RubblePorter, Role.WallDresser, Role.Plasterer, Role.Painter };

    public TombConfig Config { get; }
    public TombPlan Plan { get; }
    public Grid Grid { get; }
    public WorkerStore Workers { get; }
    public Rng Rng { get; }
    public long Tick { get; internal set; }
    /// <summary>Copie du chantier achevé, dans son état d'aujourd'hui (<see cref="Today.Weathering"/>) : on la regarde, on ne la fait pas avancer.</summary>
    public bool Today { get; internal set; }
    /// <summary>Aujourd'hui : hauteur restante de chaque tranche d'un pylône, en mètres.</summary>
    internal IReadOnlyList<int> Ruined { get; set; } = Array.Empty<int>();
    /// <summary>Le chemin de l'entrée au fond de la chambre, en cases ; vide tant que le cortège n'est pas passé.</summary>
    public IReadOnlyList<int> Procession => ProcessionPath;
    public int Speed { get; set; } = 1;
    /// <summary>Paliers communs à tous les chantiers ; ×1 est le temps réel, et ×30 suffit à une tombe (environ deux minutes pour la plus longue).</summary>
    public static readonly int[] SpeedLevels = GamePace.RealTimeLevels[..4];
    /// <summary>Le contremaître réaffecte les ouvriers sans tâche. Désactivé, le joueur décide seul.</summary>
    public bool AutoAssign { get; set; } = true;
    public float TickSeconds => 1f / Config.TickRate;

    // État des cases, indexé comme Plan.Cells.
    public readonly CellStage[] Stage;
    /// <summary>Paniers de déblais posés sur la case.</summary>
    public readonly byte[] Rubble;
    /// <summary>1 = calcaire franc, 3 = rognon de silex.</summary>
    public readonly byte[] Hardness;
    internal readonly int[] ReservedBy;
    internal readonly byte[] RubbleClaimed;
    /// <summary>Distance à l'entrée, en cases : ordre de creusement.</summary>
    public readonly int[] Order;

    // Travail restant par salle.
    private readonly int[] _roomBelow; // [salle * 6 + étape] = cases qui n'ont pas atteint l'étape
    private readonly int[] _roomRubble;

    // Fournitures (§8.1) : l'huile éclaire, le plâtre et les pigments décorent.
    public float Oil { get; internal set; } = 60;
    public float Plaster { get; internal set; } = 30;
    public float Pigments { get; internal set; } = 20;
    public float DeliveryTimer { get; internal set; } = DeliveryPeriod;
    /// <summary>Paniers vidés au tas depuis le début : fait grossir le tas de déblais.</summary>
    public int DumpedBaskets { get; internal set; }

    /// <summary>Fournitures portées par chaque plâtrier ou peintre, en cases de travail.</summary>
    internal readonly byte[] Supplies;

    // Cortège du sarcophage.
    public bool ProcessionActive { get; internal set; }
    public bool IsComplete { get; internal set; }
    internal readonly List<int> ProcessionPath = new();
    public float ProcessionPos { get; internal set; }
    public float PrevProcessionPos { get; private set; }

    public readonly SimStats Stats = new();
    private readonly AStar _astar;
    private readonly HashSet<int> _dirtyRooms = new();
    private readonly int[] _open = new int[10];
    private double _accumulator;

    public TombSimulation(TombConfig config) : this(config, new Rng(config.Seed), 0) => Spawn();

    internal TombSimulation(TombConfig config, Rng rng, long tick)
    {
        Config = config;
        Rng = rng;
        Tick = tick;
        Plan = new TombPlan(config.Tomb);
        Grid = Plan.CreateGrid();
        int n = Plan.Cells.Count;
        Stage = new CellStage[n];
        Rubble = new byte[n];
        Hardness = new byte[n];
        ReservedBy = new int[n];
        RubbleClaimed = new byte[n];
        Order = new int[n];
        Array.Fill(ReservedBy, -1);
        ComputeOrder();
        // Les rognons de silex viennent de la graine seule : identiques après chargement.
        var flint = new Rng(config.Seed ^ 0x5117E1u);
        for (int k = 0; k < n; k++) Hardness[k] = (byte)(flint.Range(0, 100) < 6 ? 3 : 1);
        _roomBelow = new int[config.Tomb.Rooms.Count * 6];
        _roomRubble = new int[config.Tomb.Rooms.Count];
        Workers = new WorkerStore(config.Workers > 0 ? config.Workers : Math.Clamp(24 + n / 8 + (IsTemple ? 70 : 0), 36, 170) + (Yard is { } st ? st.Teams * st.Men : 0));
        Supplies = new byte[Workers.Count];
        _incidentRoom = Incidents.Select(i => config.Tomb.Rooms.FindIndex(r => r.Id == i.Room)).ToArray();
        _rocks = Incidents.Select(_ => new Rock()).ToArray();
        HurtUntil = new long[Workers.Count];
        _sketched = new bool[config.Tomb.Rooms.Count];
        SetUpFacade();
        _astar = new AStar(Grid);
        RebuildRooms();
    }

    private void ComputeOrder()
    {
        Array.Fill(Order, int.MaxValue);
        var queue = new Queue<int>();
        foreach (int c in Plan.Apron) queue.Enqueue(c);
        while (queue.Count > 0)
        {
            int c = queue.Dequeue();
            int d = Plan.CellAt[c] is var k and >= 0 ? Order[k] : 0;
            foreach (int m in Neighbours(c))
                if (Plan.CellAt[m] is var j and >= 0 && Order[j] == int.MaxValue) { Order[j] = d + 1; queue.Enqueue(m); }
        }
    }

    private IEnumerable<int> Neighbours(int cell)
    {
        // La marge du plan garantit que les quatre voisines d'une case utile existent.
        int x = cell % Grid.Width, y = cell / Grid.Width;
        if (x > 0) yield return cell - 1;
        if (x < Grid.Width - 1) yield return cell + 1;
        if (y > 0) yield return cell - Grid.Width;
        if (y < Grid.Height - 1) yield return cell + Grid.Width;
    }

    internal void RebuildRooms()
    {
        Array.Clear(_roomBelow);
        Array.Clear(_roomRubble);
        for (int k = 0; k < Stage.Length; k++)
        {
            int room = Plan.Cells[k].Room;
            for (int s = (int)Stage[k] + 1; s <= 5; s++) _roomBelow[room * 6 + s]++;
            _roomRubble[room] += Rubble[k];
            if (Stage[k] != CellStage.Rock) Grid.Cells[Plan.Cells[k].Cell] = Terrain.Gallery;
            _dirtyRooms.Add(room);
        }
    }

    // ------------------------------------------------------------------ salles

    public CellStage TargetOf(int room)
    {
        var r = Config.Tomb.Rooms[room];
        return !r.Decorated ? CellStage.Dressed : r.SketchOnly || _sketched[room] ? CellStage.Drafted : CellStage.Painted;
    }

    public bool RoomReached(int room, CellStage s) => _roomBelow[room * 6 + (int)s] == 0;
    public bool RoomDone(int room) => RoomReached(room, TargetOf(room)) && _roomRubble[room] == 0;
    public int RoomRubble(int room) => _roomRubble[room];

    /// <summary>Avancement d'une salle, de 0 à 1, toutes étapes confondues.</summary>
    public float RoomProgress(int room)
    {
        int target = (int)TargetOf(room), n = Plan.RoomCells[room].Count, left = 0;
        for (int s = 1; s <= target; s++) left += _roomBelow[room * 6 + s];
        return 1f - left / (float)(n * target);
    }

    public string RoomStatus(int room)
    {
        var cells = Plan.RoomCells[room].Count;
        if (IsGate) return GateRoomStatus(room);
        if (IsHall) return HallRoomStatus(room);
        if (_roomBelow[room * 6 + 1] == cells) return "roche intacte";
        if (!RoomReached(room, CellStage.Cut)) return "en cours de creusement";
        if (_roomRubble[room] > 0) return "déblais à évacuer";
        if (RoomDone(room)) return "achevée";
        if (!RoomReached(room, CellStage.Dressed)) return "parois à dresser";
        if (!RoomReached(room, CellStage.Plastered)) return "enduit en cours";
        return RoomReached(room, CellStage.Drafted) ? "peinture en cours" : "dessin en cours";
    }

    public float Progress
    {
        get
        {
            long total = 0, left = 0;
            for (int r = 0; r < Plan.RoomCells.Length; r++)
            {
                int target = (int)TargetOf(r);
                total += Plan.RoomCells[r].Count * target;
                for (int s = 1; s <= target; s++) left += _roomBelow[r * 6 + s];
            }
            if (Front is { } f) { total += FaceRows.Length * f.Height - EmptyRows; left += FaceRows.Length * f.Height - FaceRows.Sum(r => r); }
            if (Yard != null) { total += StonesInAll * 6L; left += (StonesInAll - StonesLaid) * 6L; }
            if (IsGate) { total += G.MonolithWeight; left += G.MonolithWeight - Enumerable.Range(0, MonolithsSet).Sum(m => G.Monoliths[m].Weight); }
            if (IsDomain) { total += Magazines.Length * 40L; left += (long)(Magazines.Length * 40 * (1 - StoreShare)); }
            return 1f - left / (float)total;
        }
    }

    public int DugCells => Stage.Count(s => s != CellStage.Rock);

    public float GameSeconds => Tick * TickSeconds;

    /// <summary>Dépôts de fondation déjà enfouis : le rite ouvre le chantier, il se déduit donc de l'heure.</summary>
    public int DepositsBuried => Config.Tomb.Deposits is { } d ? Math.Min(d.Count, (int)(GameSeconds / d.Seconds)) : 0;
    /// <summary>Le rite est en cours : on ne creuse pas encore.</summary>
    public bool Founding => Config.Tomb.Deposits is { } d && DepositsBuried < d.Count;

    /// <summary>Phase en cours, comme sur les chantiers de pierre : numéro (à partir de 1), nom et explication.</summary>
    public (int Number, string Name, string Description) Phase =>
        IsGate ? GatePhase : IsHall ? HallPhase : IsStatue ? StatuePhase : IsTemple ? TemplePhase :
        IsComplete ? (PhaseCount, "Tombe achevée", "Le roi repose dans sa chambre funéraire.") :
        OnStrike ? (DugCells < Stage.Length ? 1 : 2, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Dépôts de fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (3, "Cortège funéraire", "Le sarcophage descend vers la chambre funéraire.") :
        DugCells < Stage.Length ? (1, "Creusement de la roche", "Les terrassiers avancent salle après salle ; les porteurs sortent les déblais au panier.") :
        (2, "Finitions et décor", "Les parois sont dressées, enduites, dessinées en rouge puis peintes.");
    public int PhaseCount => IsBuilt ? 5 : IsTemple ? 4 : 3;

    private (int, string, string) TemplePhase =>
        IsComplete ? (4, "Temple achevé", "La barque du dieu repose devant les quatre statues.") :
        OnStrike ? (TempleOpen ? DugCells < Stage.Length ? 2 : 3 : 1, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Dépôts de fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (4, "Entrée du dieu", "Les prêtres tirent la barque sacrée jusqu'au sanctuaire.") :
        !TempleOpen ? (1, "Taille de la falaise", "On descend du sommet vers le sol : les terrassiers abattent la roche, les tailleurs dégagent les colosses, les peintres suivent.") :
        DugCells < Stage.Length ? (2, "Creusement du temple", "Les terrassiers entrent dans la montagne, droit vers le lever du soleil ; dehors, la façade continue.") :
        (3, "Finitions et décor", "Les parois et les piliers sont dressés, sculptés puis peints.");

    public string PhaseLabel =>
        IsGate ? GatePhase.Item2 : IsHall ? HallPhase.Item2 : IsStatue ? StatuePhase.Item2 : IsTemple ? TemplePhase.Item2 :
        IsComplete ? "Tombe achevée" :
        ProcessionActive ? "Le sarcophage descend vers la chambre funéraire" :
        Founding ? "Dépôts de fondation" :
        DugCells < Stage.Length ? "Creusement" : "Finitions et décor";

    /// <summary>Le rendu récupère les salles modifiées depuis le dernier appel.</summary>
    public bool TakeDirtyRooms(List<int> into)
    {
        into.Clear();
        into.AddRange(_dirtyRooms);
        _dirtyRooms.Clear();
        return into.Count > 0;
    }

    private void SetStage(int k, CellStage s)
    {
        int room = Plan.Cells[k].Room;
        for (int q = (int)Stage[k] + 1; q <= (int)s; q++) _roomBelow[room * 6 + q]--;
        Stage[k] = s;
        _dirtyRooms.Add(room);
        // Une paroi appartient aussi à la vue de la salle voisine (portes).
        foreach (int m in Neighbours(Plan.Cells[k].Cell)) if (Plan.CellAt[m] is var j and >= 0) _dirtyRooms.Add(Plan.Cells[j].Room);
    }

    // ------------------------------------------------------------------ équipe

    private void Spawn()
    {
        float[] shares = { 0.24f, 0.44f, 0.14f, 0.08f, 0.10f };
        int i = 0;
        for (int r = 0; r < Crew.Length; r++)
        {
            int all = HaulersFrom, count = r == Crew.Length - 1 ? all - i : (int)(all * shares[r]);
            for (int k = 0; k < count; k++, i++)
            {
                int c = Plan.Apron[Rng.Range(0, Plan.Apron.Count)];
                while (Grid.Cells[c] == Terrain.Rock) c = Plan.Apron[Rng.Range(0, Plan.Apron.Count)]; // une place déjà occupée
                Workers.Teleport(i, c % Grid.Width + 0.5f, c / Grid.Width + 0.5f);
                Workers.Speed[i] = WalkMin + Rng.NextFloat() * WalkSpread;
                Workers.Role[i] = Crew[r];
            }
        }
        SpawnHaulers();
    }

    public int CountRole(Role r) => Workers.Role.Count(x => x == r);

    /// <summary>Déplace un ouvrier d'un métier à l'autre ; il termine d'abord sa tâche. Faux si le métier est vide.</summary>
    public bool Reassign(Role from, Role to)
    {
        if (from == to) return false;
        int best = -1;
        for (int i = 0; i < Workers.Count; i++)
        {
            if (Workers.Role[i] != from || Workers.PendingRole[i] != 255) continue;
            if (best < 0 || (Workers.State[i] == WorkerState.Idle && Workers.State[best] != WorkerState.Idle)) best = i;
        }
        if (best < 0) return false;
        Workers.PendingRole[best] = (byte)to;
        return true;
    }

    // ------------------------------------------------------------------ temps

    public float Advance(double realDelta)
    {
        if (Speed <= 0) return 1f;
        _accumulator += realDelta * Speed;
        int steps = 0, maxSteps = GamePace.MaxSteps(Speed);
        while (_accumulator >= TickSeconds && steps < maxSteps) { Step(); _accumulator -= TickSeconds; steps++; }
        if (_accumulator > TickSeconds * 4) _accumulator = 0;
        return (float)(_accumulator / TickSeconds);
    }

    public void Step()
    {
        long t0 = Stopwatch.GetTimestamp();
        float dt = TickSeconds;
        PrevProcessionPos = ProcessionPos;
        UpdateSupplies(dt);
        UpdateFood(dt);
        UpdateRocks();
        if (Tick % Config.TickRate == 0) CountOpenTasks();
        int below = 0;
        for (int i = 0; i < Workers.Count; i++)
        {
            Workers.SavePrev(i);
            UpdateWorker(i, dt);
            UpdateDepth(i);
            if (IsTemple ? !OnCliff(i) && Plan.CellAt[CellOf(i)] is var k and >= 0 && !Config.Tomb.Rooms[Plan.Cells[k].Room].OpenAir : Workers.Z[i] < -1f) below++;
        }
        UpdateTeams(dt);
        UpdateHall(dt);
        Oil = Math.Max(0, Oil - below * 0.0045f * dt);
        if (AutoAssign && !OnStrike && Tick % (Config.TickRate * 2) == 0) Dispatch();
        if (!ProcessionActive && !IsComplete && Tick % Config.TickRate == 0 && AllDone()) StartProcession();
        if (ProcessionActive) UpdateProcession(dt);
        Tick++;
        Stats.RecordTick(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
    }

    private void UpdateSupplies(float dt)
    {
        if ((DeliveryTimer -= dt) > 0) return;
        DeliveryTimer = DeliveryPeriod;
        Oil = Math.Min(StockMax, Oil + 25);
        float load = IsTemple ? 64 : 40; // un bateau porte plus que des ânes
        Plaster = Math.Min(StockMax, Plaster + load);
        Pigments = Math.Min(StockMax, Pigments + load);
    }

    private bool AllDone()
    {
        for (int r = 0; r < Plan.RoomCells.Length; r++) if (!RoomDone(r)) return false;
        return FacadeDone && StonesDone && MonolithsDone && StoresDone;
    }

    /// <summary>Rendement d'un travail sous terre : lumière des lampes et air qui se raréfie avec la distance (§6.1).</summary>
    public float WorkRate(int k)
    {
        if (Config.Tomb.Rooms[Plan.Cells[k].Room].OpenAir) return 1f;
        float light = Oil > 0 ? 1f : 0.3f;
        float air = 1f - Math.Min(0.4f, Order[k] / 400f);
        return light * air;
    }

    // ------------------------------------------------------------------ tâches

    private bool CanDig(int k)
    {
        if (Stage[k] != CellStage.Rock || ReservedBy[k] >= 0 || RoomHeld(Plan.Cells[k].Room)) return false;
        return StandFor(k) >= 0;
    }

    /// <summary>Case d'où attaquer la roche ; -1 si le front n'est pas atteint ou s'il est encombré de déblais.</summary>
    private int StandFor(int k)
    {
        int best = -1, bestOrder = int.MaxValue;
        foreach (int m in Neighbours(Plan.Cells[k].Cell))
        {
            if (!Grid.Cells[m].IsWalkable()) continue;
            int j = Plan.CellAt[m];
            if (IsGate && j < 0 && m / Grid.Width < Plan.FacadeAt.Y) continue; // on entre par la porte, pas par l'emprise des tours
            if (IsHall && j < 0 && InHallFloor(m) && m % Grid.Width < Plan.FacadeAt.X) continue; // la tranchée coupe encore le nord de la salle du parvis
            int order = j >= 0 ? Order[j] : 0;
            if (j >= 0 && Rubble[j] >= RubbleLimit) continue;
            if (order < bestOrder) { best = m; bestOrder = order; }
        }
        return best;
    }

    private int FindRock()
    {
        if (Founding || !TempleOpen) return -1;
        int best = -1;
        for (int k = 0; k < Stage.Length; k++)
            if ((best < 0 || Order[k] < Order[best]) && CanDig(k)) best = k;
        return best;
    }

    private int FindRubble()
    {
        // D'abord la case la plus encombrée, sinon la plus proche de la sortie.
        int best = -1, score = int.MinValue;
        for (int k = 0; k < Stage.Length; k++)
        {
            int free = Rubble[k] - RubbleClaimed[k];
            if (free <= 0) continue;
            int s = free * 40 - Order[k];
            if (s > score) { score = s; best = k; }
        }
        return best;
    }

    /// <summary>Paroi à travailler pour amener une case à l'étape <paramref name="to"/>, salle par salle.</summary>
    private int FindWall(CellStage to)
    {
        if (IsBuilt && !HallEmptied) return -1; // le dallage vient quand la terre est partie
        int best = -1;
        for (int k = 0; k < Stage.Length; k++)
        {
            if (Stage[k] != to - 1 || ReservedBy[k] >= 0) continue;
            int room = Plan.Cells[k].Room;
            if (to > TargetOf(room) || !RoomReached(room, to - 1) || _roomRubble[room] > 0 || to == CellStage.Painted && RoomHeld(room, true)) continue;
            if (best < 0 || Order[k] < Order[best]) best = k;
        }
        return best;
    }

    private int FindFor(Role r) => r switch
    {
        Role.Digger => FindRock(),
        Role.RubblePorter => FindRubble(),
        Role.WallDresser => FindWall(CellStage.Dressed),
        Role.Plasterer => FindWall(CellStage.Plastered),
        Role.Painter => FindWall(CellStage.Painted) is var p and >= 0 ? p : FindWall(CellStage.Drafted),
        _ => -1,
    };

    private void CountOpenTasks()
    {
        Array.Clear(_open);
        CountFaceTasks();
        bool open = TempleOpen;
        for (int k = 0; k < Stage.Length; k++)
        {
            int room = Plan.Cells[k].Room;
            _open[(int)Role.RubblePorter] += Math.Max(0, Rubble[k] - RubbleClaimed[k]);
            if (ReservedBy[k] >= 0) continue;
            if (Stage[k] == CellStage.Rock) { if (open && CanDig(k)) _open[(int)Role.Digger]++; continue; }
            var next = Stage[k] + 1;
            if (IsBuilt && !HallEmptied || next > TargetOf(room) || !RoomReached(room, Stage[k]) || _roomRubble[room] > 0 || next == CellStage.Painted && RoomHeld(room, true)) continue;
            _open[(int)(next == CellStage.Dressed ? Role.WallDresser : next == CellStage.Plastered ? Role.Plasterer : Role.Painter)]++;
        }
    }

    public int OpenTasks(Role r) => _open[(int)r];
    internal void SetOpenTasks(Role r, int n) => _open[(int)r] = n;

    /// <summary>Le contremaître retire un ouvrier désœuvré du métier le moins demandé pour le métier le plus en retard.</summary>
    private void Dispatch()
    {
        Role from = Role.Reserve, to = Role.Reserve;
        int mostIdle = 1;
        float need = 0.8f;
        foreach (var r in Crew)
        {
            int idle = 0, total = 0;
            for (int i = 0; i < Workers.Count; i++)
            {
                if (Workers.PendingRole[i] != 255 ? Workers.PendingRole[i] == (byte)r : Workers.Role[i] == r) total++;
                if (Workers.Role[i] == r && Workers.PendingRole[i] == 255 && Workers.State[i] is WorkerState.Idle or WorkerState.Walking) idle++;
            }
            // Sans fournitures, plâtriers et peintres n'ont rien à faire : ils prêtent main-forte ailleurs.
            bool starved = r == Role.Plasterer && Plaster < 1 || r == Role.Painter && Pigments < 1;
            int open = starved ? 0 : _open[(int)r];
            if (open == 0 && idle > mostIdle) { mostIdle = idle; from = r; }
            float n = open / (float)Math.Max(1, total);
            if (n > need) { need = n; to = r; }
        }
        if (from != Role.Reserve && to != Role.Reserve)
            for (int k = 0; k < Math.Max(1, mostIdle / 4); k++) Reassign(from, to);
    }

    // ------------------------------------------------------------------ ouvriers

    private int CellOf(int i) => Grid.Index((int)Workers.X[i], (int)Workers.Y[i], 0);

    private bool GoTo(int i, int cell, WorkerState state)
    {
        var w = Workers;
        long t0 = Stopwatch.GetTimestamp();
        bool ok = _astar.FindPath(CellOf(i), cell, w.Path[i]);
        Stats.PathExpanded += _astar.LastExpanded;
        Stats.RecordPaths(1, Stopwatch.GetElapsedTime(t0).TotalMilliseconds, 0);
        w.PathPos[i] = 0;
        if (!ok) { w.Path[i].Clear(); return false; }
        w.State[i] = state;
        return true;
    }

    private void Release(int i)
    {
        int k = Workers.Task[i];
        if (k >= VaultTask) _vaultMen[k - VaultTask]--;
        else if (k >= YardTask) _yardMen[k - YardTask]--;
        else if (k >= EarthTask) _earthClaimed--;
        else if (k >= ChipTask) ChipsClaimed[k - ChipTask]--;
        else if (k >= FaceTask) FaceMen[k - FaceTask]--;
        else if (k >= 0)
        {
            if (ReservedBy[k] == i) ReservedBy[k] = -1;
            else if (Workers.State[i] is WorkerState.ToRubble or WorkerState.LoadingRubble && RubbleClaimed[k] > 0) RubbleClaimed[k]--;
        }
        Workers.Task[i] = -1;
    }

    private void Rest(int i, float seconds)
    {
        Workers.Task[i] = -1;
        Workers.State[i] = WorkerState.Idle;
        Workers.Timer[i] = seconds;
    }

    private void UpdateWorker(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.Idle:
                if ((w.Timer[i] -= dt) <= 0) TakeTask(i);
                break;
            case WorkerState.InTeam:
                break; // placé par le cortège
            case WorkerState.Walking:
                if (Follow(i, dt)) Rest(i, 0.5f + Rng.NextFloat());
                break;

            case WorkerState.ToFace:
                if (Follow(i, dt)) { w.State[i] = WorkerState.Digging; w.Timer[i] = 1.1f * Plan.Cells[w.Task[i]].Height * Hardness[w.Task[i]] * DigSlowness(w.Task[i]) / Led("creusement"); Face(i, w.Task[i]); }
                break;
            case WorkerState.Digging:
                if ((w.Timer[i] -= Vigorous(dt) * WorkRate(w.Task[i])) <= 0) CutCell(i);
                break;

            case WorkerState.ToRubble:
                if (Follow(i, dt)) { w.State[i] = WorkerState.LoadingRubble; w.Timer[i] = 0.7f; }
                break;
            case WorkerState.LoadingRubble:
                if ((w.Timer[i] -= dt) > 0) break;
                {
                    int k = w.Task[i];
                    if (k >= EarthTask) { CarryEarthUp(i); break; }
                    if (k >= ChipTask) { ChipsClaimed[k - ChipTask]--; Chips[k - ChipTask]--; FacadeChanged = true; }
                    else
                    {
                        RubbleClaimed[k]--;
                        Rubble[k]--;
                        _roomRubble[Plan.Cells[k].Room]--;
                        _dirtyRooms.Add(Plan.Cells[k].Room);
                    }
                    w.Task[i] = -1;
                    w.Carry[i] = -2;
                    GoTo(i, Plan.DumpCell, WorkerState.ToDump);
                }
                break;
            case WorkerState.ToDump:
                if (Follow(i, dt)) { w.State[i] = WorkerState.Dumping; w.Timer[i] = 0.5f; }
                break;
            case WorkerState.Dumping:
                if ((w.Timer[i] -= dt) <= 0) { w.Carry[i] = -1; if (!EarthLaid(i)) DumpedBaskets++; Rest(i, 0); }
                break;

            case WorkerState.ToCliff: case WorkerState.Climbing: case WorkerState.OnCliff: case WorkerState.CliffWork:
                UpdateOnCliff(i, dt);
                break;

            case WorkerState.ToStore:
                if (Follow(i, dt)) { w.State[i] = WorkerState.TakingSupplies; w.Timer[i] = 0.8f; }
                break;
            case WorkerState.TakingSupplies:
                if ((w.Timer[i] -= dt) <= 0) TakeSupplies(i);
                break;
            case WorkerState.ToWall:
                if (Follow(i, dt)) { w.State[i] = WorkerState.WallWork; w.Timer[i] = w.Task[i] >= YardTask ? DressingSpell : WallSeconds(w.Task[i]) * PaintSlowness(w.Task[i]); }
                break;
            case WorkerState.WallWork when w.Task[i] >= YardTask:
                DressBlock(i, dt);
                break;
            case WorkerState.WallWork:
                if ((w.Timer[i] -= Vigorous(dt) * WorkRate(w.Task[i])) <= 0) FinishWall(i);
                break;
        }
    }

    private float WallSeconds(int k)
    {
        float unit = Plan.Cells[k].Edge ? 1f : 0.4f; // au milieu d'une salle, seul le plafond est à traiter
        return unit * Stage[k] switch { CellStage.Cut => 2.6f, CellStage.Dressed => 2.2f, CellStage.Plastered => 2.2f, _ => 4f };
    }

    private void TakeTask(int i)
    {
        var w = Workers;
        if (w.PendingRole[i] != 255)
        {
            w.Role[i] = (Role)w.PendingRole[i];
            w.PendingRole[i] = 255;
            Supplies[i] = 0;
        }
        if (ProcessionActive || IsComplete || OnStrike) { LeaveTomb(i); return; }
        if (HurtUntil[i] > Tick) { GoToApron(i); return; }
        var role = w.Role[i];
        if (role == Role.RubblePorter && FindChips() is var chips and >= 0 && (FindRubble() is not (>= 0 and var heap) || Chips[chips] - ChipsClaimed[chips] > Rubble[heap]))
        {
            w.Task[i] = ChipTask + chips;
            ChipsClaimed[chips]++;
            if (!GoTo(i, ChipCell(chips), WorkerState.ToRubble)) { Release(i); Rest(i, 1f); }
            return;
        }
        if (IsBuilt && TakeHallTask(i, role)) return;
        int face = FindFace(i, role), k = face >= 0 ? face : FindFor(role);
        if (k < 0) { LeaveTomb(i); return; }

        if (role is Role.Plasterer or Role.Painter && Supplies[i] == 0)
        {
            if (!GoTo(i, Plan.StoreCell, WorkerState.ToStore)) Rest(i, 1f);
            return;
        }
        if (face >= 0)
        {
            TakeFace(i, face);
            if (!GoTo(i, IsGate ? GateFoot(i, face) : IsHall ? HallFoot(i, face) : PathFoot, WorkerState.ToCliff)) { Release(i); Rest(i, 1f); }
            return;
        }
        w.Task[i] = k;
        bool ok;
        if (role == Role.Digger) { ReservedBy[k] = i; ok = GoTo(i, StandFor(k), WorkerState.ToFace); }
        else if (role == Role.RubblePorter) { RubbleClaimed[k]++; ok = GoTo(i, Plan.Cells[k].Cell, WorkerState.ToRubble); if (!ok) RubbleClaimed[k]--; }
        else { ReservedBy[k] = i; ok = GoTo(i, Plan.Cells[k].Cell, WorkerState.ToWall); }
        if (!ok) { Release(i); Rest(i, 1f); }
    }

    /// <summary>Sans tâche : attendre un peu, et remonter sur le parvis plutôt que d'encombrer les couloirs.</summary>
    private void LeaveTomb(int i)
    {
        Rest(i, 0.8f + Rng.NextFloat());
        // Un terrassier attend son tour près du front : remonter à chaque pause coûterait des minutes dans les longues tombes.
        if (!OnStrike && Workers.Role[i] == Role.Digger && DugCells < Stage.Length) return;
        if (Plan.CellAt[CellOf(i)] >= 0 || InHall(i) || OnStrike && CellOf(i) == Plan.StoreCell) GoTo(i, Plan.Apron[Rng.Range(0, Plan.Apron.Count)], WorkerState.Walking);
    }

    private void CutCell(int i)
    {
        int k = Workers.Task[i];
        var c = Plan.Cells[k];
        Grid.Set(c.X, c.Y, 0, Terrain.Gallery);
        int baskets = Math.Max(1, (int)Math.Round(c.Height / 2.2f, MidpointRounding.AwayFromZero));
        if (IsBuilt) baskets = 0; // la terre des tranchées reste au bord : elle servira la première
        Rubble[k] = (byte)baskets;
        _roomRubble[c.Room] += baskets;
        SetStage(k, CellStage.Cut);
        Release(i);
        Rest(i, 0.2f);
        CheckRock(k);
    }

    private void TakeSupplies(int i)
    {
        bool painter = Workers.Role[i] == Role.Painter;
        float stock = painter ? Pigments : Plaster;
        int take = (int)Math.Min(SuppliesPerTrip, stock);
        if (take == 0 && OnStrike) { Rest(i, 0); return; }
        if (take == 0) { Workers.Timer[i] = 1.5f; return; } // attend la caravane au dépôt
        if (painter) Pigments -= take; else Plaster -= take;
        Supplies[i] = (byte)take;
        Rest(i, 0);
    }

    private void FinishWall(int i)
    {
        int k = Workers.Task[i];
        if (Workers.Role[i] is Role.Plasterer or Role.Painter && Supplies[i] > 0) Supplies[i]--;
        SetStage(k, Stage[k] + 1);
        Release(i);
        Rest(i, 0);
    }

    private void Face(int i, int k)
    {
        float dx = Plan.Cells[k].X + 0.5f - Workers.X[i], dy = Plan.Cells[k].Y + 0.5f - Workers.Y[i];
        Workers.Facing[i] = (sbyte)(dx - dy >= 0 ? 1 : -1);
    }

    private bool Follow(int i, float dt)
    {
        var w = Workers;
        float left = w.Speed[i] * dt;
        while (w.PathPos[i] < w.Path[i].Count)
        {
            int c = w.Path[i][w.PathPos[i]];
            float gx = c % Grid.Width + 0.5f, gy = c / Grid.Width + 0.5f;
            float dx = gx - w.X[i], dy = gy - w.Y[i], dist = MathF.Sqrt(dx * dx + dy * dy);
            if (MathF.Abs(dx - dy) > 0.01f) w.Facing[i] = (sbyte)(dx - dy > 0 ? 1 : -1);
            if (dist > left)
            {
                w.X[i] += dx / dist * left;
                w.Y[i] += dy / dist * left;
                return false;
            }
            w.X[i] = gx; w.Y[i] = gy;
            left -= dist;
            w.PathPos[i]++;
        }
        return true;
    }

    /// <summary>Profondeur du sol en mètres à un point quelconque (0 sur le parvis).</summary>
    public float DepthAt(float x, float y)
    {
        if (IsBuilt) return -HallGround(x - Plan.FacadeAt.X, y - Plan.FacadeAt.Y);
        // Interpolation entre les centres des cases creusables voisines, pour descendre sans à-coups.
        int cx = (int)x, cy = (int)y;
        int k = Plan.CellAt[cy * Grid.Width + cx];
        float here = k >= 0 ? Plan.Cells[k].Depth : 0;
        float fx = x - cx - 0.5f, fy = y - cy - 0.5f;
        float Side(int nx, int ny)
        {
            int c = ny * Grid.Width + nx;
            if (nx < 0 || ny < 0 || nx >= Grid.Width || ny >= Grid.Height || !Grid.Cells[c].IsWalkable()) return here;
            return Plan.CellAt[c] is var j and >= 0 ? Plan.Cells[j].Depth : 0;
        }
        float dx = (Side(cx + Math.Sign(fx), cy) - here) * MathF.Abs(fx);
        float dy = (Side(cx, cy + Math.Sign(fy)) - here) * MathF.Abs(fy);
        return here + dx + dy;
    }

    private void UpdateDepth(int i) { if (!OnCliff(i)) Workers.Z[i] = -DepthAt(Workers.X[i], Workers.Y[i]); }

    // ------------------------------------------------------------------ cortège

    private void StartProcession()
    {
        if (!_astar.FindPath(Plan.StoreCell, Plan.SarcophagusCell, ProcessionPath)) throw new InvalidOperationException("Chambre funéraire inaccessible.");
        ProcessionPath.Insert(0, Plan.StoreCell);
        ProcessionActive = true;
        ProcessionPos = PrevProcessionPos = 0;
        for (int i = 0; i < Math.Min(ProcessionCrew, Workers.Count); i++) { Release(i); Workers.Carry[i] = -1; Workers.State[i] = WorkerState.InTeam; }
    }

    /// <summary>Point du trajet du cortège, en coordonnées de grille.</summary>
    public (float x, float y) ProcessionPoint(float pos)
    {
        pos = Math.Clamp(pos, 0, ProcessionPath.Count - 1);
        int a = (int)pos, b = Math.Min(a + 1, ProcessionPath.Count - 1);
        float f = pos - a;
        float X(int n) => ProcessionPath[n] % Grid.Width + 0.5f;
        float Y(int n) => ProcessionPath[n] / Grid.Width + 0.5f;
        return (X(a) + (X(b) - X(a)) * f, Y(a) + (Y(b) - Y(a)) * f);
    }

    private void UpdateProcession(float dt)
    {
        ProcessionPos = Math.Min(ProcessionPath.Count - 1, ProcessionPos + HaulSpeed * dt);
        bool arrived = ProcessionPos >= ProcessionPath.Count - 1;
        for (int i = 0; i < Math.Min(ProcessionCrew, Workers.Count); i++)
        {
            if (Workers.State[i] != WorkerState.InTeam) continue;
            // Moitié de l'équipe tire devant, l'autre retient derrière.
            // Le sarcophage mesure environ 2,70 m : le premier homme de chaque file se tient à son extrémité.
            float offset = i % 2 == 0 ? 2.0f + i * 0.45f : -1.5f - i * 0.45f;
            var (x, y) = ProcessionPoint(ProcessionPos + offset);
            float dx = x - Workers.X[i], dy = y - Workers.Y[i];
            if (MathF.Abs(dx - dy) > 0.005f) Workers.Facing[i] = (sbyte)(dx - dy > 0 ? 1 : -1);
            Workers.X[i] = x; Workers.Y[i] = y;
            if (arrived) Rest(i, 2f + i * 0.4f);
        }
        if (!arrived) return;
        ProcessionActive = false;
        IsComplete = true;
        _dirtyRooms.Add(Plan.BurialRoom);
        for (int i = HaulersFrom; i < Workers.Count; i++) Rest(i, 1f); // les cordes sont posées
    }

    // ------------------------------------------------------------------ explications

    /// <summary>Pourquoi ça ralentit (§8.5) : causes en clair, la plus grave d'abord.</summary>
    public List<string> Blockers()
    {
        var list = new List<string>();
        if (IsComplete || ProcessionActive) return list;
        DiagnoseFood(list);
        DiagnoseRocks(list);
        DiagnoseHall(list);
        if (IsBuilt) { }
        else if (Oil <= 0) list.Add("Plus d'huile : sans lampes, le travail tourne au tiers de son rythme.");
        else if (Oil < 12) list.Add("L'huile des lampes baisse : moins d'hommes sous terre en consommeraient moins.");
        int clogged = 0;
        for (int k = 0; k < Rubble.Length; k++) if (Rubble[k] >= 2) clogged++;
        if (IsTemple && Enumerable.Range(0, Bands).Count(b => Chips[b] >= ChipLimit) is var buried and > 0) list.Add($"Les éclats s'entassent {(IsHall ? "entre" : "au pied de")} {(IsHall ? "les colonnes" : IsGate ? "la rampe" : IsStatue ? "la butte" : "la façade")} : on ne taille plus au-dessus de {buried} colonne{(buried > 1 ? "s" : "")}.");
        if (_open[(int)Role.RubblePorter] > CountRole(Role.RubblePorter) || clogged > 12) list.Add("Les déblais s'accumulent : il manque des porteurs.");
        if (TempleOpen && DugCells < Stage.Length && _open[(int)Role.Digger] == 0 && CountRole(Role.Digger) > 4) list.Add("Front de taille étroit : tous les terrassiers ne peuvent pas creuser à la fois.");
        foreach (var r in Crew) if (CountRole(r) == 0 && _open[(int)r] > 0) list.Add($"Personne au poste « {WorkerStore.RoleLabel(r)} », alors que {_open[(int)r]} tâches attendent.");
        if (Plaster < 1 && _open[(int)Role.Plasterer] > 0) list.Add("Plus de plâtre au dépôt : la caravane est attendue.");
        if (Pigments < 1 && _open[(int)Role.Painter] > 0) list.Add("Plus de pigments au dépôt : la caravane est attendue.");
        for (int i = 0; i < Workers.Count; i++)
            if (Workers.State[i] == WorkerState.Digging && Hardness[Workers.Task[i]] > 1) { list.Add("Rognon de silex au front : cette roche se creuse trois fois moins vite."); break; }
        return list;
    }
}
