using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>Un rang de tambours, d'architraves ou de dalles : une rangée de la salle, et l'assise d'un mètre où il se pose.</summary>
public readonly record struct HallCourse(int Row, int Level);

/// <summary>
/// La grande salle hypostyle de Karnak. On ne lève pas les pierres : on hausse le sol. Chaque assise posée est enterrée, et la suivante se
/// traîne sur la terre par une rampe qui monte avec elle. Le toit fini, on retire la terre du haut vers le bas pendant que les tailleurs lissent
/// les fûts, puis on sculpte et l'on peint depuis des échafaudages. Remblai et rampes : admis par les fouilleurs, traces de rampes à Karnak ;
/// une seule rampe, la brèche du mur sud, équipes et cadences : simplifications et réglages du jeu. Voir docs/conception/karnak.md.
/// </summary>
public sealed partial class TombSimulation
{
    public TombDefinition.HallDef? Hall => Front?.Hall;
    public bool IsHall => Hall != null;
    /// <summary>Ouvrage bâti de pierres et de terre : une salle à colonnes, ou un pylône.</summary>
    public TombDefinition.WorksDef? Works => Front?.Works;
    public bool IsBuilt => Works != null;

    /// <summary>Tâches de la salle, à la suite de celles de la façade : porter la terre, équarrir une pierre.</summary>
    internal const int EarthTask = 3_000_000, YardTask = 4_000_000;
    /// <summary>Un équarrisseur s'arrête et regarde son travail après ce temps.</summary>
    private const float DressingSpell = 8f;
    private const int BlockPlaces = 14;
    /// <summary>Hausser d'un mètre la seule nef demande bien moins de terre que toute la salle.</summary>
    private const float NaveShare = 0.3f;
    private const float ScaffoldSpeed = 0.45f, TrenchDeep = 0.9f;
    /// <summary>La terre s'arrête sous les dernières dalles : on les pose, on ne les enterre pas.</summary>
    private int FillTop => (IsGate ? G.High : HallShape.NaveTop) - 1;

    private readonly List<HallCourse> _lots = new();
    /// <summary>Tous les rangs de pierres, dans l'ordre où on les pose.</summary>
    public IReadOnlyList<HallCourse> Courses => _lots;
    private int[] _built = Array.Empty<int>();
    private int _builtFor = -1, _earthClaimed;
    private readonly int[] _yardMen = new int[BlockPlaces];
    private float _dressed;
    /// <summary>Paniers de terre portés dans la salle.</summary>
    public int EarthBaskets { get; private set; }

    /// <summary>Le toit est posé : la terre peut redescendre.</summary>
    public bool Raised => IsBuilt && StonesLaid >= _lots.Count;
    /// <summary>Il ne reste plus de terre entre les colonnes.</summary>
    public bool HallEmptied => IsBuilt && Raised && FaceShare(FaceWork.Cut) >= 1 && (!IsGate || _doors == GateDoors.Open);
    /// <summary>Avancement du gros œuvre, de 0 à 1 : la montée jusqu'à 0,5, puis la descente de la terre.</summary>
    public float HallShare => IsGate ? GateShare : IsHall ? 0.5f * StonesLaid / _lots.Count + 0.5f * FaceShare(FaceWork.Cut) : 0;
    private bool Trenched => Plan.RoomCells.Select((_, r) => r).All(r => RoomReached(r, CellStage.Cut) && _roomRubble[r] == 0);
    /// <summary>La première pierre peut partir.</summary>
    public bool Raising => IsBuilt && !Raised && (StonesLaid > 0 || _dispatched > 0 || (IsGate ? RoomReached(0, CellStage.Cut) : Trenched));

