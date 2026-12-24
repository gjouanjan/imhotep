using System.Text.Json;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Simulation.Tests;

public class CampaignTests
{
    private static string Dir => Path.Combine(TestData.RepoRoot, "game", "data", "campagne");
    private static CampaignDefinition Egypt => CampaignDefinition.FromJson(File.ReadAllText(Path.Combine(Dir, "egypte.json")));

    private static CampaignDefinition Mini(string monuments) => CampaignDefinition.FromJson($$"""
        { "format": 1, "eres": [{ "id": "e" }], "regions": [{ "id": "r" }],
          "sites": [{ "id": "s", "region": "r", "lat": 29, "lon": 31 }], "monuments": [{{monuments}}] }
        """);

    private static string M(string id, int year, params string[] after) =>
        $$"""{ "id": "{{id}}", "site": "s", "ere": "e", "annee": {{year}}, "contexte": "c", "apres": {{JsonSerializer.Serialize(after)}} }""";

    private static CampaignDefinition Chain => Mini(string.Join(",", M("a", -30), M("b", -20, "a"), M("c", -10, "b")));

    [Fact]
    public void La_campagne_du_jeu_est_valide_et_chaque_site_sert()
    {
        var def = Egypt; // lève une exception si invalide
        Assert.All(def.Sites, s => Assert.NotEmpty(def.MonumentsAt(s.Id)));
        Assert.InRange(def.Monuments.Count, 40, 70);
    }

