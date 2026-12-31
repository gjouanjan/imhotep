using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Story;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Tests;

public class StoryTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", file));
    private static StoryBook Book => StoryBook.FromJson(Data("recit/djeser.json"));

    private static Simulation Site()
    {
        var sim = new Simulation(new SimConfig { Monument = MonumentDefinition.FromJson(Data("monuments/djeser.json")), Seed = 7 }.WithMonumentCrew());
        sim.BeginStory();
        return sim;
    }

    private static void Tell(Simulation sim, StoryBook.Step s, float at) => sim.Tell(s.At(at), s.Players, s.Start + at);

    private static string Print(Simulation sim) => string.Join("|",
        string.Join(",", sim.Blocks.State.Select(b => (int)b)), string.Join(",", sim.Site.RampTop), string.Join(",", sim.Site.Height), string.Join(",", sim.Workers.X.Select(x => x.ToString("F2"))),
        string.Join(",", sim.Grid.Cells.Select(c => (int)c)), string.Join(",", sim.GroundBaskets), sim.PitLoads, sim.VaultBuilt);

    [Fact]
    public void Le_recit_compte_six_chapitres_et_dix_huit_trouvailles()
    {
        var book = Book;
        Assert.Equal(6, book.Chapters.Count);
        Assert.Equal(37, book.Steps.Count);
        Assert.InRange(book.Seconds / 60, 12, 20);
        Assert.InRange(book.Chapters[2].Steps.Sum(s => s.Seconds) / 60, 5, 15); // « pas plus de 15 minutes sur les plus grands édifices »
        Assert.Equal(18, book.Finds.Count);
        Assert.Equal(18, book.Finds.Select(f => f.Id).Distinct().Count());
        Assert.All(book.Finds, f => Assert.Contains(f.Family, StoryBook.Families));
        Assert.All(book.Finds, f => Assert.True(f.Text.Length > 60 && f.Where.Length > 10 && (f.Place.Length > 0 || f.Screen is { Length: 2 }), f.Id));
    }

    [Fact]
    public void Voix_sous_titres_et_images_sont_livres_avec_le_jeu()
    {
        foreach (var s in Book.Steps)
        {
            Assert.True(File.Exists(Path.Combine(TestData.RepoRoot, "game", s.Voice["res://".Length..])), s.Voice);
            Assert.NotEmpty(s.Lines);
            Assert.True(s.Lines.Zip(s.Lines.Skip(1)).All(p => p.First.At < p.Second.At), s.Title);
            Assert.True(s.Lines[^1].At < s.Seconds, s.Title);
            Assert.All(s.Lines, l => Assert.True(l.Text.Length <= 170, l.Text));
        }
        foreach (var f in Book.Finds) Assert.True(File.Exists(Path.Combine(TestData.RepoRoot, "game", f.Picture["res://".Length..])), f.Picture);
    }

    [Fact]
    public void L_enceinte_et_les_tableaux_ont_toutes_leurs_images()
    {
        string root = Path.Combine(TestData.RepoRoot, "game", "assets", "recit", "djeser");
        var pieces = System.Text.Json.JsonDocument.Parse(Data("recit/enceinte.json")).RootElement.EnumerateObject().ToList();
        Assert.True(pieces.Count > 20);
        foreach (var piece in pieces)
            Assert.True(File.Exists(Path.Combine(root, "enceinte", piece.Name + ".webp")), piece.Name);
        string code = File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "scripts", "StoryTableau.cs"));
        foreach (var s in Book.Steps.Where(s => s.Tableau.Length > 0)) Assert.Contains($"[\"{s.Tableau}\"]", code);
    }

    [Fact]
    public void Chaque_photo_d_archives_est_livree_avec_son_auteur_et_une_licence_libre()
    {
        var photos = System.Text.Json.JsonDocument.Parse(Data("recit/djeser_photos.json")).RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(photos);
        string[] free = { "domaine public", "CC0", "CC BY 4.0", "Licence Ouverte 2.0" };
        foreach (var p in photos)
        {
            string Of(string key) => p.GetProperty(key).GetString()!;
            Assert.True(File.Exists(Path.Combine(TestData.RepoRoot, "game", Of("image")["res://".Length..])), Of("id"));
            Assert.Contains(Of("licence"), free);
            Assert.All(new[] { "legende", "annee", "source" }, k => Assert.NotEmpty(Of(k)));
            Assert.StartsWith("https://commons.wikimedia.org/wiki/File:", Of("page"));
        }
        foreach (var s in Book.Steps)
            foreach (var c in s.Sketches.Where(c => c.Id.StartsWith("photo:"))) Assert.Contains(photos, p => "photo:" + p.GetProperty("id").GetString() == c.Id);
    }

    [Fact]
    public void Le_roi_est_mis_au_tombeau_puis_on_montre_ou_il_repose()
    {
        var steps = Book.Chapters[2].Steps;
        Assert.NotEmpty(steps[^3].Procession);
        Assert.Equal("caveau", steps[^2].Tableau);
        Assert.Contains(steps[^1].Marks, m => m.Place == "salle:puits");
    }

    [Fact]
    public void Le_chantier_raconte_va_du_sable_a_la_pyramide_achevee()
    {
        var (book, sim) = (Book, Site());
        int before = 0;
        foreach (var s in book.Steps)
            for (float at = 0; at <= s.Seconds; at += 1.5f)
            {
                Tell(sim, s, at);
                Assert.True(sim.StoryStones.Built >= before, s.Title);
                before = sim.StoryStones.Built;
                Assert.Equal(before, sim.Blocks.PlacedCount);
                for (int i = 0; i < sim.Workers.Count; i++)
                    Assert.True(sim.Grid.InBounds((int)sim.Workers.X[i], (int)sim.Workers.Y[i]) && sim.Workers.Z[i] is >= 0 and <= 21, $"{s.Title} : ouvrier {i}, {sim.Workers.Role[i]}");
            }
        Assert.True(sim.IsComplete);
        Assert.True(sim.SubstructureComplete);
        Assert.Equal(1f, sim.StoryWall);
    }

    [Fact]
    public void Revenir_en_arriere_ou_sauter_donne_la_meme_image()
    {
        var (book, told, jumped) = (Book, Site(), Site());
        int[] order = { 28, 6, 14, 3, 17, 9, 16, 12, 8, 36, 10 };
        foreach (int k in order) Tell(jumped, book.Steps[k], book.Steps[k].Seconds * 0.6f);
        for (int k = 0; k <= 10; k++) for (float at = 0; at < book.Steps[k].Seconds; at += 3) Tell(told, book.Steps[k], at);
        Tell(told, book.Steps[10], book.Steps[10].Seconds * 0.6f);
        Assert.Equal(Print(told), Print(jumped));
    }

    [Fact]
    public void Les_attelages_roulent_sans_sauter_et_montent_sur_la_rampe()
    {
        var (book, sim) = (Book, Site());
        var s = book.Steps[book.IndexOf(2, 10)];
        float high = 0;
        for (float at = 5; at < s.Seconds * 0.9f; at += 0.1f)
        {
            Tell(sim, s, at);
            for (int k = 0; k < sim.Sledges.Count; k++)
            {
                high = Math.Max(high, sim.Sledges.Z[k]);
                float step = MathF.Abs(sim.Sledges.X[k] - sim.Sledges.PrevX[k]) + MathF.Abs(sim.Sledges.Y[k] - sim.Sledges.PrevY[k]);
                Assert.True(step < 0.3f, $"attelage {k} : {step} en un vingtième de seconde");
            }
        }
        Assert.True(high > 12, $"plus haut attelage : {high}");
        Assert.Contains(Enumerable.Range(0, sim.Workers.Count), i => sim.Workers.State[i] == WorkerState.Adjusting && sim.Workers.Z[i] > 10);
    }

    [Fact]
    public void La_rampe_est_toujours_une_seule_pente_sans_trou_ni_marche()
    {
        var (book, sim) = (Book, Site());
        int highest = 0;
        foreach (var s in book.Chapters[2].Steps)
            for (float at = 0; at <= s.Seconds; at += 0.25f)
            {
                Tell(sim, s, at);
                var site = sim.Site;
                int[] raised = Enumerable.Range(0, site.RampColumns).Where(k => site.RampTop[k] > site.RampBase[k]).ToArray();
                if (raised.Length == 0) continue;
                highest = Math.Max(highest, site.RampTop[raised[^1]]);
                Assert.True(raised[^1] - raised[0] + 1 == raised.Length, $"{s.Title}, {at} s : rampe en morceaux");
                foreach (int k in raised.Skip(1))
                    Assert.True(site.RampTop[k] - site.RampTop[k - 1] is 0 or 1, $"{s.Title}, {at} s : marche à la colonne {k}");
            }
        Assert.True(highest > 10, $"sommet de la rampe : {highest}");
    }
}
