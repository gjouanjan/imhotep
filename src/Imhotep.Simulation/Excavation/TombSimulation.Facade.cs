using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>Les trois métiers de la façade, dans l'ordre où ils passent sur un même rang de la falaise.</summary>
public enum FaceWork { Cut = 0, Carve = 1, Paint = 2 }

/// <summary>
/// La façade d'un temple rupestre. La falaise est coupée en colonnes de deux mètres et en rangs d'un mètre, et tout se fait du haut
/// vers le bas : les terrassiers abattent la roche et descendent avec leur terrasse, les tailleurs dégagent les colosses au-dessus d'eux,
/// les peintres suivent. Personne ne travaille sous personne : une colonne ne descend jamais plus d'un rang avant ses voisines.
/// Les éclats tombent au pied, où les porteurs les ramassent. Le temple lui-même ne s'ouvre que lorsque la taille touche le sol de l'axe.
/// Taille du haut vers le bas : méthode observée dans les tombes et les temples rupestres ; colonnes, rangs et sentier : simplification du jeu.
/// </summary>
public sealed partial class TombSimulation
{
    public const float BandWidth = 2f;
    /// <summary>Paniers d'éclats par rang abattu, et paniers au pied d'une colonne qui arrêtent les terrassiers au-dessus.</summary>
    private const int ChipBaskets = 3, ChipLimit = 14;
    /// <summary>Les tâches de façade partagent <see cref="WorkerStore.Task"/> avec les cases de roche : elles se comptent à partir d'ici.</summary>
    internal const int FaceTask = 1_000_000, ChipTask = 2_000_000;
    /// <summary>Sentier taillé au nord de la façade : quatre volées en lacets, d'un bout à l'autre et hauteur de chacune.</summary>
    private const float PathNear = 21.9f, PathFar = 34.3f, Flight = 8.35f, LadderSlowness = 2.5f;

    public TombDefinition.FacadeDef? Front => Config.Tomb.Facade;
    public bool IsTemple => Front != null;
    public int Bands { get; private set; }
    /// <summary>Rangs achevés depuis le haut, par colonne et par métier.</summary>
    internal byte[] FaceRows = Array.Empty<byte>();
    /// <summary>Travail déjà fourni sur le rang en cours, en secondes d'homme.</summary>
    internal float[] FaceDone = Array.Empty<float>();
    internal int[] FaceMen = Array.Empty<int>();
    /// <summary>Paniers d'éclats au pied de chaque colonne, et ceux qu'un porteur vient chercher.</summary>
    internal int[] Chips = Array.Empty<int>(), ChipsClaimed = Array.Empty<int>();
    /// <summary>Ouvriers sur le sentier ou sur la façade : chemin parcouru depuis le pied, hauteur visée, et s'ils redescendent.</summary>
    internal float[] Way = Array.Empty<float>(), WayZ = Array.Empty<float>();
    internal bool[] GoingDown = Array.Empty<bool>();
    /// <summary>La falaise a changé depuis le dernier dessin.</summary>
    public bool FacadeChanged { get; set; } = true;

    private void SetUpFacade()
    {
        if (Front is not { } f) return;
        Bands = f.Width / 2;
        (FaceRows, FaceDone, FaceMen) = (new byte[Bands * 3], new float[Bands * 3], new int[Bands * 3]);
        (Chips, ChipsClaimed) = (new int[Bands], new int[Bands]);
        (Way, WayZ, GoingDown) = (new float[Workers.Count], new float[Workers.Count], new bool[Workers.Count]);
        SetUpStatue();
        SetUpHall();
        SetUpGate();
    }

