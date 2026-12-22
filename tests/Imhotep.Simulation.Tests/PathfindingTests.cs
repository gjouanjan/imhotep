using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

public class PathfindingTests
{
    private static Grid OpenGrid(int w = 20, int h = 20)
    {
        var g = new Grid(w, h, 2);
        g.Fill(0, 0, w - 1, h - 1, Grid.Surface, Terrain.Sand);
        g.Fill(0, 0, w - 1, h - 1, Grid.Underground, Terrain.Rock);
        return g;
    }

    [Fact]
    public void AStar_contourne_un_mur()
    {
        var g = OpenGrid();
        g.Fill(10, 0, 10, 18, Grid.Surface, Terrain.Water); // mur avec un passage en bas
        var astar = new AStar(g);
        var path = new List<int>();
        Assert.True(astar.FindPath(g.Index(2, 2, 0), g.Index(17, 2, 0), path));
        Assert.Equal(g.Index(17, 2, 0), path[^1]);
        Assert.Contains(path, c => g.Coords(c) is (10, 19, 0)); // passe par l'unique ouverture
        Assert.DoesNotContain(path, c => !g.Cells[c].IsWalkable());
    }

    [Fact]
    public void AStar_renvoie_faux_si_inaccessible()
    {
        var g = OpenGrid();
        g.Fill(10, 0, 10, 19, Grid.Surface, Terrain.Water);
        Assert.False(new AStar(g).FindPath(g.Index(2, 2, 0), g.Index(17, 2, 0), new List<int>()));
    }

    [Fact]
    public void AStar_passe_par_le_puits_pour_changer_de_niveau()
    {
        var g = OpenGrid();
        g.Set(5, 5, Grid.Surface, Terrain.Shaft);
        g.Set(5, 5, Grid.Underground, Terrain.Shaft);
        g.Fill(6, 5, 12, 5, Grid.Underground, Terrain.Gallery);
        g.AddLink(g.Index(5, 5, 0), g.Index(5, 5, 1));
        var path = new List<int>();
        Assert.True(new AStar(g).FindPath(g.Index(1, 1, 0), g.Index(12, 5, 1), path));
        int down = path.FindIndex(c => g.Coords(c).Level == 1);
        Assert.True(down > 0);
        Assert.Equal(g.Index(5, 5, 0), path[down - 1]);
        Assert.Equal(g.Index(5, 5, 1), path[down]);
    }

    [Fact]
    public void FlowField_descend_jusqu_a_la_cible_et_se_met_a_jour()
    {
        var g = OpenGrid();
        var field = new FlowField(g, 0, new[] { 3 * 20 + 15 }, "test");
        int x = 1, y = 17, steps = 0;
        while (field.Next(x, y, out int nx, out int ny)) { x = nx; y = ny; steps++; Assert.True(steps < 100); }
        Assert.Equal((15, 3), (x, y));
        Assert.Equal(1, field.RebuildCount);

        g.Fill(14, 0, 14, 10, Grid.Surface, Terrain.Water); // la carte change : le champ doit se reconstruire
        Assert.True(field.Distance(1, 17) > 0);
        Assert.Equal(2, field.RebuildCount);
    }

    [Fact]
    public void FlowField_prefere_la_piste_sans_faire_de_grand_detour()
    {
        var g = OpenGrid();
        g.Fill(0, 12, 19, 12, Grid.Surface, Terrain.Road);
        int OnRoad(int row)
        {
            var field = new FlowField(g, 0, new[] { row * 20 + 18 }, "test");
            int x = 1, y = row, n = 0;
            while (field.Next(x, y, out int nx, out int ny)) { x = nx; y = ny; if (y == 12) n++; }
            Assert.Equal((18, row), (x, y));
            return n;
        }
        Assert.True(OnRoad(10) > 8, "deux cases plus loin, la piste vaut le détour");
        Assert.Equal(0, OnRoad(1)); // trop loin : on coupe par le sable
    }
}
