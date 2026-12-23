using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>La pyramide à deux pentes : sa forme, le choix du joueur en plein chantier, et ce que ce choix coûte.</summary>
public class RhomboidaleTests
{
    private readonly ITestOutputHelper _out;
    public RhomboidaleTests(ITestOutputHelper output) => _out = output;

    /// <summary>Part du monument posée quand l'assise du coude commence.</summary>
    private static float AtBend
    {
        get { var plan = new MonumentPlan(TestData.Bent, 100, 60); return (plan.CourseStart[plan.Stages[^1][15].Index] + 0.5f) / plan.TotalBlocks; }
    }

    private static Simulation AtCheck(uint seed = 42, float risk = 0.3f, float flaws = 0f)
    {
        var def = TestData.Bent;
        def.Faces!.Risk = risk;
        def.Flaws!.Chance = flaws;
        var sim = new Simulation(TestData.BentSite with { Monument = def, PrebuiltFraction = AtBend, Seed = seed, Supplied = true });
        sim.LetPlayerDecide();
        return sim;
    }

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 900_000)
    {
        for (int t = 0; t < ticks && !stop(); t++)
        {
            if (sim.FleetAwaitsOrders) sim.OrderFleet(8);
            if (sim.FlawedCourse >= 0) sim.OrderFlaw(FlawOrder.Wedge);
            sim.Step();
        }
        Assert.True(stop(), "rien n'est arrivé : " + string.Join(" | ", sim.Diagnostics));
    }

    private static void EveryBlockRests(MonumentPlan plan, BlockStore blocks)
    {
        var height = new Dictionary<(int, int), int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell));
            height[cell] = blocks.Layer[i] + 1;
            Assert.Equal(i, plan.BlockIdAt(blocks.BX[i], blocks.BY[i], blocks.Layer[i]));
        }
    }

    [Fact]
    public void Les_deux_pentes_ont_les_vraies_mesures()
    {
        var def = TestData.Bent;
        var (plan, f, p) = (new MonumentPlan(def, 100, 60), def.Faces!, def.Profile!);
        EveryBlockRests(plan, plan.CreateBlocks(new Rng(1)));
        double Angle(int k) => Math.Atan(p.CourseMeters / (f.Slope(k) / (double)FacesDef.Unit * p.BlockMeters)) * 180 / Math.PI;
        Assert.Equal(189.43, def.Base.Width * p.BlockMeters, 1.5);
        Assert.Equal(47.04, f.Bend * p.CourseMeters, 1.0);
        Assert.Equal(104.71, f.HeightFor(def.Base.Width, f.Bend) * p.CourseMeters, 2.5);
        Assert.Equal(54.46, Angle(0), 1.0);
        Assert.Equal(43.37, Angle(20), 1.0);
        Assert.Equal(34, plan.Layers);
        // Le premier projet disparaît tout entier sous l'enveloppe.
        foreach (var c in plan.Stages[0]) Assert.True(plan.Stages[1][c.Layer].X0 < c.X0 && plan.Stages[1][c.Layer].X1 > c.X1);
    }

    [Fact]
    public void Les_salles_tiennent_dans_la_pyramide_et_dans_la_fosse()
    {
        var def = TestData.Bent;
        var (f, p) = (def.Faces!, def.Profile!);
        foreach (var r in p.Rooms)
            foreach (var (y, z) in new[] { (r.Y0, r.Z0), (r.Y1, r.Z1), (r.Y0, r.Z0 + r.Height), (r.Y1, r.Z1 + r.Height) })
            {
                Assert.True(z > -p.Below, r.Name);
                if (z > 0) Assert.True(Math.Abs(y) <= (def.Base.Width / 2f - f.Recess((int)(z / p.CourseMeters)) / (float)FacesDef.Unit) * p.BlockMeters + 2.5f, $"{r.Name} sort de la face");
            }
    }

    [Fact]
    public void Rien_ne_monte_avant_l_ordre_et_l_histoire_adoucit_sans_joueur()
    {
        var sim = AtCheck();
        Assert.True(sim.SlopeAwaitsOrders);
        int placed = sim.Blocks.PlacedCount;
        for (int t = 0; t < 40_000; t++) sim.Step();
        Assert.Equal(placed, sim.Blocks.PlacedCount);
        Assert.Contains(sim.Diagnostics, d => d.Contains("changement de pente"));

        var alone = new Simulation(TestData.BentSite with { PrebuiltFraction = AtBend });
        alone.Step();
        Assert.False(alone.SlopeAwaitsOrders);
        Assert.Equal((34, 15), (alone.Plan.Layers, alone.Config.Monument.Faces!.Bend));
    }

    [Fact]
    public void Garder_la_pente_refait_le_plan_sans_toucher_aux_pierres_posees()
    {
        var sim = AtCheck();
        int placed = sim.Blocks.PlacedCount, count = sim.Blocks.Count, version = sim.PlanVersion;
        var before = Enumerable.Range(0, placed).Select(b => (sim.Blocks.BX[b], sim.Blocks.BY[b], sim.Blocks.Layer[b], sim.Blocks.WeightTons[b], sim.Blocks.State[b])).ToList();
        var (courses, blocks) = sim.SlopeForecast(21);
        Assert.True(sim.OrderSlope(SlopeOrder.Keep));
        Assert.False(sim.OrderSlope(SlopeOrder.Keep)); // la question est close jusqu'au contrôle suivant
        Assert.Equal(before, Enumerable.Range(0, placed).Select(b => (sim.Blocks.BX[b], sim.Blocks.BY[b], sim.Blocks.Layer[b], sim.Blocks.WeightTons[b], sim.Blocks.State[b])));
        Assert.Equal((courses, placed + blocks), (sim.Plan.Layers, sim.Blocks.Count));
        Assert.True(sim.Blocks.Count > count && sim.PlanVersion > version);
        EveryBlockRests(sim.Plan, sim.Blocks);
        Until(sim, () => sim.Blocks.PlacedCount > placed + 20);
    }

    /// <summary>La partie enregistrée garde la pente choisie, et la suite est la même au bloc près.</summary>
    [Theory, InlineData(SlopeOrder.Soften), InlineData(SlopeOrder.Keep), InlineData(SlopeOrder.Shore)]
    public void Une_partie_rechargee_continue_de_meme(SlopeOrder order)
    {
        var sim = AtCheck();
        var waiting = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        waiting.AttachSkills(TestData.BentSkills);
        Assert.True(waiting.SlopeAwaitsOrders);
        foreach (var s in new[] { sim, waiting }) { Assert.True(s.OrderSlope(order)); for (int t = 0; t < 4000; t++) s.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(waiting));
        var after = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        after.AttachSkills(TestData.BentSkills);
        Assert.Equal((sim.Plan.Layers, sim.Blocks.Count, sim.BlocksToRework), (after.Plan.Layers, after.Blocks.Count, after.BlocksToRework));
        foreach (var s in new[] { sim, after }) for (int t = 0; t < 4000; t++) s.Step();
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(after));
    }

    [Fact]
    public void Etayer_fait_reprendre_le_sommet_et_rassure_le_sol()
    {
        var sim = AtCheck();
        int zone = sim.ShoringBlocks;
        Assert.True(sim.OrderSlope(SlopeOrder.Shore));
        Assert.Equal(zone, sim.BlocksToRework);
        Assert.True(sim.SettlingChance(true) < sim.SettlingChance(false) / 2);
        int c = sim.Site.CurrentCourse;
        Until(sim, () => sim.BlocksToRework == 0);
        Until(sim, () => sim.Site.CurrentCourse > c);
    }

    /// <summary>Le sol cède : une assise se fend, le sommet penche, des hommes sont blessés, puis le chantier reprend. La même question revient plus haut.</summary>
    [Fact]
    public void Le_sol_cede_et_le_chantier_s_en_remet()
    {
        var sim = AtCheck(risk: 1f);
        sim.OrderSlope(SlopeOrder.Keep);
        Until(sim, () => sim.Settlings > 0);
        Assert.True(sim.BlocksToRework > 0);
        Until(sim, () => sim.Settlings == 0 || sim.BlocksToRework == 0);
        var j = Judgement.SoFar(sim)!;
        Assert.Equal((sim.Settlings, sim.Register.Sum(e => e.Kind is SiteEventKind.Settled or SiteEventKind.RopeBroken or SiteEventKind.RampSlumped ? e.B : 0)), (j.Settlings, j.Hurt));
        Assert.True(j.Damaged > 0);
    }

    [Fact]
    public void Le_jugement_dit_la_hauteur_et_les_deux_pentes()
    {
        var sim = AtCheck();
        sim.OrderSlope(SlopeOrder.Soften);
        var soft = Judgement.SoFar(sim)!;
        Assert.True(soft.Bent);
        Assert.InRange(soft.Height, 104, 108);
        var kept = AtCheck();
        for (kept.OrderSlope(SlopeOrder.Keep); kept.Config.Monument.Faces!.Bend > 0;)
        {
            int layer = kept.Config.Monument.Faces.Bend;
            Until(kept, () => kept.SlopeAwaitsOrders, 3_000_000);
            Assert.Equal(layer, kept.Plan.Courses[kept.Site.CurrentCourse].Layer);
            kept.OrderSlope(SlopeOrder.Keep);
        }
        var tall = Judgement.SoFar(kept)!;
        Assert.False(tall.Bent);
        Assert.InRange(tall.Height, 134, 138);
        Assert.Contains(tall.Lines(), l => l.Name == "Hauteur" && l.Value.Contains("une seule pente"));
        Assert.DoesNotContain(Judgement.SoFar(new Simulation(TestData.KheopsSite with { Supplied = true }))!.Lines(), l => l.Name == "Hauteur");
    }

    /// <summary>Le chantier entier en tronçons parallèles, comme à Khéops : aucune assise ne doit rester coincée.</summary>
    [Fact]
    public void Le_chantier_avance_a_toutes_les_assises()
    {
        float[] cuts = { 0f, 0.06f, 0.16f, 0.27f, 0.38f, 0.5f, 0.62f, 0.74f, 0.85f, 0.95f, 1f };
        var report = new string[cuts.Length - 1];
        Parallel.For(0, cuts.Length - 1, k =>
        {
            var sim = new Simulation(TestData.BentSite with { PrebuiltFraction = cuts[k] });
            int goal = (int)(cuts[k + 1] * sim.Blocks.Count), idle = 0, minutes = 0;
            for (; sim.Blocks.PlacedCount < goal && idle < 30; minutes++)
            {
                var last = (sim.Blocks.PlacedCount, sim.GroundVersion, sim.DugCells, sim.Site.RampFillUnits());
                for (int t = 0; t < 1200; t++) sim.Step();
                idle = last == (sim.Blocks.PlacedCount, sim.GroundVersion, sim.DugCells, sim.Site.RampFillUnits()) ? idle + 1 : 0;
            }
            report[k] = $"{cuts[k]:P0} à {cuts[k + 1]:P0} : {minutes} min, {sim.Blocks.PlacedCount}/{goal}, {sim.Rescues} dégagements{(idle > 0 || sim.Rescues > 0 ? ", COINCÉ à l'assise " + (sim.Site.CurrentCourse + 1) : "")}";
        });
        foreach (var line in report) _out.WriteLine(line);
        Assert.DoesNotContain(report, l => l.Contains("COINCÉ"));
    }
}