    /// <summary>Milieu d'une colonne, en mètres depuis l'axe du temple.</summary>
    public float BandX(int band) => IsGate ? G.BandX(band) : IsHall ? HallShape.RowX[band] : (band + 0.5f) * BandWidth - Bands;
    public int RowsDone(int band, FaceWork kind) => FaceRows[band * 3 + (int)kind];
    public int ChipsAt(int band) => Chips[band];
    /// <summary>Part de la façade abattue, sculptée ou peinte.</summary>
    public float FaceShare(FaceWork kind)
    {
        if (Front is not { } f) return 1;
        int done = 0;
        for (int b = 0; b < Bands; b++) done += FaceRows[b * 3 + (int)kind];
        // Les rangs vides d'une statue ne sont pas un ouvrage fait.
        int before = _emptyByKind[(int)kind];
        return (done - before) / (float)(Bands * f.Height - before);
    }
    private readonly int[] _emptyByKind = new int[3];
    public bool FacadeDone => Front == null || FaceRows.All(r => r >= Front.Height) && Chips.All(c => c == 0);
    /// <summary>La taille a touché le sol devant la porte : on peut creuser l'intérieur.</summary>
    public bool TempleOpen => Front is not { } f || IsBuilt || f.Statue is { } s && FaceShare(FaceWork.Cut) >= s.TempleAt || !IsStatue && Enumerable.Range(0, Bands).All(b => Math.Abs(BandX(b)) > Config.Tomb.Rooms[0].Width / 2 + 1 || FaceRows[b * 3] >= f.Height);

    /// <summary>Altitude, en mètres, au-dessus de laquelle ce travail est fait dans une colonne ; au-dessus du sommet tant que rien n'est commencé.</summary>
    public float LineAt(int band, FaceWork kind)
    {
        if (Today && kind == FaceWork.Paint) return 99; // les couleurs sont parties
        int j = band * 3 + (int)kind;
        float rows = FaceRows[j];
        if (rows >= Front!.Height) return 0;
        rows += Math.Clamp(FaceDone[j] / RowSeconds(band, kind), 0, 1);
        return rows < 1 && Yard == null ? 41 - (41 - Front.Height + 1) * rows : Front.Height - rows;
    }

    // Profil de la falaise et des colosses : les mêmes cotes que outils/abou_simbel/volumes.py.
    private static float Cliff(float z) => 11.6f - 0.26f * z;
    /// <summary>Bord de la roche en place à cette hauteur : la falaise, ou le flanc de la butte.</summary>
    private float Edge(float x, float z) => IsStatue ? HillHalf(x, z) : Cliff(z);
    private static float Wall(float z) => -0.062f * z;

    /// <summary>Jusqu'où avance ce qui reste de roche à cette hauteur : le mur, ou le colosse assis devant lui.</summary>
    public float MassFront(float x, float z)
    {
        if (IsStatue) return StatueHalf(x, z) is var half and > 0 ? half : 1.5f;
        bool colossus = Front!.Colossi.Any(c => Math.Abs(x - c) < 4.6f);
        if (z < 3.2f) return colossus ? 11.7f : 2.5f;
        if (!colossus) return 2f;
        return z < 7.5f ? 9.7f : z < 22.5f ? 4.7f : 2f;
    }

    /// <summary>Un homme abat en une seconde de moins ou de plus selon l'épaisseur de roche devant l'ouvrage.</summary>
    private float RowSeconds(int band, FaceWork kind)
    {
        var f = Front!;
        float x = BandX(band), z = Math.Max(0.5f, f.Height - FaceRows[band * 3 + (int)kind] - 0.5f);
        float slow = FaceSlowness(x);
        if (IsGate) return GateRowSeconds(band, kind, slow);
        if (IsHall) return HallRowSeconds(band, kind, slow);
        if (IsStatue)
        {
            float whole = 2 * HillHalf(x, z - 0.4f), kept = 2 * StatueHalf(x, z);
            if (kind == FaceWork.Cut) return f.CutSeconds * BandWidth * Math.Max(1.5f, whole - kept) * slow / Led("creusement");
            if (kept <= 0 || kind == FaceWork.Paint && Looks("nu") && z < 12) return 0.5f;
            // La tête demande bien plus de soin qu'un flanc.
            float care = z > 12.8f && x is > 5 and < 21 ? 2.6f : z > 11 ? 1f : 1.3f;
            return kind == FaceWork.Carve ? f.CarveSeconds * care * slow : f.PaintSeconds * (Looks("habille") && z < 12 ? 0.6f : 1);
        }
        return kind switch
        {
            FaceWork.Cut => f.CutSeconds * BandWidth * Math.Max(2f, Cliff(z) - Wall(z) - (MassFront(x, z) > 2.5f ? MassFront(x, z) * 0.7f : 0)) * slow / Led("creusement"),
            FaceWork.Carve => f.CarveSeconds * (MassFront(x, z) > 2.5f ? 1.3f : 0.7f) * slow,
            _ => f.PaintSeconds,
        };
    }

