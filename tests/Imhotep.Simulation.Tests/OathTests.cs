using System.Text.Json;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Tests;

/// <summary>Serments facultatifs : ce qu'on propose, ce qui les rompt, ce que la campagne en garde.</summary>
public class OathTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
    private static OathBook Book => OathBook.FromJson(Data("serments.json"));
    private static OathBook.OathDef Oath(string id) => Book.Oaths.Single(o => o.Id == id);
    private static readonly Judgement Perfect = new() { Year = 18, Expected = 19, Promise = Promise.Kept, Quality = 100, Men = 800, Inspected = true };

    [Fact]
    public void Chaque_seuil_parle_d_un_vrai_monument_a_echeance()
    {
        foreach (var o in Book.Oaths)
            foreach (var (monument, limit) in o.Limits ?? new())
            {
                using var doc = JsonDocument.Parse(Data($"monuments/{monument}.json"), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                bool tomb = doc.RootElement.TryGetProperty("genre", out var g) && g.GetString() == "excavation";
                Assert.Contains(tomb ? "tombe" : "pyramide", o.For);
                Assert.True(doc.RootElement.GetProperty("regne").GetProperty("jugement").GetProperty("attendu").GetInt32() > (o.Rule == "avance" ? limit : 0));
            }
    }

    [Fact]
    public void On_ne_propose_que_ce_qui_a_un_sens_ici()
    {
        Assert.Equal(new[] { "hommes", "assises", "pierres" }, Book.On("djeser", false).Select(o => o.Id));
        Assert.Equal(new[] { "hommes", "couleurs", "avance" }, Book.On("kv17", true).Select(o => o.Id));
        Assert.DoesNotContain(Book.On("kv62", true), o => o.Id == "avance");
        Assert.Contains("an 10", Oath("avance").Describe("kv17", 11));
        Assert.Contains("82 %", Oath("pierres").Describe("djeser", 19));
    }

    [Fact]
    public void Chaque_serment_se_rompt_par_sa_propre_faute()
    {
        void Only(string id, string monument, Judgement fault)
        {
            Assert.False(OathBook.Broken(Oath(id), monument, Perfect, true), id);
            Assert.True(OathBook.Broken(Oath(id), monument, fault, true), id);
        }
        Only("hommes", "djeser", Perfect with { Hurt = 1 });
        Only("assises", "djeser", Perfect with { Hidden = 1 });
        Only("assises", "djeser", Perfect with { Wedged = 1 });
        Only("assises", "djeser", Perfect with { Opened = 1 });
        Only("pierres", "djeser", Perfect with { Quality = 81 });
        Only("couleurs", "kv17", Perfect with { Sketched = 1 });
        Only("avance", "kv17", Perfect with { Year = 19 });
        Assert.All(Book.Oaths, o => Assert.True(OathBook.Broken(o, "kheops", Perfect with { Promise = Promise.Late }, false)));
    }

    [Fact]
    public void La_qualite_ne_se_juge_qu_a_la_fin() =>
        Assert.False(OathBook.Broken(Oath("pierres"), "djeser", Perfect with { Quality = 10 }, false));

    [Fact]
    public void Les_serments_suivent_le_contremaitre_dans_la_sauvegarde()
    {
        var sim = new TombSimulation(new TombConfig { Tomb = TombDefinition.FromJson(Data("monuments/kv62.json")) });
        sim.AttachSupply();
        sim.Lead(new Foreman { House = "corde", Oaths = new() { "hommes", "retire_du_jeu" } });
        var copy = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.Equal(new[] { "hommes" }, Book.SwornWith(copy.Foreman).Select(o => o.Id));
        Assert.Null(Judgement.Of(copy));
        Assert.False(OathBook.Broken(Oath("hommes"), "kv62", Judgement.SoFar(copy)!, false)); // rien n'est rompu au premier jour
        Assert.Empty(Book.SwornWith(null));
    }

    [Fact]
    public void La_campagne_garde_les_serments_tenus_et_n_en_ote_aucun()
    {
        CampaignProgress New() => new(CampaignDefinition.FromJson(Data("campagne/egypte.json")), _ => true);
        var p = New();
        var man = new Foreman { Oaths = new() { "hommes", "pierres" } };
        var kept = Book.Kept(man, "djeser", Perfect with { Hurt = 3 });
        Assert.Equal(new[] { "pierres" }, kept);
        Assert.False(p.KeepOaths("djeser", kept)); // pas encore achevé
        p.Complete("djeser");
        Assert.True(p.KeepOaths("djeser", kept));
        Assert.False(p.KeepOaths("djeser", kept));
        Assert.True(p.KeepOaths("djeser", new[] { "hommes" }));
        var copy = New();
        copy.LoadJson(p.ToJson());
        Assert.Equal(new[] { "pierres", "hommes" }, copy.OathsKept("djeser"));
        copy.LoadJson("""{ "format": 1, "acheves": ["djeser"] }""");
        Assert.Empty(copy.OathsKept("djeser"));
    }

    [Theory, InlineData("\"sans_blesse\"", "\"sans_blessé\""), InlineData("\"djeser\": 82", "\"djeser\": 182"), InlineData("\"id\": \"hommes\"", "\"id\": \"assises\"")]
    public void Un_fichier_errone_est_refuse(string from, string to) => Assert.Throws<FormatException>(() => OathBook.FromJson(Data("serments.json").Replace(from, to)));
}
