using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;
using Xunit;

namespace Imhotep.Simulation.Tests;

/// <summary>Le port de Dahchour : un bassin fermé de murs, où l'on n'entre que par la porte et par le fleuve.</summary>
public class HarbourTests
{
    private static MonumentDefinition Bent() => MonumentDefinition.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "monuments", "rhomboidale.json")));

    [Fact]
    public void Le_bassin_a_les_mesures_de_la_fouille()
    {
        var site = new Simulation(new SimConfig { Monument = Bent() }.WithMonumentCrew()).Site;
        var b = site.BasinTiles!.Value;
        Assert.InRange((site.NileX0 - site.BasinWallX) * 10, 140, 155);       // 145 m d'est en ouest, quai compris
        Assert.InRange((b.Y1 - b.Y0 + 1) * 10, 85, 100);                      // 95 m du nord au sud
        Assert.Equal(140, (site.Causeway!.Value.X1 - site.Causeway.Value.X0 + 1) * 10);
    }

    [Fact]
    public void La_chaussee_haute_relie_le_temple_bas_a_la_pyramide()
    {
        var sim = new Simulation(new SimConfig { Monument = Bent() }.WithMonumentCrew());
        var (site, line) = (sim.Site, sim.Site.UpperCauseway);
        float length = 0;
        for (int k = 1; k < line.Count; k++) length += 10 * MathF.Sqrt(MathF.Pow(line[k].X - line[k - 1].X, 2) + MathF.Pow(line[k].Y - line[k - 1].Y, 2));
        Assert.InRange(length, 695, 715);                                      // 704 m
        Assert.Equal(site.Forecourt!.Value.X0, line[0].X);
        Assert.InRange(line[^1].X, sim.Plan.TileX0 + sim.Plan.TileW - 1.5f, sim.Plan.TileX0 + sim.Plan.TileW + 1.5f); // face au côté est
        Assert.InRange(line[^1].Y, sim.Plan.TileY0 - 7f, sim.Plan.TileY0 - 4f); // au mur nord de l'enceinte
        Assert.All(line, p => Assert.Equal(Terrain.Building, sim.Grid.Get((int)p.X, (int)p.Y - (p == line[^1] ? 1 : 0), Grid.Surface)));
    }

    [Fact]
    public void Le_chaland_entre_par_le_fleuve_et_personne_ne_traverse_les_murs()
    {
        var sim = new Simulation(new SimConfig { Monument = Bent(), Seed = 42, PrebuiltFraction = 0.6f }.WithMonumentCrew());
        var site = sim.Site;
        bool docked = false, left = false, hauled = false;
        for (int t = 0; t < 60 * 60 * sim.Config.TickRate && !(docked && left && hauled); t++)
        {
            sim.Step();
            int x = (int)site.BoatX, y = (int)MathF.Floor(site.BoatY);
            if (site.Boat != BoatState.Away && sim.Grid.InBounds(x, y)) Assert.Equal(Terrain.Water, sim.Grid.Get(x, y, Grid.Surface));
            docked |= site.Boat == BoatState.Docked;
            left |= docked && site.Boat == BoatState.Away;
            for (int s = 0; s < sim.Sledges.Count; s++)
            {
                var (sx, sy) = ((int)sim.Sledges.X[s], (int)sim.Sledges.Y[s]);
                // Le mur occupe la moitié est de sa case.
                if (sim.Sledges.X[s] > site.BasinWallX + 0.5f && sx == site.BasinWallX && sy >= site.QuayTiles.Y0 - 1 && sy <= site.QuayTiles.Y1 + 1) Assert.InRange(sy, site.BasinGate.First, site.BasinGate.Last);
                hauled |= sx < site.BasinWallX && sim.Sledges.X[s] > site.BasinWallX - 3 && sim.Sledges.Block[s] >= 0;
            }
        }
        Assert.True(docked && hauled, "le chaland accoste et les pierres sortent du port");
        Assert.True(left, "le chaland repart");
    }

    /// <summary>Une partie commencée avant le bassin garde son quai au bord du fleuve.</summary>
    [Fact]
    public void Sans_bassin_le_quai_borde_le_fleuve()
    {
        var def = Bent();
        (def.Basin, def.RiverGap) = (null, 85);
        var sim = new Simulation(new SimConfig { Monument = def }.WithMonumentCrew());
        Assert.Null(sim.Site.BasinTiles);
        Assert.Equal(sim.Site.NileX0 - 1, sim.Site.QuayTiles.X1);
        var s = Surroundings.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "abords", "rhomboidale.json")), sim).Fitted();
        Assert.True(s.Places.Count >= 12);
    }
}