    private int Places(FaceWork kind) => IsBuilt ? HallPlaces(kind) : kind switch { FaceWork.Cut => 3, FaceWork.Carve => 2, _ => 1 };
    private static Role RoleFor(FaceWork kind) => kind switch { FaceWork.Cut => Role.Digger, FaceWork.Carve => Role.WallDresser, _ => Role.Painter };

    private bool FaceOpen(int band, FaceWork kind)
    {
        int k = (int)kind, rows = FaceRows[band * 3 + k], all = Front!.Height;
        if (rows >= all || Founding || FaceHeld(BandX(band))) return false;
        if (IsGate) return GateOpen(band, kind);
        if (IsHall) return HallOpen(band, kind);
        // On ne taille pas sous des voisins qui frappent encore plus haut.
        int slack = kind == FaceWork.Cut ? 0 : 2;
        for (int d = -1; d <= 1; d += 2)
            if (band + d >= 0 && band + d < Bands && rows > FaceRows[(band + d) * 3 + k] + slack) return false;
        return kind switch
        {
            FaceWork.Cut => Chips[band] < ChipLimit,
            FaceWork.Carve => FaceRows[band * 3] >= Math.Min(all, rows + 3),
            _ => FaceRows[band * 3 + 1] >= Math.Min(all, rows + 2),
        };
    }

    /// <summary>Colonne à prendre : la plus en retard, puis la plus proche. -1 s'il n'y a rien pour ce métier.</summary>
    private int FindFace(int worker, Role role)
    {
        if (Front == null || role is not (Role.Digger or Role.WallDresser or Role.Painter)) return -1;
        var kind = role == Role.Digger ? FaceWork.Cut : role == Role.WallDresser ? FaceWork.Carve : FaceWork.Paint;
        float x = Workers.X[worker] - Plan.FacadeAt.X, best = float.MaxValue;
        int found = -1;
        for (int b = 0; b < Bands; b++)
        {
            int j = b * 3 + (int)kind;
            if (FaceMen[j] >= Places(kind) || !FaceOpen(b, kind)) continue;
            float score = FaceRows[j] * 6 + FaceMen[j] * 9 + Math.Abs(BandX(b) - x);
            if (score < best) (best, found) = (score, j);
        }
        return found;
    }

    private void CountFaceTasks()
    {
        CountHallTasks();
        for (int b = 0; b < Bands; b++)
        {
            for (int k = 0; k < 3; k++)
                if (FaceOpen(b, (FaceWork)k)) _open[(int)RoleFor((FaceWork)k)] += Math.Max(0, Places((FaceWork)k) - FaceMen[b * 3 + k]);
            _open[(int)Role.RubblePorter] += Math.Max(0, Chips[b] - ChipsClaimed[b]);
        }
    }

    // ------------------------------------------------------------------ se déplacer sur la falaise

    private float PathY(float z) => IsStatue ? StairFoot - 0.9f : Cliff(z + 0.5f) - 6.1f;
    /// <summary>Case du parvis au pied du sentier.</summary>
    private int PathFoot => IsStatue ? Grid.Index((int)(Plan.FacadeAt.X + StairX), (int)(Plan.FacadeAt.Y + StairFoot), 0) : Grid.Index((int)(Plan.FacadeAt.X + PathNear), (int)(Plan.FacadeAt.Y + Config.Tomb.Rooms[0].Length + 0.6f), 0);
    public bool OnCliff(int i) => Workers.State[i] is WorkerState.Climbing or WorkerState.OnCliff or WorkerState.CliffWork;

