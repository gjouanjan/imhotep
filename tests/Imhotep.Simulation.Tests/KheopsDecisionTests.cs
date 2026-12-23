using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Repos, malfaçon et crue sur une pyramide lisse d'un seul projet, sans choix de rampe.</summary>
public class KheopsDecisionTests
{
    private static Simulation Site(float prebuilt, float flaws = 1f)
    {
        var def = TestData.Kheops;
        def.Flaws!.Chance = flaws;
        var sim = new Simulation(TestData.KheopsSite with { Monument = def, PrebuiltFraction = prebuilt, Supplied = true });
        sim.LetPlayerDecide();
        return sim;
    }

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 900_000)
    {
        for (int t = 0; t < ticks && !stop(); t++)
        {
            if (sim.FleetAwaitsOrders) sim.OrderFleet(4);
            sim.Step();
        }
        Assert.True(stop(), "rien n'est arrivé");
    }

    [Fact]
    public void Le_joueur_decide_a_Kheops_sans_avoir_de_rampe_a_dessiner()
    {
        var sim = Site(0);
        Assert.True(sim.PlayerDecides);
        Assert.True(sim.HasFlood);
        Assert.Equal(1, sim.RestingPhyles);
        Assert.False(sim.RampAwaitsOrders);
        Assert.Equal(-1, sim.StageToDesign);
    }

    [Theory, InlineData(0.6f), InlineData(0.97f)] // rampe droite, puis rampe enroulée
    public void Un_coin_descelle_se_repose_jusque_sur_la_rampe_enroulee(float prebuilt)
    {
        var sim = Site(prebuilt);
        Until(sim, () => sim.FlawedCourse >= 0);
        int c = sim.FlawedCourse;
        Assert.True(sim.OrderFlaw(FlawOrder.Rebuild));
        Assert.True(sim.BlocksToRework > 0);
        Until(sim, () => sim.Site.CurrentCourse > c);
        Assert.Equal((0, FlawState.Rebuilt), (sim.BlocksToRework, sim.FlawOf(c)));
        Until(sim, () => sim.FlawedCourse > c || sim.IsComplete); // le chantier reprend sa montée
    }

    [Fact]
    public void Un_blesse_revient_a_son_metier_meme_sans_choix_de_rampe()
    {
        var sim = Site(0.9f);
        sim.Config.Monument.Flaws!.BearsSilent = new[] { 2f, 2f, 2f };
        Until(sim, () => { if (sim.FlawedCourse >= 0) sim.OrderFlaw(FlawOrder.Silence); return sim.Wounded > 0; });
        Assert.Contains(sim.Register, e => e.Kind == SiteEventKind.FlawOpened && e.B > 0);
        sim.Config.Monument.Flaws!.Chance = 0;
        Until(sim, () => { if (sim.FlawedCourse >= 0) sim.OrderFlaw(FlawOrder.Rebuild); return sim.Wounded == 0; });
    }

    [Fact]
    public void Une_partie_rechargee_continue_de_meme()
    {
        var sim = Site(0.6f);
        Until(sim, () => sim.FlawedCourse >= 0);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal((sim.FlawedCourse, sim.StoneStock, sim.FleetOut, sim.PlayerDecides), (copy.FlawedCourse, copy.StoneStock, copy.FleetOut, copy.PlayerDecides));
        foreach (var s in new[] { sim, copy }) { s.OrderFlaw(FlawOrder.Wedge); for (int t = 0; t < 3000; t++) s.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }
}
