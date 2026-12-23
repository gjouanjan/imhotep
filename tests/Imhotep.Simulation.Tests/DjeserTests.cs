using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>Djéser à l'échelle réelle : mêmes mètres que Khéops, trois projets successifs, équipes selon le poids.</summary>
public class DjeserTests
{
    private readonly ITestOutputHelper _out;
    public DjeserTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Les_trois_projets_ont_leurs_vraies_dimensions()
    {
        const float block = 5.007f, course = 3.187f;
        var plan = new MonumentPlan(TestData.Djeser, 128, 128);
        Assert.Equal(block, plan.Definition.BlockMeters);
        Assert.Equal(4800, plan.TotalBlocks);
        // Largeur est-ouest, profondeur nord-sud et hauteur, en mètres, d'après Lauer.
        (float w, float d, float h)[] real = { (63, 63, 8.4f), (85.5f, 77, 42), (121, 109, 62) };
        for (int s = 0; s < 3; s++)
        {
            var ground = plan.Stages[s][0];
            Assert.InRange((ground.X1 - ground.X0) * block, real[s].w - 5, real[s].w + 5);
            Assert.InRange((ground.Y1 - ground.Y0) * block, real[s].d - 5, real[s].d + 5);
            Assert.InRange(plan.Stages[s].Count * course, real[s].h - 2, real[s].h + 2);
        }
        Assert.Equal(TestData.Kheops.BlockMeters, plan.Definition.BlockMeters);
    }

    /// <summary>Le chantier entier, en trois tronçons menés de front : chacun part d'une pyramide déjà en partie bâtie.</summary>
    [Fact]
    public void Le_chantier_avance_sans_attelage_coince() =>
        Parallel.Invoke(() => Build(1234, 0f, 0.35f), () => Build(7, 0.3f, 0.7f), () => Build(99, 0.65f, 1f));

    private void Build(uint seed, float from, float to)
    {
        var sim = new Simulation(TestData.DjeserSite(seed, from));
        int goal = (int)(to * sim.Blocks.Count), placed = -1, ramp = -1, ground = -1;
        float pit = -1;
        double last = 0;
        while (to < 1f ? sim.Blocks.PlacedCount < goal : !sim.IsComplete)
        {
            sim.Step();
            // Élever ou démonter la rampe entre deux projets, préparer le terrain, creuser le puits : c'est aussi avancer.
            if (sim.Blocks.PlacedCount != placed || sim.Site.RampVersion != ramp || sim.GroundVersion != ground || !sim.PitReady && sim.PitProgress != pit) { ground = sim.GroundVersion; pit = sim.PitProgress; placed = sim.Blocks.PlacedCount; ramp = sim.Site.RampVersion; last = sim.GameSeconds; }
            Assert.True(sim.GameSeconds - last < 2500, $"plus rien depuis 2 500 s : {placed}/{sim.Blocks.Count}, assise {sim.Site.CurrentCourse}");
        }
        _out.WriteLine($"graine {seed}, de {from:P0} à {to:P0} : {sim.GameSeconds:F0} s de simulation, {sim.SiteSeconds / 3600:F0} h de chantier");
    }

    [Fact]
    public void Un_budget_par_image_etale_le_retard_sans_changer_le_chantier()
    {
        var steady = new Simulation(TestData.DjeserSite(7));
        var busy = new Simulation(TestData.DjeserSite(7));
        steady.Speed = busy.Speed = 280;
        for (int k = 0; k < 60; k++) steady.Advance(1 / 60.0);
        busy.Advance(1 / 60.0, 0);
        Assert.Equal(1, busy.Tick);                 // au moins un pas, quel que soit le budget
        while (busy.Tick < steady.Tick) busy.Advance(1 / 60.0, 0);
        Assert.Equal(Save.SaveSystem.StateHash(steady), Save.SaveSystem.StateHash(busy));
    }
}