    /// <summary>Où se tient un homme de cette tâche : sur la terrasse pour abattre, sur un échafaudage pour sculpter ou peindre.</summary>
    private (float X, float Y, float Z) Post(int job, int worker)
    {
        if (IsGate) return GatePost(job, worker);
        if (IsHall) return HallPost(job, worker);
        int band = job / 3;
        var kind = (FaceWork)(job % 3);
        float x = BandX(band) + (worker % 3 - 1) * 0.55f, ground = LineAt(band, FaceWork.Cut), z = kind == FaceWork.Cut ? ground : Math.Max(ground, LineAt(band, kind) - 1.3f);
        float from = MassFront(x, z) + 0.8f;
        if (kind != FaceWork.Cut) return (x, from + (worker & 1) * 0.35f, z);
        float deep = Math.Max(0.5f, Edge(x, z) - 0.9f - from);
        return (x, from + deep * (worker % 5) / 4f, z);
    }

    /// <summary>Palier du sentier le plus proche de cette hauteur ; une échelle fait le reste.</summary>
    private static int LandingFor(float z) => Math.Clamp((int)MathF.Round(z / (2 * Flight)), 0, 2);

    /// <summary>Point du chemin à « s » mètres du pied : le sentier, l'échelle, puis la terrasse jusqu'au poste.</summary>
    private (float X, float Y, float Z) RouteAt(float s, float z, out float length)
    {
        Span<(float X, float Y, float Z)> p = stackalloc (float, float, float)[8];
        int n = 0, landing = LandingFor(z);
        if (IsStatue) p[n++] = (StairX, StairFoot, 0);
        else
        {
            p[n++] = (PathNear, Config.Tomb.Rooms[0].Length + 0.6f, 0);
            p[n++] = (PathNear, PathY(0), 0);
        }
        for (int k = 0; k < landing && !IsStatue; k++)
        {
            p[n++] = (PathFar, PathY((2 * k + 1) * Flight), (2 * k + 1) * Flight);
            p[n++] = (PathNear, PathY((2 * k + 2) * Flight), (2 * k + 2) * Flight);
        }
        p[n++] = LadderTop(z);
        length = 0;
        var at = p[n - 1];
        bool found = false;
        for (int k = 1; k < n; k++)
        {
            float dx = p[k].X - p[k - 1].X, dy = p[k].Y - p[k - 1].Y, dz = p[k].Z - p[k - 1].Z;
            float leg = MathF.Sqrt(dx * dx + dy * dy + dz * dz) * (k == n - 1 ? LadderSlowness : 1);
            if (!found && s <= length + leg)
            {
                float t = leg > 0 ? Math.Clamp((s - length) / leg, 0, 1) : 1;
                at = (p[k - 1].X + dx * t, p[k - 1].Y + dy * t, p[k - 1].Z + dz * t);
                found = true;
            }
            length += leg;
        }
        return at;
    }

    /// <summary>L'échelle qui relie le sentier à une terrasse de cette hauteur : ses deux bouts, en mètres depuis le pied du mur.</summary>
    public ((float X, float Y, float Z) Foot, (float X, float Y, float Z) Top) LadderFor(float z)
    {
        if (IsStatue) return ((StairX, StairFoot - 0.6f, 0), LadderTop(z));
        float landing = LandingFor(z) * 2 * Flight;
        return ((PathNear, PathY(landing), landing), LadderTop(z));
    }

    private (float X, float Y, float Z) LadderTop(float z) => IsStatue ? (StairX, Math.Max(StatueHalf(StairX, z) + 1.2f, HillHalf(StairX, z) - 0.8f), z) : (18.4f, Math.Max(MassFront(18.4f, z) + 0.9f, Cliff(z) - 1.4f), z);

    private void PutOnCliff(int i, float x, float y, float z)
    {
        var w = Workers;
        float gx = x + Plan.FacadeAt.X, gy = y + Plan.FacadeAt.Y;
        if (MathF.Abs(gx - w.X[i] - (gy - w.Y[i])) > 0.004f) w.Facing[i] = (sbyte)(gx - w.X[i] - (gy - w.Y[i]) > 0 ? 1 : -1);
        (w.X[i], w.Y[i], w.Z[i]) = (gx, gy, z);
    }

    /// <summary>Se rapproche d'un point en ligne droite ; vrai s'il y est.</summary>
    private bool StepTo(int i, (float X, float Y, float Z) to, float step)
    {
        var w = Workers;
        float dx = to.X + Plan.FacadeAt.X - w.X[i], dy = to.Y + Plan.FacadeAt.Y - w.Y[i], dz = to.Z - w.Z[i];
        float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        if (d <= step) { PutOnCliff(i, to.X, to.Y, to.Z); return true; }
        PutOnCliff(i, w.X[i] - Plan.FacadeAt.X + dx / d * step, w.Y[i] - Plan.FacadeAt.Y + dy / d * step, w.Z[i] + dz / d * step);
        return false;
    }

