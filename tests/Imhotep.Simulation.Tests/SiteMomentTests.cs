using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

/// <summary>Courts événements du décor : un calendrier fixé par la graine, ni trop vide ni trop bavard.</summary>
public class SiteMomentTests
{
    private static string Text => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "evenements.json"));
    private static readonly SiteMoments Book = SiteMoments.FromJson(Text);

    /// <summary>Un jour au milieu de chaque mois, sur tant d'années.</summary>
    private static IEnumerable<ReignDate> Months(int years) =>
        Enumerable.Range(0, years).SelectMany(y => Enumerable.Range(0, 13).Select(m => ReignDate.FromDay(y * 365 + Math.Min(m * 30 + 14, 362), 1)));

    [Fact]
    public void Un_meme_calendrier_pour_une_meme_graine()
    {
        List<string?> Plan(uint seed) => Months(19).Select(d => Book.In(d, seed, SiteMoments.Pyramid)?.Id).ToList();
        Assert.Equal(Plan(1234), Plan(1234));
        Assert.NotEqual(Plan(1234), Plan(7));
    }

    [Fact]
    public void Chaque_mois_a_son_numero() => Assert.Equal(19 * 13, Months(19).Select(SiteMoments.MonthOf).Distinct().Count());

    [Theory, InlineData("pyramide", 19), InlineData("tombe", 11), InlineData("temple", 20)]
    public void Un_chantier_en_voit_quelques_uns_sans_y_passer_sa_vie(string kind, int years)
    {
        double perYear = Enumerable.Range(1, 60).Average(seed => Months(years).Count(d => Book.In(d, (uint)seed, kind) != null)) / years;
        Assert.InRange(perYear, 0.8, 4);
    }

    [Fact]
    public void Chaque_evenement_arrive_un_jour_et_a_sa_saison()
    {
        foreach (string kind in new[] { "pyramide", "tombe", "temple" })
        {
            var seen = Enumerable.Range(1, 20).SelectMany(seed => Months(27).Select(d => (Date: d, Moment: Book.In(d, (uint)seed, kind)))).Where(p => p.Moment != null).ToList();
            Assert.Equal(Book.Moments.Where(m => m.For == kind).Select(m => m.Id).Order(), seen.Select(p => p.Moment!.Id).Distinct().Order());
            Assert.All(seen, p => Assert.Equal(p.Moment!.Season, p.Date.Season));
            Assert.All(seen.Where(p => p.Moment!.CountYears), p => Assert.Contains("année du", p.Date.CountText));
        }
    }

    [Theory, InlineData("\"visuel\": \"vent\"", "\"visuel\": \"orage\""), InlineData("\"duree_s\": 34", "\"duree_s\": 900"), InlineData("\"atteste\"", "\"certain\""), InlineData("\"duree_s\": 27", "\"duree_s\": 300"), InlineData("\"pour\": \"tombe\", \"duree_s\": 30", "\"pour\": \"temple\", \"duree_s\": 30")]
    public void Un_fichier_errone_est_refuse(string from, string to) => Assert.Throws<FormatException>(() => SiteMoments.FromJson(Text.Replace(from, to)));
}
