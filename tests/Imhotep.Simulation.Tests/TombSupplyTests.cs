using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Tests;

public class TombSupplyTests
{
    private static TombSimulation Start(string id, uint seed = 42, bool fed = true)
    {
        var sim = new TombSimulation(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson(id)), Seed = seed });
        if (fed) sim.AttachSupply();
        return sim;
    }

    [Theory, MemberData(nameof(TombPlanTests.AllTombs), MemberType = typeof(TombPlanTests))]
    public void Chaque_tombe_a_son_calendrier_et_s_acheve_dans_les_annees_prevues(string id)
    {
        var sim = Start(id);
        var reign = sim.Config.Tomb.Reign!;
        Assert.Equal(reign.FirstYear, sim.Date!.Value.Year);
        for (int t = 0; t < 3 * 3600 * 20 && !sim.IsComplete; t++) sim.Step();
        Assert.True(sim.IsComplete, string.Join(" / ", sim.Blockers()));
        // La durée mesurée dans le fichier reste juste, à 15 % près : sinon, la remesurer.
        Assert.InRange(sim.GameSeconds / reign.SiteSeconds, 0.85f, 1.15f);
        var end = sim.Date.Value;
        for (int t = 0; t < 2000; t++) sim.Step();
        Assert.Equal(end, sim.Date.Value); // tombe achevée : la date ne bouge plus
    }

    /// <summary>Fait vivre une équipe jusqu'à la fin de l'an 29 ; renvoie le nombre de pas passés en grève.</summary>
    private static (int Strike, TombSimulation Sim) Year29(Func<ReignDate, RationLevel> choose, uint seed = 42)
    {
        var sim = Start("kv11", seed);
        sim.Supply!.Days = 13 * 365; // an 28
        int strike = 0;
        while (sim.Date!.Value.Year < 30)
        {
            sim.Supply.Ration = choose(sim.Date.Value);
            sim.Step();
            if (sim.OnStrike) strike++;
        }
        return (strike, sim);
    }

    [Fact]
    public void L_an_29_de_Ramses_III_mene_a_la_greve_si_rien_n_est_prepare()
    {
        var (strike, sim) = Year29(_ => RationLevel.Ordinary);
        Assert.True(strike > 0);
        Assert.False(sim.OnStrike); // le grain revenu, l'équipe reprend
        Assert.True(sim.Supply!.Vigor > 0.95f);
    }

    [Fact]
    public void Des_rations_maigres_a_temps_evitent_la_greve()
    {
        foreach (uint seed in new uint[] { 1, 7, 42, 1234 })
        {
            var (strike, sim) = Year29(d => d.Year == 28 && d.Season != Season.Akhet || d.Year == 29 && d.Season != Season.Shemu ? RationLevel.Lean : RationLevel.Ordinary, seed);
            Assert.True(strike == 0, $"graine {seed} : {strike} pas de grève");
            Assert.True(sim.Supply!.Fed > 0.7f);
        }
    }

    [Fact]
    public void Le_recit_de_la_greve_n_accompagne_que_la_disette_historique()
    {
        static SupplyNews Strike(int day)
        {
            var sim = Start("kv11");
            sim.Supply!.Days = day;
            while (!sim.OnStrike) { sim.Supply.Grain = sim.Supply.Bread = sim.Supply.Beer = 0; sim.Supply.LastDelivery = 0; sim.Supply.News.Clear(); sim.Step(); }
            return sim.Supply.News.Last();
        }
        Assert.Equal(TombSimulation.StrikeStory, Strike(14 * 365 + 122).Story); // an 29, Péret
        Assert.Null(Strike(5 * 365).Story); // an 20 : une équipe affamée par le joueur
    }

    [Fact]
    public void En_greve_plus_personne_ne_creuse()
    {
        var sim = Start("kv11");
        for (int t = 0; t < 2400; t++) sim.Step();
        sim.Supply!.Days = 14 * 365 + 62;
        while (!sim.OnStrike) { sim.Supply.Grain = sim.Supply.Bread = sim.Supply.Beer = 0; sim.Step(); }
        for (int t = 0; t < 700 && sim.OnStrike; t++) sim.Step(); // chacun finit son geste
        Assert.True(sim.OnStrike);
        int dug = sim.DugCells;
        for (int t = 0; t < 100; t++) sim.Step();
        Assert.True(sim.OnStrike);
        Assert.Equal(dug, sim.DugCells);
        Assert.Contains(sim.Blockers(), b => b.Contains("grève"));
    }

    [Fact]
    public void Le_salaire_arrive_le_28_du_mois()
    {
        var s = new SupplyState(2, 1, 5, Diet.Village);
        s.Fill(40);
        s.Advance(26.5f, 40, 4);
        Assert.Equal(0, s.Deliveries);
        s.Advance(1, 40, 4);
        Assert.Equal(1, s.Deliveries);
        s.Advance(30, 40, 4);
        Assert.Equal(2, s.Deliveries);
    }

    [Fact]
    public void La_sauvegarde_garde_les_vivres_de_la_tombe()
    {
        var a = Start("kv62");
        a.Supply!.Ration = RationLevel.Generous;
        for (int t = 0; t < 1500; t++) a.Step();
        var b = TombSave.Deserialize(TombSave.Serialize(a));
        Assert.Equal(a.Date, b.Date);
        Assert.Equal(TombSave.StateHash(a), TombSave.StateHash(b));
        for (int t = 0; t < 1000; t++) { a.Step(); b.Step(); }
        Assert.Equal(TombSave.StateHash(a), TombSave.StateHash(b));
    }

    [Fact]
    public void Une_tombe_commencee_sans_vivres_les_recoit_a_la_bonne_date()
    {
        var sim = Start("kv62", fed: false);
        for (int t = 0; t < 200 * 20; t++) sim.Step();
        var reign = sim.Config.Tomb.Reign!;
        var old = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.Null(old.Supply);
        old.AttachSupply(reign);
        Assert.InRange(old.Supply!.Days, 199.0 / reign.SiteSeconds * reign.Years * 365, reign.Years * 365);
    }
}