    private void TakeFace(int i, int job)
    {
        Workers.Task[i] = FaceTask + job;
        FaceMen[job]++;
    }

    private void UpdateOnCliff(int i, float dt)
    {
        if (IsBuilt) { UpdateOnScaffold(i, dt); return; }
        var w = Workers;
        float step = w.Speed[i] * dt;
        switch (w.State[i])
        {
            case WorkerState.ToCliff:
                if (!Follow(i, dt)) break;
                Way[i] = 0;
                GoingDown[i] = false;
                WayZ[i] = Post(w.Task[i] - FaceTask, i).Z;
                w.State[i] = WorkerState.Climbing;
                break;
            case WorkerState.Climbing:
            {
                var at = RouteAt(Way[i], WayZ[i], out float length);
                // Pour redescendre, on rejoint d'abord le haut de l'échelle à pied, le long de la terrasse.
                if (GoingDown[i] && Way[i] >= length && !StepTo(i, at, step)) break;
                Way[i] += GoingDown[i] ? -step : step;
                at = RouteAt(Way[i], WayZ[i], out length);
                PutOnCliff(i, at.X, at.Y, at.Z);
                if (!GoingDown[i] && Way[i] >= length) w.State[i] = WorkerState.OnCliff;
                else if (GoingDown[i] && Way[i] <= 0)
                {
                    w.Teleport(i, PathFoot % Grid.Width + 0.5f, PathFoot / Grid.Width + 0.5f);
                    w.Z[i] = 0;
                    Rest(i, 0.2f);
                }
                break;
            }
            case WorkerState.OnCliff:
                if (w.Task[i] < 0) { if ((w.Timer[i] -= dt) <= 0) NextFace(i); }
                else if (StepTo(i, Post(w.Task[i] - FaceTask, i), step)) { w.State[i] = WorkerState.CliffWork; w.Facing[i] = 1; }
                break;
            case WorkerState.CliffWork:
            {
                int job = w.Task[i] - FaceTask;
                StepTo(i, Post(job, i), step);
                if (OnStrike || HurtUntil[i] > Tick || w.PendingRole[i] != 255 || FaceDone[job] == 0 && !FaceOpen(job / 3, (FaceWork)(job % 3))) { NextFace(i); break; }
                FaceDone[job] += Vigorous(dt);
                FacadeChanged = true;
                if (FaceDone[job] >= RowSeconds(job / 3, (FaceWork)(job % 3))) RowDone(i, job);
                break;
            }
        }
    }

    /// <summary>Un rang est fini : les hommes de la colonne passent au suivant, ou cherchent plus loin.</summary>
    private void RowDone(int i, int job)
    {
        var (band, kind) = (job / 3, (FaceWork)(job % 3));
        FaceDone[job] = 0;
        FaceRows[job]++;
        if (kind == FaceWork.Cut)
        {
            Chips[band] += ChipBaskets;
            if (IsRockTemple && TempleOpen && Stage[Plan.RoomCells[0][0]] == CellStage.Rock) OpenPassage();
            CheckFace();
        }
        if (kind == FaceWork.Paint && Supplies[i] > 0) Supplies[i]--;
        for (int o = 0; o < Workers.Count; o++)
            if (Workers.State[o] == WorkerState.CliffWork && Workers.Task[o] == FaceTask + job) NextFace(o);
    }

