using System.Diagnostics;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>Terrassiers : creusement case par case des galeries souterraines (A* multi-niveaux par le puits).</summary>
public sealed partial class Simulation
{
    private void StartDigTask(int i)
    {
        var w = Workers;
        if (PitSinking) { AssignPit(i); return; }
        if (NextUndergroundTask() is var k && k < 0)
        {
            w.Task[i] = -1;
            // Plus rien à faire en bas pour l'instant : on remonte attendre près du tas de gravats.
            if (w.Level[i] == Grid.Underground) { w.State[i] = WorkerState.ToDump; RequestPath(i); }
            else { w.State[i] = WorkerState.Idle; w.Timer[i] = 2f; }
            return;
        }
        w.Task[i] = k;
        w.State[i] = WorkerState.ToFace;
        RequestPath(i);
    }

    /// <summary>Case praticable voisine de la case à creuser ; -1 si aucune (il faut attendre).</summary>
    private int StandCellFor(int k)
    {
        if (IsVaultTask(k)) return VaultSpot(k);
        if (k >= DigPlan.Count) return FinishPlan[k - DigPlan.Count];
        var (x, y, l) = Grid.Coords(DigPlan[k]);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx | dy) == 0) continue;
                if (Grid.Walkable(x + dx, y + dy, l)) return Grid.Index(x + dx, y + dy, l);
            }
        return -1;
    }

    /// <summary>Hommes qui font passer les paniers dans un boyau, au plus, et cases entre deux d'entre eux.</summary>
    private const int ChainMen = 12, ChainStep = 2;

    /// <summary>
    /// Place d'un terrassier dont la case n'est pas encore accessible. Dans un boyau, un ou deux hommes creusent de front :
    /// ceux qui suivent s'échelonnent derrière eux pour passer les paniers, et les autres attendent dehors, près de l'entrée.
    /// </summary>
    private int ChainCell(int i)
    {
        var w = Workers;
        int rank = 0;
        for (int o = 0; o < w.Count; o++)
            if (o != i && w.Role[o] == Role.Digger && w.Task[o] >= 0 && w.Task[o] < DigPlan.Count && w.Task[o] < w.Task[i]
                && w.State[o] is WorkerState.Idle or WorkerState.ToFace && StandCellFor(w.Task[o]) < 0) rank++;
        // Dernière case ouverte : la chaîne part du front et remonte vers l'entrée.
        int skip = 2 + rank * ChainStep;
        for (int k = Math.Min(w.Task[i], DigPlan.Count) - 1; k >= 0 && rank < ChainMen; k--)
            if (Grid.Cells[DigPlan[k]] != Terrain.Rock && skip-- == 0) return DigPlan[k];
        // Dehors : par rangs de six, au nord de l'entrée.
        for (int k = rank; k < rank + 40; k++)
            if (Grid.Walkable(ShaftX - 3 + k % 6, ShaftY - 2 - k / 6 % 4, Grid.Surface)) return Grid.Index(ShaftX - 3 + k % 6, ShaftY - 2 - k / 6 % 4, Grid.Surface);
        return Grid.Index(ShaftX, ShaftY, Grid.Underground);
    }

    private void UpdateDigger(int i, float dt)
    {
        var w = Workers;
        if (UpdatePitGang(i, dt)) return;
        switch (w.State[i])
        {
            case WorkerState.Walking:
                if (Move(w, i, w.Speed[i], dt)) StartDigTask(i);
                break;
            case WorkerState.ToFace:
            case WorkerState.ToDump:
                if (w.NeedsPath[i]) break; // en attente d'un calcul A*
                if (FollowPath(i, dt))
                {
                    if (w.State[i] == WorkerState.ToDump) { w.State[i] = WorkerState.Dumping; w.Timer[i] = 0.8f; }
                    else if (IsVaultTask(w.Task[i])) { w.State[i] = WorkerState.WallWork; w.Timer[i] = Config.Monument.Substructure!.VaultSeconds; }
                    else if (w.Task[i] >= DigPlan.Count && IsNextTo(i, FinishPlan[w.Task[i] - DigPlan.Count])) { w.State[i] = WorkerState.WallWork; w.Timer[i] = AdornTime; }
                    else if (w.Task[i] < DigPlan.Count && IsNextTo(i, DigPlan[w.Task[i]])) { w.State[i] = WorkerState.Digging; w.Timer[i] = (Config.Monument.Profile?.Dig?.Seconds ?? Config.Monument.Substructure?.DigSeconds ?? 2.5f) / Boost("creusement"); }
                    else { w.State[i] = WorkerState.Idle; w.Timer[i] = 1f; } // front pas encore accessible : attente au puits
                }
                break;
            case WorkerState.Digging:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    var (x, y, l) = Grid.Coords(DigPlan[w.Task[i]]);
                    if (Grid.Get(x, y, l) == Terrain.Rock) Grid.Set(x, y, l, Terrain.Gallery);
                    Skills?.Observe("case_creusee");
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.ToDump;
                    RequestPath(i);
                }
                break;
            case WorkerState.WallWork:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (IsVaultTask(w.Task[i])) { VaultBuilt++; Grid.LevelVersion[Grid.Underground]++; }
                    else
                    {
                        var (x, y, l) = Grid.Coords(FinishPlan[w.Task[i] - DigPlan.Count]);
                        Grid.Set(x, y, l, Terrain.Adorned);
                    }
                    if (w.PendingRole[i] != NoPendingRole) { w.Task[i] = -1; w.State[i] = WorkerState.ToDump; RequestPath(i); }
                    else StartDigTask(i);
                }
                break;
            case WorkerState.Dumping:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    if (w.Carry[i] == -2) Site.Rubble++;
                    w.Carry[i] = -1; // les déblais des galeries servent aussi à remblayer la rampe
                    if (w.PendingRole[i] != NoPendingRole) { w.Task[i] = -1; ApplyRole(i, (Role)w.PendingRole[i]); }
                    else StartDigTask(i);
                }
                break;
            case WorkerState.Idle:
                if (w.Level[i] == Grid.Surface && w.PendingRole[i] != NoPendingRole) { ApplyRole(i, (Role)w.PendingRole[i]); break; }
                if (w.Task[i] >= 0 && (w.Timer[i] -= dt) <= 0 && StandCellFor(w.Task[i]) < 0 && ChainCell(i) == Grid.Index((int)w.X[i], (int)w.Y[i], w.Level[i])) w.Timer[i] = 1f; // il garde sa place dans la chaîne
                else if (w.Task[i] >= 0 && w.Timer[i] <= 0) { w.State[i] = WorkerState.ToFace; RequestPath(i); }
                else if (w.Task[i] < 0 && w.Level[i] == Grid.Surface && (w.Timer[i] -= dt) <= 0) StartDigTask(i); // du travail est peut-être apparu
                break;
        }
        if (w.Level[i] == Grid.Surface && w.State[i] != WorkerState.Walking) UpdateHeight(w, i, dt);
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
        MoveTowardCell(i, dt);
        return w.StepTarget[i] < 0 && w.PathPos[i] >= w.Path[i].Count;
    }

    /// <summary>Avance vers la case StepTarget (éventuellement par un lien vertical : puits).</summary>
    private void MoveTowardCell(int i, float dt)
    {
        var w = Workers;
        var (tx, ty, tl) = Grid.Coords(w.StepTarget[i]);
        if (tl != w.Level[i])
        {
            w.Level[i] = (byte)tl;
            w.X[i] = tx + 0.5f; w.Y[i] = ty + 0.5f;
            w.StepTarget[i] = -1;
            return;
        }
        float gx = tx + 0.5f, gy = ty + 0.5f;
        float dx = gx - w.X[i], dy = gy - w.Y[i];
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float step = w.Speed[i] * dt;
        // Les appartements ont des cases d'un peu moins de 2 m, bien plus petites que celles du chantier à l'échelle réelle.
        if (w.Level[i] == Grid.Underground && Config.Monument.Substructure != null) step /= Body;
        float screenDx = dx - dy;
        if (MathF.Abs(screenDx) > 0.01f) w.Facing[i] = (sbyte)(screenDx > 0 ? 1 : -1);
        if (dist <= step)
        {
            w.X[i] = gx; w.Y[i] = gy;
            w.StepTarget[i] = -1;
            return;
        }
        w.X[i] += dx / dist * step;
        w.Y[i] += dy / dist * step;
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
            if (w.Role[i] != Role.Digger) { w.NeedsPath[i] = false; continue; }
            // Le personnage peut être entre deux cases : on part de la case visée.
            int start = w.StepTarget[i] >= 0 ? w.StepTarget[i] : Grid.Index((int)w.X[i], (int)w.Y[i], w.Level[i]);
            int goal = w.State[i] == WorkerState.ToDump ? DumpCell : StandCellFor(w.Task[i]);
            if (goal < 0) goal = ChainCell(i); // front pas encore accessible
            if (_astar.FindPath(start, goal, w.Path[i]))
            {
                w.PathPos[i] = 0;
                w.NeedsPath[i] = false;
            }
            else
            {
                w.Path[i].Clear();
                _retry.Add(i);
            }
            Stats.PathExpanded += _astar.LastExpanded;
            done++;
        }
        Stats.RecordPaths(done, Stopwatch.GetElapsedTime(t0).TotalMilliseconds, _pathRequests.Count);
    }

    private readonly List<int> _retry = new();

    /// <summary>Remet en file les demandes échouées (appelé une fois par seconde de jeu).</summary>
    private void FlushRetries()
    {
        foreach (int i in _retry) RequestPath(i);
        _retry.Clear();
    }

    // ------------------------------------------------------------------ sauvegarde des chemins

    internal void WritePaths(BinaryWriter w)
    {
        for (int i = 0; i < Workers.Count; i++)
        {
            if (Workers.Role[i] != Role.Digger) continue;
            w.Write(Workers.NeedsPath[i]); w.Write(Workers.PathPos[i]); w.Write(Workers.Path[i].Count);
            foreach (int c in Workers.Path[i]) w.Write(c);
        }
        foreach (var list in new[] { _pathRequests.ToArray(), _retry.ToArray() })
        {
            w.Write(list.Length);
            foreach (int i in list) w.Write(i);
        }
    }

    internal void ReadPaths(BinaryReader r)
    {
        for (int i = 0; i < Workers.Count; i++)
        {
            if (Workers.Role[i] != Role.Digger) continue;
            Workers.NeedsPath[i] = r.ReadBoolean(); Workers.PathPos[i] = r.ReadInt32();
            int n = r.ReadInt32();
            Workers.Path[i].Clear();
            for (int k = 0; k < n; k++) Workers.Path[i].Add(r.ReadInt32());
        }
        for (int n = r.ReadInt32(); n > 0; n--) { int i = r.ReadInt32(); _pathRequests.Enqueue(i); _pathQueued[i] = true; }
        for (int n = r.ReadInt32(); n > 0; n--) _retry.Add(r.ReadInt32());
    }
}
