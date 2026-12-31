using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Construction pierre par pierre (§5, §8.5) :
/// carriers → bloc taillé au front de carrière ; bateau de Tourah → bloc de parement au quai ;
/// traîneau + haleurs → entrepôt ; traîneau + haleurs → rampe → assise en cours ;
/// maçons → positionnement, ajustement, pose, finition ; remblayeurs → élévation puis démontage de la rampe.
/// </summary>
public sealed partial class Simulation
{
    public const byte NoPendingRole = 255;

    // Durées (secondes de jeu).
    private const float LoadTime = 1.5f;
    private const float UnloadTime = 1.5f;
    private const float HandTime = 0.2f;     // passer la main aux maçons
    private const float PushSpeed = 1.1f;    // bloc poussé au levier, tuiles par seconde
    private const float PushGap = 0.5f;      // du milieu du bloc à celui qui le pousse
    private const float DressTime = 2.0f;
    private const float FinishTime = 2.5f;
    private const float FillTime = 1.2f;
    private const float DigFillTime = 25f;   // remplir un panier à la pioche, tas vide
    private const int Digging = -3;          // « Carry » d'un remblayeur qui pioche
    private const float TipTime = 1.0f;
    private const float ExcavateTime = 1.3f;
    private const float BoatSpeed = 4f;
    private const float BoatUnloadTime = 1.0f;
    private const float SledgeBaseSpeed = 1.8f;
    private const float HaulerPace = 2.4f;

    /// <summary>Blocs hors du monument (en taille, en attente, en transport, en pose), triés par ordre de pose.</summary>
    public readonly SortedSet<int> LooseBlocks = new();
    private int _nextQuarryBlock, _nextBoatBlock;
    private bool _dismantleStarted;
    private readonly Queue<long> _recentPlacements = new();

    /// <summary>Raisons pour lesquelles le chantier ralentit ou bloque (§8.5), rafraîchies chaque seconde.</summary>
    public readonly List<string> Diagnostics = new();

    public bool IsComplete => Told ? Topped && _now.Casing >= 1 : Site.AllPlaced && !Polishing && !Site.RampHasFill() && LooseBlocks.Count == 0 && !AnyFinishingPending() && !TemplePending;

    private int LookAhead => Math.Min(36, Site.YardSlots.Count * 3 / 5);

    private bool IsBoatMaterial(int b) => Plan.Material(Blocks.Material[b]).Origin == "bateau";

    // ------------------------------------------------------------------ répartition des tâches

    private readonly List<int>[] _idle = Enum.GetValues<Role>().Select(_ => new List<int>()).ToArray();

    private void Dispatch()
    {
        var w = Workers;
        foreach (var l in _idle) l.Clear();
        for (int i = 0; i < w.Count; i++)
            if (w.State[i] == WorkerState.Idle && w.PendingRole[i] == NoPendingRole && w.Task[i] < 0 && w.Level[i] == Grid.Surface)
                if (w.Role[i] == Role.Hauler || !OnBreak(i)) _idle[(int)w.Role[i]].Add(i);

        // Rampe du projet précédent entièrement démontée : celle du projet suivant peut commencer.
        if (Site.RampRemoval && !Site.AllPlaced && !Site.RampHasFill() && !AnyoneStillUp())
        {
            Site.SetRampStage(Site.CurrentStage);
            _dismantleStarted = false;
        }

        DispatchQuarry();
        DispatchTeams();
        DispatchSledgeJobs();
        DispatchMasons();
    }

    /// <summary>Le bloc peut-il être produit maintenant ? (on ne fait pas d'avance au-delà de l'assise suivante)</summary>
    private bool ProductionAllowed(int b, ref int future)
    {
        if (Blocks.Course[b] <= Site.CurrentCourse) return true;
        return future < LookAhead;
    }

    private int CountFutureProduced()
    {
        int n = 0;
        foreach (int b in LooseBlocks) if (Blocks.Course[b] > Site.CurrentCourse) n++;
        foreach (int b in Site.BoatCargo) if (Blocks.Course[b] > Site.CurrentCourse) n++;
        return n;
    }

    /// <summary>Prochain bloc à produire pour une origine (carrière ou bateau), dans l'ordre de pose ; -1 si aucun.</summary>
    private int NextProducible(bool boat, ref int cursor, ref int future)
    {
        for (int j = cursor; j < Blocks.Count; j++)
        {
            if (IsBoatMaterial(j) != boat) continue;
            if (Blocks.State[j] != BlockState.Planned || Blocks.Holder[j] != -1)
            {
                if (j == cursor) cursor++;
                continue;
            }
            cursor = j;
            if (GraniteHeld(j)) return -1;
            return ProductionAllowed(j, ref future) ? j : -1;
        }
        cursor = Blocks.Count;
        return -1;
    }

    private int TakeNearest(List<int> pool, float x, float y)
    {
        int best = -1, bestK = -1;
        float bestD = float.MaxValue;
        for (int k = 0; k < pool.Count; k++)
        {
            int i = pool[k];
            float dx = Workers.X[i] - x, dy = Workers.Y[i] - y;
            float d = dx * dx + dy * dy;
            if (d < bestD) { bestD = d; best = i; bestK = k; }
        }
        if (bestK >= 0) pool.RemoveAt(bestK);
        return best;
    }

    private void DispatchQuarry()
    {
        var pool = _idle[(int)Role.Quarryman];
        if (pool.Count == 0) return;
        int future = CountFutureProduced();
        for (int slot = 0; slot < Site.QuarrySlots.Count && pool.Count > 0; slot++)
        {
            if (Site.QuarrySlotBlock[slot] >= 0) continue;
            int b = NextProducible(false, ref _nextQuarryBlock, ref future);
            if (b < 0) return;
            var s = Site.QuarrySlots[slot];
            int i = TakeNearest(pool, s.WorkerX, s.WorkerY);
            Site.QuarrySlotBlock[slot] = b;
            Blocks.State[b] = BlockState.Quarrying;
            Blocks.Where[b] = BlockSite.Quarry;
            Blocks.Slot[b] = (short)slot;
            Blocks.Holder[b] = i;
            Blocks.Progress[b] = 0;
            LooseBlocks.Add(b);
            if (Blocks.Course[b] > Site.CurrentCourse) future++;
            _nextQuarryBlock = b + 1;
            Workers.Task[i] = b;
            Workers.State[i] = WorkerState.ToQuarryFace;
            GoTo(Workers, i, s.WorkerX, s.WorkerY, Station.Quarry);
        }
    }

    private void DispatchTeams()
    {
        var pool = _idle[(int)Role.Hauler];
        var sl = Sledges;
        // Partie commencée avec plus d'attelages : les équipes en trop se dispersent une fois libres.
        for (int s = MaxTeams; s < sl.Count; s++)
            for (int k = 0; k < sl.CrewSize && sl.State[s] == SledgeState.Idle; k++)
            {
                int i = sl.CrewOf(s, k);
                if (i < 0 || Workers.State[i] != WorkerState.InTeam) continue;
                sl.SetCrew(s, k, -1);
                BecomeIdle(i);
            }
        for (int s = 0; s < sl.Count && s < MaxTeams; s++)
        {
            if (sl.State[s] != SledgeState.Idle) continue;
            if (Site.AllPlaced && !Site.InElevatedZone(sl.X[s], sl.Y[s])) continue; // plus de transport à prévoir
            if (sl.State[s] == SledgeState.Idle && sl.Job[s] == SledgeJob.None) ResizeTeam(s);
            if (sl.CrewCount(s) is > 0 and var c && c < sl.Size[s] && Aloft(s)) continue; // elle redescend d'abord
            for (int k = 0; k < sl.Size[s] && pool.Count > 0; k++)
            {
                if (sl.CrewOf(s, k) >= 0) continue;
                int i = TakeNearest(pool, sl.X[s], sl.Y[s]);
                sl.SetCrew(s, k, i);
                Workers.Task[i] = s;
                Workers.State[i] = WorkerState.ToSledge;
                var (fx, fy) = CrewSpot(s, k);
                GoTo(Workers, i, fx, fy, StationNear(sl.X[s], sl.Y[s]));
            }
        }
        if (pool.Count == 0) MergeTeams();
    }

