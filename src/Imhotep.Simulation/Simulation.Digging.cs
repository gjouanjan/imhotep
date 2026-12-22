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
        if (DigPlanNext >= DigPlan.Count) { w.State[i] = WorkerState.Idle; w.Task[i] = -1; return; }
        w.Task[i] = DigPlanNext++;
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
            case WorkerState.Walking:
                if (Move(w, i, w.Speed[i], dt)) StartDigTask(i);
                break;
            case WorkerState.ToFace:
            case WorkerState.ToDump:
                if (w.NeedsPath[i]) break; // en attente d'un calcul A*
                if (FollowPath(i, dt))
                {
                    if (w.State[i] == WorkerState.ToDump) { w.State[i] = WorkerState.Dumping; w.Timer[i] = 0.8f; }
                    else if (IsNextTo(i, DigPlan[w.Task[i]])) { w.State[i] = WorkerState.Digging; w.Timer[i] = 2.5f; }
                    else { w.State[i] = WorkerState.Idle; w.Timer[i] = 1f; } // front pas encore accessible : attente au puits
                }
                break;
            case WorkerState.Digging:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    var (x, y, l) = Grid.Coords(DigPlan[w.Task[i]]);
                    if (Grid.Get(x, y, l) == Terrain.Rock) Grid.Set(x, y, l, Terrain.Gallery);
                    w.Carry[i] = -2;
                    w.State[i] = WorkerState.ToDump;
                    RequestPath(i);
                }
                break;
            case WorkerState.Dumping:
                if ((w.Timer[i] -= dt) <= 0)
                {
                    w.Carry[i] = -1;
                    Site.Rubble++; // les déblais des galeries servent aussi à remblayer la rampe
                    if (w.PendingRole[i] != NoPendingRole) { w.Task[i] = -1; ApplyRole(i, (Role)w.PendingRole[i]); }
                    else StartDigTask(i);
                }
                break;
            case WorkerState.Idle:
                if (w.Level[i] == Grid.Surface && w.PendingRole[i] != NoPendingRole) { ApplyRole(i, (Role)w.PendingRole[i]); break; }
                if (w.Task[i] >= 0 && (w.Timer[i] -= dt) <= 0) { w.State[i] = WorkerState.ToFace; RequestPath(i); }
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
            // Front pas encore accessible : on attend au pied du puits plutôt qu'en surface.
            if (goal < 0) goal = Grid.Index(ShaftX, ShaftY, Grid.Underground);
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
}
