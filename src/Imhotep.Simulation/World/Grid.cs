namespace Imhotep.Simulation.World;

/// <summary>
/// Grille logique cartésienne multi-niveaux. L'isométrie n'existe qu'à l'affichage.
/// Niveau 0 = surface, niveau 1 = souterrain. Les liens (puits, rampes, escaliers)
/// relient des cases de niveaux différents et sont utilisés par le pathfinding.
/// </summary>
public sealed class Grid
{
    public const int Surface = 0;
    public const int Underground = 1;

    public readonly int Width;
    public readonly int Height;
    public readonly int Levels;
    public readonly Terrain[] Cells;

    /// <summary>Liens verticaux : index de case → index de case (bidirectionnel).</summary>
    public readonly Dictionary<int, int> Links = new();

    /// <summary>Incrémenté à chaque modification d'un niveau (invalidation des caches de chemins).</summary>
    public readonly int[] LevelVersion;

    public Grid(int width, int height, int levels)
    {
        Width = width;
        Height = height;
        Levels = levels;
        Cells = new Terrain[width * height * levels];
        LevelVersion = new int[levels];
    }

    public int CellsPerLevel => Width * Height;

    public int Index(int x, int y, int level) => level * Width * Height + y * Width + x;

    public (int X, int Y, int Level) Coords(int index)
    {
        int level = index / CellsPerLevel;
        int rest = index - level * CellsPerLevel;
        return (rest % Width, rest / Width, level);
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public Terrain Get(int x, int y, int level) => Cells[Index(x, y, level)];

    public void Set(int x, int y, int level, Terrain t)
    {
        Cells[Index(x, y, level)] = t;
        LevelVersion[level]++;
    }

    public bool Walkable(int x, int y, int level) => InBounds(x, y) && Get(x, y, level).IsWalkable();

    public void AddLink(int a, int b)
    {
        Links[a] = b;
        Links[b] = a;
    }

    public void Fill(int x0, int y0, int x1, int y1, int level, Terrain t)
    {
        for (int y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
                Cells[Index(x, y, level)] = t;
        LevelVersion[level]++;
    }
}