    /// <summary>
    /// Les haleurs manquent : deux attelages à moitié pleins s'attendraient sans fin. Le dernier se disperse, et ses hommes
    /// complètent les autres.
    /// </summary>
    private void MergeTeams()
    {
        var sl = Sledges;
        int first = -1, last = -1;
        for (int s = 0; s < sl.Count && s < MaxTeams; s++)
        {
            if (sl.State[s] != SledgeState.Idle || sl.Job[s] != SledgeJob.None || sl.CrewCount(s) >= sl.Size[s] || Aloft(s)) continue;
            if (first < 0) first = s;
            else if (sl.CrewCount(s) > 0 && CrewPresent(s)) last = s;
        }
        if (last < 0) return;
        for (int k = 0; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(last, k);
            if (i < 0) continue;
            sl.SetCrew(last, k, -1);
            BecomeIdle(i);
        }
    }

    /// <summary>Attelages en service : au-delà, les pistes seraient encombrées. Les haleurs en trop se reposent et prennent la relève.</summary>
    public const int MaxTeams = 24;

    private bool TeamReady(int s)
    {
        for (int k = 0; k < Sledges.Size[s]; k++)
        {
            int i = Sledges.CrewOf(s, k);
            if (i < 0 || Workers.State[i] != WorkerState.InTeam) return false;
        }
        return true;
    }

    /// <summary>Au moins un haleur, et tous ceux de l'équipage sont en place.</summary>
    private bool CrewPresent(int s)
    {
        for (int k = 0; k < Sledges.CrewSize; k++)
        {
            int i = Sledges.CrewOf(s, k);
            if (i >= 0 && Workers.State[i] != WorkerState.InTeam) return false;
        }
        return Sledges.CrewCount(s) > 0;
    }

    /// <summary>Une équipe sans mission ne reste pas sur le monument : elle ramène son traîneau à vide près de l'entrepôt.</summary>
    private void SendDown(int s)
    {
        var sl = Sledges;
        if (!Site.InElevatedZone(sl.X[s], sl.Y[s])) return;
        sl.Job[s] = SledgeJob.Return;
        sl.State[s] = SledgeState.ToDrop;
        var (x, y) = ParkSpot(s);
        Drive(s, x, y);
    }

    /// <summary>
    /// Monument ou projet terminé : les ouvriers libres redescendent par la rampe avant son démontage. Les haleurs
    /// libérés d'une équipe allégée redescendent aussi pendant le chantier.
    /// Retourne true si l'ouvrier est en train de redescendre.
    /// </summary>
    private bool UpdateDescent(int i, float dt)
    {
        var w = Workers;
        // Un haleur que son équipe n'emploie plus ne reste pas planté sur la rampe.
        bool spare = ByWeight && w.Role[i] == Role.Hauler;
        if (!(Site.RampRemoval || spare) || w.Role[i] is Role.Digger or Role.RampBuilder or Role.Reserve || Polishing && w.Role[i] == Role.Mason) return false;
        if (w.State[i] == WorkerState.Walking)
        {
            if (Move(w, i, w.Speed[i], dt)) BecomeIdle(i);
            return true;
        }
        if (w.State[i] != WorkerState.Idle || !IsWorkerOnMonument(i)) return false;
        w.State[i] = WorkerState.Walking;
        // À l'échelle réelle, ils sont nombreux : quatre rangs à l'écart de la piste, chacun sa place.
        if (spare) GoTo(w, i, Site.EntryCenterX - 2f - i % 20 * 0.5f, Site.EntryCenterY - 3.4f + i / 20 % 4 * 0.4f, Station.RampFoot);
        else GoTo(w, i, Site.EntryCenterX - 2f - i % 8, Site.EntryCenterY - 2f + i % 4, Station.RampFoot);
        return true;
    }

    private bool AnyoneStillUp()
    {
        bool polishing = Polishing;
        bool Up(int i) => Workers.Role[i] != Role.RampBuilder && !(polishing && Workers.Role[i] == Role.Mason) && IsWorkerOnMonument(i);
        if (_lastUp < Workers.Count && Up(_lastUp)) return true;
        for (int i = 0; i < Workers.Count; i++) if (Up(i)) { _lastUp = i; return true; }
        return false;
    }

    /// <summary>Dernier ouvrier vu en haut : on le regarde d'abord. Simple raccourci, jamais sauvegardé.</summary>
    private int _lastUp;

    private bool Aloft(int s) => Site.InElevatedZone(Sledges.X[s], Sledges.Y[s]);

    /// <summary>Un haleur au moins de cet attelage encore en haut est attendu à un autre poste.</summary>
    private bool Leaving(int s)
    {
        if (!Aloft(s)) return false;
        for (int k = 0; k < Sledges.CrewSize; k++) if (Sledges.CrewOf(s, k) is >= 0 and var i && Workers.PendingRole[i] != NoPendingRole) return true;
        return false;
    }

    private readonly List<int> _readyForSite = new();
    private readonly List<int> _waitingCut = new();

    private void DispatchSledgeJobs()
    {
        var sl = Sledges;
        bool anyReadyTeam = false;
        for (int s = 0; s < sl.Count; s++)
        {
            if (sl.State[s] != SledgeState.Idle || sl.Job[s] != SledgeJob.None || !CrewPresent(s)) continue;
            // Une équipe réduite, ou qui va perdre des hommes, redescend d'abord : en haut, elle gênerait les autres.
            if (TeamReady(s) && !Leaving(s)) anyReadyTeam = true; else SendDown(s);
        }
        if (!anyReadyTeam) return;

        int course = Site.CurrentCourse;
        bool rampOk = Site.CurrentCourseServed && MissingSkillFor(course) < 0 && !FlawAwaitsOrders && !SlopeAwaitsOrders && !EdgesAwaitOrders && FoundationsReady;
        _readyForSite.Clear();
        _waitingCut.Clear();
        foreach (int b in LooseBlocks)
        {
            if (Blocks.Holder[b] != -1) continue;
            if (Blocks.State[b] == BlockState.Stored && rampOk && Blocks.Course[b] == course) _readyForSite.Add(b);
            else if (Blocks.State[b] == BlockState.Cut) _waitingCut.Add(b);
        }
        int toSite = 0, toYard = 0, toQuay = 0;
        for (int s = 0; s < sl.Count; s++)
        {
            if (sl.Job[s] == SledgeJob.ToSite) toSite++;
            else if (sl.Job[s] == SledgeJob.ToYard)
            {
                toYard++;
                if (IsBoatMaterial(sl.Block[s])) toQuay++;
            }
        }

        int siteK = 0, cutK = 0;
        for (int s = 0; s < sl.Count; s++)
        {
            if (sl.State[s] != SledgeState.Idle || sl.Job[s] != SledgeJob.None || !TeamReady(s)) continue;
            bool canSite = siteK < _readyForSite.Count && toSite < MaxToSite && (!ByWeight || ClimbsRamp(s));
            int freeSlot = FreeYardSlot();
            // Trop d'attelages au même endroit se gêneraient : on passe au bloc suivant de l'autre provenance.
            while (cutK < _waitingCut.Count && (IsBoatMaterial(_waitingCut[cutK]) ? toQuay >= MaxToQuay : toYard - toQuay >= MaxToQuarry)) cutK++;
            bool canYard = cutK < _waitingCut.Count && freeSlot >= 0;
            if (!canSite && !canYard || IsResting(PhyleOfSledge(s)))
            {
                Park(s);
                continue;
            }
            // Priorité d'approvisionnement : on équilibre l'acheminement vers l'assise et le déblaiement des fronts.
            bool site = canSite && (!canYard || toSite <= toYard);
            int b;
            if (site)
            {
                b = _readyForSite[siteK++];
                sl.Job[s] = SledgeJob.ToSite;
                toSite++;
            }
            else
            {
                b = _waitingCut[cutK++];
                sl.Job[s] = SledgeJob.ToYard;
                sl.DropSlot[s] = freeSlot;
                Site.YardSlotBlock[freeSlot] = b;
                toYard++;
                if (IsBoatMaterial(b)) toQuay++;
            }
            sl.Block[s] = b;
            Blocks.Holder[b] = s;
            sl.State[s] = SledgeState.ToPickup;
            var (px, py) = PickupPoint(b);
            Drive(s, px, py);
        }
    }

