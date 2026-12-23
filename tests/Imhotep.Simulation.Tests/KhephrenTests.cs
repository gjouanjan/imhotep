using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>Khéphren : une pente raide à grain fin, un pied de granit, et quatre arêtes à ramener vers la même pointe.</summary>
public class KhephrenTests
{
    private readonly ITestOutputHelper _out;
    public KhephrenTests(ITestOutputHelper output) => _out = output;

    /// <summary>Chantier à quelques pierres de la fin d'une assise, le joueur à sa tête, sans défaut dans les murs.</summary>
    private static Simulation Before(int courses, bool player = true, float drift = 2f)
    {
        var def = TestData.Khephren;
        def.Flaws!.Chance = 0;
        def.Demands!.Clear();
        def.Edges!.Drift = new[] { drift, drift };
        var plan = new MonumentPlan(def, 100, 60);
        var sim = new Simulation(TestData.KhephrenSite with { Monument = def, Supplied = true, PrebuiltFraction = (plan.CourseStart[courses] - 6f) / plan.TotalBlocks });
        if (player) sim.LetPlayerDecide();
        return sim;
    }

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 1_500_000)
    {
        for (int t = 0; t < ticks && !stop(); t++)
        {
            if (sim.FleetAwaitsOrders) sim.OrderFleet(4);
            sim.Step();
        }
        Assert.True(stop(), "rien n'est arrivé : " + string.Join(" | ", sim.Diagnostics));
    }

    [Fact]
    public void Les_mesures_sont_celles_de_Gizeh()
    {
        var def = TestData.Khephren;
        var (plan, f, p) = (new MonumentPlan(def, 100, 60), def.Faces!, def.Profile!);
        var height = new Dictionary<(int, int), int>();
        var blocks = plan.CreateBlocks(new Rng(1));
        int granite = plan.MaterialKeys.ToList().IndexOf("granit_assouan");
        for (int i = 0; i < blocks.Count; i++)
        {
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell)); // chaque bloc repose sur un autre
            height[cell] = blocks.Layer[i] + 1;
            Assert.Equal(blocks.Layer[i] == 0 && blocks.Casing[i], blocks.Material[i] == granite); // granit au pied du parement, et là seulement
        }
        Assert.Equal(215.3, (def.Base.Width - 2 * f.Start / (double)f.Grain) * p.BlockMeters, 0.3);
        Assert.Equal(143.5, f.HeightFor(def.Base.Width, 0) * p.CourseMeters, 0.5);
        Assert.Equal(53.17, Math.Atan(p.CourseMeters / (f.Steep / (double)f.Grain * p.BlockMeters)) * 180 / Math.PI, 0.2);
        Assert.Equal(45, plan.Layers);
        Assert.False(f.CanBend);
    }

    [Fact]
    public void Les_salles_tiennent_dans_la_roche_et_la_pyramide()
    {
        var def = TestData.Khephren;
        var (f, p) = (def.Faces!, def.Profile!);
        foreach (var r in p.Rooms)
            foreach (var (y, z) in new[] { (r.Y0, r.Z0), (r.Y1, r.Z1), (r.Y0, r.Z0 + r.Height), (r.Y1, r.Z1 + r.Height) })
            {
                Assert.True(z > -p.Below, r.Name);
                float half = (def.Base.Width / 2f - (f.Start + z / p.CourseMeters * f.Steep) / f.Grain) * p.BlockMeters;
                if (z > 0 && !r.Dug) Assert.True(Math.Abs(y) <= half + 6f, $"{r.Name} sort de la face");
            }
        Assert.True(new Simulation(TestData.KhephrenSite).HasShaft);
    }

    [Fact]
    public void Le_plateau_garde_sa_paroi_au_nord_et_a_l_ouest()
    {
        var sim = new Simulation(TestData.KhephrenSite);
        int gap = sim.Config.Monument.Groundwork!.Terrace!.Gap, x0 = sim.Plan.TileX0 - gap, y0 = sim.Plan.TileY0 - gap;
        Assert.Equal(Terrain.Rock, sim.Grid.Get(sim.Plan.TileX0, y0, Grid.Surface));
        Assert.Equal(Terrain.Rock, sim.Grid.Get(x0, sim.Plan.TileY0, Grid.Surface));
        Assert.NotEqual(Terrain.Rock, sim.Grid.Get(x0, sim.Site.EntryY, Grid.Surface)); // la rampe passe
    }

    /// <summary>Rien ne monte avant l'ordre ; chaque ordre tient ce que l'écran annonce, et la sauvegarde garde tout.</summary>
    [Theory, InlineData(EdgeOrder.Redo), InlineData(EdgeOrder.Turn), InlineData(EdgeOrder.Leave)]
    public void Les_aretes_attendent_un_ordre(EdgeOrder order)
    {
        var sim = Before(19);
        Until(sim, () => sim.EdgesAwaitOrders);
        Assert.Equal(19, sim.EdgeCheck);
        Assert.Equal(9, sim.CoursesToNextSight);
        int placed = sim.Blocks.PlacedCount;
        for (int t = 0; t < 400; t++) sim.Step();
        Assert.Equal(placed, sim.Blocks.PlacedCount);
        float miss = sim.EdgeMiss, announced = sim.EdgeMissAfter(order);
        Assert.True(miss > 5 && sim.EdgeBlocks > 100);
        Assert.True(sim.OrderEdges(order));
        Assert.False(sim.OrderEdges(order));
        switch (order)
        {
            case EdgeOrder.Redo: Assert.Equal(announced, sim.EdgeMiss, 0.01f); Assert.Equal(miss - 3, sim.EdgeMiss, 0.01f); break;
            case EdgeOrder.Turn: Assert.Equal(miss, sim.EdgeMiss); Assert.Equal(8, sim.CoursesToTurn); break;
            default: Assert.Equal(miss, sim.EdgeMiss); Assert.Equal(0, sim.CoursesToTurn); break;
        }
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        copy.AttachSkills(TestData.KhephrenSkills);
        foreach (var s in new[] { sim, copy }) for (int t = 0; t < 4000; t++) s.Step();
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
        Until(sim, () => sim.Blocks.PlacedCount > placed + 20);
    }

    [Fact]
    public void Sans_ordre_le_contremaitre_fait_tourner_les_faces()
    {
        var sim = Before(19);
        Until(sim, () => sim.EdgesAwaitOrders);
        Until(sim, () => !sim.EdgesAwaitOrders);
        Assert.Equal(8, sim.CoursesToTurn);
        Assert.Contains(sim.Register, e => e.Kind == SiteEventKind.EdgesOrdered && e.B == (int)EdgeOrder.Turn + Simulation.ByForeman);
        // Sans joueur, rien n'attend : c'est ce que l'on mesure sur la vraie pyramide.
        var alone = Before(19, player: false);
        Until(alone, () => alone.CoursesToTurn == 8);
        Assert.False(alone.EdgesAwaitOrders);
    }

    /// <summary>Près de la pointe, il ne reste plus assez d'assises pour tout rattraper.</summary>
    [Fact]
    public void Tourner_rattrape_moins_pres_de_la_pointe()
    {
        var (low, high) = (Before(19), Before(37));
        Until(low, () => low.EdgesAwaitOrders);
        Until(high, () => high.EdgesAwaitOrders);
        Assert.Equal(6.4f, low.EdgeMiss - low.EdgeMissAfter(EdgeOrder.Turn), 0.01f);
        Assert.Equal(6.4f, high.EdgeMiss - high.EdgeMissAfter(EdgeOrder.Turn), 0.01f);
        Assert.Equal(8, high.CoursesToNextSight); // aucune autre visée avant la pointe
        Assert.True(high.EdgeBlocks < low.EdgeBlocks);
    }

    [Fact]
    public void Le_roi_voit_si_les_aretes_se_rejoignent()
    {
        foreach (var (drift, good) in new[] { (0.05f, true), (4f, false) })
        {
            var sim = Before(44, player: false, drift: drift);
            Until(sim, () => sim.Site.AllPlaced);
            var j = Judgement.SoFar(sim)!;
            Assert.NotNull(j.EdgeMiss);
            _out.WriteLine($"dérive {drift} : {j.EdgeMiss} cm");
            if (!good) { sim = Before(37, player: true, drift: 4f); Until(sim, () => sim.EdgesAwaitOrders); j = Judgement.SoFar(sim)!; Assert.True(j.EdgeMiss > 8); }
            Assert.Contains(j.Lines(), l => l.Name == "Arêtes au sommet" && l.Good == good);
        }
    }

    [Fact]
    public void Kheops_est_achevee_a_sa_vraie_distance()
    {
        var sim = new Simulation(TestData.KhephrenSite);
        var around = Surroundings.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "abords", "khephren.json")), sim);
        var kheops = around.Neighbours.Single(n => n.Monument == "kheops");
        Assert.Equal((230.3f, 146.6f), (kheops.BaseMeters, kheops.HeightMeters));
        Assert.True(kheops.X > 0 && kheops.Y < 0); // au nord-est
        Assert.InRange(Math.Sqrt(kheops.X * kheops.X + kheops.Y * kheops.Y) * 10, 450, 520);
    }

    [Fact]
    public void Les_deux_demandes_du_roi_arrivent_a_leur_heure()
    {
        var def = TestData.Khephren;
        var plan = new MonumentPlan(def, 100, 60);
        var sim = new Simulation(TestData.KhephrenSite with { Supplied = true, PrebuiltFraction = (plan.CourseStart[14] + 1f) / plan.TotalBlocks });
        sim.LetPlayerDecide();
        sim.Step();
        int asked = sim.PendingDemand;
        Assert.Equal("statues", sim.Demands[asked].Id);
        Assert.True(sim.AnswerDemand(asked, 0));
        Until(sim, () => sim.MenAway >= 150);
        Assert.Contains("mon visage", Judgement.SoFar(sim)!.KingOnDemands);
        var end = new Simulation(TestData.KhephrenSite with { Supplied = true, PrebuiltFraction = 1f });
        end.LetPlayerDecide();
        end.Step();
        Assert.True(end.TemplePending);
        Assert.Equal("temple", end.Demands[end.PendingDemand].Id);
    }

    /// <summary>Le chantier entier en tronçons parallèles : aucune assise ne doit rester coincée.</summary>
    [Fact]
    public void Le_chantier_avance_a_toutes_les_assises()
    {
        float[] cuts = { 0f, 0.05f, 0.15f, 0.27f, 0.39f, 0.51f, 0.63f, 0.75f, 0.86f, 0.95f, 1f };
        var report = new string[cuts.Length - 1];
        Parallel.For(0, cuts.Length - 1, k =>
        {
            var sim = new Simulation(TestData.KhephrenSite with { PrebuiltFraction = cuts[k] });
            int goal = (int)(cuts[k + 1] * sim.Blocks.Count), idle = 0, minutes = 0;
            for (; sim.Blocks.PlacedCount < goal && idle < 30; minutes++)
            {
                var last = (sim.Blocks.PlacedCount, sim.GroundVersion, sim.DugCells, sim.Site.RampFillUnits());
                for (int t = 0; t < 1200; t++) sim.Step();
                idle = last == (sim.Blocks.PlacedCount, sim.GroundVersion, sim.DugCells, sim.Site.RampFillUnits()) ? idle + 1 : 0;
            }
            report[k] = $"{cuts[k]:P0} à {cuts[k + 1]:P0} : {minutes} min, {sim.Blocks.PlacedCount}/{goal}, {sim.Rescues} dégagements{(idle > 0 || sim.Rescues > 0 ? ", COINCÉ à l'assise " + (sim.Site.CurrentCourse + 1) + " " + string.Join(" | ", sim.Diagnostics) : "")}";
        });
        foreach (var line in report) _out.WriteLine(line);
        Assert.DoesNotContain(report, l => l.Contains("COINCÉ"));
    }
}
