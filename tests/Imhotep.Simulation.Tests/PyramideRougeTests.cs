using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>La pyramide rouge : une seule pente douce, aucune fosse, et un roi qui demande des hommes en cours de route.</summary>
public class PyramideRougeTests
{
    private readonly ITestOutputHelper _out;
    public PyramideRougeTests(ITestOutputHelper output) => _out = output;

    private static float AtLayer(int layer)
    {
        var plan = new MonumentPlan(TestData.Red, 100, 60);
        return (plan.CourseStart[layer] + 0.5f) / plan.TotalBlocks;
    }

    /// <summary>Chantier arrivé à cette assise, le joueur à sa tête, sans défaut dans les murs.</summary>
    private static Simulation At(int layer, float prebuilt = -1, bool player = true)
    {
        var def = TestData.Red;
        def.Flaws!.Chance = 0;
        var sim = new Simulation(TestData.RedSite with { Monument = def, PrebuiltFraction = prebuilt >= 0 ? prebuilt : AtLayer(layer), Supplied = true });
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
    public void Les_mesures_sont_celles_de_Dahchour()
    {
        var def = TestData.Red;
        var (plan, f, p) = (new MonumentPlan(def, 100, 60), def.Faces!, def.Profile!);
        var height = new Dictionary<(int, int), int>();
        var blocks = plan.CreateBlocks(new Rng(1));
        for (int i = 0; i < blocks.Count; i++)
        {
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell)); // chaque bloc repose sur un autre
            height[cell] = blocks.Layer[i] + 1;
        }
        Assert.Equal(219.5, def.Base.Width * p.BlockMeters, 1.5);
        Assert.Equal(105, f.HeightFor(def.Base.Width, 0) * p.CourseMeters, 1.0);
        Assert.Equal(43.6, Math.Atan(p.CourseMeters / (f.Steep / (double)FacesDef.Unit * p.BlockMeters)) * 180 / Math.PI, 0.5);
        Assert.False(f.CanBend);
        Assert.Equal(33, plan.Layers);
    }

    [Fact]
    public void Les_salles_tiennent_dans_la_pyramide_sans_rien_creuser()
    {
        var def = TestData.Red;
        var (f, p) = (def.Faces!, def.Profile!);
        foreach (var r in p.Rooms)
            foreach (var (y, z) in new[] { (r.Y0, r.Z0), (r.Y1, r.Z1), (r.Y0, r.Z0 + r.Height), (r.Y1, r.Z1 + r.Height) })
            {
                Assert.True(z >= 0, r.Name);
                Assert.True(Math.Abs(y) <= (def.Base.Width / 2f - z / p.CourseMeters * f.Steep / FacesDef.Unit) * p.BlockMeters + 1.5f, $"{r.Name} sort de la face");
            }
        var sim = new Simulation(TestData.RedSite);
        Assert.False(sim.HasShaft);
        Assert.Empty(sim.DigPlan);
        Assert.False(sim.SlopeAwaitsOrders);
        Assert.DoesNotContain(sim.Diagnostics, d => d.Contains("terrassier"));
    }

    /// <summary>Le roi demande, le chantier continue, les hommes partent puis reviennent à leur métier avec un savoir-faire.</summary>
    [Fact]
    public void Les_hommes_pretes_partent_et_reviennent()
    {
        var sim = At(5);
        int masons = sim.CountRole(Role.Mason), haulers = sim.CountRole(Role.Hauler), placed = sim.Blocks.PlacedCount, total = sim.Workers.Count;
        sim.Step();
        Assert.Equal("meidoum", sim.Demands[sim.PendingDemand].Id);
        Until(sim, () => sim.Blocks.PlacedCount > placed + 5); // rien n'attend la réponse
        Assert.False(sim.AnswerDemand(sim.PendingDemand, 3));
        Assert.False(sim.AnswerDemand(sim.PendingDemand + 1, 0));
        float known = sim.Skills!.Progress[sim.Skills.Catalogue.IndexOf("face_en_biais")];
        int asked = sim.PendingDemand;
        Assert.True(sim.AnswerDemand(asked, 0));
        Assert.False(sim.AnswerDemand(asked, 1));
        Assert.Equal(-1, sim.PendingDemand);
        Until(sim, () => sim.MenAway >= 170 && Enumerable.Range(0, total).Count(i => sim.Workers.Role[i] == Role.Envoy && sim.Workers.State[i] == WorkerState.Aboard) >= 170);
        Assert.True(sim.CountRole(Role.Mason) < masons && sim.CountRole(Role.Hauler) < haulers);
        Assert.InRange(sim.MonthsLeft(asked), 1, 30);
        var gone = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        gone.AttachSkills(TestData.RedSkills);
        Assert.Equal((sim.MenAway, sim.MonthsLeft(asked), 0), (gone.MenAway, gone.MonthsLeft(asked), gone.AnswerTo(asked)));
        foreach (var s in new[] { sim, gone }) for (int t = 0; t < 4000; t++) s.Step();
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(gone));
        Until(sim, () => sim.MonthsLeft(asked) == 0 && sim.MenAway == 0, 4_000_000);
        Assert.Equal(masons, sim.CountRole(Role.Mason));
        Assert.True(sim.Skills.Progress[sim.Skills.Catalogue.IndexOf("face_en_biais")] > known);
        Assert.Contains("Meïdoum brille", Judgement.SoFar(sim)!.KingOnDemands);
    }

    [Fact]
    public void Sans_reponse_le_contremaitre_repond()
    {
        var sim = At(12);
        sim.Step();
        int asked = sim.PendingDemand;
        Assert.Equal("temple_bas", sim.Demands[asked].Id);
        Assert.InRange(sim.DemandDaysLeft(asked), 59, 60);
        Until(sim, () => sim.PendingDemand < 0);
        Assert.Equal(sim.Demands[asked].Default, sim.AnswerTo(asked));
        Assert.Contains(sim.Register, e => e.Kind == SiteEventKind.DemandAnswered && e.B >= Simulation.ByForeman);
        // Sans joueur, tout se règle au premier pas.
        var alone = At(12, player: false);
        alone.Step();
        Assert.Equal(-1, alone.PendingDemand);
    }

    [Fact]
    public void Refuser_ne_coute_aucun_homme_mais_le_roi_en_parle()
    {
        var sim = At(5);
        sim.Step();
        Assert.True(sim.AnswerDemand(sim.PendingDemand, 2));
        for (int t = 0; t < 4000; t++) sim.Step();
        Assert.Equal(0, sim.MenAway);
        var j = Judgement.SoFar(sim)!;
        Assert.Contains("Meïdoum", j.KingOnDemands);
        Assert.Contains(j.Lines(), l => l.Name == "Meïdoum" && !l.Good);
    }

    /// <summary>La dernière pierre ne suffit pas : le monument attend son temple, sauf si le bâtisseur le laisse au successeur.</summary>
    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public void Le_temple_se_batit_quand_la_derniere_pierre_est_posee(int order)
    {
        var sim = At(0, 1f);
        sim.Step();
        Assert.True(sim.TemplePending);
        Assert.False(sim.IsComplete);
        Assert.True(sim.AnswerDemand(sim.PendingDemand, order));
        if (order < 2)
        {
            Until(sim, () => sim.TempleProgress > 0.5f, 3_000_000);
            Assert.True(sim.MenAway > 10);
            Assert.All(Enumerable.Range(0, sim.Workers.Count).Where(i => sim.Workers.Role[i] == Role.Envoy), i => Assert.NotEqual(WorkerState.Aboard, sim.Workers.State[i]));
            Assert.Equal(order == 1, sim.TempleInBrick);
        }
        Until(sim, () => sim.IsComplete, 6_000_000);
        Assert.Equal(order < 2 ? 1f : 0f, sim.TempleProgress);
        Assert.Contains(Judgement.Of(sim)!.Lines(), l => l.Name == "Temple de l'est" && l.Good == order < 2);
    }

    /// <summary>La rhomboïdale voisine prend la hauteur et la pente choisies par le joueur.</summary>
    [Fact]
    public void La_pyramide_voisine_a_la_forme_choisie_par_le_joueur()
    {
        var n = new Surroundings.Neighbour { BaseMeters = 189.4f, HeightMeters = 104.7f, BendMeters = 47, BendWidth = 122.2f };
        var def = TestData.Bent;
        n.Take(def, new Judgement { Height = 107, Bent = true });
        Assert.InRange(n.BendMeters, 46, 49);
        Assert.InRange(n.BendWidth, 118, 126);
        Assert.Equal(3, n.Outline.Count);
        n.Take(def, new Judgement { Height = (int)Math.Round(def.Faces!.HeightFor(def.Base.Width, 0) * def.Profile!.CourseMeters) });
        Assert.InRange(n.HeightMeters, 134, 138);
        Assert.Equal(2, n.Outline.Count);
    }

    /// <summary>Le chantier entier en tronçons parallèles : aucune assise ne doit rester coincée.</summary>
    [Fact]
    public void Le_chantier_avance_a_toutes_les_assises()
    {
        float[] cuts = { 0f, 0.05f, 0.15f, 0.27f, 0.39f, 0.51f, 0.63f, 0.75f, 0.86f, 0.95f, 1f };
        var report = new string[cuts.Length - 1];
        Parallel.For(0, cuts.Length - 1, k =>
        {
            var sim = new Simulation(TestData.RedSite with { PrebuiltFraction = cuts[k] });
            int goal = (int)(cuts[k + 1] * sim.Blocks.Count), idle = 0, minutes = 0;
            for (; sim.Blocks.PlacedCount < goal && idle < 30; minutes++)
            {
                var last = (sim.Blocks.PlacedCount, sim.GroundVersion, sim.Site.RampFillUnits());
                for (int t = 0; t < 1200; t++) sim.Step();
                idle = last == (sim.Blocks.PlacedCount, sim.GroundVersion, sim.Site.RampFillUnits()) ? idle + 1 : 0;
            }
            report[k] = $"{cuts[k]:P0} à {cuts[k + 1]:P0} : {minutes} min, {sim.Blocks.PlacedCount}/{goal}, {sim.Rescues} dégagements{(idle > 0 || sim.Rescues > 0 ? ", COINCÉ à l'assise " + (sim.Site.CurrentCourse + 1) + " " + string.Join(" | ", sim.Diagnostics) : "")}";
        });
        foreach (var line in report) _out.WriteLine(line);
        Assert.DoesNotContain(report, l => l.Contains("COINCÉ"));
    }
}
