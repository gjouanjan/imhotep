using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>Pyramide à faces lisses : rocher naturel, rampe enroulée, granit et ravalement du sommet vers la base.</summary>
public class KheopsTests
{
    private readonly ITestOutputHelper _out;
    public KheopsTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Kheops_enferme_un_rocher_et_finit_en_pointe()
    {
        var plan = new MonumentPlan(TestData.Kheops, 100, 80);
        Assert.Equal(46, plan.Layers);
        Assert.Equal(8 * 4324 - 900 - 784, plan.TotalBlocks); // 8 × (1² + 2² + … + 23²), moins le rocher
        var blocks = plan.CreateBlocks(new Rng(1));
        var height = new Dictionary<(int, int), int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell, plan.BedrockAt(blocks.BX[i], blocks.BY[i])));
            height[cell] = blocks.Layer[i] + 1;
        }
        int granite = plan.IndexOfMaterial("granit_assouan");
        Assert.Equal(16, blocks.Material.Count(m => m == granite));
        // Même pente que la vraie : 146,6 m pour une demi-base de 115,15 m.
        var p = TestData.Kheops.Profile!;
        Assert.Equal(1.273, plan.Layers * p.CourseMeters / (23 * p.BlockMeters), 0.002);
    }

    [Fact]
    public void La_rampe_enroulee_monte_sans_trou_ni_marche_jusqu_aux_dernieres_assises()
    {
        var plan = new MonumentPlan(TestData.Kheops, 100, 80);
        var wrap = plan.Wrap!;
        var seen = new HashSet<(int, int)>();
        var (x, y) = (wrap.LandingX, wrap.LandingY);
        int top = 14;
        for (int c = 0; c < wrap.Columns.Count; c++)
        {
            var col = wrap.Columns[c];
            Assert.InRange(col.Top - top, 0, 1);
            top = col.Top;
            float d = MathF.Sqrt((col.X - x) * (col.X - x) + (col.Y - y) * (col.Y - y));
            Assert.True(d <= 1.8f, $"tronçon {c} : saut de {d:F2} tuiles");
            (x, y) = (col.X, col.Y);
            foreach (var (bx, by) in col.Cells)
            {
                Assert.True(seen.Add((bx, by)), $"tronçon {c} : case déjà prise");
                Assert.Equal(c, wrap.ColumnAt(bx, by));
                // Le remblai repose sur les gradins et ne recouvre pas les assises qu'il doit desservir.
                Assert.False(plan.Stages[0][col.Step < 0 ? col.Top : col.Top - 1].Covers(bx, by));
            }
        }
        _out.WriteLine($"{wrap.Columns.Count} tronçons, {wrap.Columns.Sum(c => c.Need)} paniers, {wrap.Columns.Sum(c => c.Volume)} blocs, sommet à {top}, faces {string.Join("", wrap.Columns.Select(c => c.Face).Distinct())}");
        Assert.InRange(top, 38, 43);
    }

    /// <summary>Le chantier entier, en tronçons qui se suivent et avancent en parallèle : aucun ne doit rester coincé, quelle que soit l'assise.</summary>
    [Fact]
    public void Le_chantier_de_Kheops_avance_a_toutes_les_assises()
    {
        float[] cuts = { 0f, 0.08f, 0.2f, 0.32f, 0.44f, 0.56f, 0.68f, 0.78f, 0.88f, 0.96f, 1f };
        var report = new string[cuts.Length - 1];
        Parallel.For(0, cuts.Length - 1, k =>
        {
            var sim = new Simulation(TestData.KheopsSite with { PrebuiltFraction = cuts[k] });
            int goal = (int)(cuts[k + 1] * sim.Blocks.Count), last = -1, idle = 0, minutes = 0;
            for (; sim.Blocks.PlacedCount < goal && idle < 15; minutes++)
            {
                last = sim.Blocks.PlacedCount;
                for (int t = 0; t < 1200; t++) sim.Step();
                idle = sim.Blocks.PlacedCount == last ? idle + 1 : 0;
            }
            report[k] = $"{cuts[k]:P0} à {cuts[k + 1]:P0} : {minutes} min, {sim.Blocks.PlacedCount}/{goal}{(idle > 0 ? ", COINCÉ à l'assise " + (sim.Site.CurrentCourse + 1) : "")}";
        });
        foreach (var line in report) _out.WriteLine(line);
        Assert.DoesNotContain(report, l => l.Contains("COINCÉ"));
    }

    [Fact]
    public void Kheops_finit_en_pointe_puis_est_lisse_du_sommet_vers_la_base()
    {
        var sim = new Simulation(TestData.KheopsSite with { PrebuiltFraction = 0.97f });
        long t = 0, placed = 0;
        bool saved = false;
        const long limit = 20L * 60 * 1200;
        while (!sim.IsComplete && t < limit)
        {
            sim.Step();
            t++;
            if (placed == 0 && sim.Site.AllPlaced) placed = t;
            if (t % (20 * 60) != 0) continue;
            if (t % (20 * 3600) == 0 || sim.Site.AllPlaced)
            {
                _out.WriteLine($"{t / 1200} min : {sim.Blocks.PlacedCount}/{sim.Blocks.Count}, assise {sim.Site.CurrentCourse + 1}, « {sim.CurrentPhase().phase.Name} », {sim.PlacementsLastMinute}/min, rampe {sim.Site.RampFillUnits()}, ravalement {sim.PolishLayer}");
                foreach (var d in sim.Diagnostics) _out.WriteLine("   · " + d);
            }
            if (!saved && sim.Site.AllPlaced && sim.PolishLayer < 30)
            {
                // Une sauvegarde en plein ravalement reprend à l'identique.
                saved = true;
                var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
                Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
                for (int k = 0; k < 400; k++) { sim.Step(); copy.Step(); t++; }
                Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
            }
            // Le lissage descend : jamais une pierre lisse sous un remblai.
            for (int b = 0; b < sim.Blocks.Count; b++)
                if (sim.Blocks.State[b] == BlockState.Finished) Assert.True(sim.Blocks.Layer[b] > sim.PolishLayer - 3 && !sim.Site.RampCovers(sim.Blocks.BX[b], sim.Blocks.BY[b], sim.Blocks.Layer[b] + 1));
        }
        _out.WriteLine($"Posé en {placed / 1200} min, achevé en {t / 1200} min de jeu");
        Assert.True(sim.IsComplete, $"inachevé : {sim.Blocks.PlacedCount}/{sim.Blocks.Count}, assise {sim.Site.CurrentCourse}, ravalement {sim.PolishLayer}, rampe {sim.Site.RampFillUnits()}");
        Assert.True(saved);
        for (int i = 0; i < sim.Blocks.Count; i++) Assert.Equal(sim.Blocks.Casing[i] ? BlockState.Finished : BlockState.Placed, sim.Blocks.State[i]);
        for (int k = 0; k < 20 * 90; k++) sim.Step(); // les derniers redescendent
        Assert.DoesNotContain(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.Role[i] != Role.RampBuilder && sim.IsWorkerOnMonument(i));
        Assert.Equal("acheve", sim.CurrentPhase().phase.Id);
        Assert.True(sim.DigPlan.All(c => sim.Grid.Cells[c] == Terrain.Gallery), "la chambre souterraine doit être creusée");
    }

    [Fact]
    public void Une_rampe_enroulee_trop_basse_est_refusee()
    {
        var json = TestData.MonumentJson("kheops").Replace("\"depart_assise\": 14", "\"depart_assise\": 4");
        var e = Assert.Throws<MonumentDefinitionException>(() => MonumentDefinition.FromJson(json));
        Assert.Contains(e.Errors, m => m.Contains("enveloppante"));
    }
}
