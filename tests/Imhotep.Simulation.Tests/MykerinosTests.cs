using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

/// <summary>Mykérinos : un pied de granit dont le joueur choisit la hauteur, puis l'état des faces, à côté des deux géantes achevées.</summary>
public class MykerinosTests
{
    private readonly ITestOutputHelper _out;
    public MykerinosTests(ITestOutputHelper output) => _out = output;

    /// <summary>Chantier déjà bâti jusqu'à cette part, sans défaut ni demande du roi.</summary>
    private static Simulation Site(float prebuilt, bool player = true)
    {
        var def = TestData.Mykerinos;
        def.Flaws!.Chance = 0;
        def.Demands!.Clear();
        var sim = new Simulation(TestData.MykerinosSite with { Monument = def, Supplied = true, PrebuiltFraction = prebuilt });
        if (player) sim.LetPlayerDecide();
        return sim;
    }

    /// <summary>Toutes les pierres en place, sauf la dernière : le ravalement va commencer.</summary>
    private static Simulation AlmostUp(bool player = true) => Site(1f - 1.5f / new MonumentPlan(TestData.Mykerinos, 100, 60).TotalBlocks, player);

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 1_000_000)
    {
        for (int t = 0; t < ticks && !stop(); t++)
        {
            if (sim.FleetAwaitsOrders) sim.OrderFleet(4);
            if (sim.StageToDesign is >= 0 and var g) sim.DesignRamp(g, 3, 4, true);
            sim.Step();
        }
        Assert.True(stop(), "rien n'est arrivé : " + string.Join(" | ", sim.Diagnostics));
    }

    private static int Granite(Simulation sim) => sim.Plan.MaterialKeys.ToList().IndexOf("granit_assouan");
    private static int[] GraniteLayers(Simulation sim) => Enumerable.Range(0, sim.Blocks.Count).Where(b => sim.Blocks.Material[b] == Granite(sim)).Select(b => (int)sim.Blocks.Layer[b]).Distinct().OrderBy(l => l).ToArray();

    [Fact]
    public void Les_mesures_sont_celles_de_Petrie()
    {
        var def = TestData.Mykerinos;
        var (plan, f, p) = (new MonumentPlan(def, 100, 60), def.Faces!, def.Profile!);
        var height = new Dictionary<(int, int), int>();
        var blocks = plan.CreateBlocks(new Rng(1));
        int granite = plan.MaterialKeys.ToList().IndexOf("granit_assouan");
        for (int i = 0; i < blocks.Count; i++)
        {
            var cell = (blocks.BX[i], blocks.BY[i]);
            Assert.Equal(blocks.Layer[i], height.GetValueOrDefault(cell)); // chaque bloc repose sur un autre
            height[cell] = blocks.Layer[i] + 1;
            Assert.Equal(blocks.Layer[i] < 5 && blocks.Casing[i], blocks.Material[i] == granite);
        }
        Assert.Equal(105.5, (def.Base.Width - 2 * f.Start / (double)f.Grain) * p.BlockMeters, 0.5);
        Assert.Equal(65.5, f.HeightFor(def.Base.Width, 0) * p.CourseMeters, 0.5);
        Assert.Equal(51.2, Math.Atan(p.CourseMeters / (f.Steep / (double)f.Grain * p.BlockMeters)) * 180 / Math.PI, 0.2);
        Assert.Equal(16.4, def.Stones.LowCasing!.Courses * p.CourseMeters, 0.6);
        Assert.Equal(21, plan.Layers);
    }

    [Fact]
    public void Les_salles_tiennent_dans_la_roche_et_la_pyramide()
    {
        var def = TestData.Mykerinos;
        var (f, p) = (def.Faces!, def.Profile!);
        foreach (var r in p.Rooms)
            foreach (var (y, z) in new[] { (r.Y0, r.Z0), (r.Y1, r.Z1), (r.Y0, r.Z0 + r.Height), (r.Y1, r.Z1 + r.Height) })
            {
                Assert.True(z > -p.Below, r.Name);
                float half = (def.Base.Width / 2f - (f.Start + z / p.CourseMeters * f.Steep) / f.Grain) * p.BlockMeters;
                if (z > 0 && !r.Dug) Assert.True(Math.Abs(y) <= half + 6f, $"{r.Name} sort de la face");
            }
        Assert.True(new Simulation(TestData.MykerinosSite).HasShaft);
    }

    /// <summary>Rien de plus haut ne quitte Assouan avant l'ordre ; ensuite le parement suit la hauteur choisie, sauvegarde comprise.</summary>
    [Theory, InlineData(5), InlineData(3), InlineData(2)]
    public void Le_granit_monte_jusqu_ou_le_joueur_le_dit(int courses)
    {
        var plan = new MonumentPlan(TestData.Mykerinos, 100, 60);
        var sim = Site((plan.CourseStart[1] + 2f) / plan.TotalBlocks);
        Assert.True(sim.GraniteHeightAwaitsOrders);
        for (int t = 0; t < 3000; t++) sim.Step();
        Assert.DoesNotContain(Enumerable.Range(0, sim.Blocks.Count), b => sim.Blocks.Material[b] == Granite(sim) && sim.Blocks.Layer[b] >= 2 && sim.Blocks.State[b] != BlockState.Planned);
        Assert.False(sim.OrderGraniteHeight(4)); // hauteur que l'écran ne propose pas
        Assert.True(sim.GraniteDays(GraniteFace.Polished, 5) > 1.5 * sim.GraniteDays(GraniteFace.Polished, 2));
        Assert.True(sim.OrderGraniteHeight(courses));
        Assert.False(sim.OrderGraniteHeight(courses));
        Assert.Equal(Enumerable.Range(0, courses), GraniteLayers(sim));
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        copy.AttachSkills(TestData.MykerinosSkills);
        Assert.Equal(Enumerable.Range(0, courses), GraniteLayers(copy));
        Assert.False(copy.GraniteAwaitsOrders);
        foreach (var s in new[] { sim, copy }) for (int t = 0; t < 4000; t++) s.Step();
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
        Assert.Equal(5, TestData.Mykerinos.Stones.LowCasing!.Courses); // le plan du fichier n'a pas bougé
    }

    [Fact]
    public void Sans_ordre_le_contremaitre_suit_l_histoire()
    {
        var plan = new MonumentPlan(TestData.Mykerinos, 100, 60);
        var sim = Site((plan.CourseStart[1] + 2f) / plan.TotalBlocks);
        Until(sim, () => !sim.GraniteHeightAwaitsOrders);
        Assert.Equal(5, sim.GraniteCourses);
        Assert.Contains(sim.Register, e => e.Kind == SiteEventKind.GraniteOrdered && e.A == 5 && e.B == Simulation.ByForeman);
        var alone = Site((plan.CourseStart[1] + 2f) / plan.TotalBlocks, player: false);
        alone.Step();
        Assert.False(alone.GraniteAwaitsOrders);
    }

    /// <summary>Les maçons attendent l'ordre devant le granit ; chaque réponse va à son terme, et le roi en parle.</summary>
    [Theory, InlineData(GraniteFace.Polished), InlineData(GraniteFace.Zones), InlineData(GraniteFace.Rough)]
    public void Le_granit_se_polit_ou_reste_brut(GraniteFace face)
    {
        var sim = AlmostUp();
        Until(sim, () => sim.GraniteFaceAwaitsOrders);
        bool Cut(int b) => sim.Blocks.Casing[b] && sim.Blocks.Layer[b] < 5 && sim.Blocks.State[b] == BlockState.Finished;
        for (int t = 0; t < 2000; t++) sim.Step();
        Assert.DoesNotContain(Enumerable.Range(0, sim.Blocks.Count), Cut);
        Assert.False(sim.IsComplete);
        Assert.True(sim.OrderGraniteFace(face));
        Assert.False(sim.OrderGraniteFace(face));
        int polished = sim.GraniteToPolish(face);
        Assert.Equal(face switch { GraniteFace.Polished => 372, GraniteFace.Zones => 60, _ => 0 }, polished);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(polished, Enumerable.Range(0, copy.Blocks.Count).Count(b => copy.Blocks.Casing[b] && copy.Blocks.Layer[b] < 5 && !copy.Plan.LeavesRough(copy.Blocks, b, copy.Config.Monument.Granite!.Face)));
        double from = sim.Supply!.Days, announced = sim.GraniteDays(face);
        Until(sim, () => sim.IsComplete);
        _out.WriteLine($"{face} : {sim.Supply.Days - from:F0} jours, annoncé {announced:F0}");
        var j = Judgement.Of(sim)!;
        Assert.Equal((16, face), (j.GraniteMeters, j.GraniteFace));
        Assert.Contains(j.Lines(), l => l.Name == "Faces de granit" && l.Good == (face != GraniteFace.Rough));
        Assert.Equal(face == GraniteFace.Rough, Renown.Marks(j).Any(m => m.Why.Contains("granit laissé brut")));
        Assert.Contains("granit", j.Speech());
    }

    /// <summary>Poli seulement au milieu de la face nord et de la face est, comme sur la vraie pyramide.</summary>
    [Fact]
    public void Les_abords_polis_sont_ceux_de_l_entree_et_du_temple()
    {
        var sim = Site(1f, player: false);
        Assert.Equal(GraniteFace.Zones, sim.Config.Monument.Granite!.Face);
        for (int b = 0; b < sim.Blocks.Count; b++)
        {
            if (sim.Blocks.Material[b] != Granite(sim) || sim.Plan.LeavesRough(sim.Blocks, b, GraniteFace.Zones)) continue;
            var c = sim.Plan.Courses[sim.Blocks.Course[b]];
            bool north = sim.Blocks.BY[b] == c.Y0, east = sim.Blocks.BX[b] == c.X1 - 1;
            Assert.True(north || east);
            int off = Math.Abs(2 * (north ? sim.Blocks.BX[b] - sim.Plan.OriginBX : sim.Blocks.BY[b] - sim.Plan.OriginBY) + 1 - 22);
            Assert.True(off <= 5);
        }
    }

    [Fact]
    public void Les_deux_geantes_sont_a_leur_vraie_distance()
    {
        var sim = new Simulation(TestData.MykerinosSite);
        var around = Surroundings.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "abords", "mykerinos.json")), sim);
        foreach (var (id, east, north, meters) in new[] { ("khephren", 240.0, 385.3, 215.3f), ("kheops", 574.4, 739.2, 230.3f) }) // W. M. F. Petrie, 1883
        {
            var n = around.Neighbours.Single(k => k.Monument == id);
            Assert.Equal(meters, n.BaseMeters);
            Assert.Equal(east, n.X * 10, 5.0);
            Assert.Equal(north, -n.Y * 10, 5.0);
        }
        // Les trois petites pyramides et le temple ont trouvé leur place.
        Assert.Equal((1, 2, 1), (sim.Camp.Count(b => b.Kind == "pyramide"), sim.Camp.Count(b => b.Kind == "pyramide_degres"), sim.Camp.Count(b => b.Kind == Simulation.TempleKind)));
    }

    [Fact]
    public void Debehen_puis_le_temple()
    {
        var plan = new MonumentPlan(TestData.Mykerinos, 100, 60);
        var sim = new Simulation(TestData.MykerinosSite with { Supplied = true, PrebuiltFraction = (plan.CourseStart[8] + 1f) / plan.TotalBlocks });
        sim.LetPlayerDecide();
        sim.Step();
        int asked = sim.PendingDemand;
        Assert.Equal("debehen", sim.Demands[asked].Id);
        Assert.Equal(50, sim.Demands[asked].Orders[0].Men);
        Assert.True(sim.AnswerDemand(asked, 0));
        Until(sim, () => sim.MenAway >= 50);
        var end = new Simulation(TestData.MykerinosSite with { Supplied = true, PrebuiltFraction = 1f });
        end.LetPlayerDecide();
        end.Step();
        Assert.Equal("temple", end.Demands[end.PendingDemand].Id);
        end.AnswerDemand(end.PendingDemand, 1);
        Assert.True(end.TempleInBrick);
    }

    /// <summary>Le chantier entier en tronçons parallèles : aucune assise ne doit rester coincée.</summary>
    [Fact]
    public void Le_chantier_avance_a_toutes_les_assises()
    {
        float[] cuts = { 0f, 0.12f, 0.3f, 0.5f, 0.7f, 0.88f, 1f };
        var report = new string[cuts.Length - 1];
        Parallel.For(0, cuts.Length - 1, k =>
        {
            var sim = new Simulation(TestData.MykerinosSite with { PrebuiltFraction = cuts[k] });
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