    /// <summary>Encore sur la façade : un autre rang à prendre sans redescendre, ou le chemin du retour.</summary>
    private void NextFace(int i)
    {
        if (IsBuilt) { NextOnScaffold(i); return; }
        var w = Workers;
        Release(i);
        bool stop = OnStrike || HurtUntil[i] > Tick || w.PendingRole[i] != 255 || w.Role[i] == Role.Painter && Supplies[i] == 0;
        int job = stop ? -1 : FindFace(i, w.Role[i]);
        if (job >= 0) { TakeFace(i, job); w.State[i] = WorkerState.OnCliff; return; }
        // Une minute d'attente vaut mieux qu'un aller et retour par le sentier, si le travail reprend bientôt.
        if (!stop && w.State[i] != WorkerState.OnCliff && w.Role[i] != Role.Painter && FaceShare(w.Role[i] == Role.Digger ? FaceWork.Cut : FaceWork.Carve) < 0.97f)
        {
            (w.State[i], w.Timer[i]) = (WorkerState.OnCliff, 6f);
            return;
        }
        WayZ[i] = w.Z[i];
        RouteAt(0, WayZ[i], out float length);
        (Way[i], GoingDown[i], w.State[i]) = (length, true, WorkerState.Climbing);
    }

    /// <summary>La terrasse a rejoint le sol dans l'axe : l'allée qui mène à la porte est dégagée d'un coup, sa roche est déjà comptée.</summary>
    private void OpenPassage()
    {
        foreach (int k in Plan.RoomCells[0])
        {
            var c = Plan.Cells[k];
            Grid.Set(c.X, c.Y, 0, Terrain.Gallery);
            SetStage(k, CellStage.Cut);
        }
        Supply?.News.Enqueue(new SupplyNews("La porte du temple", "La taille de la falaise a touché le sol. Les terrassiers peuvent entrer dans la montagne.", false, Icon: "ciseau"));
    }

    private int FindChips()
    {
        int best = -1, most = 0;
        for (int b = 0; b < Bands; b++) if (Chips[b] - ChipsClaimed[b] > most) (best, most) = (b, Chips[b] - ChipsClaimed[b]);
        return best;
    }

    /// <summary>Case du parvis où tombent les éclats d'une colonne.</summary>
    public int ChipCell(int band) => IsGate ? GateHeap(band) : IsHall ? HallHeap(band) : IsStatue ? Grid.Index((int)(Plan.FacadeAt.X + BandX(band)), (int)(Plan.FacadeAt.Y + 21.2f), 0) : Grid.Index((int)(Plan.FacadeAt.X + BandX(band)), (int)(Plan.FacadeAt.Y + Config.Tomb.Rooms[0].Length + 1.2f), 0);

    // ------------------------------------------------------------------ décisions sur la façade

    private IEnumerable<int> FaceIncidents => Enumerable.Range(0, _rocks.Length).Where(i => Incidents[i].OnFacade);
    private bool Touches(int incident, float x) => x >= (Incidents[incident].From ?? float.MinValue) && x <= (Incidents[incident].To ?? float.MaxValue);

    /// <summary>Une question ou une réparation arrête les terrassiers et les tailleurs dans cette partie de la falaise.</summary>
    private bool FaceHeld(float x)
    {
        for (int i = 0; i < _rocks.Length; i++)
            if (Incidents[i].OnFacade && _rocks[i].State != RockState.Ahead && (_rocks[i].State == RockState.Waiting || Tick < _rocks[i].Until) && Touches(i, x)) return true;
        return false;
    }

    private float FaceSlowness(float x)
    {
        float slow = 1;
        for (int i = 0; i < _rocks.Length; i++)
            if (Incidents[i].OnFacade && _rocks[i].Order >= 0 && Touches(i, x)) slow *= SlownessOf(Incidents[i].Orders[_rocks[i].Order]);
        return slow;
    }

    private void CheckFace()
    {
        float all = IsBuilt ? HallShare : FaceShare(FaceWork.Cut);
        foreach (int i in FaceIncidents)
        {
            float cut = Incidents[i].OfStores ? StoreShare : all;
            float from = Incidents[i].Part;
            if (_rocks[i].State != RockState.Ahead && Incidents[i].YieldsAt is { } later) from = later;
            if (_rocks[i].State == RockState.Ahead && (IsObelisk(i) ? ObeliskDue : cut >= from) && RockWaiting < 0)
            {
                (_rocks[i].State, _rocks[i].Until) = (RockState.Waiting, Tick + Ticks(Incidents[i].DelaySeconds));
                Register.Add(new TombEvent(TombEventKind.RockFound, Tick, i, 0));
            }
            else if (_rocks[i].State == RockState.Ordered && _rocks[i].Order is var o and >= 0 && Fate(i, 1) < RiskOf(Incidents[i].Orders[o]) && (IsObelisk(i) ? ObeliskStrained : cut >= from + (Incidents[i].YieldsAt == null ? 1f - from : 0.16f) * (0.35f + 0.5f * Fate(i, 2))))
                FaceFalls(i);
        }
    }

