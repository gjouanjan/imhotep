using Imhotep.Simulation.Knowledge;

namespace Imhotep.Simulation.Tests;

/// <summary>Le panthéon du savoir : cohérence des vraies données du jeu et règles de déblocage.</summary>
public class KnowledgeTests
{
    private static string DataDir => Path.Combine(TestData.RepoRoot, "game", "data", "savoir");
    private static string Read(string file) => File.ReadAllText(Path.Combine(DataDir, file));
    private static readonly KnowledgeBase Kb = KnowledgeBase.Load(Read);

    [Fact]
    public void Catalogue_covers_the_whole_library_of_the_specification()
    {
        var covered = Kb.Catalogue.SelectMany(m => m.Covers).ToHashSet();
        Assert.Empty(Enumerable.Range(1, 62).Where(n => !covered.Contains(n)));
    }

    [Fact]
    public void Every_playable_monument_has_a_full_sheet()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "..", "monuments"), "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(file);
            if (id.EndsWith("_benchmark")) continue;
            Assert.True(Kb.Sheet(id) != null, $"Le monument jouable « {id} » n'a pas de fiche dans data/savoir/monuments.");
        }
    }

    [Fact]
    public void Every_sheet_and_image_file_is_declared_and_present()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "monuments"), "*.json"))
            Assert.NotNull(Kb.Sheet(Path.GetFileNameWithoutExtension(file)));
        foreach (var i in Kb.Images) Assert.True(File.Exists(Path.Combine(DataDir, "images", i.File)), i.File);
    }

    [Fact]
    public void The_story_opened_by_the_strike_exists_and_can_be_read_again_in_its_sheets()
    {
        var story = Kb.Story(Excavation.TombSimulation.StrikeStory);
        Assert.NotNull(story);
        Assert.NotNull(Kb.Image(story.Image));
        Assert.All(story.Monuments, m => Assert.NotNull(Kb.Sheet(m)));
        Assert.Contains("kv11", story.Monuments);
    }

    /// <summary>Les livres animés : une vraie salle par étape de visite, une vraie paroi, un roi qui a ses cartouches.</summary>
    [Fact]
    public void Every_royal_tomb_has_a_book_that_matches_its_plan()
    {
        var names = RoyalName.FromJson(File.ReadAllText(Path.Combine(DataDir, "..", "cartouches.json")));
        Assert.Equal(10, Kb.Books.Count);
        Assert.Equal(10, Kb.Books.Values.Select(b => b.Scene.Kind).Distinct().Count());
        foreach (var (id, book) in Kb.Books)
        {
            var tomb = Excavation.TombDefinition.FromJson(File.ReadAllText(Path.Combine(DataDir, "..", "monuments", $"{id}.json")));
            var rooms = tomb.Rooms.Select(r => r.Id).ToHashSet();
            Assert.Empty(book.Steps.Select(s => s.Room).Where(r => r.Length > 0 && !rooms.Contains(r)).Select(r => $"{id} : salle {r}"));
            Assert.Equal(book.Tour.Count, book.Tour.Select(s => s.Room).Distinct().Count());
            Assert.Contains(tomb.Rooms.First(r => r.Type == "chambre_funeraire").Id, book.Tour.Select(s => s.Room));
            var walls = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "assets", "tombes", $"{id}.json"))).RootElement;
            foreach (var wall in book.Steps.Where(s => s.Image.StartsWith("paroi:")).Select(s => s.Image[6..].Split('/')))
                Assert.True(walls.TryGetProperty(wall[0], out var sides) && sides.TryGetProperty(wall[1], out _), $"{id} : paroi {wall[0]}/{wall[1]}");
            Assert.True(names.ContainsKey($"{book.King}:1") && names.ContainsKey($"{book.King}:2"), id);
            Assert.All(book.Steps, s => Assert.InRange(s.Text.Length, 40, 420));
        }
    }

    [Fact]
    public void Every_article_has_its_pictures_and_no_picture_is_left_over()
    {
        var used = Kb.Articles.SelectMany(a => a.Pictures.Select(p => p.File).Concat(a.Signs.Length > 0 ? new[] { $"signes_{a.Id}" } : Array.Empty<string>())).Concat(Kb.Books.Values.SelectMany(b => b.Pictures)).ToHashSet();
        var files = Directory.GetFiles(Path.Combine(DataDir, "illustrations"), "*.webp").Select(f => Path.GetFileNameWithoutExtension(f)!).ToHashSet();
        Assert.Empty(used.Except(files));
        Assert.Empty(files.Except(used));
        Assert.True(Kb.Articles.Count(a => a.Group == "dieux") >= 20);
        foreach (var g in Article.Groups.Keys) Assert.Contains(Kb.Articles, a => a.Group == g);
    }

    [Theory]
    [InlineData("articles.json", "\"groupe\": \"vivre\"", "\"groupe\": \"vie\"", "vie")]
    [InlineData("recits.json", "\"image\": \"ramesseum_belzoni\"", "\"image\": \"absente\"", "absente")]
    [InlineData("tombes/kv17.json", "\"lieu\": \"cachette\"", "\"lieu\": \"nulle_part\"", "nulle_part")]
    [InlineData("tombes/kv7.json", "\"genre\": \"crues\"", "\"genre\": \"deluge\"", "deluge")]
    [InlineData("tombes/kv62.json", "archive:kv62_masque", "archive:absente", "absente")]
    [InlineData("recits.json", "\"deir_el_medineh\"", "\"nulle_part\"", "nulle_part")]
    [InlineData("personnages.json", "\"id\": \"nimaathap\", \"certitude\": \"hypothese\"", "\"id\": \"inconnue\", \"certitude\": \"hypothese\"", "inconnue")]
    [InlineData("personnages.json", "\"certitude\": \"hypothese\"", "\"certitude\": \"certain\"", "certitude")]
    [InlineData("catalogue.json", "\"imhotep\"", "\"imotep\"", "imotep")]
    [InlineData("familles.json", "\"den\": [0, 1]", "\"den\": [2, 1]", "deux personnages")]
    [InlineData("familles.json", "\"snefrou\": [2, 1]", "\"snefrou\": [2, 5]", "au-dessus")]
    [InlineData("chronologie.json", "\"resume\"", "\"resumé\"", "chronologie.json")]
    public void Broken_data_is_refused_with_a_clear_message(string file, string from, string to, string expected)
    {
        string Broken(string f) => f == file ? Read(f).Replace(from, to) : Read(f);
        Assert.NotEqual(Read(file), Broken(file));
        var e = Assert.Throws<KnowledgeException>(() => KnowledgeBase.Load(Broken));
        Assert.Contains(expected, e.Message);
    }

    [Fact]
    public void An_image_without_a_free_licence_or_a_source_is_refused()
    {
        const string image = """[{ "id": "x", "fichier": "x.jpg", "titre": "X", "auteur": "Y", "source": "", "licence": "CC BY-NC 4.0" }]""";
        var e = Assert.Throws<KnowledgeException>(() => KnowledgeBase.Load(f => f == "images.json" ? image : Read(f)));
        Assert.Contains("licence", e.Message);
        Assert.Contains("source", e.Message);
    }

    [Fact]
    public void Completing_a_monument_reveals_its_people_once()
    {
        var p = new PantheonProgress();
        Assert.False(p.IsRevealed(Kb, "imhotep"));

        var fresh = p.Complete(Kb, "djeser");
        Assert.Contains(fresh!, x => x.Id == "imhotep");
        Assert.True(p.IsUnlocked("djeser"));
        Assert.True(p.IsRevealed(Kb, "imhotep"));
        Assert.False(p.IsRevealed(Kb, "kheops"));

        Assert.Null(p.Complete(Kb, "djeser"));
        Assert.Null(p.Complete(Kb, "djeser_benchmark"));
        // Imhotep est aussi lié à Sekhemkhet : il n'est pas annoncé une seconde fois.
        Assert.DoesNotContain(p.Complete(Kb, "sekhemkhet")!, x => x.Id == "imhotep");
    }

    [Fact]
    public void Progress_survives_a_restart_and_a_damaged_file_is_kept_aside()
    {
        string dir = Directory.CreateTempSubdirectory("pantheon").FullName;
        string path = Path.Combine(dir, "pantheon.json");
        try
        {
            Assert.Empty(PantheonProgress.LoadFromFile(path).Completed);
            var p = new PantheonProgress();
            p.Complete(Kb, "kv62");
            p.Complete(Kb, "djeser");
            p.SaveToFile(path);
            Assert.Equal(new[] { "kv62", "djeser" }, PantheonProgress.LoadFromFile(path).Completed);

            File.WriteAllText(path, "{ abîmé");
            Assert.Empty(PantheonProgress.LoadFromFile(path).Completed);
            Assert.Equal("{ abîmé", File.ReadAllText(path + ".illisible"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(-2667, -2648, "2667 à 2648 av. J.-C.")]
    [InlineData(-380, 300, "380 av. J.-C. à 300")]
    [InlineData(1922, 1922, "1922")]
    public void Dates_are_readable(int start, int end, string expected) => Assert.Equal(expected, KnowledgeBase.FormatSpan(start, end));
}