    private void SetUpHall()
    {
        if (Hall is not { } def) return;
        for (int level = 0; level < HallShape.NaveTop; level++)
            for (int k = 0; k < HallShape.Rows; k++)
            {
                // Une assise du nord au sud, la suivante au retour.
                int row = level % 2 == 0 ? k : HallShape.Rows - 1 - k;
                if (level < HallShape.TopOf(row)) _lots.Add(new(row, level));
            }
        for (int b = 0; b < Bands; b++)
            for (int k = 0; k < 3; k++) _emptyByKind[k] += FaceRows[b * 3 + k] = (byte)(HallShape.NaveTop - HallShape.TopOf(b));
        EmptyRows = _emptyByKind.Sum();
        for (int k = 0; k < def.Teams; k++) Teams.Add(new Team { Timer = k * 4 });
    }

    /// <summary>Hauteur bâtie d'une rangée, en mètres.</summary>
    public int BuiltOf(int row)
    {
        if (_builtFor != StonesLaid)
        {
            _built = new int[Math.Max(HallShape.Rows, RearRow + 1)];
            for (int k = 0; k < StonesLaid; k++) _built[_lots[k].Row]++;
            _builtFor = StonesLaid;
        }
        return Today && row < Ruined.Count ? Math.Min(_built[row], Ruined[row]) : _built[row];
    }

    // ------------------------------------------------------------------ la terre

    private float BasketsFor(float metres) => IsGate ? GateBaskets(metres) : Works!.BasketsPerMetre * (Math.Min(metres, HallShape.WingTop) + NaveShare * Math.Max(0, metres - HallShape.WingTop));
    /// <summary>Jusqu'où l'on peut enterrer : la terre suit les pierres déjà posées, un peu plus bas qu'elles.</summary>
    private float FillAllowed
    {
        get
        {
            if (StonesLaid >= _lots.Count) return FillTop;
            if (IsGate) return Math.Clamp((StonesLaid - BuiltOf(RearRow)) / (float)GateShape.Rows + 0.8f, 0, FillTop);
            int level = _lots[StonesLaid].Level, first = StonesLaid;
            while (first > 0 && _lots[first - 1].Level == level) first--;
            return Math.Clamp(level + (StonesLaid - first) / (float)(level < HallShape.WingTop ? HallShape.Rows : 2) - 0.4f, 0, FillTop);
        }
    }

    /// <summary>Hauteur de la terre pendant la montée, en mètres.</summary>
    public float FillZ
    {
        get
        {
            if (IsGate) return GateFill;
            float wings = BasketsFor(HallShape.WingTop);
            return EarthBaskets <= wings ? EarthBaskets / (float)Works!.BasketsPerMetre : HallShape.WingTop + (EarthBaskets - wings) / (NaveShare * Works!.BasketsPerMetre);
        }
    }

    private int EarthWanted => !Raising ? 0 : Math.Max(0, (int)MathF.Ceiling(BasketsFor(FillAllowed)) - EarthBaskets - _earthClaimed);

    /// <summary>Hauteur de la terre devant une rangée.</summary>
    public float FillAt(int row) => Math.Min(Math.Min(FillZ, HallShape.TopOf(row)), Raised ? LineAt(row, FaceWork.Cut) : HallShape.NaveTop);

