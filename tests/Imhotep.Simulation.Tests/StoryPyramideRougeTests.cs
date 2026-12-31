using System.Text.Json;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Story;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

/// <summary>Le récit de la pyramide rouge, tenu aux mêmes règles que les trois premiers.</summary>
public class StoryPyramideRougeTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
    private static readonly StoryBook Book = StoryBook.FromJson(Data("recit/pyramide_rouge.json"));
    private static bool Shipped(string res) => File.Exists(Path.Combine(TestData.RepoRoot, "game", res["res://".Length..]));

    private static Simulation Site()
    {
        var sim = new Simulation(new SimConfig { Monument = MonumentDefinition.FromJson(Data("monuments/pyramide_rouge.json")), Seed = 7 }.WithMonumentCrew());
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
        Assert.Equal(39, Book.Steps.Count);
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
            foreach (var c in s.Sketches)
                if (c.Id.StartsWith("photo:")) Assert.Contains($"\"id\": \"{c.Id["photo:".Length..]}\"", Data("recit/pyramide_rouge_photos.json"));
                else Assert.Contains($"case \"{c.Id}\"", paper);
        }
        foreach (var f in Book.Finds) Assert.True(Shipped(f.Picture), f.Picture);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(tableaux, "\"pyramide_rouge/([a-z_0-9]*[a-z0-9])\"")) Assert.True(Shipped($"res://assets/recit/pyramide_rouge/tableaux/{m.Groups[1].Value}.webp"), m.Value);
    }

    [Fact]
    public void Les_photos_ont_un_auteur_et_une_licence_libre()
    {
        var photos = JsonDocument.Parse(Data("recit/pyramide_rouge_photos.json")).RootElement.EnumerateArray().ToList();
        string[] free = { "domaine public", "CC0", "CC BY 2.0", "CC BY 3.0", "CC BY 4.0", "CC BY-SA 2.5", "CC BY-SA 3.0", "CC BY-SA 4.0", "Licence Ouverte 2.0", "usage libre" };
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
    public void Le_roi_est_depose_dans_la_derniere_salle_puis_l_on_montre_ou_est_son_tombeau()
    {
        var steps = Book.Chapters[2].Steps;
        Assert.NotEmpty(steps[^3].Procession);
        Assert.Equal("cercueil_rouge", steps[^2].Tableau);
        Assert.Contains("Ce n'est pas certain", string.Join(" ", steps[^3].Lines.Select(l => l.Text)));
        Assert.Contains("salle:chambre", steps[^1].Marks.Select(m => m.Place));
        // Scellé après les funérailles, pillé pendant la visite d'aujourd'hui, intact de nouveau quand on revoit le monument neuf.
        var sim = Site();
        float Sealed(int chapter, int step) { var s = Book.Steps[Book.IndexOf(chapter, step)]; Tell(sim, s, s.Seconds); return sim.StoryNow.Sealed; }
        Assert.Equal((0f, 1f, 2f, 2f, 1f), (Sealed(2, 16), Sealed(2, 18), Sealed(3, 5), Sealed(4, 2), Sealed(5, 0)));
    }

    [Fact]
    public void Rien_n_est_creuse_la_rampe_s_arrete_a_soixante_dix_metres_et_le_temple_vient_en_dernier()
    {
        var sim = Site();
        void At(int step, float part) { var s = Book.Steps[Book.IndexOf(2, step)]; Tell(sim, s, s.Seconds * part); }
        int Top() => Enumerable.Range(0, sim.Blocks.Count).Where(b => sim.Blocks.State[b] == BlockState.Placed).Max(b => sim.Blocks.Layer[b]) + 1;
        At(1, 1);
        Assert.Equal((0, 0), (sim.DigPlan.Count, sim.Blocks.PlacedCount));
        At(2, 1);
        Assert.Equal(4, Top()); // les grandes assises
        At(8, 1);
        Assert.Equal(8, Top()); // les plafonds des trois salles
        At(10, 1);
        Assert.Equal(22, Top()); // soixante-dix mètres : la fin de la rampe
        Assert.Equal(0f, sim.TempleProgress);
        At(14, 1);
        Assert.True(sim.IsComplete);
        Assert.Equal(33, sim.Plan.Layers);
        At(15, 0.5f);
        Assert.InRange(sim.TempleProgress, 0.1f, 0.9f);
        At(15, 1);
        Assert.Equal((1f, true), (sim.TempleProgress, sim.TempleInBrick));
    }

    [Fact]
    public void La_pyramide_monte_sans_jamais_redescendre_et_les_rampes_restent_d_un_seul_tenant()
    {
        var sim = Site();
        int before = 0, highest = 0;
        foreach (var s in Book.Steps)
            for (float at = 0; at <= s.Seconds; at += 1.5f)
            {
                Tell(sim, s, at);
                Assert.True(sim.StoryStones.Built >= before, s.Title);
                before = sim.StoryStones.Built;
                Assert.Equal(before, sim.Blocks.PlacedCount);
                for (int i = 0; i < sim.Workers.Count; i++)
                    Assert.True(sim.Grid.InBounds((int)sim.Workers.X[i], (int)sim.Workers.Y[i]) && sim.Workers.Z[i] is >= 0 and <= 34, $"{s.Title} : ouvrier {i}");
                var site = sim.Site;
                int[] raised = Enumerable.Range(0, site.RampColumns).Where(k => site.RampTop[k] > site.RampBase[k]).ToArray();
                if (raised.Length > 0)
                {
                    highest = Math.Max(highest, site.RampTop[raised[^1]]);
                    Assert.True(raised[^1] - raised[0] + 1 == raised.Length, $"{s.Title}, {at} s : rampe en morceaux");
                    foreach (int k in raised.Skip(1)) Assert.True(site.RampTop[k] - site.RampTop[k - 1] is 0 or 1, $"{s.Title}, {at} s : marche à la colonne {k}");
                }
            }
        Assert.True(sim.IsComplete);
        Assert.True(highest > 15, $"rampe droite {highest}");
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
    public void Les_attelages_montent_la_rampe_sans_sauter()
    {
        var sim = Site();
        var s = Book.Steps[Book.IndexOf(2, 10)];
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
        Assert.True(high > 9, $"plus haut attelage : {high}");
    }
}
