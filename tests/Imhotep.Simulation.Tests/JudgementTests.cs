using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Tests;

/// <summary>Le jugement du roi : échéances, succession et bilan gardé par la campagne.</summary>
public class JudgementTests
{
    private static MonumentDefinition.ReignDef Reign(string id) =>
        MonumentGenre.Of(TestData.MonumentJson(id)) == MonumentGenre.Excavation ? TombDefinition.FromJson(TestData.MonumentJson(id)).Reign! : MonumentDefinition.FromJson(TestData.MonumentJson(id)).Reign!;

    public static IEnumerable<object[]> All => Directory.GetFiles(Path.Combine(TestData.RepoRoot, "game", "data", "monuments"), "*.json")
        .Select(f => Path.GetFileNameWithoutExtension(f)!).Where(n => n != "djeser_benchmark").Select(n => new object[] { n });

    [Theory, MemberData(nameof(All))]
    public void Chaque_chantier_a_une_echeance_tenable_et_dit_ce_qui_est_suppose(string id)
    {
        var r = Reign(id);
        var j = r.Judgement!;
        Assert.InRange(r.FirstYear + r.Years, r.FirstYear + 1, j.Expected + 1); // la durée mesurée tient dans l'échéance
        Assert.Contains(j.Known, k => k.Certainty != "atteste");
        Assert.Equal("", r.RulerIn(j.LastYear).Successor);
        Assert.Equal(j.Successors[0].Name, r.RulerIn(j.LastYear + 1).Successor);
        Assert.Equal(j.Successors[^1].Name, r.RulerIn(j.LastYear + 500).Successor); // il y a toujours un roi
    }

    [Fact]
    public void Les_successeurs_comptent_leurs_propres_annees()
    {
        var djeser = Reign("djeser");
        Assert.Equal(("Sekhemkhet", 1), djeser.RulerIn(29));
        Assert.Equal(("Sekhemkhet", 6), djeser.RulerIn(34));
        Assert.Equal(("Khaba", 1), djeser.RulerIn(35));
        Assert.Equal(("Thoutmosis III", 23), Reign("kv20").RulerIn(23)); // il comptait déjà les siennes du temps d'Hatchepsout
    }

    private static TombSimulation Finish(int startDay)
    {
        var sim = new TombSimulation(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson("kv62")), Seed = 42 });
        sim.AttachSupply();
        sim.Supply!.Days = startDay;
        Assert.Null(Judgement.Of(sim));
        for (int t = 0; t < 3 * 3600 * 20 && !sim.IsComplete; t++) sim.Step();
        return sim;
    }

    [Theory]
    [InlineData(0, Promise.Kept, "")]
    [InlineData(365, Promise.Late, "")]
    [InlineData(2 * 365, Promise.Successor, "Aÿ")]
    public void La_tombe_s_acheve_a_temps_en_retard_ou_sous_le_successeur(int startDay, Promise promise, string successor)
    {
        var sim = Finish(startDay);
        var j = Judgement.Of(sim)!;
        Assert.Equal((promise, successor, 9), (j.Promise, j.Successor, j.Expected));
        Assert.NotEmpty(j.Speech());
        Assert.Equal(startDay == 2 * 365, sim.Supply!.News.Any(n => n.Title == "Le roi est mort"));
        Assert.Equal(startDay > 0, sim.Supply.News.Any(n => n.Title == "L'échéance est passée") || promise == Promise.Successor);
        Assert.Equal(j, Judgement.Of(TombSave.Deserialize(TombSave.Serialize(sim)))); // rechargé, le bilan est le même
    }

    [Fact]
    public void Le_roi_ne_sait_rien_des_defauts_tus()
    {
        var j = new Judgement { Year = 19, Expected = 19, Promise = Promise.Kept, Quality = 80, Men = 300, Inspected = true };
        Assert.Equal(j.Speech(), (j with { Hidden = 4 }).Speech());
        Assert.Contains((j with { Hidden = 4 }).Lines(), l => l.Value == "4 tus" && !l.Good);
        Assert.NotEqual(j.Speech(), (j with { Opened = 1 }).Speech());
        Assert.NotEqual(j.Speech(), (j with { Hurt = 200 }).Speech());
    }

    [Fact]
    public void La_campagne_garde_le_dernier_bilan_et_lit_les_parties_plus_anciennes()
    {
        var def = CampaignDefinition.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "campagne", "egypte.json")));
        var progress = new CampaignProgress(def, _ => true);
        var judgement = new Judgement { Year = 21, Expected = 19, Promise = Promise.Late, Quality = 83, Hurt = 3, Men = 320 };
        Assert.False(progress.Judge("djeser", judgement)); // pas encore achevé
        progress.Complete("djeser");
        Assert.True(progress.Judge("djeser", judgement));
        Assert.False(progress.Judge("djeser", judgement));
        var copy = new CampaignProgress(def, _ => true);
        copy.LoadJson(progress.ToJson());
        Assert.Equal(judgement, copy.JudgementOf("djeser"));
        copy.LoadJson("""{"format":1,"acheves":["djeser"]}""");
        Assert.True(copy.IsCompleted("djeser"));
        Assert.Null(copy.JudgementOf("djeser"));
    }

    [Fact]
    public void Un_chantier_sans_echeance_s_acheve_sans_reproche()
    {
        var tomb = TombDefinition.FromJson(TestData.MonumentJson("kv62"));
        tomb.Reign!.Judgement = null;
        var sim = new TombSimulation(new TombConfig { Tomb = tomb, Seed = 42 });
        sim.AttachSupply();
        for (int t = 0; t < 3 * 3600 * 20 && !sim.IsComplete; t++) sim.Step();
        var j = Judgement.Of(sim)!;
        Assert.Equal(Promise.None, j.Promise);
        Assert.DoesNotContain("attendu", j.YearLine);
    }
}