    /// <summary>Hauteur du sol, en mètres, à un point donné depuis la porte de l'ouest : la terre, la rampe, ou la tranchée des fondations.</summary>
    public float HallGround(float x, float y)
    {
        if (IsGate) return GateGround(x, y);
        if (y <= -HallShape.Deep || y >= 0 || x <= -HallShape.HalfWidth || x >= HallShape.RampFoot) return 0;
        if (EarthBaskets == 0)
        {
            // La tranchée de la nef, ouverte puis refermée par les premières assises.
            if (StonesLaid > 0 || MathF.Abs(x) >= 4 || y < HallShape.PorchFrom + 1) return 0;
            int c = Grid.Index((int)(x + Plan.FacadeAt.X), (int)(y + Plan.FacadeAt.Y), 0);
            return Plan.CellAt[c] is var k and >= 0 && Stage[k] != CellStage.Rock ? -TrenchDeep * Math.Clamp(Math.Min(4 - MathF.Abs(x), Math.Min(-y, y - HallShape.PorchFrom - 1)), 0, 1) : 0;
        }
        bool strip = y is > HallShape.RampFar - 1 and < HallShape.RampNear + 1;
        float south = FillAt(HallShape.Rows - 1);
        if (x > HallShape.HalfWidth) return strip ? south * Math.Min(1, (HallShape.RampFoot - x) / (HallShape.RampFoot - HallShape.WallOut)) : 0;
        var aisle = HallShape.AisleX;
        float ground;
        if (x <= aisle[0]) ground = FillAt(0);
        else if (x >= aisle[^1]) ground = south;
        else
        {
            int b = Array.FindIndex(aisle, a => a > x) - 1;
            float t = (x - aisle[b]) / (aisle[b + 1] - aisle[b]);
            ground = FillAt(b) + (FillAt(b + 1) - FillAt(b)) * t;
        }
        // Au-dessus des bas-côtés, la rampe continue sur la terre jusqu'à la nef.
        if (strip && x > aisle[8] && FillAt(8) is var nave && nave > south) ground = Math.Max(ground, south + (nave - south) * (HallShape.HalfWidth - x) / (HallShape.HalfWidth - aisle[8]));
        return ground;
    }

    private bool InHall(int i) => IsGate ? OnGate(i) : IsHall && Workers.X[i] - Plan.FacadeAt.X is > -HallShape.HalfWidth and < HallShape.RampFoot && Workers.Y[i] - Plan.FacadeAt.Y is > -HallShape.Deep and < 0
        && HallGround(Workers.X[i] - Plan.FacadeAt.X, Workers.Y[i] - Plan.FacadeAt.Y) != 0;

    private bool InHallFloor(int cell) => cell / Grid.Width < Plan.FacadeAt.Y && cell % Grid.Width + 0.5f - Plan.FacadeAt.X is > -HallShape.HalfWidth and < HallShape.HalfWidth;

    private int CellAt(float x, float y) => Grid.Index((int)(Plan.FacadeAt.X + x), (int)(Plan.FacadeAt.Y + y), 0);

    /// <summary>Ce qui se fait dans la salle et nulle part ailleurs : monter la terre, équarrir les pierres.</summary>
    private bool TakeHallTask(int i, Role role)
    {
        var w = Workers;
        if (role == Role.RubblePorter && EarthWanted > 0)
        {
            w.Task[i] = EarthTask;
            _earthClaimed++;
            if (!GoTo(i, Plan.DumpCell, WorkerState.ToRubble)) { Release(i); Rest(i, 1f); }
            return true;
        }
        if (role == Role.Plasterer && TakeVault(i)) return true;
        if (role == Role.WallDresser && BlocksWanted && FreeBlock() is var spot and >= 0)
        {
            w.Task[i] = YardTask + spot;
            _yardMen[spot]++;
            var (x, y) = BlockAt(spot);
            if (!GoTo(i, CellAt(x, y + 0.9f), WorkerState.ToWall)) { Release(i); Rest(i, 1f); }
            return true;
        }
        return false;
    }

    private void CountHallTasks()
    {
        if (!IsBuilt) return;
        // Tant que la salle monte, toute main libre peut prendre un panier.
        _open[(int)Role.RubblePorter] += EarthWanted > 0 ? EarthWanted + 40 : 0;
        // Une charge d'avance sur chaque traîneau : au-delà, les tailleurs seraient mieux ailleurs.
        CountVaults();
        if (BlocksWanted) _open[(int)Role.WallDresser] += Math.Max(0, BlockPlaces + 4 - _yardMen.Sum());
    }

