using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Ce qui suit le joueur d'un chantier au suivant : maisons de contremaîtres, savoir-faire, titre.</summary>
public class ForemanTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
    private static ForemanBook Book => ForemanBook.FromJson(Data("contremaitres.json"));
    private static CampaignProgress Progress() => new(CampaignDefinition.FromJson(Data("campagne/egypte.json")), _ => true);
    private static readonly string[] None = Array.Empty<string>();

    [Fact]
    public void Une_maison_grandit_avec_les_monuments_acheves_avec_elle()
    {
        var (book, p) = (Book, Progress());
        var house = book.Houses[0];
        var young = book.Send(house, false, p);
        Assert.False(p.Remember("djeser", house.Id, None)); // pas encore achevé
        p.Complete("djeser");
        Assert.True(p.Remember("djeser", house.Id, None));
        Assert.False(p.Remember("djeser", house.Id, None)); // refaire le même chantier ne compte pas deux fois
        var known = book.Send(house, false, p);
        Assert.NotEqual(young.Rank, known.Rank);
        Assert.All(known.Effects, e => Assert.True(MathF.Abs(e.Value - 1f) > MathF.Abs(young.Effects[e.Key] - 1f)));
        Assert.Equal(young.Rank, book.Send(book.Houses[1], false, p).Rank);
        Assert.NotEqual(known.Name, book.Send(house, true, p).Name); // d'un millénaire à l'autre, ce n'est plus le même homme
    }

    [Fact]
    public void La_partie_garde_maisons_et_savoir_faire_et_accepte_les_anciennes()
    {
        var p = Progress();
        p.Complete("djeser");
        p.Remember("djeser", "corde", new[] { "leviers", "cordages" });
        var copy = Progress();
        copy.LoadJson(p.ToJson());
        Assert.Equal("corde", copy.ForemanOf("djeser"));
        Assert.Equal(p.Skills.Order(), copy.Skills.Order());
        copy.LoadJson("""{ "format": 1, "acheves": ["djeser"] }""");
        Assert.Null(copy.ForemanOf("djeser"));
        Assert.Empty(copy.Skills);
    }

    [Fact]
    public void Le_titre_ne_compte_que_les_monuments_rendus_a_temps()
    {
        var (book, p) = (Book, Progress());
        p.Complete("djeser");
        p.Judge("djeser", new Judgement { Promise = Promise.Late });
        Assert.Equal(book.Titles[0].Name, book.TitleOf(p));
        p.Judge("djeser", new Judgement { Promise = Promise.Kept });
        Assert.Equal(book.Titles[1].Name, book.TitleOf(p));
    }

    [Fact]
    public void Kheops_part_de_ce_que_Djeser_a_appris_mais_pas_de_tout()
    {
        var sim = new Simulation(TestData.KheopsSite);
        var helped = sim.Skills!.Inherit(TestData.Skills.Skills.Select(s => s.Id).ToList());
        Assert.Equal(4, helped.Count);
        Assert.All(helped, k => Assert.InRange(sim.Skills.Progress[k], 0.1f, 0.9f));
        Assert.All(sim.Skills.Catalogue.Skills.Where(s => s.Inherits != null).SelectMany(s => s.Inherits!.Keys), id => Assert.True(TestData.Skills.IndexOf(id) >= 0, id));
        Assert.Empty(new Simulation(TestData.KheopsSite).Skills!.Inherit(None));
    }

    [Fact]
    public void Le_contremaitre_change_le_chantier_et_reste_dans_la_sauvegarde()
    {
        var man = Book.Send(Book.Houses.Find(h => h.Id == "niveau")!, false, Progress());
        var plain = new Simulation(TestData.DjeserSite(1234));
        var led = new Simulation(TestData.DjeserSite(1234));
        Assert.True(led.Lead(man));
        Assert.False(led.Lead(man));
        Assert.True(led.FlawChance < plain.FlawChance);
        for (int t = 0; t < 200; t++) led.Step();
        var copy = SaveSystem.Deserialize(SaveSystem.Serialize(led));
        Assert.Equal((man.Name, man.HouseName, man.Rank), (copy.Foreman!.Name, copy.Foreman.HouseName, copy.Foreman.Rank));
        Assert.Equal(led.FlawChance, copy.FlawChance);
        Assert.False(copy.Lead(man)); // on ne change pas de contremaître en route
    }

    [Fact]
    public void Dans_une_tombe_de_bons_meneurs_creusent_plus_vite()
    {
        const string id = "corde";
        var p = Progress();
        var house = Book.Houses.Find(h => h.Id == id)!;
        foreach (string m in new[] { "djeser", "kheops", "kv34", "kv35", "wv22", "kv62" }) { p.Complete(m); p.Remember(m, id, None); }
        double Time(Foreman? man)
        {
            double total = 0;
            foreach (uint seed in new uint[] { 1, 2, 3, 4 })
            {
                var sim = new TombSimulation(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson("kv20")), Seed = seed });
                if (man != null) sim.Lead(man);
                while (!sim.IsComplete) { if (sim.RockWaiting >= 0) sim.OrderRock(0); sim.Step(); }
                total += sim.GameSeconds;
            }
            return total;
        }
        var man = Book.Send(house, true, p);
        Assert.Equal("illustre", man.Rank);
        double plain = Time(null), led = Time(man);
        Assert.True(led < plain, $"{led:F0} s contre {plain:F0} s");
        Assert.True(led > plain * 0.8, $"{led:F0} s contre {plain:F0} s"); // un coup de main, pas un raccourci
    }

    [Fact]
    public void Un_plafond_est_moins_dangereux_avec_une_maison_prudente()
    {
        var sim = new TombSimulation(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson("kv17")) });
        var order = sim.Config.Tomb.Incidents![0].Orders[2];
        Assert.Equal(order.Risk, sim.RiskOf(order));
        Assert.True(sim.Lead(Book.Send(Book.Houses.Find(h => h.Id == "niveau")!, true, Progress())));
        Assert.True(sim.RiskOf(order) < order.Risk);
        for (int t = 0; t < 100; t++) sim.Step();
        var copy = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.Equal(sim.RiskOf(order), copy.RiskOf(order));
    }

    [Fact]
    public void Un_fichier_incoherent_est_refuse()
    {
        string json = Data("contremaitres.json");
        Assert.Throws<FormatException>(() => ForemanBook.FromJson(json.Replace("\"qualite\": 1.03", "\"qualite\": 3")));
        Assert.Throws<FormatException>(() => ForemanBook.FromJson(json.Replace("\"malfacon\"", "\"chance\"")));
    }
}
