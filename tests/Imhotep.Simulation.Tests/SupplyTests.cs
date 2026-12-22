using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Tests;

public class SupplyTests
{
    private static SimConfig Fed => TestData.Small with { Supplied = true };

    [Fact]
    public void Le_calendrier_suit_trois_saisons_de_quatre_mois_et_cinq_jours_en_plus()
    {
        Assert.Equal(new ReignDate(2, Season.Akhet, 1, 1), ReignDate.FromDay(0, 2));
        Assert.Equal(new ReignDate(2, Season.Akhet, 4, 30), ReignDate.FromDay(119.9, 2));
        Assert.Equal(new ReignDate(2, Season.Peret, 1, 1), ReignDate.FromDay(120, 2));
        Assert.Equal(new ReignDate(2, Season.Shemu, 4, 30), ReignDate.FromDay(359, 2));
        Assert.Equal(new ReignDate(2, Season.Epagomenal, 0, 5), ReignDate.FromDay(364, 2));
        Assert.Equal(new ReignDate(3, Season.Akhet, 1, 1), ReignDate.FromDay(365, 2));
        Assert.Equal("2e mois d'Akhet", ReignDate.FromDay(35, 2).MonthText);
        // Le journal de Merer : l'an 26 de Khéops est « l'année après le 13e recensement ».
        Assert.Equal("année après le 13e recensement", new ReignDate(26, Season.Akhet, 1, 1).CountText);
    }

    [Fact]
    public void Avec_assez_de_boulangers_et_de_bonnes_recoltes_tout_le_monde_mange()
    {
        const int people = 200;
        foreach (uint seed in new uint[] { 1, 42, 1234 })
        {
            var s = new SupplyState(2, 1, seed);
            s.Fill(people);
            for (int day = 0; day < 365; day++)
            {
                s.Advance(1, people, s.BakersNeeded(people));
                Assert.True(s.Grain >= 0 && s.Bread >= 0 && s.Beer >= 0);
            }
            Assert.True(s.Fed > 0.9f, $"graine {seed} : {s.Fed}");
        }
    }

    [Fact]
    public void Sans_boulanger_le_chantier_ralentit_puis_se_retablit()
    {
        var s = new SupplyState(2, 1, 42);
        s.Fill(100);
        s.Advance(60, 100, 0);
        Assert.True(s.Vigor < 0.65f);
        s.Advance(90, 100, 6);
        Assert.True(s.Vigor > 0.95f);
    }

    [Fact]
    public void Des_rations_maigres_font_durer_le_grain_mais_coutent_de_l_allure()
    {
        var full = new SupplyState(2, 1, 7);
        var lean = new SupplyState(2, 1, 7) { Ration = RationLevel.Lean };
        full.Fill(100); lean.Fill(100);
        full.Advance(29, 100, 5); lean.Advance(29, 100, 5);
        Assert.True(lean.Grain > full.Grain);
        Assert.True(lean.Vigor < full.Vigor);
    }

    [Fact]
    public void Le_decoupage_du_temps_ne_change_presque_rien()
    {
        var fine = new SupplyState(2, 0.7, 5);
        var coarse = new SupplyState(2, 0.7, 5);
        fine.Fill(200); coarse.Fill(200);
        for (int k = 0; k < 20 * 600; k++) fine.Advance(0.05f, 200, 10);
        for (int k = 0; k < 60; k++) coarse.Advance(10f, 200, 10);
        Assert.Equal(fine.Date, coarse.Date);
        Assert.InRange(coarse.Grain / fine.Grain, 0.97f, 1.03f);
    }

    [Fact]
    public void Les_boulangers_rejoignent_les_fours_du_village()
    {
        var sim = new Simulation(Fed);
        int bakers = sim.CountRole(Role.Baker);
        Assert.True(bakers >= sim.Supply!.BakersNeeded(sim.Workers.Count));
        for (int t = 0; t < 20 * 90; t++) sim.Step();
        Assert.Equal(bakers, sim.BakersAtWork);
        // Rendus à la réserve, ils quittent les fours.
        Assert.True(sim.RequestRoleChange(Role.Baker, Role.Reserve));
        for (int t = 0; t < 40; t++) sim.Step();
        Assert.Equal(bakers - 1, sim.CountRole(Role.Baker));
    }

    [Fact]
    public void La_sauvegarde_garde_les_vivres_et_la_suite_est_identique()
    {
        var a = new Simulation(Fed);
        a.Supply!.Ration = RationLevel.Lean;
        for (int t = 0; t < 1500; t++) a.Step();
        var b = SaveSystem.Deserialize(SaveSystem.Serialize(a));
        Assert.Equal(a.Supply.Days, b.Supply!.Days);
        Assert.Equal(SaveSystem.StateHash(a), SaveSystem.StateHash(b));
        for (int t = 0; t < 1000; t++) { a.Step(); b.Step(); }
        Assert.Equal(SaveSystem.StateHash(a), SaveSystem.StateHash(b));
    }

    [Fact]
    public void Une_partie_sans_vivres_les_recoit_a_la_bonne_date()
    {
        var sim = new Simulation(TestData.Small);
        Assert.Null(sim.Date);
        for (int t = 0; t < 20 * 60; t++) sim.Step();
        sim.AttachSupply();
        Assert.True(sim.Supply!.Days >= 59.9 * sim.Supply.DaysPerSecond);
        // À moitié bâti, on est au milieu du chantier : Djéser va de l'an 2 à l'an 19.
        var half = new Simulation(Fed with { PrebuiltFraction = 0.5f });
        Assert.InRange(half.Date!.Value.Year, 10, 11);
        Assert.True(sim.CountRole(Role.Baker) > 0);
    }
}