    private void CarryEarthUp(int i)
    {
        var w = Workers;
        w.Carry[i] = -2; // la tâche reste prise jusqu'au panier vidé
        for (int k = 0; k < 40; k++)
        {
            int c = Plan.HallFloor[Rng.Range(0, Plan.HallFloor.Count)];
            float x = c % Grid.Width + 0.5f - Plan.FacadeAt.X, y = c / Grid.Width + 0.5f - Plan.FacadeAt.Y;
            if (IsGate ? !GateDump(x, y) : x > HallShape.HalfWidth - 1 || FillAllowed >= HallShape.WingTop && MathF.Abs(x) > 8.5f || MathF.Abs(y - HallShape.CrossLane) < 1.6f) continue;
            if (GoTo(i, c, WorkerState.ToDump)) return;
        }
        w.Carry[i] = -1;
        Release(i);
        Rest(i, 1f);
    }

    /// <summary>Le panier qu'il vide hausse la salle ; faux s'il venait d'ailleurs.</summary>
    private bool EarthLaid(int i)
    {
        if (Workers.Task[i] is not (>= EarthTask and < YardTask)) return false;
        Release(i);
        EarthBaskets++;
        FacadeChanged = true;
        return true;
    }

    // ------------------------------------------------------------------ les pierres

    /// <summary>Charges déjà équarries ; on ne garde que quelques pierres d'avance.</summary>
    public int BlocksReady => IsBuilt ? Math.Max(0, (int)(_dressed / Works!.DressSeconds) - _dispatched) : 0;
    private bool BlocksWanted => Works is { } h && !Founding && _dispatched < Trips && (int)(_dressed / h.DressSeconds) < Math.Min(Trips, _dispatched + 5);
    private int FreeBlock()
    {
        int best = Array.IndexOf(_yardMen, 0);
        return best >= 0 ? best : Array.FindIndex(_yardMen, n => n < 2);
    }

    /// <summary>Les pierres qui attendent, en deux files près du quai.</summary>
    public (float X, float Y) BlockAt(int spot) => (Yard!.Store[0] + 8 + 5f * (spot % (BlockPlaces / 2)), Yard.Store[1] + 5.5f * (spot / (BlockPlaces / 2)));
    public int BlockCount => IsBuilt ? BlockPlaces : 0;

    private void DressBlock(int i, float dt)
    {
        _dressed += Vigorous(dt);
        if ((Workers.Timer[i] -= dt) > 0 && !OnStrike && Workers.PendingRole[i] == 255 && HurtUntil[i] <= Tick) return;
        if (BlocksWanted && !OnStrike && Workers.PendingRole[i] == 255 && HurtUntil[i] <= Tick) { Workers.Timer[i] = DressingSpell; return; }
        Release(i);
        Rest(i, 0.3f);
    }

    /// <summary>Longueur d'une voie jusqu'au pied de la rampe, où toutes se rejoignent.</summary>
    private static readonly (float X, float Y) Gathering = (124.5f, -13);

    /// <summary>Du dépôt au pied de la rampe, puis sur la terre jusqu'à la rangée où se pose la charge.</summary>
    private (float X, float Y)[] HallLane(int trip, int team)
    {
        if (IsGate) return GateLane(trip, team);
        var c = _lots[Math.Clamp(trip * Yard!.StonesPerTrip, 0, _lots.Count - 1)];
        float x = 118.5f - 7.5f * team, to = HallShape.Nave(c.Row) || c.Level >= HallShape.WingTop ? HallShape.AisleX[7] : Math.Min(45f, HallShape.AisleX[c.Row]);
        return new[] { (x, 26f), (x, 6f), Gathering, (124.5f, HallShape.CrossLane), (to, HallShape.CrossLane), (to, trip % 2 == 0 ? -9f : -38f) };
    }

    private float ToGathering(int team)
    {
        var l = HallLane(0, team);
        float Leg(int k) => MathF.Sqrt((l[k].X - l[k - 1].X) * (l[k].X - l[k - 1].X) + (l[k].Y - l[k - 1].Y) * (l[k].Y - l[k - 1].Y));
        return Leg(1) + Leg(2);
    }

