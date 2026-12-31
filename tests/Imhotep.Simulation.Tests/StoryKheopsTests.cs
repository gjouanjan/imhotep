using System.Text.Json;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Story;

namespace Imhotep.Simulation.Tests;

/// <summary>Le récit de Khéops, tenu aux mêmes règles que celui de Djéser.</summary>
public class StoryKheopsTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
    private static readonly StoryBook Book = StoryBook.FromJson(Data("recit/kheops.json"));
    private static bool Shipped(string res) => File.Exists(Path.Combine(TestData.RepoRoot, "game", res["res://".Length..]));

    private static Simulation Site()
    {
        var sim = new Simulation(new SimConfig { Monument = MonumentDefinition.FromJson(Data("monuments/kheops.json")), Seed = 7 }.WithMonumentCrew());
        sim.BeginStory();
        return sim;
    }

    private static void Tell(Simulation sim, StoryBook.Step s, float at) => sim.Tell(s.At(at), s.Players, s.Start + at);

    private static string Print(Simulation sim) => string.Join("|",
        string.Join(",", sim.Blocks.State.Select(b => (int)b)), string.Join(",", sim.Site.RampTop), string.Join(",", sim.Site.WrapLoad), string.Join(",", sim.Site.Height),
        string.Join(",", sim.Workers.X.Select(x => x.ToString("F2"))), string.Join(",", sim.GroundBaskets), sim.StoryNow);

    [Fact]
    public void Le_recit_a_six_chapitres_dix_huit_trouvailles_et_moins_d_un_quart_d_heure_de_chantier()
    {
        Assert.Equal(6, Book.Chapters.Count);
        Assert.Equal(37, Book.Steps.Count);
        Assert.InRange(Book.Seconds / 60, 12, 20);
        Assert.InRange(Book.Chapters[2].Steps.Sum(s => s.Seconds) / 60, 5, 15);
        Assert.Equal(18, Book.Finds.Select(f => f.Id).Distinct().Count());
        Assert.All(Book.Finds, f => Assert.Contains(f.Family, StoryBook.Families));
        Assert.All(Book.Finds, f => Assert.True(f.Text.Length > 60 && f.Where.Length > 10, f.Id));
        Assert.Equal(3, Book.End.Looks.Count);
    }

    [Fact]
    public void Voix_sous_titres_croquis_tableaux_et_images_sont_livres()
    {
        string scripts = Path.Combine(TestData.RepoRoot, "game", "scripts");
        string tableaux = File.ReadAllText(Path.Combine(scripts, "StoryTableau.cs")), paper = File.ReadAllText(Path.Combine(scripts, "StoryPaper.cs"));
        foreach (var s in Book.Steps)
        {
            Assert.True(Shipped(s.Voice), s.Voice);
            Assert.NotEmpty(s.Lines);
            Assert.True(s.Lines.Zip(s.Lines.Skip(1)).All(p => p.First.At < p.Second.At) && s.Lines[^1].At < s.Seconds, s.Title);
            Assert.All(s.Lines, l => Assert.True(l.Text.Length <= 170, l.Text));
            if (s.Tableau.Length > 0) Assert.Contains($"[\"{s.Tableau}\"]", tableaux);
            foreach (var c in s.Sketches) Assert.Contains($"case \"{c.Id}\"", paper);
        }
        foreach (var f in Book.Finds) Assert.True(Shipped(f.Picture), f.Picture);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(tableaux, "\"kheops/([a-z_0-9]*[a-z0-9])\"")) Assert.True(Shipped($"res://assets/recit/kheops/tableaux/{m.Groups[1].Value}.webp"), m.Value);
        foreach (string piece in new[] { "corps", "devant", "couvercle" }) Assert.True(Shipped($"res://assets/recit/kheops/tableaux/sarcophage_{piece}.webp"), piece);
    }

    [Fact]
    public void Les_photos_ont_un_auteur_et_une_licence_libre()
    {
        var photos = JsonDocument.Parse(Data("recit/kheops_photos.json")).RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(photos);
        string[] free = { "domaine public", "CC0", "CC BY 4.0", "Licence Ouverte 2.0" };
        foreach (var p in photos)
        {
            string Of(string key) => p.GetProperty(key).GetString()!;
            Assert.True(Shipped(Of("image")), Of("id"));
            Assert.Contains(Of("licence"), free);
            Assert.All(new[] { "legende", "annee", "source" }, k => Assert.NotEmpty(Of(k)));
            Assert.StartsWith("https://commons.wikimedia.org/wiki/File:", Of("page"));
        }
    }

    [Fact]
    public void Le_roi_est_depose_puis_le_tombeau_est_ferme_et_l_on_montre_ou_il_repose()
    {
        var steps = Book.Chapters[2].Steps;
        Assert.NotEmpty(steps[^4].Procession);
        Assert.Equal("sarcophage", steps[^3].Tableau);
        Assert.Equal(0, steps[^2].At(0).Sealed);
        Assert.Equal(1, steps[^2].At(steps[^2].Seconds).Sealed);
        Assert.Contains(steps[^1].Marks, m => m.Place == "salle:roi");
        Assert.Equal(2, Book.Chapters[3].Steps[0].At(1).Sealed); // quand on visite, des voleurs sont déjà passés
    }

    [Fact]
    public void La_pyramide_monte_sans_jamais_redescendre_et_les_rampes_restent_d_un_seul_tenant()
    {
        var sim = Site();
        int before = 0, highest = 0, wrapped = 0;
        foreach (var s in Book.Steps)
            for (float at = 0; at <= s.Seconds; at += 1.5f)
            {
                Tell(sim, s, at);
                Assert.True(sim.StoryStones.Built >= before, s.Title);
                before = sim.StoryStones.Built;
                Assert.Equal(before, sim.Blocks.PlacedCount);
                for (int i = 0; i < sim.Workers.Count; i++)
                    Assert.True(sim.Grid.InBounds((int)sim.Workers.X[i], (int)sim.Workers.Y[i]) && sim.Workers.Z[i] is >= 0 and <= 47, $"{s.Title} : ouvrier {i}");
                var site = sim.Site;
                int[] raised = Enumerable.Range(0, site.RampColumns).Where(k => site.RampTop[k] > site.RampBase[k]).ToArray();
                if (raised.Length > 0)
                {
                    highest = Math.Max(highest, site.RampTop[raised[^1]]);
                    Assert.True(raised[^1] - raised[0] + 1 == raised.Length, $"{s.Title}, {at} s : rampe en morceaux");
                    foreach (int k in raised.Skip(1)) Assert.True(site.RampTop[k] - site.RampTop[k - 1] is 0 or 1, $"{s.Title}, {at} s : marche à la colonne {k}");
                }
                // La rampe qui tourne avance d'un bout à l'autre : jamais de tronçon en l'air devant un trou.
                int[] done = Enumerable.Range(0, sim.Plan.Wrap!.Columns.Count).Where(k => site.WrapDone(k)).ToArray();
                if (s.At(at).Casing > 0) continue; // elle se démonte alors par le haut
                wrapped = Math.Max(wrapped, done.Length);
                Assert.Equal(Enumerable.Range(0, done.Length), done);
            }
        Assert.True(sim.IsComplete);
        Assert.True(highest > 10 && wrapped == sim.Plan.Wrap!.Columns.Count, $"rampe droite {highest}, rampe tournante {wrapped}");
    }

    [Fact]
    public void Sauter_d_une_etape_a_l_autre_donne_la_meme_image()
    {
        var (told, jumped) = (Site(), Site());
        foreach (int k in new[] { 28, 6, 14, 3, 17, 9, 16, 36, 15 }) Tell(jumped, Book.Steps[k], Book.Steps[k].Seconds * 0.6f);
        for (int k = 0; k <= 15; k++) for (float at = 0; at < Book.Steps[k].Seconds; at += 5) Tell(told, Book.Steps[k], at);
        Tell(told, Book.Steps[15], Book.Steps[15].Seconds * 0.6f);
        Assert.Equal(Print(told), Print(jumped));
    }

    [Fact]
    public void Les_attelages_montent_la_rampe_tournante_sans_sauter()
    {
        var sim = Site();
        var s = Book.Steps[Book.IndexOf(2, 9)];
        float high = 0;
        for (float at = 5; at < s.Seconds * 0.9f; at += 0.1f)
        {
            Tell(sim, s, at);
            for (int k = 0; k < sim.Sledges.Count; k++)
            {
                high = Math.Max(high, sim.Sledges.Z[k]);
                float step = MathF.Abs(sim.Sledges.X[k] - sim.Sledges.PrevX[k]) + MathF.Abs(sim.Sledges.Y[k] - sim.Sledges.PrevY[k]);
                Assert.True(step < 0.3f, $"attelage {k} à {at} s : {step} en un vingtième de seconde");
            }
        }
        Assert.True(high > 16, $"plus haut attelage : {high}");
    }
}
