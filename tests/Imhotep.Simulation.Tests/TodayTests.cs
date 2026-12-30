using Imhotep.Simulation.Core;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.Today;

namespace Imhotep.Simulation.Tests;

/// <summary>« Le monument aujourd'hui » : des données complètes, et une usure qui ne touche jamais la partie du joueur.</summary>
public class TodayTests
{
    private static readonly TodayBook Book = TodayBook.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "aujourdhui.json")));

    [Fact]
    public void Chaque_monument_jouable_a_son_etat_actuel()
    {
        Assert.All(TestData.PlayableMonuments, id => Assert.True(Book.Of(id) != null, id));
        Assert.All(Book.Entries.Keys, id => Assert.Contains(id, TestData.PlayableMonuments));
        Assert.All(Book.Entries, e => Assert.True(e.Value.Limits.Length > 0, $"{e.Key} : dire ce que l'image simplifie"));
    }

    [Fact]
    public void L_usure_correspond_au_genre_du_monument()
    {
        foreach (string id in TestData.PlayableMonuments)
        {
            var e = Book.Of(id)!;
            Assert.Equal(id.StartsWith("kv") || id.StartsWith("wv"), e.Tomb != null);
            if (e.Tomb != null) Assert.Contains(e.Tomb.Coffin, new[] { "en_place", "brise", "absent" });
        }
        Assert.All(new[] { "djeser", "rhomboidale", "pyramide_rouge", "kheops", "khephren", "mykerinos" }, id => Assert.NotNull(Book.Of(id)!.Pyramid));
        foreach (var (id, shape) in new[] { ("louxor", GateShape.Louxor), ("ramesseum", GateShape.Ramesseum) })
        {
            Assert.Equal(GateShape.Rows, Book.Of(id)!.Pylon.Count);
            Assert.All(Book.Of(id)!.Pylon, h => Assert.InRange(h, 1, shape.High));
        }
    }

    [Theory]
    [InlineData("""{ "x": { "autrefois": "vers 1250 av. J.-C.", "resume": "Rien.", "changements": [] } }""")]
    [InlineData("""{ "x": { "autrefois": "vers 1250 av. J.-C.", "resume": "Rien.", "changements": [ { "titre": "a", "texte": "b", "certitude": "sûr", "source": "c" } ] } }""")]
    [InlineData("""{ "x": { "autrefois": "vers 1250 av. J.-C.", "resume": "Rien.", "changements": [ { "titre": "a", "texte": "b", "certitude": "atteste" } ] } }""")]
    public void Un_changement_sans_source_ou_sans_certitude_est_refuse(string json) => Assert.Throws<InvalidDataException>(() => TodayBook.FromJson(json));

    [Fact]
    public void Une_pyramide_s_use_sans_toucher_la_partie()
    {
        var sim = new Simulation(new SimConfig { Monument = TestData.Djeser, PrebuiltFraction = 1, Seed = 5 });
        var before = SaveSystem.Serialize(sim);
        var wear = Book.Of("djeser")!.Pyramid!;
        var now = Weathering.Of(sim, wear);
        Assert.True(now.Today);
        Assert.False(sim.Today);
        Assert.Equal(before, SaveSystem.Serialize(sim));

        int Standing(Simulation s) => Enumerable.Range(0, s.Blocks.Count).Count(s.Blocks.IsInMonument);
        Assert.InRange(Standing(now), Standing(sim) / 2, Standing(sim) - 1);
        // Rien ne flotte : ce qui reste repose toujours sur une pierre, comme avant.
        var plan = now.Plan;
        foreach (int id in Enumerable.Range(0, now.Blocks.Count).Where(now.Blocks.IsInMonument).Where(b => now.Blocks.Layer[b] > 0))
            if (plan.BlockIdAt(now.Blocks.BX[id], now.Blocks.BY[id], now.Blocks.Layer[id] - 1) is var under and >= 0 && sim.Blocks.IsInMonument(under)) Assert.True(now.Blocks.IsInMonument(under), $"bloc {id}");
        // Le même chantier donne toujours la même ruine.
        var again = Weathering.Of(sim, wear);
        Assert.Equal(Enumerable.Range(0, now.Blocks.Count).Select(now.Blocks.IsInMonument), Enumerable.Range(0, again.Blocks.Count).Select(again.Blocks.IsInMonument));
    }

    private static TombSimulation Tomb(string id) => new(new TombConfig { Tomb = TombDefinition.FromJson(TestData.MonumentJson(id)), Seed = 42 });

    [Fact]
    public void Une_tombe_fermee_garde_ses_debris_et_une_tombe_visitee_est_degagee()
    {
        foreach (var (id, blocked) in new[] { ("kv7", true), ("kv20", true), ("kv62", false) })
        {
            var sim = Tomb(id);
            var before = TombSave.Serialize(sim);
            var now = Weathering.Of(sim, Book.Of(id));
            Assert.True(now.Today);
            Assert.False(sim.Today);
            Assert.Equal(before, TombSave.Serialize(sim));
            Assert.Equal(blocked, now.Rubble.Any(r => r > 0));
        }
    }

    [Fact]
    public void Un_temple_perd_ses_couleurs_et_son_pylone_s_affaisse()
    {
        foreach (string id in new[] { "karnak_hypostyle", "louxor", "ramesseum", "sphinx", "abou_simbel" })
        {
            var now = Weathering.Of(Tomb(id), Book.Of(id));
            for (int b = 0; b < now.Bands; b++) Assert.Equal(99, now.LineAt(b, FaceWork.Paint));
            Assert.All(now.Rubble, r => Assert.Equal(0, r));
            for (int b = 0; b < Book.Of(id)!.Pylon.Count; b++) Assert.True(now.BuiltOf(b) <= Book.Of(id)!.Pylon[b]);
        }
    }
}