    /// <summary>La charge est équarrie, la terre porte assez haut, et aucun traîneau ne sera au même endroit de la rampe.</summary>
    private bool HallTripReady(int team)
    {
        if (!Raising || _dispatched >= Trips || BlocksReady == 0 || HaulHeld || GiantAwaited) return false;
        // Il partira pour une assise un peu plus haute que la terre d'aujourd'hui : le temps du trajet, elle aura monté.
        if (FillZ < LevelOf(_dispatched) - 4) return false;
        float mine = ToGathering(team);
        for (int k = 0; k < Teams.Count; k++)
            if (Teams[k].Phase == HaulPhase.Loaded && MathF.Abs(Teams[k].At - ToGathering(k) + mine) < 21f) return false;
        return true;
    }

    private int LevelOf(int trip) => _lots[Math.Min(_lots.Count - 1, trip * Yard!.StonesPerTrip)].Level;
    /// <summary>La terre porte la charge à la hauteur où elle se pose, à une assise près.</summary>
    private bool CanLay(int trip) => !IsBuilt || (!IsGate || _doors == GateDoors.Raising) && FillZ >= Math.Min(FillTop, LevelOf(trip)) - 1.5f;

    /// <summary>Une question ou une réparation arrête les traîneaux.</summary>
    private bool HaulHeld => FaceHeld(0);

    private void UpdateHall(float dt)
    {
        if (!IsBuilt || IsComplete) return;
        if (Tick % Config.TickRate != 0) return;
        CheckFace();
        if (IsGate) { TurnGateDoors(); StoreGrain(); return; }
        if (_dispatched < Trips) return;
        // Les dernières pierres posées, les haleurs prennent un panier : la terre est longue à sortir.
        for (int k = 0; k < Teams.Count; k++)
        {
            if (Teams[k].Phase != HaulPhase.Waiting || ProcessionActive) continue;
            foreach (int i in MenOf(k))
                if (Workers.State[i] == WorkerState.InTeam) { Workers.Role[i] = Role.RubblePorter; Rest(i, Rng.NextFloat() * 4); }
        }
        if (HallEmptied) CloseBreach();
    }

    private bool _closed;
    /// <summary>La rampe partie, le mur du sud se referme ; il n'y reste que sa porte.</summary>
    private void CloseBreach()
    {
        if (_closed) return;
        var gap = Plan.HallFloor.Where(c => c % Grid.Width + 0.5f - Plan.FacadeAt.X is > HallShape.HalfWidth and < HallShape.WallOut + 0.5f && MathF.Abs(c / Grid.Width + 0.5f - Plan.FacadeAt.Y - HallShape.CrossLane) > 2.3f).ToHashSet();
        for (int i = 0; i < Workers.Count; i++)
        {
            if (gap.Contains(CellOf(i))) return;
            for (int p = Workers.PathPos[i]; p < Workers.Path[i].Count; p++) if (gap.Contains(Workers.Path[i][p])) return;
        }
        foreach (int c in gap) Grid.Cells[c] = Terrain.Rock;
        _closed = true;
    }

    // ------------------------------------------------------------------ vider, lisser, décorer

    private int HallPlaces(FaceWork kind) => kind switch { FaceWork.Cut => 5, FaceWork.Carve => 4, _ => 5 };

    private bool HallOpen(int row, FaceWork kind)
    {
        if (!Raised) return false;
        int all = HallShape.NaveTop, done = FaceRows[row * 3 + (int)kind], wing = all - HallShape.WingTop;
        switch (kind)
        {
            case FaceWork.Cut:
                if (Chips[row] >= ChipLimit) return false;
                // La nef d'abord, tant que la rampe la sert ; puis la terre descend en gradins, du sud vers le nord.
                if (!HallShape.Nave(row) && (FaceRows[7 * 3] < wing || FaceRows[8 * 3] < wing)) return false;
                if (row < HallShape.Rows - 1 && done > FaceRows[(row + 1) * 3]) return false;
                if (row > 0 && done > FaceRows[(row - 1) * 3] + 3) return false;
                return !Looks("ensemble") || done < FaceRows[row * 3 + 2] + 6;
            case FaceWork.Carve:
                return FaceRows[row * 3] >= Math.Min(all, done + 2);
            default:
                // Les fenêtres hautes se peignent tant que la rampe est là ; le reste attend le sol, sauf si l'on décore en descendant.
                return FaceRows[row * 3 + 1] >= Math.Min(all, done + 1) && (done < wing || Looks("ensemble") || HallEmptied);
        }
    }