    private int FreeYardSlot()
    {
        for (int k = 0; k < Site.YardSlotBlock.Length; k++) if (Site.YardSlotBlock[k] < 0) return k;
        return -1;
    }

    /// <summary>Où le traîneau s'arrête, dans l'allée, à côté du bloc à charger ou de la place à garnir.</summary>
    private (float x, float y) PickupPoint(int b)
    {
        int slot = Blocks.Slot[b];
        return Blocks.Where[b] switch
        {
            BlockSite.Quarry => (LoadingLane, Site.QuarrySlots[slot].Y),
            BlockSite.Quay => (QuayLane, Site.QuaySlots[slot].Y),
            _ => (Site.YardSlots[slot].X, YardLane(Site.YardSlots[slot].Y)),
        };
    }

    private Station StationNear(float x, float y)
    {
        var yd = Site.YardTiles;
        if (x >= yd.X0 - 2 && x <= yd.X1 + 3 && y >= yd.Y0 - 2 && y <= yd.Y1 + 2f + ParkPitch * 3) return Station.Yard;
        if (x < 21) return Station.Quarry;
        var q = Site.QuayTiles;
        if (x >= q.X0 - 1 && y >= q.Y0 - 1 && y <= q.Y1 + 1) return Station.Quay;
        return Station.None;
    }

    public static (float x, float y) BlockTarget(BlockStore b, int id) => ((b.BX[id] + 0.5f) / 2f, (b.BY[id] + 0.5f) / 2f);

    private void DispatchMasons()
    {
        var pool = _idle[(int)Role.Mason];
        if (pool.Count == 0) return;
        if (Polishing) { DispatchPolishers(pool); return; }
        DispatchReceivers(pool);
        DispatchLevelers(pool);
        foreach (int b in LooseBlocks)
        {
            if (pool.Count == 0) return;
            if (Blocks.State[b] != BlockState.Positioning || Blocks.Holder[b] != -1) continue;
            var (bx, by) = BlockTarget(Blocks, b);
            int i = TakeNearest(pool, bx, by);
            Blocks.Holder[b] = i;
            Workers.Task[i] = b;
            Workers.State[i] = WorkerState.ToBlock;
            // Côté ouest du bloc, ou côté est s'il est adossé à la paroi du projet précédent.
            var around = Plan.Courses[Blocks.Course[b]];
            bool wall = Config.Monument.Smooth && bx < Plan.TileX0 + Plan.TileW / 2f && !(Plan.Stages.Count > 1 && around.InHole((int)MathF.Floor((bx + 0.32f) * 2f), Blocks.BY[b]))
                || around.InHole((int)MathF.Floor((bx - 0.32f) * 2f), Blocks.BY[b]);
            GoTo(Workers, i, bx + (wall ? 0.32f : -0.32f), by + 0.05f, Station.None);
        }
    }

    // ------------------------------------------------------------------ traîneaux

    /// <summary>L'équipe longe la paroi du projet existant au lieu d'y grimper quand la bande libre est étroite.</summary>
    private (float x, float y) OutOfCore(float sx, float sy, (float x, float y) p)
    {
        if (Site.AllPlaced) return p;
        var c = Plan.Courses[Site.CurrentCourse];
        if (!c.HasHole || !c.InHole((int)MathF.Floor(p.x * 2f), (int)MathF.Floor(p.y * 2f))) return p;
        const float gap = 0.03f;
        if (sy * 2f <= c.HY0) return (p.x, c.HY0 / 2f - gap);
        if (sy * 2f >= c.HY1) return (p.x, c.HY1 / 2f + gap);
        if (sx * 2f <= c.HX0) return (c.HX0 / 2f - gap, p.y);
        if (sx * 2f >= c.HX1) return (c.HX1 / 2f + gap, p.y);
        return p;
    }

    private void UpdateSledges(float full)
    {
        RerouteFromTop();
        WatchProgress(full);
        var sl = Sledges;
        for (int s = 0; s < sl.Count; s++)
        {
            float dt = full * PhylePace(PhyleOfSledge(s));
            switch (sl.State[s])
            {
                case SledgeState.ToPickup:
                    if (MoveTeam(s, SledgeBaseSpeed, dt)) { sl.State[s] = SledgeState.Loading; sl.Timer[s] = LoadTime; }
                    break;
                case SledgeState.Loading:
                    if ((sl.Timer[s] -= dt) <= 0) StartDelivery(s);
                    break;
                case SledgeState.ToDrop:
                {
                    int b = sl.Block[s];
                    if (b < 0) // retour à vide
                    {
                        if (MoveTeam(s, SledgeBaseSpeed, dt)) { sl.State[s] = SledgeState.Idle; sl.Job[s] = SledgeJob.None; }
                        break;
                    }
                    if (HeldByAccident(s, dt)) break;
                    float ahead = Site.SurfaceHeight(sl.X[s] + sl.DirX[s] * 0.5f, sl.Y[s] + sl.DirY[s] * 0.5f);
                    if (MoveTeam(s, SledgeBaseSpeed * LoadedPace(s, b, ahead > sl.Z[s] + 0.05f), dt))
                    {
                        sl.State[s] = SledgeState.Unloading;
                        sl.Timer[s] = UnloadTime;
                        sl.Pass[s] = Passage.None;
                        if (sl.Job[s] == SledgeJob.ToSite) { sl.Timer[s] = HandTime; SwapEnds(s); }
                    }
                    else RopeMayBreak(s, b);
                    break;
                }
                case SledgeState.Unloading:
                    if (sl.Job[s] != SledgeJob.ToYard) UnloadOnSite(s, dt);
                    else if ((sl.Timer[s] -= dt) <= 0) FinishDelivery(s);
                    break;
                default:
                    UpdateHeight(sl, s, dt);
                    break;
            }
            // L'équipe marche devant le traîneau.
            for (int k = 0; k < sl.CrewSize; k++)
            {
                int i = sl.CrewOf(s, k);
                if (i < 0 || Workers.State[i] != WorkerState.InTeam) continue;
                var (fx, fy) = OutOfCore(sl.X[s], sl.Y[s], CrewSpot(s, k));
                // Chacun rejoint sa place en marchant, sans jamais y être transporté, et sans enjamber le traîneau.
                (fx, fy) = AroundSledge(s, Workers.X[i], Workers.Y[i], fx, fy);
                float hx = fx - Workers.X[i], hy = fy - Workers.Y[i], gap = MathF.Sqrt(hx * hx + hy * hy), pace = HaulerPace * dt;
                Workers.X[i] = gap <= pace ? fx : Workers.X[i] + hx / gap * pace;
                Workers.Y[i] = gap <= pace ? fy : Workers.Y[i] + hy / gap * pace;
                Workers.Facing[i] = sl.Facing[s];
                UpdateHeight(Workers, i, dt);
            }
        }
    }

    private void StartDelivery(int s)
    {
        var sl = Sledges;
        int b = sl.Block[s];
        int slot = Blocks.Slot[b];
        switch (Blocks.Where[b])
        {
            case BlockSite.Quarry: Site.QuarrySlotBlock[slot] = -1; break;
            case BlockSite.Quay: Site.QuaySlotBlock[slot] = -1; break;
            case BlockSite.Yard: Site.YardSlotBlock[slot] = -1; break;
        }
        Blocks.State[b] = BlockState.Hauling;
        Blocks.Where[b] = BlockSite.None;
        Blocks.Slot[b] = -1;
        sl.State[s] = SledgeState.ToDrop;
        if (sl.Job[s] == SledgeJob.ToYard)
        {
            var y = Site.YardSlots[sl.DropSlot[s]];
            Drive(s, y.X, YardLane(y.Y));
        }
        else
        {
            var spot = Berth(s);
            Drive(s, spot.X, spot.Y);
        }
    }

