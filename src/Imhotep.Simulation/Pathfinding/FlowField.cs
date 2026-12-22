using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Pathfinding;

/// <summary>
/// Champ de flux vers un ensemble de cases cibles d'un même niveau.
/// Un seul calcul (Dijkstra inversé) sert à tous les agents qui vont au même endroit :
/// c'est ce qui permet à des centaines de porteurs de circuler pour un coût quasi nul.
/// Recalculé automatiquement quand le niveau de la grille change.
/// </summary>
public sealed class FlowField
{
    public const int Unreachable = int.MaxValue;

    private readonly Grid _grid;
    private readonly int _level;
    private readonly int[] _targets;
    private readonly int[] _dist;
    private int _builtForVersion = -1;

    private static readonly (int dx, int dy, int cost)[] Neighbours =
    {
        (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10),
        (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14),
    };

    public string Name { get; }
    public int RebuildCount { get; private set; }

    public FlowField(Grid grid, int level, IEnumerable<int> targetCellsXY, string name)
    {
        _grid = grid;
        _level = level;
        _targets = targetCellsXY.ToArray();
        _dist = new int[grid.CellsPerLevel];
        Name = name;
    }

    /// <summary>Distance (×10 par case de sable, moins sur la piste) de la case (x, y) à la cible la plus proche.</summary>
    public int Distance(int x, int y)
    {
        EnsureBuilt();
        return _dist[y * _grid.Width + x];
    }

    /// <summary>Case suivante (x, y) en descendant le champ ; false si déjà arrivé ou inaccessible.</summary>
    public bool Next(int x, int y, out int nx, out int ny)
    {
        EnsureBuilt();
        nx = x; ny = y;
        int best = _dist[y * _grid.Width + x];
        if (best == 0 || best == Unreachable) return false;
        foreach (var (dx, dy, _) in Neighbours)
        {
            int tx = x + dx, ty = y + dy;
            if (!_grid.InBounds(tx, ty)) continue;
            if (dx != 0 && dy != 0 && (!_grid.Walkable(x + dx, y, _level) || !_grid.Walkable(x, y + dy, _level)))
                continue;
            int d = _dist[ty * _grid.Width + tx];
            if (d < best) { best = d; nx = tx; ny = ty; }
        }
        return nx != x || ny != y;
    }

    private void EnsureBuilt()
    {
        if (_builtForVersion == _grid.LevelVersion[_level]) return;
        Build();
    }

    private void Build()
    {
        Array.Fill(_dist, Unreachable);
        var open = new PriorityQueue<int, int>();
        foreach (int t in _targets)
        {
            _dist[t] = 0;
            open.Enqueue(t, 0);
        }
        int w = _grid.Width;
        while (open.Count > 0)
        {
            open.TryDequeue(out int cur, out int d);
            if (d > _dist[cur]) continue;
            int cx = cur % w, cy = cur / w;
            foreach (var (dx, dy, cost) in Neighbours)
            {
                int nx = cx + dx, ny = cy + dy;
                if (!_grid.Walkable(nx, ny, _level)) continue;
                if (dx != 0 && dy != 0 && (!_grid.Walkable(cx + dx, cy, _level) || !_grid.Walkable(cx, cy + dy, _level)))
                    continue;
                // Le champ part de l'arrivée : on paie la case que l'agent quitte pour entrer dans « cur ».
                int ni = ny * w + nx, nd = d + cost * _grid.Get(nx, ny, _level).Effort() / 100;
                if (nd < _dist[ni]) { _dist[ni] = nd; open.Enqueue(ni, nd); }
            }
        }
        _builtForVersion = _grid.LevelVersion[_level];
        RebuildCount++;
    }
}