    [Fact]
    public void Les_dix_tombes_royales_suivent_l_ordre_des_regnes_comme_les_autres_monuments()
    {
        string[] reigns = { "kv20", "kv34", "kv35", "wv22", "kv62", "kv57", "kv17", "kv7", "kv11", "kv9" };
        var def = Egypt;
        var kb = Knowledge.KnowledgeBase.Load(f => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "savoir", f)));
        var progress = new CampaignProgress(def, id => reigns.Contains(id));
        for (int i = 0; i < reigns.Length; i++)
        {
            string id = reigns[i];
            if (i > 0) Assert.True(def.Monument(reigns[i - 1]).Year < def.Monument(id).Year);
            Assert.Equal(MonumentState.Available, progress.StateOf(id));
            Assert.All(reigns.Skip(i + 1), later => Assert.Equal(MonumentState.Locked, progress.StateOf(later)));
            progress.Complete(id);
            // Même traitement que les autres : place sur la frise, fiche complète, image d'archives, illustration.
            Assert.True(kb.Entry(id)!.HasSheet);
            Assert.NotEmpty(kb.Sheet(id)!.Images);
            Assert.True(File.Exists(Path.Combine(TestData.RepoRoot, "game", "assets", "carte", "monuments", id + ".png")), id);
        }
    }

    /// <summary>Un ouvrage de l'an 2 ne peut pas attendre la fin d'un autre que le même roi n'ouvrira qu'en l'an 15.</summary>
    [Fact]
    public void Un_monument_ne_demande_jamais_un_chantier_plus_tardif_du_meme_regne()
    {
        // Le premier roi nommé sur la carte ouvre le chantier : « Séthi Ier et Ramsès II » compte pour Séthi.
        string King(string id) => Egypt.Monument(id).Pharaoh.Split(new[] { " et ", ",", " (" }, StringSplitOptions.None)[0];
        int Opening(string id)
        {
            using var doc = JsonDocument.Parse(TestData.MonumentJson(id), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return doc.RootElement.GetProperty("regne").GetProperty("premiere_annee").GetInt32();
        }
        var playable = TestData.PlayableMonuments.ToHashSet();
        Assert.InRange(playable.Count, 19, 60);
        foreach (string id in playable)
            foreach (string before in Egypt.Monument(id).After.Where(b => playable.Contains(b) && King(b) == King(id)))
                Assert.True(Opening(before) <= Opening(id), $"{id} (an {Opening(id)}) demande {before} (an {Opening(before)}), du même roi.");
    }

    /// <summary>La carte affiche les dates du panthéon : un monument absent du catalogue garderait une date à lui.</summary>
    [Fact]
    public void Chaque_monument_de_la_carte_a_ses_dates_dans_le_pantheon()
    {
        var kb = Knowledge.KnowledgeBase.Load(f => File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "savoir", f)));
        Assert.All(Egypt.Monuments, m => Assert.True(kb.Entry(m.Id) is { } e && e.Start <= e.End, m.Id));
    }

    /// <summary>Sans ce réglage versionné, les grandes images scintilleraient de loin (voir SpriteBank.Mipmapped).</summary>
    [Theory]
    [InlineData("carte/carte_couleur.png")]
    [InlineData("carte/carte_papyrus.png")]
    [InlineData("carte/vignettes.png")]
    [InlineData("sprites/blocs.png")]
    [InlineData("sprites/blocs_lisse.png")]
    [InlineData("sprites/entites.png")]
    [InlineData("sprites/pistes.png")]
    [InlineData("sprites/pyramides_reines.png")]
    [InlineData("habillage/portraits/djeser.jpg")]
    [InlineData("habillage/portraits/kheops.jpg")]
    [InlineData("habillage/portraits/tombe.jpg")]
    public void Les_grandes_images_sont_importees_avec_leurs_reductions(string image) =>
        Assert.Contains("mipmaps/generate=true", File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "assets", image + ".import")));

    /// <summary>La planche des pierres pèse 154 Mo telle quelle, 39 Mo compressée pour la carte graphique (BC7), sans différence visible.</summary>
    [Fact]
    public void Les_pierres_des_pyramides_restent_compressees_en_memoire_video()
    {
        string import = File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "assets", "sprites", "blocs_lisse.png.import"));
        Assert.Contains("compress/mode=2", import);
        Assert.Contains("compress/high_quality=true", import);
    }

    [Fact]
    public void La_carte_generee_place_tous_les_sites_dans_le_cadre()
    {
        var def = Egypt;
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "carte.json")));
        var root = doc.RootElement;
        int w = root.GetProperty("largeur").GetInt32(), h = root.GetProperty("hauteur").GetInt32(), marge = root.GetProperty("marge").GetInt32();
        var vignettes = root.GetProperty("vignettes").EnumerateArray().Select(v => v.GetString()).ToHashSet();
        var genres = root.GetProperty("genres_reperes").EnumerateArray().Select(v => v.GetString()).ToHashSet();
        void Inside(JsonElement p)
        {
            Assert.InRange(p.GetProperty("x").GetInt32(), marge, w - marge);
            Assert.InRange(p.GetProperty("y").GetInt32(), marge, h - marge);
        }
        foreach (var s in def.Sites)
        {
            Assert.Contains(s.Vignette, vignettes);
            Inside(root.GetProperty("sites").GetProperty(s.Id));
        }
        foreach (var l in def.Landmarks)
        {
            Assert.Contains(l.Kind, genres);
            Inside(root.GetProperty("reperes").GetProperty(l.Id));
        }
    }

    [Fact]
    public void Chaque_chantier_du_jeu_est_sur_la_carte_et_Djeser_est_ouvert_au_depart()
    {
        var def = Egypt;
        var ids = Directory.GetFiles(Path.Combine(Dir, "..", "monuments"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Where(i => !i.EndsWith("_benchmark")).ToHashSet();
        Assert.All(ids, id => Assert.True(def.Has(id), $"{id} absent de la campagne"));
        Assert.Equal(MonumentState.Available, new CampaignProgress(def, ids.Contains).StateOf("djeser"));
    }

    [Fact]
    public void Achever_un_monument_ouvre_le_suivant()
    {
        var p = new CampaignProgress(Chain, _ => true);
        Assert.Equal(MonumentState.Available, p.StateOf("a"));
        Assert.Equal(MonumentState.Locked, p.StateOf("b"));
        Assert.True(p.Complete("a"));
        Assert.False(p.Complete("a"));
        Assert.False(p.Complete("inconnu"));
        Assert.Equal(MonumentState.Completed, p.StateOf("a"));
        Assert.Equal(MonumentState.Available, p.StateOf("b"));
        Assert.Equal(new[] { "b" }, p.MissingFor("c"));
        Assert.Equal(MonumentState.Available, p.SiteState("s"));
    }

    [Fact]
    public void Un_prerequis_sans_chantier_ne_bloque_pas_mais_transmet_les_siens()
    {
        var p = new CampaignProgress(Chain, id => id != "b");
        Assert.Equal(MonumentState.Locked, p.StateOf("c"));
        Assert.Equal(new[] { "a" }, p.MissingFor("c"));
        p.Complete("a");
        Assert.Equal(MonumentState.ComingSoon, p.StateOf("b"));
        Assert.Equal(MonumentState.Available, p.StateOf("c"));
    }

    [Fact]
    public void Un_chantier_ouvert_le_reste_quand_un_monument_s_ajoute_avant_lui()
    {
        var before = new CampaignProgress(Chain, id => id != "b"); // « b » n'existe pas encore dans le jeu
        Assert.False(before.Open("c")); // essai hors campagne : rien n'est noté
        before.Complete("a");
        Assert.True(before.Open("c"));
        var after = new CampaignProgress(Chain, _ => true);
        after.LoadJson(before.ToJson());
        Assert.Equal(MonumentState.Available, after.StateOf("b"));
        Assert.Equal(MonumentState.Available, after.StateOf("c"));
        after.AdoptOpened(new[] { "b" }); // progression récente : on s'en tient à ce qu'elle note
        after.LoadJson("""{ "format": 1, "acheves": ["a"] }""");
        Assert.Equal(MonumentState.Locked, after.StateOf("c"));
        after.AdoptOpened(new[] { "c", "inconnu" });
        Assert.Equal(MonumentState.Available, after.StateOf("c"));
    }

    [Fact]
    public void Definition_incoherente_refusee()
    {
        Assert.Contains("inconnu ou déclaré après", Assert.Throws<CampaignDefinitionException>(() => Mini(M("a", -10, "z"))).Message);
        Assert.Contains("plus récent", Assert.Throws<CampaignDefinitionException>(() => Mini(M("a", -10) + "," + M("b", -20, "a"))).Message);
        Assert.Contains("en double", Assert.Throws<CampaignDefinitionException>(() => Mini(M("a", -10) + "," + M("a", -10))).Message);
    }

    [Fact]
    public void Progression_sauvegardee_et_fichier_abime_mis_de_cote()
    {
        var dir = Directory.CreateTempSubdirectory("imhotep_campagne").FullName;
        try
        {
            string path = Path.Combine(dir, "campagne.json");
            var p = new CampaignProgress(Chain, _ => true);
            p.Complete("a");
            p.SaveToFile(path);
            var q = new CampaignProgress(Chain, _ => true);
            Assert.True(q.LoadFromFile(path));
            Assert.Equal(new[] { "a" }, q.Completed);

            File.WriteAllText(path, "{ cassé");
            var r = new CampaignProgress(Chain, _ => true);
            Assert.False(r.LoadFromFile(path));
            Assert.Empty(r.Completed);
            Assert.Equal("{ cassé", File.ReadAllText(path + ".abime"));
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Sur la carte, chaque dessin est sur la vraie rive du Nil. Philae est une île ; Abou Rawash et Gizeh sont à la hauteur du Delta, où la ligne s'arrête.</summary>
    [Fact]
    public void Chaque_site_est_sur_sa_rive_du_Nil()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "carte.json")));
        var nile = doc.RootElement.GetProperty("nil").EnumerateArray().Select(p => (X: p[0].GetDouble(), Y: p[1].GetDouble())).ToArray();
        bool East(double x, double y) => nile.Zip(nile.Skip(1)).Count(s => s.First.Y > y != s.Second.Y > y && s.First.X + (y - s.First.Y) / (s.Second.Y - s.First.Y) * (s.Second.X - s.First.X) > x) % 2 == 0;
        string[] east = { "beni_hassan", "akhetaton", "karnak", "louxor", "kom_ombo" };
        foreach (var site in doc.RootElement.GetProperty("sites").EnumerateObject().Where(s => s.Name is not ("philae" or "abou_rawash" or "gizeh")))
            Assert.True(east.Contains(site.Name) == East(site.Value.GetProperty("x").GetDouble(), site.Value.GetProperty("y").GetDouble()), site.Name);
    }
}