    /// <summary>En haut de la rampe : l'équipe change de bout pendant que le maçon se place derrière le bloc, puis il le pousse.</summary>
    private void UnloadOnSite(int s, float dt)
    {
        var sl = Sledges;
        int b = sl.Block[s], mason = sl.DropSlot[s];
        UpdateHeight(sl, s, dt);
        if (b >= 0)
        {
            if (mason < 0 || !Assembled(s) || !AtHandle(mason, s) || (sl.Timer[s] -= dt) > 0) return;
            FinishDelivery(s);
            sl.State[s] = SledgeState.Unloading; // le temps que le bloc quitte le traîneau
            sl.Job[s] = SledgeJob.Return;
            sl.Timer[s] = 0.7f / PushSpeed;
            return;
        }
        if ((sl.Timer[s] -= dt) > 0) return;
        sl.State[s] = SledgeState.Idle;
        sl.Job[s] = SledgeJob.None;
    }

    // L'attelage a déjà changé de bout : l'arrière du bloc est du côté des haleurs.
    private (float x, float y) Handle(int s)
    {
        var spot = Berth(s);
        return (Sledges.X[s] - spot.Ux * PushGap, Sledges.Y[s] - spot.Uy * PushGap);
    }

    private bool AtHandle(int i, int s)
    {
        var (x, y) = Handle(s);
        return Workers.State[i] == WorkerState.Receiving && !Workers.HasRoute(i) && Distance(Workers.X[i], Workers.Y[i], x, y) < 0.1f;
    }

    /// <summary>Un maçon attend chaque bloc qui arrive en haut de la rampe, au bord de la voie montante.</summary>
    private void DispatchReceivers(List<int> pool)
    {
        var sl = Sledges;
        for (int s = 0; s < sl.Count && pool.Count > 0; s++)
        {
            int b = sl.Block[s];
            if (b < 0 || sl.Job[s] != SledgeJob.ToSite || sl.DropSlot[s] >= 0 || sl.State[s] is not (SledgeState.ToDrop or SledgeState.Unloading)) continue;
            if (Plan.Wrap != null && !Site.InElevatedZone(sl.X[s], sl.Y[s])) continue;
            var spot = Berth(s);
            var (along, right) = spot.Local(sl.X[s], sl.Y[s]);
            if (along < -4.5f || MathF.Abs(right) > (spot.Shared ? 1f : 3f) || spot.Column >= 0 && MathF.Abs(sl.Z[s] - Plan.Wrap!.Columns[spot.Column].Top) > 2.5f) continue;
            int i = TakeNearest(pool, spot.X, spot.Y);
            sl.DropSlot[s] = i;
            Workers.Task[i] = b;
            Workers.State[i] = WorkerState.Receiving;
            var (wx, wy) = spot.At(1.45f + b % 2 * 0.4f, spot.Column >= 0 ? 0.3f : 0.42f);
            GoTo(Workers, i, wx, wy, Station.None);
        }
    }

    /// <summary>Le maçon pousse le bloc devant lui, au levier, le long de la bande libre de l'assise.</summary>
    private void Push(int i, int b, float dt)
    {
        var w = Workers;
        Blocks.PrevMX[b] = Blocks.MX[b]; Blocks.PrevMY[b] = Blocks.MY[b];
        float left = PushSpeed * dt / Leverage(b);
        while (left > 0f && w.HasRoute(i))
        {
            var leg = w.Legs[i][w.LegPos[i]];
            float dx = leg.X - Blocks.MX[b], dy = leg.Y - Blocks.MY[b], d = MathF.Sqrt(dx * dx + dy * dy), step = MathF.Min(left, d);
            if (d > 1e-4f) { Blocks.MX[b] += dx / d * step; Blocks.MY[b] += dy / d * step; }
            left -= step;
            if (d - step > 1e-3f) break;
            w.LegPos[i]++;
        }
        float ax = Blocks.MX[b] - w.X[i], ay = Blocks.MY[b] - w.Y[i], a = MathF.Sqrt(ax * ax + ay * ay);
        if (a > PushGap) (w.X[i], w.Y[i]) = OutOfCore(Blocks.MX[b], Blocks.MY[b], (Blocks.MX[b] - ax / a * PushGap, Blocks.MY[b] - ay / a * PushGap));
        if (MathF.Abs(ax - ay) > 0.01f) w.Facing[i] = (sbyte)(ax - ay > 0 ? 1 : -1);
        UpdateHeight(w, i, dt);
        if (w.HasRoute(i)) return;
        (Blocks.PrevMX[b], Blocks.PrevMY[b]) = (Blocks.MX[b], Blocks.MY[b]);
        StartAdjusting(i, b);
    }

    private void StartAdjusting(int i, int b)
    {
        Workers.State[i] = WorkerState.Adjusting;
        Workers.Timer[i] = _rework.TryGetValue(b, out float siteSeconds) ? SiteTime(siteSeconds) : (2f + Blocks.WeightTons[b] * 0.6f) / Boost("pose") * EdgeCare(b);
    }

    private void FinishDelivery(int s)
    {
        var sl = Sledges;
        int b = sl.Block[s];
        if (sl.Job[s] == SledgeJob.ToYard)
        {
            Blocks.State[b] = BlockState.Stored;
            Blocks.Where[b] = BlockSite.Yard;
            Blocks.Slot[b] = (short)sl.DropSlot[s];
            Skills?.Observe("bloc_livre");
        }
        else
        {
            Blocks.State[b] = BlockState.Positioning;
            Blocks.Where[b] = BlockSite.Site;
            Blocks.Progress[b] = 0;
            Blocks.MX[b] = Blocks.PrevMX[b] = sl.X[s];
            Blocks.MY[b] = Blocks.PrevMY[b] = sl.Y[s];
            int mason = sl.DropSlot[s];
            Workers.State[mason] = WorkerState.Pushing;
            Workers.ClearRoute(mason);
            var legs = Workers.Legs[mason];
            PushPath(legs, Berth(s), b, sl.X[s], sl.Y[s]);
        }
        Blocks.Holder[b] = sl.Job[s] == SledgeJob.ToYard ? -1 : sl.DropSlot[s];
        sl.Block[s] = -1;
        sl.DropSlot[s] = -1;
        sl.Job[s] = SledgeJob.None;
        sl.State[s] = SledgeState.Idle;
        // Les haleurs réaffectés par le joueur quittent l'équipe entre deux missions.
        for (int k = 0; k < sl.CrewSize; k++)
        {
            int i = sl.CrewOf(s, k);
            if (i >= 0 && Workers.PendingRole[i] != NoPendingRole && !Aloft(s))
            {
                sl.SetCrew(s, k, -1);
                ApplyRole(i, (Role)Workers.PendingRole[i]);
            }
        }
    }

    // ------------------------------------------------------------------ ouvriers

