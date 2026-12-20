using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Pathfinding;

/// <summary>
/// A* sur grille 8 directions, multi-niveaux (suit les liens verticaux de la grille).
/// Les tableaux de travail sont réutilisés d'un appel à l'autre (marquage par génération)
/// pour ne rien allouer pendant la partie.
/// Prochaine étape prévue : découpage en régions (HPA*) pour les très longues distances.
/// </summary>
public sealed class AStar
{
    private const int StraightCost = 10;
    private const int DiagonalCost = 14;

    private readonly Grid _grid;
    private readonly int[] _g;
    private readonly int[] _parent;
    private readonly int[] _generation;
    private readonly bool[] _closed;
    private int _currentGeneration;
    private readonly PriorityQueue<int, int> _open = new();

    private static readonly (int dx, int dy, int cost)[] Neighbours =
    {
        (1, 0, StraightCost), (-1, 0, StraightCost), (0, 1, StraightCost), (0, -1, StraightCost),
        (1, 1, DiagonalCost), (1, -1, DiagonalCost), (-1, 1, DiagonalCost), (-1, -1, DiagonalCost),
    };

    /// <summary>Nombre de cases explorées par le dernier appel (statistique de profiling).</summary>
    public int LastExpanded { get; private set; }

    public AStar(Grid grid)
    {
        _grid = grid;
        int n = grid.Cells.Length;
        _g = new int[n];
        _parent = new int[n];
        _generation = new int[n];
        _closed = new bool[n];
    }

    /// <summary>
    /// Calcule un chemin de <paramref name="start"/> à <paramref name="goal"/> (index de cases).
    /// Le chemin rendu exclut la case de départ et inclut l'arrivée. Retourne false si aucun chemin.
    /// </summary>
    public bool FindPath(int start, int goal, List<int> result)
    {
        result.Clear();
        LastExpanded = 0;
        if (start == goal) return true;

        _currentGeneration++;
        _open.Clear();
        Touch(start);
        _g[start] = 0;
        _parent[start] = -1;
        _open.Enqueue(start, Heuristic(start, goal));

        while (_open.Count > 0)
        {
            int current = _open.Dequeue();
            if (_closed[current]) continue;
            _closed[current] = true;
            LastExpanded++;

            if (current == goal)
            {
                for (int c = goal; c != start; c = _parent[c]) result.Add(c);
                result.Reverse();
                return true;
            }

            var (cx, cy, level) = _grid.Coords(current);
            int gCurrent = _g[current];

            foreach (var (dx, dy, cost) in Neighbours)
            {
                int nx = cx + dx, ny = cy + dy;
                if (!_grid.Walkable(nx, ny, level)) continue;
                // Pas de coupe de coin en diagonale.
                if (dx != 0 && dy != 0 && (!_grid.Walkable(cx + dx, cy, level) || !_grid.Walkable(cx, cy + dy, level)))
                    continue;
                Relax(current, _grid.Index(nx, ny, level), gCurrent + cost, goal);
            }

            // Lien vertical (puits, rampe, escalier) : coût d'un pas fois 3.
            if (_grid.Links.TryGetValue(current, out int linked))
                Relax(current, linked, gCurrent + StraightCost * 3, goal);
        }
        return false;
    }

    private void Relax(int from, int to, int g, int goal)
    {
        Touch(to);
        if (_closed[to] || g >= _g[to]) return;
        _g[to] = g;
        _parent[to] = from;
        _open.Enqueue(to, g + Heuristic(to, goal));
    }

    private void Touch(int i)
    {
        if (_generation[i] == _currentGeneration) return;
        _generation[i] = _currentGeneration;
        _g[i] = int.MaxValue;
        _closed[i] = false;
    }

    /// <summary>Distance octile, plus un surcoût si l'arrivée est sur un autre niveau.</summary>
    private int Heuristic(int a, int b)
    {
        var (ax, ay, al) = _grid.Coords(a);
        var (bx, by, bl) = _grid.Coords(b);
        int dx = Math.Abs(ax - bx), dy = Math.Abs(ay - by);
        int h = StraightCost * (dx + dy) + (DiagonalCost - 2 * StraightCost) * Math.Min(dx, dy);
        return al == bl ? h : h + StraightCost * 3;
    }
}