    private float HallRowSeconds(int row, FaceWork kind, float slow)
    {
        var f = Front!;
        int z = HallShape.NaveTop - FaceRows[row * 3 + (int)kind] - 1, columns = HallShape.ColumnsY(row).Count();
        float size = columns * (HallShape.Nave(row) ? 2f : 1f) / 9f, column = HallShape.Nave(row) ? HallShape.GreatColumn : HallShape.SmallColumn;
        // Le chapiteau demande plus de soin qu'un fût ; les architraves n'ont que leurs cartouches.
        float care = z >= column ? 0.7f : z >= column - 3 ? 1.7f : 1f;
        return kind switch
        {
            FaceWork.Cut => f.CutSeconds * BandWidth * (z >= HallShape.WingTop ? 0.6f : 1f) / Led("creusement"),
            FaceWork.Carve => f.CarveSeconds * size * care * slow,
            _ => f.PaintSeconds * size * care * (Looks("ensemble") ? 1.25f : 1f) * (row > 8 ? slow : 1),
        };
    }

    /// <summary>Dans l'allée, devant la rangée : au sol pour ôter la terre, à hauteur du travail pour tailler ou peindre.</summary>
    private (float X, float Y, float Z) HallPost(int job, int worker)
    {
        int row = job / 3;
        var kind = (FaceWork)(job % 3);
        int spots = (int)(-HallPostEnd(row) - 4) / 3;
        float y = -3.5f - 3f * ((worker * 5 + FaceRows[job] * 2) % spots), x = HallShape.AisleX[row] + ((worker & 1) == 0 ? -0.7f : 0.7f), ground = HallGround(x, y);
        // Le tailleur monte tourné vers le fût : son échafaudage le touche presque.
        if (kind != FaceWork.Cut) x = HallShape.RowX[row] + HallShape.RadiusOf(row) + 0.75f;
        if (kind != FaceWork.Cut) y = HallShape.ColumnsY(row).MinBy(c => MathF.Abs(c - y)) + ((worker & 1) == 0 ? -0.6f : 0.6f);
        ground = HallGround(x, y);
        return (x, y, kind == FaceWork.Cut ? ground : Math.Max(ground, LineAt(row, kind) - 1.3f));
    }

    private static float HallPostEnd(int row) => row is >= 6 and <= 8 ? HallShape.PorchFrom + 1 : -HallShape.Deep + 1;

    /// <summary>Case d'où l'on monte à son poste.</summary>
    private int HallFoot(int i, int job)
    {
        var p = HallPost(job, i);
        int c = CellAt(p.X, p.Y);
        return Grid.Cells[c].IsWalkable() ? c : CellAt(MathF.Max(p.X, HallShape.RowX[job / 3] + HallShape.RadiusOf(job / 3) + 1.1f), p.Y);
    }

    /// <summary>Où les porteurs trouvent la terre ôtée d'une rangée.</summary>
    private int HallHeap(int row) => CellAt(HallShape.AisleX[row], row % 2 == 0 ? -12.2f : -34.3f);

    /// <summary>Tourné vers son ouvrage : les colonnes et le mur de la cour sont à gauche de l'image, la façade du pylône à droite.</summary>
    private sbyte Toward(int job) => (sbyte)(IsGate && !G.Wall(job / 3) ? 1 : -1);

