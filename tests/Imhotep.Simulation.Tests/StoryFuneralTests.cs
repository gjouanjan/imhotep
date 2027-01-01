using Imhotep.Simulation.Story;

namespace Imhotep.Simulation.Tests;

/// <summary>Chaque roi a son cortège : ni la même lumière, ni le même trajet que les autres.</summary>
public class StoryFuneralTests
{
    private static readonly string[] Kings = { "djeser", "kheops", "rhomboidale", "pyramide_rouge", "khephren" };

    private static StoryBook.Step Funeral(string id) => StoryBook.FromJson(Data($"recit/{id}.json")).Steps.Single(s => s.Procession.Count > 0);

    [Fact]
    public void Chaque_cortege_a_une_lumiere_et_une_direction_connues()
    {
        foreach (string id in Kings)
        {
            var step = Funeral(id);
            Assert.Contains(step.Light, new[] { "", "aube", "couchant", "torches" });
            Assert.All(step.Procession, p => Assert.Contains(p.Toward, new[] { "ouest", "nord", "sud", "barque" }));
            Assert.Equal(step.Procession.OrderBy(p => p.At).Select(p => p.At), step.Procession.Select(p => p.At));
        }
    }

    [Fact]
    public void Les_cinq_corteges_sont_tous_differents()
    {
        string Look(string id) { var s = Funeral(id); return s.Light + "/" + string.Join(",", s.Procession.Select(p => p.Toward)); }
        Assert.Equal(Kings.Length, Kings.Select(Look).Distinct().Count());
        Assert.Equal("barque", Funeral("kheops").Procession[0].Toward);
    }

    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
}
