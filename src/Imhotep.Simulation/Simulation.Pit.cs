using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Fonçage du grand puits, avant la première pierre. Les terrassiers se partagent le travail : au fond, les piqueurs
/// abattent la roche sur toute la surface ; au bord, les haleurs remontent les paniers à la corde ; d'autres les portent
/// au tas. On descend et on remonte par l'échelle. Une fois le fond atteint, quelques hommes ouvrent la descenderie.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Paniers sortis pour une case du plan.</summary>
    private const int LoadsPerCell = 8;
    /// <summary>Durée d'un panier à la pioche, en part du temps de creusement d'une case de galerie.</summary>
    private const float LoadShare = 0.46f;
    /// <summary>Paniers pleins qui tiennent au fond : au-delà, les piqueurs attendent la corde.</summary>
    private const int FloorRoom = 12;
    public const int PitRopes = 2, MenPerRope = 3;
    // Poste d'un terrassier du puits, gardé dans Workers.Task : une case du fond (moins de 100), une place à la corde, au repos, ou un panier à porter.
    private const int RopePost = 100, RestPost = 200, LoadPost = 300, MouthPost = 400;

    /// <summary>Paniers de roche abattus depuis le début du puits.</summary>
    public int PitLoads { get; private set; }
    /// <summary>Paniers pleins qui attendent au fond, puis au bord.</summary>
    public int PitFilled { get; private set; }
    public int PitAtRim { get; private set; }
    private int _pitDumped;
    private readonly float[] _rope = new float[PitRopes];
    private readonly bool[] _ropeLoaded = new bool[PitRopes];
    private float _ladder; // délai avant que l'échelon du haut, ou du bas, soit libre

    public bool HasPitGang => PitCells > 0 && Config.Monument.Substructure is { PitFirst: true };
    /// <summary>Le grand puits se creuse en ce moment.</summary>
    public bool PitSinking => HasPitGang && GroundReady(0) && !PitDug;
    private int PitFloorCells => RoomCells[0].Count;
    private int PitLoadsTotal => PitCells * LoadsPerCell;
    /// <summary>Profondeur atteinte par le grand puits, de 0 à 1.</summary>
    public float PitDepth => !HasPitGang ? 1f : PitDug ? 1f : Math.Min(1f, PitLoads / (float)(PitFloorCells * LoadsPerCell));
    /// <summary>Profondeur du grand puits de Djéser, en mètres (Lauer).</summary>
    public const float PitMetersTotal = 28f;
    public float PitMeters => PitDepth * PitMetersTotal;
    /// <summary>Part ouverte de la descenderie, creusée une fois le fond atteint.</summary>
    public float RampOpened => !HasPitGang || PitDug ? 1f : Math.Clamp((PitLoads - PitFloorCells * LoadsPerCell) / (float)((PitCells - PitFloorCells) * LoadsPerCell), 0f, 1f);
    /// <summary>Panier d'une corde : 0 au fond, 1 au bord ; et s'il est plein.</summary>
    public (float Height, bool Loaded) PitBasket(int rope) => (1f - MathF.Abs(1f - 2f * _rope[rope]), _ropeLoaded[rope]);

    /// <summary>Milieu du grand puits, en tuiles.</summary>
    public (float X, float Y) PitCenter { get { var c = Plan.Stages[0][0]; return ((c.X0 + c.X1) / 4f, (c.Y0 + c.Y1) / 4f); } }
    /// <summary>Demi-côté de la bouche du puits (7 m), en tuiles de 10 m.</summary>
    public const float PitHalf = 0.35f;

    // ------------------------------------------------------------------ places

    /// <summary>Où l'on se tient au bord : aux cordes au sud, au repos à l'ouest, près des paniers à l'est, à l'échelle au nord.</summary>
    private (float x, float y) PitPlace(int post)
    {
        var (cx, cy) = PitCenter;
        if (post >= MouthPost) return (cx + 0.2f, cy - PitHalf - 0.05f);
        if (post >= LoadPost) return (cx + PitHalf + 0.14f + post % 3 * 0.07f, cy + 0.1f + post % 4 * 0.07f);
        if (post >= RestPost) return (cx - PitHalf - 0.3f - (post - RestPost) / 6 * 0.2f, cy - 0.35f + (post - RestPost) % 6 * 0.17f);
        int k = post - RopePost;
        return (cx + (k / MenPerRope == 0 ? -0.15f : 0.15f), cy + PitHalf + 0.22f + k % MenPerRope * 0.15f);
    }

    /// <summary>Case du fond au pied de l'échelle.</summary>
    private (float x, float y) LadderFoot()
    {
        var (x, y, _) = Grid.Coords(RoomCells[0][0]);
        return (x + 4.5f, y + 0.6f);
    }

    /// <summary>Prochaine case à piocher : tout le fond d'abord, puis la descenderie, depuis le puits vers la surface. Jamais deux hommes au même endroit.</summary>
    private int PitCellFor(int i)
    {
        var ramp = RoomCells[^1];
        bool opening = PitDepth >= 1f;
        var near = new List<int>();
        if (opening)
        {
            foreach (int c in ramp) if (Grid.Cells[c] != Terrain.Rock) near.Add(c);
            var (fx, fy, _) = Grid.Coords(ramp[^1]);
            near.AddRange(RoomCells[0].OrderBy(c => { var (x, y, _) = Grid.Coords(c); return Math.Abs(x - fx) + Math.Abs(y - fy); }).Take(6));
        }
        else near.AddRange(RoomCells[0]);
        var taken = new HashSet<int>();
        for (int o = 0; o < Workers.Count; o++) if (o != i && Workers.State[o] == WorkerState.Sinking && Workers.Path[o].Count > 0) taken.Add(Workers.Path[o][0]);
        for (int k = 0; k < near.Count; k++)
        {
            int c = near[opening ? k : (PitLoads * 5 + i * 7 + k) % near.Count];
            if (!taken.Contains(c)) return c;
        }
        return near[0];
    }

    // ------------------------------------------------------------------ partage du travail

    private void AssignPit(int i)
    {
        var w = Workers;
        if (w.PendingRole[i] != NoPendingRole) { w.Task[i] = -1; ApplyRole(i, (Role)w.PendingRole[i]); return; }
        int n = 0, floor = 0, carrying = 0;
        Span<bool> rope = stackalloc bool[PitRopes * MenPerRope];
        Span<bool> rest = stackalloc bool[RopePost];
        for (int o = 0; o < w.Count; o++)
        {
            if (w.Role[o] != Role.Digger) continue;
            n++;
            if (o == i || w.State[o] is not (WorkerState.ToPit or WorkerState.OnLadder or WorkerState.Sinking or WorkerState.Hoisting or WorkerState.PitRest)) continue;
            int post = w.Task[o];
            if (post == MouthPost || w.State[o] == WorkerState.Sinking) floor++;
            else if (post >= LoadPost) carrying++;
            else if (post >= RestPost) rest[post - RestPost] = true;
            else if (post >= RopePost) rope[post - RopePost] = true;
        }
        int hands = n >= 12 ? rope.Length : n >= 6 ? 2 : PitFilled > 0 ? 1 : 0;
        int diggers = Math.Clamp((int)(n * 0.45f), 1, PitDepth >= 1f ? 6 : 10);
        // Sur une petite équipe, un seul homme fait tour à tour tous les métiers.
        int place = -1;
        for (int k = 0; k < rope.Length && place < 0; k++) { int p = k % PitRopes * MenPerRope + k / PitRopes; if (!rope[p]) place = p; }
        int pulling = 0;
        foreach (bool r in rope) if (r) pulling++;
        int task;
        if (PitAtRim > carrying) task = LoadPost + i % 12;
        else if (pulling < hands) task = RopePost + place;
        else if (floor < diggers && PitFilled < FloorRoom) task = MouthPost;
        else
        {
            int seat = 0;
            while (seat < rest.Length - 1 && rest[seat]) seat++;
            task = RestPost + seat;
            if (w.State[i] == WorkerState.PitRest) { w.Timer[i] = 2f; return; } // rien de neuf : il garde sa place
        }
        w.Task[i] = task;
        w.State[i] = WorkerState.ToPit;
        var (x, y) = PitPlace(task);
        GoTo(w, i, x, y, Station.None);
    }

    /// <summary>Remonte de l'échelle, ou rentre du tas, une fois le puits fini : le terrassier reprend le plan de creusement.</summary>
    private void LeavePit(int i)
    {
        var w = Workers;
        w.Task[i] = -1;
        w.Path[i].Clear();
        w.PathPos[i] = 0;
        w.Z[i] = 0;
        if (w.PendingRole[i] != NoPendingRole && w.Level[i] == Grid.Surface) { ApplyRole(i, (Role)w.PendingRole[i]); return; }
        if (w.Level[i] == Grid.Underground) { w.ClearRoute(i); StartDigTask(i); return; }
        w.State[i] = WorkerState.Walking; // il rejoint l'entrée de la descenderie
        GoTo(w, i, ShaftX + 0.5f, ShaftY - 0.5f, Station.None);
    }

    /// <summary>Les deux cordes, une fois par pas : le panier plein monte, se vide au bord et redescend.</summary>
    private void UpdateHoist(float dt)
    {
        if (!PitSinking) return;
        _ladder -= dt;
        Span<int> men = stackalloc int[PitRopes];
        for (int i = 0; i < Workers.Count; i++) if (Workers.State[i] == WorkerState.Hoisting) men[(Workers.Task[i] - RopePost) / MenPerRope]++;
        float trip = 2f + 10f * PitDepth;
        for (int r = 0; r < PitRopes; r++)
        {
            if (men[r] == 0) continue;
            if (_rope[r] <= 0)
            {
                if (PitFilled == 0) continue;
                PitFilled--;
                _ropeLoaded[r] = true;
            }
            _rope[r] += dt * Math.Min(1f, men[r] / (float)MenPerRope) / trip;
            if (_ropeLoaded[r] && _rope[r] >= 0.5f) { _ropeLoaded[r] = false; PitAtRim++; }
            if (_rope[r] >= 1f) _rope[r] = 0;
        }
    }

    /// <summary>Un panier de plus : tous les huit, une case du plan est ouverte.</summary>
    private void BreakPitRock()
    {
        PitLoads++;
        PitFilled++;
        if (PitLoads % LoadsPerCell == 0) { OpenPitCells(); Skills?.Observe("case_creusee"); }
        if (PitDug) { DigPlanNext = Math.Max(DigPlanNext, PitCells); PitFilled = PitAtRim = 0; Array.Clear(_rope); Array.Clear(_ropeLoaded); }
    }

    /// <summary>Le fond d'abord ; la descenderie ensuite, qui remonte du puits vers la surface.</summary>
    private void OpenPitCells()
    {
        var ramp = RoomCells[^1];
        int open = Math.Min(PitCells, PitLoads / LoadsPerCell);
        for (int k = 0; k < open; k++) Grid.Cells[k < PitFloorCells ? RoomCells[0][k] : ramp[^(k - PitFloorCells + 1)]] = Terrain.Gallery;
        Grid.LevelVersion[Grid.Underground]++;
    }

    // ------------------------------------------------------------------ un terrassier du puits

    /// <summary>Vrai si cet homme fait partie de l'équipe du puits, et que son pas est fait.</summary>
    private bool UpdatePitGang(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.ToPit:
                if (!PitSinking) { LeavePit(i); return true; }
                if (!Move(w, i, w.Speed[i], dt)) return true;
                if (w.Task[i] == MouthPost)
                {
                    if (_ladder > 0) return true; // chacun son tour sur l'échelle
                    _ladder = 1f;
                    var (fx, fy) = LadderFoot();
                    w.Level[i] = Grid.Underground;
                    w.Teleport(i, fx, fy);
                    w.State[i] = WorkerState.OnLadder;
                    w.Timer[i] = LadderTime;
                    w.Z[i] = PitDepth;
                }
                else if (w.Task[i] >= LoadPost)
                {
                    if (PitAtRim == 0) { AssignPit(i); return true; }
                    PitAtRim--;
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.FromPit;
                    GoTo(w, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
                }
                else if (w.Task[i] >= RestPost) { w.State[i] = WorkerState.PitRest; w.Timer[i] = 2f; }
                else { w.State[i] = WorkerState.Hoisting; w.Timer[i] = 0; }
                return true;

            case WorkerState.OnLadder: // Z : hauteur au-dessus du fond, en part de la profondeur finale
                w.Timer[i] -= dt;
                float left = Math.Clamp(w.Timer[i] / LadderTime, 0f, 1f);
                bool up = w.Task[i] < 0;
                w.Z[i] = PitDepth * (up ? 1f - left : left);
                if (w.Timer[i] > 0) return true;
                w.Z[i] = 0;
                if (!up) { ToPitFloor(i); return true; }
                w.Level[i] = Grid.Surface;
                var (mx, my) = PitPlace(MouthPost);
                w.Teleport(i, mx, my);
                if (PitSinking) AssignPit(i); else LeavePit(i);
                return true;

            case WorkerState.Sinking:
                if (!PitSinking) { LeavePit(i); return true; }
                if (w.StepTarget[i] >= 0) { MoveTowardCell(i, dt); return true; }
                if ((w.Timer[i] -= dt) > 0) return true;
                if (PitFilled >= FloorRoom && CountRole(Role.Digger) >= 6) { w.Timer[i] = 1f; return true; } // le fond est plein : on attend la corde
                BreakPitRock();
                if (!PitSinking) { LeavePit(i); return true; }
                if (w.PendingRole[i] != NoPendingRole || NeedAbove(i)) ClimbOut(i); else ToPitFloor(i);
                return true;

            case WorkerState.Hoisting:
                if (!PitSinking) { LeavePit(i); return true; }
                bool idle = !_ropeLoaded[(w.Task[i] - RopePost) / MenPerRope] && PitFilled == 0;
                if (idle && w.PendingRole[i] != NoPendingRole || idle && CountRole(Role.Digger) < 6) AssignPit(i);
                return true;

            case WorkerState.PitRest:
                if (!PitSinking) { LeavePit(i); return true; }
                if ((w.Timer[i] -= dt) <= 0) AssignPit(i);
                return true;

            case WorkerState.FromPit:
                if (!Move(w, i, w.Speed[i], dt)) return true;
                w.State[i] = WorkerState.EmptyingPit;
                w.Timer[i] = 0.8f;
                return true;

            case WorkerState.EmptyingPit:
                if ((w.Timer[i] -= dt) > 0) return true;
                w.Carry[i] = -1;
                if (++_pitDumped % LoadsPerCell == 0) Site.Rubble++; // les déblais servent aussi à la rampe
                if (PitSinking) AssignPit(i); else LeavePit(i);
                return true;
        }
        return false;
    }

    private float LadderTime => 1f + 8f * PitDepth;

    /// <summary>Un piqueur remonte quand il est de trop, ou, dans une équipe de quelques hommes, pour tirer lui-même la corde.</summary>
    private bool NeedAbove(int i)
    {
        int n = CountRole(Role.Digger), floor = 0;
        for (int o = 0; o < Workers.Count; o++) if (Workers.State[o] == WorkerState.Sinking) floor++;
        return n < 6 ? PitFilled >= 3 : floor > Math.Clamp((int)(n * 0.45f), 1, PitDepth >= 1f ? 6 : 10);
    }

    private void ClimbOut(int i)
    {
        var w = Workers;
        w.Path[i].Clear();
        w.Task[i] = -1;
        w.State[i] = WorkerState.OnLadder;
        w.Timer[i] = LadderTime;
        var (fx, fy) = LadderFoot();
        w.Teleport(i, fx, fy);
    }

    private void ToPitFloor(int i)
    {
        var w = Workers;
        if (!PitSinking) { LeavePit(i); return; }
        w.State[i] = WorkerState.Sinking;
        w.Task[i] = 0;
        w.Path[i].Clear();
        w.PathPos[i] = 0;
        int cell = PitCellFor(i);
        w.Path[i].Add(cell);
        w.StepTarget[i] = cell;
        w.Timer[i] = Config.Monument.Substructure!.DigSeconds * LoadShare / Boost("creusement");
    }

    // ------------------------------------------------------------------ état

    private void WritePit(BinaryWriter w)
    {
        w.Write(PitLoads); w.Write(PitFilled); w.Write(PitAtRim); w.Write(_pitDumped); w.Write(_ladder);
        for (int r = 0; r < PitRopes; r++) { w.Write(_rope[r]); w.Write(_ropeLoaded[r]); }
    }

    private void ReadPit(BinaryReader r)
    {
        PitLoads = r.ReadInt32(); PitFilled = r.ReadInt32(); PitAtRim = r.ReadInt32(); _pitDumped = r.ReadInt32(); _ladder = r.ReadSingle();
        for (int k = 0; k < PitRopes; k++) { _rope[k] = r.ReadSingle(); _ropeLoaded[k] = r.ReadBoolean(); }
    }

    /// <summary>
    /// Partie enregistrée avant l'équipe du puits : la même part de roche est enlevée, mais par le haut, et les terrassiers
    /// se retrouvent au bord au lieu d'attendre au pied de la descenderie.
    /// </summary>
    internal void AdoptPitGang()
    {
        if (!HasPitGang) return;
        if (PitDug) { PitLoads = PitLoadsTotal; return; }
        PitLoads = DigPlan.Take(PitCells).Count(c => Grid.Cells[c] != Terrain.Rock) * LoadsPerCell;
        for (int k = 0; k < PitCells; k++) Grid.Cells[DigPlan[k]] = Terrain.Rock;
        DigPlanNext = 0;
        OpenPitCells();
        _pathRequests.Clear();
        _retry.Clear();
        Array.Clear(_pathQueued);
        for (int i = 0; i < Workers.Count; i++)
        {
            var w = Workers;
            if (w.Role[i] != Role.Digger) continue;
            w.ClearRoute(i);
            w.Path[i].Clear();
            w.PathPos[i] = 0;
            w.NeedsPath[i] = false;
            w.Carry[i] = -1;
            w.Task[i] = -1;
            w.State[i] = WorkerState.Idle;
            w.Timer[i] = 0;
            if (w.Level[i] == Grid.Surface) continue;
            w.Level[i] = w.PrevLevel[i] = Grid.Surface;
            var (x, y) = PitPlace(RestPost + i % 18);
            w.Teleport(i, x, y);
        }
    }
}