    private void UpdateOnScaffold(int i, float dt)
    {
        if (Workers.Task[i] >= VaultTask) { UpdateMason(i, dt); return; }
        var w = Workers;
        float step = w.Speed[i] * dt;
        switch (w.State[i])
        {
            case WorkerState.ToCliff:
                if (!Follow(i, dt)) break;
                (GoingDown[i], w.State[i], Way[i], WayZ[i]) = (false, WorkerState.Climbing, w.X[i] - Plan.FacadeAt.X, w.Y[i] - Plan.FacadeAt.Y);
                break;
            case WorkerState.Climbing:
            {
                float x = w.X[i] - Plan.FacadeAt.X, y = w.Y[i] - Plan.FacadeAt.Y, ground = HallGround(x, y);
                if (!GoingDown[i])
                {
                    if (w.Task[i] < 0) { GoingDown[i] = true; break; }
                    var post = Post(w.Task[i] - FaceTask, i);
                    // D'abord l'aplomb du poste, à pied, puis l'échelle.
                    if (MathF.Abs(post.X - x) + MathF.Abs(post.Y - y) > 0.05f) { StepTo(i, (post.X, post.Y, ground), step); break; }
                    if (StepTo(i, post, post.Z > w.Z[i] + 0.3f ? step * ScaffoldSpeed : step)) { w.State[i] = WorkerState.CliffWork; w.Facing[i] = Toward(w.Task[i] - FaceTask); }
                }
                else if (w.Z[i] <= ground + 0.02f)
                {
                    w.Z[i] = ground;
                    // Descendu entre deux colonnes, il rejoint à pied l'allée d'où il était parti.
                    if (Grid.Cells[CellOf(i)].IsWalkable() || StepTo(i, (Way[i], WayZ[i], ground), step)) Rest(i, 0.2f);
                }
                else w.Z[i] = Math.Max(ground, w.Z[i] - step * ScaffoldSpeed);
                break;
            }
            case WorkerState.OnCliff:
                if (w.Task[i] < 0) { if ((w.Timer[i] -= dt) <= 0) NextFace(i); }
                else if (StepTo(i, Post(w.Task[i] - FaceTask, i), step * 0.7f)) { w.State[i] = WorkerState.CliffWork; w.Facing[i] = Toward(w.Task[i] - FaceTask); }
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

    /// <summary>Un autre rang devant la même rangée, sinon il redescend.</summary>
    private void NextOnScaffold(int i)
    {
        var w = Workers;
        int here = w.Task[i] >= FaceTask ? (w.Task[i] - FaceTask) / 3 : -1;
        Release(i);
        bool stop = OnStrike || HurtUntil[i] > Tick || w.PendingRole[i] != 255 || w.Role[i] == Role.Painter && Supplies[i] == 0;
        var kind = w.Role[i] == Role.Digger ? FaceWork.Cut : w.Role[i] == Role.WallDresser ? FaceWork.Carve : FaceWork.Paint;
        if (!stop && here >= 0 && FaceOpen(here, kind) && FaceMen[here * 3 + (int)kind] < Places(kind)) { TakeFace(i, here * 3 + (int)kind); w.State[i] = WorkerState.OnCliff; return; }
        (GoingDown[i], w.State[i]) = (true, WorkerState.Climbing);
    }

    // ------------------------------------------------------------------ ce qui cède

    /// <summary>Colonne qui a perdu l'équilibre quand la terre l'a quittée : rangée et rang dans la rangée.</summary>
    public const int WeakRow = 13, WeakColumn = 2;
    private bool Yielded(string what) => FaceIncidents.Any(i => Incidents[i].Yields == what && _rocks[i].State == RockState.Collapsed);
    public bool ColumnFell => IsHall && Yielded("colonne");
    public bool RampSlid => IsBuilt && Yielded("rampe");

    private void HallFalls(int i)
    {
        bool ramp = Incidents[i].Yields == "rampe";
        float x = Plan.FacadeAt.X + (ramp ? 80 : HallShape.RowX[WeakRow]), y = Plan.FacadeAt.Y + (ramp ? HallShape.CrossLane : -15);
        var hurt = Enumerable.Range(0, Workers.Count).Where(w => HurtUntil[w] <= Tick && Workers.State[w] != WorkerState.InTeam).OrderBy(w => MathF.Abs(Workers.X[w] - x) + MathF.Abs(Workers.Y[w] - y)).Take(3 + (int)(Fate(i, 3) * 6f)).ToList();
        foreach (int w in hurt) HurtUntil[w] = Tick + Ticks(HealingSeconds * Led("guerison"));
        Register.Add(new TombEvent(TombEventKind.RockFell, Tick, i, hurt.Count));
        if (!ramp) Chips[WeakRow] += ChipBaskets * 5;
        FacadeChanged = true;
        string men = $"{hurt.Count} hommes sont blessés.";
        Supply?.News.Enqueue(ramp
            ? new SupplyNews("La rampe a glissé", $"Un flanc de terre s'est ouvert sous un traîneau. {men} On la relève en briques avant de haler de nouveau.", true, Icon: "ciseau")
            : new SupplyNews("Une colonne penche", $"La terre ne la tient plus, et ses fondations ont tassé. {men} On la redresse et on la chemise de maçonnerie : la bague se verra.", true, Icon: "ciseau"));
    }

    // ------------------------------------------------------------------ ce qu'on en dit, et ce qu'on en garde

    private string HallRoomStatus(int room) =>
        RoomDone(room) && HallEmptied ? "dallée" :
        HallEmptied ? "sol à daller" :
        !RoomReached(room, CellStage.Cut) ? _roomBelow[room * 6 + 1] == Plan.RoomCells[room].Count ? "sol intact" : "tranchée de fondation" :
        Raised ? "la terre redescend" : StonesLaid > 0 ? "sous la terre du chantier" : "fondations ouvertes";

    private (int, string, string) HallPhase =>
        IsComplete ? (5, "Salle achevée", "La barque d'Amon a traversé la forêt de pierre.") :
        OnStrike ? (!Raised ? 2 : HallEmptied ? 4 : 3, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (5, "Entrée d'Amon", "Les prêtres portent la barque sacrée le long de la nef.") :
        !Raising && !Raised ? (1, "Fondations", "Les terrassiers ouvrent les tranchées de la nef ; dans la cour, on équarrit déjà les premiers tambours.") :
        !Raised ? (2, FillAllowed < HallShape.WingTop ? "Montée des colonnes" : "Montée de la nef", "Une assise de pierre, une hauteur de terre : on ne lève rien, on hausse le sol. La rampe grandit avec la salle.") :
        !HallEmptied ? (3, "On vide la salle", "La terre ressort par où elle est entrée. Les tailleurs lissent les fûts à mesure qu'ils paraissent.") :
        FaceShare(FaceWork.Paint) < 1 ? (4, "Reliefs et couleurs", "Du haut des échafaudages, les sculpteurs et les peintres couvrent les colonnes de dieux, de rois et de papyrus.") :
        (4, "Dallage", "On pose les dalles de la nef, là où passera la barque.");

    private void DiagnoseHall(List<string> into)
    {
        if (!Raising || OnStrike) return;
        if (FillZ < LevelOf(_dispatched) - 4 || Teams.Any(t => t.Phase == HaulPhase.Setting && !CanLay(t.Trip))) into.Add("La terre est trop basse pour l'assise suivante : il faut des porteurs de paniers.");
        else if (_dispatched < Trips && BlocksReady == 0) into.Add("Aucune pierre n'est prête : il faut des tailleurs dans la cour.");
    }

    private void WriteHall(BinaryWriter w)
    {
        if (!IsBuilt) return;
        w.Write(EarthBaskets); w.Write(_earthClaimed); w.Write(_dressed); w.Write(_closed);
        foreach (int n in _yardMen) w.Write(n);
        WriteGate(w);
    }

    private void ReadHall(BinaryReader r)
    {
        if (!IsBuilt) return;
        (EarthBaskets, _earthClaimed, _dressed, bool closed) = (r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadBoolean());
        for (int k = 0; k < _yardMen.Length; k++) _yardMen[k] = r.ReadInt32();
        if (closed) CloseBreach();
        ReadGate(r);
    }
}
