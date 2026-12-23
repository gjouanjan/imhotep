using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Tests;

/// <summary>La crue à Djéser : des bateaux, des haleurs à la rame, et un tas de pierre qui doit durer l'année.</summary>
public class FloodTests
{
    private static Simulation Site(int boats, float prebuilt = 0.411f, bool player = false)
    {
        var sim = new Simulation(TestData.DjeserSite(1234, prebuilt) with { Supplied = true });
        sim.Skills!.Learn(sim.Skills.Catalogue.IndexOf("sable_mouille"), 1f, "");
        if (player) { sim.LetPlayerDecide(); for (int g = 0; g < 3; g++) sim.DesignRamp(g, 3, 4, false); }
        else Assert.True(sim.OrderFleet(boats));
        return sim;
    }

    private static void Until(Simulation sim, Func<bool> stop, int ticks = 200_000)
    {
        for (int t = 0; t < ticks && !stop(); t++) sim.Step();
        Assert.True(stop(), "rien n'est arrivé");
    }

    [Fact]
    public void Les_haleurs_embarquent_a_la_crue_et_reviennent_a_la_decrue()
    {
        var sim = Site(5);
        int haulers = sim.CountRole(Role.Hauler);
        Until(sim, () => sim.FleetOut > 0);
        Assert.Equal(Season.Akhet, sim.Date!.Value.Season);
        Until(sim, () => sim.CountRole(Role.Boatman) == 200 && Enumerable.Range(0, sim.Workers.Count).All(i => sim.Workers.Role[i] != Role.Boatman || sim.Workers.State[i] == WorkerState.Aboard));
        Assert.Equal(Season.Akhet, sim.Date!.Value.Season);
        Until(sim, () => sim.FleetOut == 0);
        Until(sim, () => sim.CountRole(Role.Boatman) == 0, 4000);
        Assert.InRange(sim.CountRole(Role.Hauler), haulers - 12, haulers); // quelques-uns peuvent se soigner
    }

    [Fact]
    public void Aucune_pierre_ne_se_perd_entre_le_bateau_et_l_assise()
    {
        var sim = Site(4);
        Until(sim, () => sim.FleetOut > 0);
        // Dès le départ de la flotte, pierres attendues, à bord, au tas et déjà prises au tas font un compte constant.
        int Count() => sim.StoneExpected + sim.Site.BoatPile + sim.StoneStock + sim.StoneUsedSince;
        int start = Count();
        Assert.InRange(sim.StoneExpected, (int)(sim.FleetLoad(4) * 0.7f), (int)(sim.FleetLoad(4) * 1.15f));
        while (sim.Date!.Value.Season == Season.Akhet) { sim.Step(); Assert.Equal(start, Count()); }
        Assert.Equal(0, sim.StoneExpected); // tous les voyages tiennent dans la crue
    }

    [Fact]
    public void Le_joueur_a_une_decade_pour_donner_son_ordre()
    {
        var sim = Site(0, 0f, true); // le règne commence avec la crue
        Assert.True(sim.FleetAwaitsOrders);
        for (int t = 0; t < 400; t++) sim.Step();
        Assert.Equal(0, sim.FleetOut);
        Assert.False(sim.OrderFleet(0));
        Assert.False(sim.OrderFleet(9));
        Assert.True(sim.OrderFleet(3));
        Assert.Equal(3, sim.FleetOut);
        Assert.True(sim.OrderFleet(6)); // pour la crue suivante
        Assert.Equal((3, 6), (sim.FleetOut, sim.Fleet));

        var late = Site(0, 0f, true);
        Until(late, () => late.FleetOut > 0, 4000);
        Assert.Equal(4, late.FleetOut);
        Assert.Equal(11, late.Date!.Value.Day);
    }

    [Fact]
    public void Une_partie_rechargee_en_pleine_crue_continue_de_meme()
    {
        var sim = Site(6);
        Until(sim, () => sim.FleetOut > 0 && sim.Site.BoatPile > 0 && sim.StoneExpected > 0);
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(sim));
        Assert.Equal((sim.Fleet, sim.FleetOut, sim.StoneStock, sim.StoneExpected), (copy.Fleet, copy.FleetOut, copy.StoneStock, copy.StoneExpected));
        for (int t = 0; t < 4000; t++) { sim.Step(); copy.Step(); }
        Assert.Equal(SaveSystem.StateHash(sim), SaveSystem.StateHash(copy));
    }

    /// <summary>Le troisième projet entier : trop peu de bateaux arrête le parement, trop en vide la piste.</summary>
    [Fact]
    public void Trop_et_trop_peu_de_bateaux_se_paient()
    {
        int[] boats = { 2, 4, 8 };
        var hours = new double[3];
        Parallel.For(0, 3, k =>
        {
            var sim = Site(boats[k]);
            double start = sim.SiteSeconds;
            for (int t = 0; t < 1_800_000 && !sim.IsComplete; t++) sim.Step();
            Assert.True(sim.IsComplete, $"chantier inachevé avec {boats[k]} bateaux");
            hours[k] = (sim.SiteSeconds - start) / 3600;
        });
        string all = string.Join(" / ", hours.Select(h => $"{h:F0} h"));
        Assert.True(hours[1] < hours[0] * 0.95 && hours[1] < hours[2] * 0.97, all);
    }

    /// <summary>Quand les haleurs manquent, des attelages à moitié pleins ne s'attendent pas les uns les autres.</summary>
    [Fact]
    public void Les_attelages_incomplets_se_regroupent()
    {
        var sim = Site(4, 0.6f);
        for (int t = 0; t < 4000; t++) sim.Step();
        for (int k = 0; k < 330; k++) sim.RequestRoleChange(Role.Hauler, Role.Reserve);
        int worst = 0, stuck = 0;
        for (int t = 0; t < 12000; t++)
        {
            sim.Step();
            var sl = sim.Sledges;
            int half = Enumerable.Range(0, sl.Count).Count(s => sl.State[s] == SledgeState.Idle && sl.Job[s] == SledgeJob.None && sl.CrewCount(s) > 0 && sl.CrewCount(s) < sl.Size[s]);
            stuck = half > 1 ? stuck + 1 : 0;
            worst = Math.Max(worst, stuck);
        }
        Assert.True(worst < 120 * sim.Config.TickRate, $"plusieurs attelages incomplets sont restés {worst / sim.Config.TickRate} s à s'attendre");
    }
}