    private void UpdateHauler(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.ToSledge:
                if (Move(w, i, w.Speed[i], dt))
                {
                    int s = w.Task[i];
                    if (w.PendingRole[i] != NoPendingRole)
                    {
                        for (int k = 0; k < Sledges.CrewSize; k++) if (Sledges.CrewOf(s, k) == i) Sledges.SetCrew(s, k, -1);
                        ApplyRole(i, (Role)w.PendingRole[i]);
                        break;
                    }
                    w.State[i] = WorkerState.InTeam;
                }
                break;
            case WorkerState.InTeam:
                // Positionné par son traîneau ; une équipe sans mission laisse partir un haleur réaffecté.
                int sledge = w.Task[i];
                if (w.PendingRole[i] != NoPendingRole && Sledges.Job[sledge] == SledgeJob.None && !Aloft(sledge))
                {
                    for (int k = 0; k < Sledges.CrewSize; k++) if (Sledges.CrewOf(sledge, k) == i) Sledges.SetCrew(sledge, k, -1);
                    ApplyRole(i, (Role)w.PendingRole[i]);
                }
                break;
            default:
                UpdateHeight(w, i, dt);
                break;
        }
    }

    private void UpdateQuarryman(int i, float dt)
    {
        var w = Workers;
        int b = w.Task[i];
        switch (w.State[i])
        {
            case WorkerState.ToQuarryFace:
                if (Move(w, i, w.Speed[i], dt))
                {
                    w.State[i] = WorkerState.Extracting;
                    w.Timer[i] = (1.5f + Blocks.WeightTons[b] * 0.9f) / Boost("taille");
                    w.Facing[i] = 1;
                }
                break;
            case WorkerState.Extracting:
                Blocks.Progress[b] = MathF.Min(0.6f, Blocks.Progress[b] + dt * 0.25f);
                if ((w.Timer[i] -= dt) <= 0) { w.State[i] = WorkerState.Dressing; w.Timer[i] = DressTime / Boost("taille"); }
                break;
            case WorkerState.Dressing:
                Blocks.Progress[b] = MathF.Min(1f, Blocks.Progress[b] + dt * 0.25f);
                if ((w.Timer[i] -= dt) <= 0)
                {
                    Blocks.State[b] = BlockState.Cut;
                    Blocks.Holder[b] = -1;
                    Blocks.Progress[b] = 1f;
                    Blocks.Quality[b] = (byte)Math.Min(255, Rng.Range(130, 256) + QualityBonus);
                    Skills?.Observe("bloc_taille");
                    Site.Rubble += Config.Monument.Ramp.RubblePerBlock; // éclats de taille : de quoi remblayer la rampe
                    BecomeIdle(i);
                }
                break;
            default:
                UpdateHeight(w, i, dt);
                break;
        }
    }

    private void UpdateMason(int i, float dt)
    {
        var w = Workers;
        int b = w.Task[i];
        switch (w.State[i])
        {
            case WorkerState.Walking: // une fois sa case nivelée, le maçon va attendre au bord du chantier
                if (Move(w, i, w.Speed[i], dt)) w.State[i] = WorkerState.Idle;
                break;
            case WorkerState.ToLevel: case WorkerState.Leveling:
                UpdateLeveler(i, dt);
                break;
            case WorkerState.ToBlock:
                if (Move(w, i, w.Speed[i], dt))
                {
                    if (Blocks.IsInMonument(b)) { w.State[i] = WorkerState.Finishing; w.Timer[i] = PolishTime * FaceWork(b) / Boost("dressage"); break; }
                    StartAdjusting(i, b);
                    w.Facing[i] = (sbyte)(w.X[i] < BlockTarget(Blocks, b).x ? 1 : -1);
                }
                break;
            case WorkerState.Receiving:
            {
                if (w.HasRoute(i)) { Move(w, i, w.Speed[i], dt); break; }
                UpdateHeight(w, i, dt);
                int s = Blocks.Holder[b];
                if (Sledges.State[s] != SledgeState.Unloading || AtHandle(i, s)) break;
                // Le traîneau est là : on le longe pour passer derrière le bloc.
                var (hx, hy) = Handle(s);
                w.ClearRoute(i);
                var spot = Berth(s) with { X = hx, Y = hy };
                w.Legs[i].Add(Leg.To(spot.At(PushGap + 0.6f, 0.5f).x, spot.At(PushGap + 0.6f, 0.5f).y));
                w.Legs[i].Add(Leg.To(spot.At(0f, 0.5f).x, spot.At(0f, 0.5f).y));
                w.Legs[i].Add(Leg.To(hx, hy));
                break;
            }
            case WorkerState.Pushing:
                Push(i, b, dt);
                break;
            case WorkerState.Adjusting:
                Blocks.Progress[b] = MathF.Min(1f, Blocks.Progress[b] + dt / 3f);
                if ((w.Timer[i] -= dt) <= 0)
                {
                    PlaceBlock(b);
                    if (!Config.Monument.Smooth && Blocks.Casing[b] && Plan.Material(Blocks.Material[b]).NeedsFinish)
                    {
                        w.State[i] = WorkerState.Finishing;
                        w.Timer[i] = FinishTime / Boost("dressage");
                    }
                    else BecomeIdle(i);
                }
                break;
            case WorkerState.Finishing:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    Blocks.Finish(b);
                    Skills?.Observe("bloc_dresse");
                    BecomeIdle(i);
                }
                break;
            default:
                UpdateHeight(w, i, dt);
                break;
        }
    }

    private void PlaceBlock(int b)
    {
        Blocks.Place(b);
        Site.OnPlaced(Blocks.BX[b], Blocks.BY[b], Blocks.Layer[b], Blocks.Course[b]);
        LooseBlocks.Remove(b);
        _recentPlacements.Enqueue(Tick);
        Skills?.Observe("bloc_pose");
        _rework.Remove(b);
        if (EdgeCare(b) > 1f) Blocks.Quality[b] = (byte)(Blocks.Quality[b] * Config.Monument.Edges!.TurnQuality);
        if (Site.CurrentCourse > Blocks.Course[b]) MeasureEdges(Blocks.Course[b]);
        if (Site.CurrentCourse > Blocks.Course[b] && !Settle(Blocks.Course[b])) Inspect(Blocks.Course[b]);
    }

    private bool AnyFinishingPending()
    {
        for (int i = 0; i < Workers.Count; i++) if (Workers.State[i] == WorkerState.Finishing) return true;
        return false;
    }

    private void UpdateReserve(int i, float dt)
    {
        var w = Workers;
        if (UpdateTrialWorker(i, dt)) return;
        if (w.State[i] == WorkerState.Walking && Move(w, i, w.Speed[i], dt)) w.State[i] = WorkerState.Idle;
        else UpdateHeight(w, i, dt);
        if (w.State[i] == WorkerState.Idle && w.PendingRole[i] != NoPendingRole) ApplyRole(i, (Role)w.PendingRole[i]);
    }

    private void BecomeIdle(int i)
    {
        var w = Workers;
        w.Task[i] = -1;
        w.State[i] = WorkerState.Idle;
        if (w.PendingRole[i] != NoPendingRole) ApplyRole(i, (Role)w.PendingRole[i]);
    }

    private void ApplyRole(int i, Role role)
    {
        var w = Workers;
        w.Role[i] = role;
        w.PendingRole[i] = NoPendingRole;
        w.Task[i] = -1;
        w.Carry[i] = -1;
        w.ClearRoute(i);
        w.State[i] = WorkerState.Idle;
        if (role == Role.Digger)
        {
            // Rejoindre le puits avant de descendre.
            w.State[i] = WorkerState.Walking;
            GoTo(w, i, ShaftX + 0.5f, ShaftY + 1.5f, Station.Heap); // sans rien à creuser, il attend près du tas
        }
        else if (role == Role.Reserve && IsWorkerOnMonument(i))
        {
            w.State[i] = WorkerState.Walking;
            GoTo(w, i, Site.EntryCenterX - 3f, Site.EntryCenterY + 1f, Station.RampFoot);
        }
    }

    /// <summary>
    /// Réaffecte un ouvrier d'un métier à un autre (organisation du chantier par le joueur).
    /// Un ouvrier libre change tout de suite ; sinon, le premier occupé changera à la fin de sa tâche.
    /// </summary>
    public bool RequestRoleChange(Role from, Role to)
    {
        if (from == to) return false;
        if (from == Role.Reserve && CountRole(Role.Reserve) <= Wounded) return false; // les blessés se soignent en réserve
        var w = Workers;
        for (int i = 0; i < w.Count; i++)
            if (w.Role[i] == from && w.PendingRole[i] == NoPendingRole && w.State[i] == WorkerState.Idle && w.Task[i] < 0 && w.Level[i] == Grid.Surface)
            {
                ApplyRole(i, to);
                return true;
            }
        for (int i = 0; i < w.Count; i++)
            if (w.Role[i] == from && w.PendingRole[i] == NoPendingRole)
            {
                w.PendingRole[i] = (byte)to;
                return true;
            }
        return false;
    }

    public int PendingFor(Role from)
    {
        int n = 0;
        for (int i = 0; i < Workers.Count; i++) if (Workers.Role[i] == from && Workers.PendingRole[i] != NoPendingRole) n++;
        return n;
    }

    // ------------------------------------------------------------------ rampe

    private (float x, float y) ColumnSpot(int c) => c >= Site.RampColumns ? WrapSpot(c - Site.RampColumns) : ((Site.RampMinX + c + 0.5f) / 2f, Site.BandCenterY);

    /// <summary>Place d'un remblayeur au pied du tas de gravats : en arc, chacun la sienne.</summary>
    private (float x, float y) HeapSpot(int i)
    {
        var hp = Site.HeapTiles;
        return (hp.X1 + 1.3f - i % 3 * 0.65f, hp.Y0 + 0.2f + i % 8 * 0.62f + i % 3 * 0.2f);
    }

    private bool CourseDelivered()
    {
        if (Site.AllPlaced) return true;
        int c = Site.CurrentCourse;
        for (int b = Plan.CourseStart[c + 1] - 1; b >= Plan.CourseStart[c]; b--) // les derniers livrés sont à la fin
            if (Blocks.State[b] < BlockState.Positioning) return false;
        return true;
    }

    private int ChooseRampColumn(bool dismantle)
    {
        int loads = Site.RampLoads;
        if (dismantle)
        {
            // Tout le monde redescend d'abord ; mais chercher qui est encore en haut coûte cher, donc seulement s'il y a une charge à ôter.
            if (Site.WrapLoad.Any(l => l > 0)) return AnyoneStillUp() ? -1 : ChooseWrapRemoval();
            bool polishing = Polishing;
            for (int c = Site.RampColumns - 1; c >= 0; c--)
            {
                if (polishing && Site.RampTop[c] > Site.RampBase[c] && !PolishedFrom(Site.RampTop[c])) return -1; // le parement voisin d'abord
                int left = (Site.RampTop[c] - Site.RampBase[c]) * loads - Site.RampProgress[c];
                if (left > 0 && Site.RampAssigned[c] < Math.Min(left, 3)) return AnyoneStillUp() ? -1 : c;
            }
            return -1;
        }
        int t = Site.RampTarget;
        if (Site.SlumpPending) return -1;
        // On n'élève pas d'avance une rampe que l'on ne sait pas encore bâtir.
        int course = Site.CurrentCourse;
        if (t > 0 && MissingSkillFor(course) >= 0) return -1;
        if (t > Plan.Courses[Math.Min(course, Plan.Courses.Count - 1)].Layer && course + 1 < Plan.Courses.Count && MissingSkillFor(course + 1) >= 0) t = Plan.Courses[course].Layer;
        if (t <= 0) return -1;
        int xt = Site.TopColumnFor(t);
        for (int x = xt; x >= Site.RampMinX; x--)
        {
            int c = x - Site.RampMinX;
            int deficit = (Site.RampProfile(t, x) - Site.RampTop[c]) * loads - Site.RampProgress[c];
            if (deficit > 0 && Site.RampAssigned[c] < Math.Min(deficit, 3)) return c;
        }
        return ChooseWrapColumn(course);
    }

    private void UpdateRampBuilder(int i, float dt)
    {
        var w = Workers;
        int c = w.Task[i];
        float speed = w.Speed[i] * (w.Carry[i] == -2 ? 0.85f : 1f);
        int loads = Site.RampLoads;
        switch (w.State[i])
        {
            case WorkerState.Idle:
            {
                UpdateHeight(w, i, dt);
                if (w.PendingRole[i] != NoPendingRole) { ApplyRole(i, (Role)w.PendingRole[i]); break; }
                if ((w.Timer[i] -= dt) > 0) break;
                w.Timer[i] = 0.5f;
                bool dismantle = Site.RampRemoval;
                if (dismantle && !_dismantleStarted && !OnBreak(i))
                {
                    _dismantleStarted = true;
                    Array.Clear(Site.RampProgress);
                }
                if (!dismantle && !OnBreak(i) && w.Carry[i] == -1 && StartClearing(i)) break;
                int col = OnBreak(i) ? -1 : ChooseRampColumn(dismantle);
                if (col < 0)
                {
                    // Rampe à hauteur : on dégage le passage des traîneaux et on attend près du tas de gravats.
                    if (!IsWorkerOnMonument(i)) break;
                    w.State[i] = WorkerState.Walking;
                    GoTo(w, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
                    break;
                }
                w.Task[i] = col;
                Site.RampAssigned[col]++;
                var (cx, cy) = ColumnSpot(col);
                if (dismantle)
                {
                    w.State[i] = WorkerState.ToRampDig;
                    GoTo(w, i, cx, cy, Station.None);
                }
                else if (w.Carry[i] == -2)
                {
                    w.State[i] = WorkerState.ToRampColumn;
                    GoTo(w, i, cx, cy, Station.None);
                }
                else
                {
                    w.State[i] = WorkerState.ToHeap;
                    GoTo(w, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
                }
                break;
            }
            case WorkerState.Walking:
                if (Move(w, i, speed, dt)) w.State[i] = WorkerState.Idle;
                break;
            case WorkerState.ToHeap:
                if (Move(w, i, speed, dt)) { w.State[i] = WorkerState.Filling; w.Timer[i] = FillTime / Boost("remblai"); }
                break;
            case WorkerState.Filling:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (w.Carry[i] != Digging)
                    {
                        if (Site.Rubble <= 0 && Config.Monument.Ramp.Choices == null) { w.Timer[i] = 1f; break; } // tas vide : on attend
                        if (Site.Rubble <= 0) { w.Carry[i] = Digging; w.Timer[i] = DigFillTime; break; } // ou on pioche le plateau, bien plus lentement
                        Site.Rubble--;
                    }
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.ToRampColumn;
                    var (cx, cy) = ColumnSpot(c);
                    GoTo(w, i, cx, cy, Station.None);
                }
                break;
            case WorkerState.ToRampColumn:
                if (Move(w, i, speed, dt)) { w.State[i] = WorkerState.Tipping; w.Timer[i] = TipTime / Boost("remblai"); }
                break;
            case WorkerState.Tipping:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (c >= Site.RampColumns) { TipOnWrap(i, c - Site.RampColumns); break; }
                    int x = Site.RampMinX + c;
                    if (!Site.RampRemoval && Site.RampTop[c] < Site.RampProfile(Site.RampTarget, x))
                    {
                        w.Carry[i] = -1;
                        Skills?.Observe("panier_verse");
                        if (++Site.RampProgress[c] >= loads)
                        {
                            Site.RampProgress[c] = 0;
                            Site.RampTop[c]++;
                            Site.RampVersion++;
                        }
                    }
                    Site.RampAssigned[c]--;
                    BecomeIdle(i);
                }
                break;
            case WorkerState.ToGround: case WorkerState.Clearing:
                UpdateClearing(i, speed, dt);
                break;
            case WorkerState.ToRampDig:
                if (Move(w, i, speed, dt)) { w.State[i] = WorkerState.Excavating; w.Timer[i] = ExcavateTime; }
                break;
            case WorkerState.Excavating:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (c >= Site.RampColumns) { DigFromWrap(i, c - Site.RampColumns); break; }
                    Site.RampAssigned[c]--;
                    w.Task[i] = -1;
                    if (Site.RampTop[c] <= Site.RampBase[c]) { BecomeIdle(i); break; }
                    if (++Site.RampProgress[c] >= loads)
                    {
                        Site.RampProgress[c] = 0;
                        Site.RampTop[c]--;
                        Site.RampVersion++;
                    }
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.ToHeapReturn;
                    GoTo(w, i, HeapSpot(i).x, HeapSpot(i).y, Station.Heap);
                }
                break;
            case WorkerState.ToHeapReturn:
                if (Move(w, i, speed, dt)) { w.State[i] = WorkerState.Unloading; w.Timer[i] = TipTime; }
                break;
            case WorkerState.Unloading:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    w.Carry[i] = -1;
                    Site.Rubble++;
                    BecomeIdle(i);
                }
                break;
            default:
                UpdateHeight(w, i, dt);
                break;
        }
    }

    // ------------------------------------------------------------------ bateau de Tourah

    /// <summary>Bord de la carte d'où viennent les bateaux de pierre, et par où ils repartent.</summary>
    private float BoatEdge => Config.Monument.BoatsFrom == "sud" ? Config.MapHeight + 4f : -4f;

    private void UpdateBoat(float dt)
    {
        var site = Site;
        float laneX = site.BoatLaneX;
        switch (site.Boat)
        {
            case BoatState.Away:
                if ((site.BoatTimer -= dt) > 0) break;
                if (HasFlood)
                {
                    site.BoatPile = Math.Min(StoneExpected, Config.Monument.Techniques.BoatCapacity);
                    StoneExpected -= site.BoatPile;
                }
                int future = CountFutureProduced();
                for (int k = 0; !HasFlood && k < Config.Monument.Techniques.BoatCapacity; k++)
                {
                    int b = NextProducible(true, ref _nextBoatBlock, ref future);
                    if (b < 0) break;
                    Blocks.Holder[b] = -2; // à bord
                    site.BoatCargo.Add(b);
                    if (Blocks.Course[b] > site.CurrentCourse) future++;
                    _nextBoatBlock = b + 1;
                }
                if (site.BoatLoad == 0) { site.BoatTimer = 5f; break; }
                site.Boat = BoatState.Arriving;
                site.BoatX = site.PrevBoatX = laneX;
                site.BoatY = site.PrevBoatY = BoatEdge;
                break;
            case BoatState.Arriving:
                // Un bassin s'aborde de face : on descend le fleuve jusqu'à son ouverture, puis on entre.
                if (site.BasinTiles != null && site.BoatX > site.NileX0 && site.BoatY != site.DockY) MoveBoat(laneX, site.DockY, dt);
                else if (MoveBoat(site.DockX, site.DockY, dt)) { site.Boat = BoatState.Docked; site.BoatTimer = BoatUnloadTime; }
                break;
            case BoatState.Docked:
                if ((site.BoatTimer -= dt) > 0) break;
                if (site.BoatLoad == 0) { site.Boat = BoatState.Leaving; break; }
                if (site.BoatPile > 0) { site.BoatPile--; StoneStock++; site.BoatTimer = BoatUnloadTime; break; }
                int slot = Array.IndexOf(site.QuaySlotBlock, -1);
                if (slot < 0) { site.BoatTimer = 0.5f; break; } // quai encombré
                int blk = site.BoatCargo[0];
                site.BoatCargo.RemoveAt(0);
                PutOnQuay(blk, slot);
                site.BoatTimer = BoatUnloadTime;
                break;
            case BoatState.Leaving:
                if (site.BasinTiles != null && site.BoatX < laneX) MoveBoat(laneX, site.DockY, dt);
                else if (MoveBoat(laneX, BoatEdge, dt))
                {
                    site.Boat = BoatState.Away;
                    site.BoatTimer = HasFlood ? NextVoyage() : Config.Monument.Techniques.BoatPeriod;
                }
                break;
        }
    }

    private void PutOnQuay(int b, int slot)
    {
        Site.QuaySlotBlock[slot] = b;
        Blocks.State[b] = BlockState.Cut;
        Blocks.Where[b] = BlockSite.Quay;
        Blocks.Slot[b] = (short)slot;
        Blocks.Holder[b] = -1;
        Blocks.Progress[b] = 1f;
        Blocks.Quality[b] = (byte)Rng.Range(170, 256); // calcaire fin, taillé à Tourah
        LooseBlocks.Add(b);
    }

    private bool MoveBoat(float tx, float ty, float dt)
    {
        var site = Site;
        float dx = tx - site.BoatX, dy = ty - site.BoatY;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        float step = BoatSpeed * dt;
        if (d <= step) { site.BoatX = tx; site.BoatY = ty; return true; }
        site.BoatX += dx / d * step;
        site.BoatY += dy / d * step;
        return false;
    }

    // ------------------------------------------------------------------ état dérivé et diagnostics

    /// <summary>Reconstruit ce qui n'est pas sauvegardé : liste des blocs en circulation, affectations de la rampe.</summary>
    private void RebuildDerivedState()
    {
        LooseBlocks.Clear();
        for (int b = 0; b < Blocks.Count; b++) if (Blocks.IsLoose(b)) LooseBlocks.Add(b);
        Array.Clear(Site.RampAssigned);
        for (int i = 0; i < Workers.Count; i++)
            if (Workers.Role[i] == Role.RampBuilder && Workers.Task[i] >= 0 && Workers.State[i] is WorkerState.ToHeap
                    or WorkerState.Filling or WorkerState.ToRampColumn or WorkerState.Tipping or WorkerState.ToRampDig or WorkerState.Excavating)
                Site.RampAssigned[Workers.Task[i]]++;
        RebuildGroundwork();
    }

    internal (int quarry, int boat, bool dismantle) Cursors => (_nextQuarryBlock, _nextBoatBlock, _dismantleStarted);
    internal void SetCursors(int quarry, int boat, bool dismantle) { _nextQuarryBlock = quarry; _nextBoatBlock = boat; _dismantleStarted = dismantle; }

    /// <summary>Blocs posés pendant la dernière minute de jeu.</summary>
    public int PlacementsLastMinute
    {
        get
        {
            long limit = Tick - 60L * Config.TickRate;
            while (_recentPlacements.Count > 0 && _recentPlacements.Peek() < limit) _recentPlacements.Dequeue();
            return _recentPlacements.Count;
        }
    }

    /// <summary>Phase en cours (§5.1), tirée de la définition du monument.</summary>
    public (int index, MonumentDefinition.PhaseDef phase) CurrentPhase()
    {
        var phases = Config.Monument.Phases;
        if (!Site.AllPlaced)
        {
            for (int k = 0; k < phases.Count; k++)
                if (phases[k].Type == "terrain" && phases[k].Stage == Site.CurrentStage && !GroundReady(Site.CurrentStage)
                    || phases[k].Type == "souterrain" && !PitReady) return (k, phases[k]);
            for (int k = 0; k < phases.Count; k++)
                if (phases[k].Type == "assises" && phases[k].UntilCourse >= Site.CurrentCourse) return (k, phases[k]);
        }
        else if (!IsComplete)
        {
            // Pierres taillées et rampe disparue : il ne reste que le temple.
            for (int k = 0; k < phases.Count; k++) if (phases[k].Type == "temple" && !Polishing && !Site.RampHasFill()) return (k, phases[k]);
            for (int k = 0; k < phases.Count; k++) if (phases[k].Type == "demontage_rampe") return (k, phases[k]);
        }
        for (int k = 0; k < phases.Count; k++) if (phases[k].Type == "acheve") return (k, phases[k]);
        return (phases.Count - 1, phases[^1]);
    }

    /// <summary>Explique au joueur pourquoi un bloc n'arrive pas ou pourquoi une phase est bloquée (§8.5).</summary>
    private void RefreshDiagnostics()
    {
        Diagnostics.Clear();
        if (IsComplete) return;
        DiagnoseSite(Diagnostics);
        DiagnosePhyles(Diagnostics);
        DiagnoseFlood(Diagnostics);
        DiagnoseFlaws(Diagnostics);
        DiagnoseDemands(Diagnostics);
        DiagnoseEdges(Diagnostics);
        DiagnoseGranite(Diagnostics);
        DiagnoseSupply(Diagnostics);
    }

    private void DiagnoseSite(List<string> d)
    {
        var w = Workers;
        int idleHaulers = 0, idleMasons = 0, builders = 0, waitingRubble = 0, quarrymen = 0;
        for (int i = 0; i < w.Count; i++)
        {
            if (w.Role[i] == Role.Hauler && w.State[i] == WorkerState.Idle) idleHaulers++;
            if (w.Role[i] == Role.Mason && w.State[i] == WorkerState.Idle) idleMasons++;
            if (w.Role[i] == Role.RampBuilder) builders++;
            if (w.Role[i] == Role.RampBuilder && w.State[i] == WorkerState.Filling && Site.Rubble <= 0) waitingRubble++;
            if (w.Role[i] == Role.Quarryman) quarrymen++;
        }

        if (Site.AllPlaced)
        {
            if (Polishing && !Enumerable.Range(0, w.Count).Any(i => w.Role[i] == Role.Mason)) d.Add("Aucun maçon : le parement ne peut pas être taillé.");
            if (builders == 0 && Site.RampHasFill()) d.Add("Aucun remblayeur : la rampe ne peut pas être démontée.");
            return;
        }
        int course = Site.CurrentCourse;
        int missing = MissingSkillFor(course);
        if (missing >= 0)
        {
            var need = Skills!.Catalogue.Skills[missing];
            d.Add($"Phase bloquée : il faut maîtriser « {need.Name} ». " + (Skills.Trial == missing ? "L'essai est en cours." : "Lancez un essai (K) ; en attendant, les équipes tâtonnent."));
        }
        if (Site.RampRemoval) d.Add("Nouveau projet : la rampe est démontée avant d'être rebâtie.");
        else if (!FoundationsReady) DiagnoseGroundwork(d);
        else if (SlopeAwaitsOrders) d.Add("Le changement de pente attend ton ordre (M). Aucune pierre ne monte d'ici là.");
        else if (RampAwaitsOrders) d.Add("La rampe attend ton projet : choisis sa pente et sa largeur (R).");
        else if (missing < 0 && !Site.CurrentCourseServed)
            d.Add($"La rampe n'atteint pas encore l'assise {(Plan.Wrap is { Columns.Count: > 0 } ? Plan.Courses[course].Layer : Math.Min(Plan.Courses[course].Layer, Plan.FrontalTop(Site.RampStage))) + 1} : les remblayeurs l'élèvent.");
        if (builders == 0 && course < Plan.Courses.Count - 1) d.Add("Aucun remblayeur : la rampe ne montera plus.");
        if (waitingRubble > 0) d.Add($"Tas de gravats vide : {waitingRubble} remblayeurs {(Config.Monument.Ramp.Choices == null ? "attendent" : "piochent le plateau, bien plus lentement")} (la carrière et les galeries en fournissent).");

        int boatBlocks = 0, positioning = 0;
        for (int b = Plan.CourseStart[course]; b < Plan.CourseStart[course + 1]; b++)
            if (Blocks.State[b] == BlockState.Planned && IsBoatMaterial(b)) boatBlocks++;
        foreach (int b in LooseBlocks) if (Blocks.State[b] == BlockState.Positioning && Blocks.Holder[b] == -1) positioning++;
        if (!HasFlood && boatBlocks > 0 && Site.Boat == BoatState.Away && Site.BoatCargo.Count == 0)
            d.Add($"{boatBlocks} blocs de parement de cette assise attendent le prochain bateau de Tourah.");
        if (quarrymen == 0) d.Add("Aucun carrier : plus aucun bloc n'est extrait.");
        if (Array.IndexOf(Site.QuarrySlotBlock, -1) < 0) d.Add("Front de carrière encombré : les traîneaux n'enlèvent pas les blocs assez vite.");
        if (Array.IndexOf(Site.YardSlotBlock, -1) < 0) d.Add("Entrepôt plein : les blocs s'accumulent en carrière.");
        if (Array.IndexOf(Site.QuaySlotBlock, -1) < 0) d.Add("Quai encombré : le bateau attend pour décharger.");

        int incomplete = 0, idleTeams = 0;
        for (int s = 0; s < Sledges.Count; s++)
        {
            if (Sledges.CrewCount(s) < Sledges.Size[s]) incomplete++;
            else if (Sledges.State[s] == SledgeState.Idle && Sledges.Job[s] == SledgeJob.None && TeamReady(s)) idleTeams++;
        }
        if (incomplete > 0 && idleHaulers == 0) d.Add($"{incomplete} traîneaux sans équipage complet : il manque des haleurs.");
        if (incomplete == 0 && idleHaulers > 0) d.Add($"{idleHaulers} haleurs sans traîneau : tous les traîneaux ont leur équipe.");
        if (positioning > 0 && idleMasons == 0) d.Add($"{positioning} blocs attendent un maçon.");
        if (idleTeams == 0 && incomplete == 0 && LooseBlocks.Count > 0 && positioning == 0)
            d.Add("Toutes les équipes de traîneau sont en mission : le transport limite le rythme.");
        // En dernier : vrai pendant tout le reste du chantier, ce conseil cacherait les autres.
        if (Config.Monument.Profile != null && HasShaft && PitReady && DigPlanNext >= DigPlan.Count && CountRole(Role.Digger) > 0)
            d.Add("Chambre souterraine terminée : les terrassiers peuvent rejoindre un autre métier.");
    }

    // ------------------------------------------------------------------ fiche d'un bloc

    /// <summary>Position actuelle d'un bloc (tuiles, assises) : à la carrière, sur un traîneau, à l'entrepôt ou en place.</summary>
    public (float x, float y, float z) BlockPosition(int b)
    {
        int slot = Blocks.Slot[b];
        switch (Blocks.State[b])
        {
            case BlockState.Hauling:
                int s = Blocks.Holder[b];
                if (!OnSledge(b)) return Slid(s, Site.YardSlots[Sledges.DropSlot[s]], Sledges.Timer[s] / UnloadTime);
                return (Sledges.X[s], Sledges.Y[s], Sledges.Z[s]);
            case BlockState.Quarrying:
            case BlockState.Cut:
            case BlockState.Stored:
                var list = Blocks.Where[b] switch { BlockSite.Quarry => Site.QuarrySlots, BlockSite.Quay => Site.QuaySlots, _ => Site.YardSlots };
                if (Blocks.Holder[b] is >= 0 and var h && Blocks.State[b] != BlockState.Quarrying && Sledges.State[h] == SledgeState.Loading) return Slid(h, list[slot], 1f - Sledges.Timer[h] / LoadTime);
                return (list[slot].X, list[slot].Y, 0);
            default:
                if (IsPushed(b))
                    return (Blocks.MX[b], Blocks.MY[b], Site.SurfaceHeight(Blocks.MX[b], Blocks.MY[b]));
                var (tx, ty) = BlockTarget(Blocks, b);
                return (tx, ty, Blocks.Layer[b]);
        }
    }

    /// <summary>Le bloc fait-il corps avec son traîneau ? Pendant le déchargement à l'entrepôt, il glisse déjà vers sa place.</summary>
    public bool OnSledge(int b) => Blocks.State[b] == BlockState.Hauling
        && !(Sledges.State[Blocks.Holder[b]] == SledgeState.Unloading && Sledges.Job[Blocks.Holder[b]] == SledgeJob.ToYard);

    /// <summary>Un maçon est-il en train de pousser ce bloc sur l'assise ?</summary>
    public bool IsPushed(int b) => Blocks.State[b] == BlockState.Positioning && Blocks.Holder[b] is >= 0 and var m && Workers.State[m] == WorkerState.Pushing;

    /// <summary>Bloc que l'on fait passer d'un emplacement au traîneau, ou l'inverse (t = 1 : sur le traîneau).</summary>
    private (float x, float y, float z) Slid(int s, BlockSlot slot, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return (slot.X + (Sledges.X[s] - slot.X) * t, slot.Y + (Sledges.Y[s] - slot.Y) * t, 0.2f * MathF.Sin(t * MathF.PI / 2f));
    }

    /// <summary>Fiche lisible d'un bloc (§5 : caractéristiques individuelles).</summary>
    public string DescribeBlock(int b)
    {
        var m = Plan.Material(Blocks.Material[b]);
        string q = Blocks.State[b] >= BlockState.Cut ? $"{Blocks.Quality[b] * 100 / 255} %" : "pas encore taillé";
        string where = Blocks.Where[b] switch
        {
            BlockSite.Quarry => "front de carrière",
            BlockSite.Quay => "quai du Nil",
            BlockSite.Yard => "entrepôt de blocs",
            BlockSite.Site => "sur l'assise",
            _ => Blocks.State[b] == BlockState.Hauling ? "sur un traîneau" : Blocks.IsInMonument(b) ? "dans le monument" : Blocks.Holder[b] == -2 ? "à bord du bateau" : "pas encore extrait",
        };
        string finish = !Blocks.Casing[b] ? "bloc de cœur, non visible" : !m.NeedsFinish ? "parement brut" :
            Blocks.State[b] == BlockState.Finished ? Config.Monument.Granite is { } g && Plan.LeavesRough(Blocks, b, g.Face) ? "granit laissé brut, avec ses bosses" : "parement dressé" : Config.Monument.Smooth ? "brut, à tailler en biais à la fin" : "parement à dresser";
        return $"Bloc n° {b + 1} / {Blocks.Count}\n" +
               $"Pierre : {m.Name} ({(Blocks.Casing[b] ? "parement" : "cœur")})\n" +
               $"Dimensions : {m.Dimensions}   poids : {Blocks.WeightTons[b]:F1} t\n" +
               $"Destination : assise {Blocks.Layer[b] + 1}, case ({Blocks.BX[b] - Plan.OriginBX}, {Blocks.BY[b] - Plan.OriginBY})\n" +
               $"État : {BlockStore.StateLabel(Blocks.State[b])}\n" +
               $"Position : {where}\n" +
               $"Qualité de taille : {q}\n" +
               $"Finition : {finish}";
    }
}
