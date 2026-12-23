using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

/// <summary>La malfaçon à Djéser : une assise contrôlée, un ordre, et le poids qui juge.</summary>
public class FlawTests
{
    private static Simulation Site(uint seed = 1234, bool player = true)
    {
        var sim = new Simulation(TestData.DjeserSite(seed, 0.411f) with { Supplied = true });
        sim.Skills!.Learn(sim.Skills.Catalogue.IndexOf("sable_mouille"), 1f, "");
        if (!player) return sim;
        sim.LetPlayerDecide();
        Assert.True(sim.DesignRamp(2, 3, 4, false));
        return sim;
    }

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 1_600_000)
    {
        for (int t = 0; t < ticks && !stop(); t++) sim.Step();
        Assert.True(stop(), "rien n'est arrivé");
    }

    private static Simulation AtFirstFlaw()
    {
        var sim = Site();
        Until(sim, () => sim.FlawedCourse >= 0);
        return sim;
    }

    [Fact]
    public void Le_chantier_attend_l_ordre_puis_le_contremaitre_tranche()
    {
        var sim = AtFirstFlaw();
        int c = sim.FlawedCourse;
        Assert.True(sim.CoursesAbove(c) >= 3);
        Assert.StartsWith("Malfaçon", sim.Diagnostics.Count > 0 ? Refreshed(sim) : "");
        for (int t = 0; t < 200; t++) sim.Step();
        int next = sim.Site.CurrentCourse;
        Assert.DoesNotContain(Enumerable.Range(0, sim.Blocks.Count), b => sim.Blocks.Course[b] == next && sim.Blocks.State[b] >= BlockState.Positioning);
        Until(sim, () => sim.FlawedCourse < 0);
        Assert.Equal(FlawState.Wedged, sim.FlawOf(c));
        Assert.Contains(sim.Register, e => e.Kind == SiteEventKind.FlawOrdered && e.A == c && e.B == Simulation.ByForeman + (int)FlawOrder.Wedge);
        Assert.False(sim.OrderFlaw(FlawOrder.Rebuild)); // trop tard
    }

    private static string Refreshed(Simulation sim)
    {
        for (int t = 0; t < 40; t++) sim.Step();
        return sim.Diagnostics[0];
    }

    /// <summary>Démonter descelle de vrais blocs : l'assise redevient celle en cours, puis se referme, entière.</summary>
    [Fact]
    public void Demonter_descelle_de_vraies_pierres_et_les_repose()
    {
        var sim = AtFirstFlaw();
        int c = sim.FlawedCourse, placed = sim.Blocks.PlacedCount, zone = sim.FlawZone(c, FlawOrder.Rebuild).Count;
        Assert.True(sim.OrderFlaw(FlawOrder.Rebuild));
        Assert.Equal(c, sim.Site.CurrentCourse);
        Assert.InRange(sim.BlocksToRework, zone - 2, zone); // une pierre encore sous le ciseau d'un maçon reste en place
        Assert.Equal(placed - sim.BlocksToRework, sim.Blocks.PlacedCount);
        double start = sim.SiteSeconds;
        Until(sim, () => sim.Site.CurrentCourse > c);
        Assert.Equal(0, sim.BlocksToRework);
        Assert.Equal(sim.Plan.Courses[c].Count, sim.Site.PlacedPerCourse[c]);
        Assert.True(sim.SiteSeconds - start > 3 * 3600 * 0.9);
        Assert.Equal(FlawState.Rebuilt, sim.FlawOf(c)); // pas de second contrôle
    }

    [Fact]
    public void Une_partie_rechargee_en_pleine_reprise_continue_de_meme()
    {
        var sim = AtFirstFlaw();
        var waiting = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal((sim.FlawedCourse, sim.ForemanDecidesIn), (waiting.FlawedCourse, waiting.ForemanDecidesIn));
        sim.OrderFlaw(FlawOrder.Rebuild);
        for (int t = 0; t < 400; t++) sim.Step();
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal(sim.BlocksToRework, copy.BlocksToRework);
        for (int t = 0; t < 4000; t++) { sim.Step(); copy.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>Le troisième projet entier : se taire se paie en hommes et en fissures, refaire ne laisse rien derrière.</summary>
    [Fact]
    public void Le_poids_juge_chaque_ordre()
    {
        var opened = new int[3];
        var hurt = new int[3];
        Parallel.For(0, 3, k =>
        {
            var sim = Site();
            int masons = sim.CountRole(Role.Mason);
            for (int t = 0; t < 1_800_000 && !sim.IsComplete; t++) { sim.OrderFlaw((FlawOrder)k); sim.Step(); }
            Assert.True(sim.IsComplete, $"chantier inachevé : {(FlawOrder)k}");
            Assert.Equal(sim.Blocks.Count, sim.Blocks.PlacedCount);
            Assert.Equal(masons, sim.CountRole(Role.Mason));
            opened[k] = sim.Register.Count(e => e.Kind == SiteEventKind.FlawOpened);
            hurt[k] = sim.Register.Where(e => e.Kind == SiteEventKind.FlawOpened).Sum(e => e.B);
        });
        string all = $"ouverts {string.Join(" / ", opened)}, blessés {string.Join(" / ", hurt)}";
        Assert.True(opened[0] == 0 && opened[2] > 0 && opened[1] <= opened[2], all);
        Assert.True(hurt[2] > hurt[1], all);
    }

    [Fact]
    public void La_fatigue_multiplie_les_defauts()
    {
        var sim = Site(player: false);
        float rested = sim.FlawChance;
        sim.SetResting(0);
        double end = sim.Supply!.Days + 60;
        while (sim.Supply.Days < end) sim.Step();
        Assert.True(sim.FlawChance > rested * 2f);
    }
}