    /// <summary>Un pan de la falaise se détache : le colosse y perd son buste, et le pied de la façade est encombré.</summary>
    private void FaceFalls(int i)
    {
        (_rocks[i].State, _rocks[i].Until) = (RockState.Collapsed, Tick + Ticks(Incidents[i].ClearSeconds * Led("arret")));
        if (IsGate) { GateFalls(i); return; }
        if (IsHall) { HallFalls(i); return; }
        for (int b = 0; b < Bands; b++) if (Touches(i, BandX(b))) Chips[b] += ChipBaskets * 4;
        float x = ((Incidents[i].From ?? 0) + (Incidents[i].To ?? 0)) / 2 + Plan.FacadeAt.X;
        var hurt = Enumerable.Range(0, Workers.Count).Where(w => OnCliff(w) && HurtUntil[w] <= Tick).OrderBy(w => MathF.Abs(Workers.X[w] - x)).Take(2 + (int)(Fate(i, 3) * 5f)).ToList();
        foreach (int w in hurt) HurtUntil[w] = Tick + Ticks(HealingSeconds * Led("guerison"));
        Register.Add(new TombEvent(TombEventKind.RockFell, Tick, i, hurt.Count));
        FacadeChanged = true;
        string men = hurt.Count == 0 ? "Personne n'était dessous." : hurt.Count == 1 ? "Un homme est blessé." : $"{hurt.Count} hommes sont blessés.";
        if (IsStatue) Supply?.News.Enqueue(new SupplyNews("La hanche se détache", $"La roche a glissé le long de la faille et gît au pied du Sphinx. {men} La plaie restera, à moins qu'un jour on ne la rebouche.", true, Icon: "ciseau"));
        else Supply?.News.Enqueue(new SupplyNews("Le colosse se brise", $"Le buste s'est détaché et gît au pied de la façade. {men} On ne recolle pas une montagne : il restera ainsi.", true, Icon: "ciseau"));
    }

    /// <summary>Un colosse a perdu son buste pendant le chantier.</summary>
    public bool ColossusBroken => FaceIncidents.Any(i => _rocks[i].State == RockState.Collapsed);

    // ------------------------------------------------------------------ l'axe et le soleil

    private IEnumerable<(int Incident, TombDefinition.RockOrderDef Order)> Given => Enumerable.Range(0, _rocks.Length).Where(i => _rocks[i].Order >= 0).Select(i => (i, Incidents[i].Orders[_rocks[i].Order]));
    /// <summary>Matins choisis pour le soleil, ou null si le temple ne vise rien.</summary>
    public string? Mornings => Given.Select(g => g.Order.Mornings).FirstOrDefault(m => m != null);
    /// <summary>Écart de l'axe en degrés, vers la droite s'il est positif : la somme de ce que chaque visée a laissé passer.</summary>
    public float AxisDrift => Given.Where(g => g.Order.Drift > 0).Sum(DriftOf);
    /// <summary>Le pire écart en chemin : deux erreurs contraires ne s'annulent pas, la lumière bute sur la porte qui dépasse entre elles.</summary>
    public float AxisGap
    {
        get
        {
            float now = 0, worst = 0;
            foreach (var g in Given.Where(g => g.Order.Drift > 0)) worst = Math.Max(worst, MathF.Abs(now += DriftOf(g)));
            return worst;
        }
    }

    private float DriftOf((int Incident, TombDefinition.RockOrderDef Order) g) => g.Order.Drift * (0.55f + 0.45f * Fate(g.Incident, 4)) * (Fate(g.Incident, 5) < 0.62f ? 1 : -1);
    /// <summary>Statues du sanctuaire que le soleil touche ces matins-là ; Ptah, dieu des profondeurs, reste dans l'ombre même quand tout est juste.</summary>
    public int LitStatues => AxisGap switch { <= 0.28f => 3, <= 0.65f => 2, <= 1.1f => 1, _ => 0 };
}
