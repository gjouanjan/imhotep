using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Knowledge;

public sealed class KnowledgeException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public KnowledgeException(IReadOnlyList<string> errors)
        : base("Données du panthéon invalides :\n- " + string.Join("\n- ", errors)) => Errors = errors;
}

/// <summary>
/// Le « puits de savoir » (§27) : chronologie, personnages, familles, catalogue des monuments et fiches,
/// lus depuis game/data/savoir. Une fiche se rattache à une définition de monument par le même « id ».
/// Les années sont des entiers, négatifs avant notre ère (-2667 = 2667 av. J.-C.).
/// </summary>
public sealed class KnowledgeBase
{
    /// <summary>Niveaux de certitude imposés par le cahier des charges (§4.7 et §27.4).</summary>
    public static readonly string[] Certainties = { "atteste", "hypothese", "discute", "simplification" };
    /// <summary>Seules licences acceptées pour une image livrée avec le jeu (§22.6).</summary>
    public static readonly string[] AllowedLicences = { "Domaine public", "CC0 1.0" };
    public static readonly string[] Silhouettes =
        { "mastaba", "pyramide_degres", "pyramide", "pyramide_rhomboidale", "sphinx", "temple", "tombe", "colosse", "obelisque", "ville" };

    public List<Period> Periods { get; private set; } = new();
    public List<CatalogueEntry> Catalogue { get; private set; } = new();
    public List<Person> People { get; private set; } = new();
    public List<Family> Families { get; private set; } = new();
    public List<ArchiveImage> Images { get; private set; } = new();
    /// <summary>Récits qui s'ouvrent quand le chantier rejoint un fait historique.</summary>
    public List<Story> Stories { get; private set; } = new();
    /// <summary>Articles sur les dieux, la tombe, le temple et la vie : toujours ouverts.</summary>
    public List<Article> Articles { get; private set; } = new();
    public Dictionary<string, MonumentSheet> Sheets { get; } = new();
    /// <summary>Les dix tombes royales qui ont leur livre animé.</summary>
    public static readonly string[] RoyalTombs = { "kv20", "kv34", "kv35", "wv22", "kv62", "kv57", "kv17", "kv7", "kv11", "kv9" };
    public Dictionary<string, RoyalBook> Books { get; } = new();

    private Dictionary<string, CatalogueEntry> _entries = new();
    private Dictionary<string, Person> _people = new();
    private Dictionary<string, ArchiveImage> _images = new();

    public CatalogueEntry? Entry(string id) => _entries.GetValueOrDefault(id);
    public Person? Person(string id) => _people.GetValueOrDefault(id);
    public ArchiveImage? Image(string id) => _images.GetValueOrDefault(id);
    public Story? Story(string id) => Stories.Find(s => s.Id == id);
    public Article? Article(string id) => Articles.Find(a => a.Id == id);
    public RoyalBook? Book(string id) => Books.GetValueOrDefault(id);
    public MonumentSheet? Sheet(string id) => Sheets.GetValueOrDefault(id);

    /// <summary>Monuments dont l'achèvement révèle ce personnage, dans l'ordre chronologique.</summary>
    public IEnumerable<CatalogueEntry> MonumentsOf(string personId) => Catalogue.Where(m => m.People.Contains(personId));

    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Une faute de frappe dans une clé est signalée au lieu d'être ignorée en silence.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Charge et valide tout le savoir. <paramref name="read"/> reçoit un chemin relatif à data/savoir.</summary>
    public static KnowledgeBase Load(Func<string, string> read)
    {
        var kb = new KnowledgeBase
        {
            Periods = Parse<List<Period>>(read, "chronologie.json"),
            Catalogue = Parse<List<CatalogueEntry>>(read, "catalogue.json").OrderBy(m => m.Start).ToList(),
            People = Parse<List<Person>>(read, "personnages.json"),
            Families = Parse<List<Family>>(read, "familles.json"),
            Images = Parse<List<ArchiveImage>>(read, "images.json"),
            Stories = Parse<List<Story>>(read, "recits.json"),
            Articles = Parse<List<Article>>(read, "articles.json"),
        };
        foreach (var m in kb.Catalogue.Where(m => m.HasSheet))
            kb.Sheets[m.Id] = Parse<MonumentSheet>(read, $"monuments/{m.Id}.json");

        foreach (var id in RoyalTombs) kb.Books[id] = Parse<RoyalBook>(read, $"tombes/{id}.json");

        var errors = kb.Validate();
        if (errors.Count > 0) throw new KnowledgeException(errors);
        kb._entries = kb.Catalogue.ToDictionary(m => m.Id);
        kb._people = kb.People.ToDictionary(p => p.Id);
        kb._images = kb.Images.ToDictionary(i => i.Id);
        return kb;
    }

    private static T Parse<T>(Func<string, string> read, string file)
    {
        try { return JsonSerializer.Deserialize<T>(read(file), Options) ?? throw new KnowledgeException(new[] { $"{file} : fichier vide." }); }
        catch (JsonException e) { throw new KnowledgeException(new[] { $"{file} : {e.Message}" }); }
    }

    private List<string> Validate()
    {
        var e = new List<string>();
        void Unique(IEnumerable<string> ids, string what)
        {
            foreach (var g in ids.GroupBy(x => x).Where(g => g.Count() > 1 || g.Key.Length == 0)) e.Add($"{what} : id « {g.Key} » vide ou en double.");
        }
        void Certain(string c, string where) { if (!Certainties.Contains(c)) e.Add($"{where} : certitude « {c} » inconnue."); }

        Unique(Periods.Select(p => p.Id), "chronologie");
        Unique(Catalogue.Select(m => m.Id), "catalogue");
        Unique(People.Select(p => p.Id), "personnages");
        Unique(Families.Select(f => f.Id), "familles");
        Unique(Images.Select(i => i.Id), "images");
        var people = People.Select(p => p.Id).ToHashSet();
        var images = Images.Select(i => i.Id).ToHashSet();

        foreach (var p in Periods.Where(p => p.End <= p.Start)) e.Add($"période « {p.Id} » : dates inversées.");
        foreach (var m in Catalogue)
        {
            if (m.End < m.Start) e.Add($"catalogue « {m.Id} » : dates inversées.");
            if (!Periods.Any(p => m.Start >= p.Start && m.Start <= p.End)) e.Add($"catalogue « {m.Id} » : hors de toute période.");
            if (!Silhouettes.Contains(m.Silhouette)) e.Add($"catalogue « {m.Id} » : silhouette « {m.Silhouette} » inconnue.");
            foreach (var id in m.People.Where(id => !people.Contains(id))) e.Add($"catalogue « {m.Id} » : personnage « {id} » inconnu.");
        }
        foreach (var p in People)
        {
            if (p.End < p.Start) e.Add($"personnage « {p.Id} » : dates inversées.");
            foreach (var l in p.Links())
            {
                if (!people.Contains(l.Id)) e.Add($"personnage « {p.Id} » : parent ou conjoint « {l.Id} » inconnu.");
                if (l.Id == p.Id) e.Add($"personnage « {p.Id} » : lié à lui-même.");
                Certain(l.Certainty, $"personnage « {p.Id} »");
            }
            if (!Catalogue.Any(m => m.People.Contains(p.Id))) e.Add($"personnage « {p.Id} » : aucun monument ne le révèle.");
        }
        foreach (var f in Families)
        {
            var seen = new HashSet<(int, int)>();
            foreach (var (id, pos) in f.Cells)
            {
                if (!people.Contains(id)) { e.Add($"famille « {f.Id} » : personnage « {id} » inconnu."); continue; }
                if (pos.Length != 2) { e.Add($"famille « {f.Id} » : « {id} » attend [colonne, génération]."); continue; }
                if (!seen.Add((pos[0], pos[1]))) e.Add($"famille « {f.Id} » : deux personnages en [{pos[0]}, {pos[1]}].");
                var p = People.First(x => x.Id == id);
                foreach (var parent in new[] { p.Father, p.Mother })
                    if (parent != null && f.Cells.TryGetValue(parent.Id, out var pp) && pp.Length == 2 && pp[1] >= pos[1])
                        e.Add($"famille « {f.Id} » : « {parent.Id} » doit être au-dessus de « {id} ».");
            }
        }
        foreach (var p in People.Where(p => Families.Count(f => f.Cells.ContainsKey(p.Id)) != 1))
            e.Add($"personnage « {p.Id} » : doit figurer dans une famille et une seule.");
        foreach (var i in Images)
        {
            if (!AllowedLicences.Contains(i.Licence)) e.Add($"image « {i.Id} » : licence « {i.Licence} » non autorisée.");
            if (i.File.Length == 0 || i.Author.Length == 0 || i.Title.Length == 0 || !i.Source.StartsWith("https://"))
                e.Add($"image « {i.Id} » : fichier, titre, auteur et adresse de la source sont obligatoires.");
        }
        Unique(Stories.Select(s => s.Id), "récits");
        foreach (var s in Stories)
        {
            if (s.Title.Length == 0 || s.Hook.Length == 0 || s.Steps.Count == 0) e.Add($"récit « {s.Id} » : titre, accroche et étapes sont obligatoires.");
            if (s.Knowledge.Count == 0 || s.Sources.Count == 0) e.Add($"récit « {s.Id} » : au moins un point de certitude et une source.");
            foreach (var k in s.Knowledge) Certain(k.Certainty, $"récit « {s.Id} »");
            if (!images.Contains(s.Image)) e.Add($"récit « {s.Id} » : image « {s.Image} » absente de images.json.");
            foreach (var id in s.Monuments.Where(id => !Catalogue.Any(m => m.Id == id))) e.Add($"récit « {s.Id} » : monument « {id} » inconnu.");
        }
        Unique(Articles.Select(a => a.Id), "articles");
        foreach (var a in Articles)
        {
            if (!Imhotep.Simulation.Knowledge.Article.Groups.ContainsKey(a.Group)) e.Add($"article « {a.Id} » : groupe « {a.Group} » inconnu.");
            if (a.Name.Length == 0 || a.Hook.Length == 0 || a.Paragraphs.Count == 0 || a.Pictures.Count == 0) e.Add($"article « {a.Id} » : nom, accroche, texte et illustration sont obligatoires.");
            if (a.Knowledge.Count == 0 || a.Sources.Count == 0) e.Add($"article « {a.Id} » : au moins un point de certitude et une source.");
            foreach (var k in a.Knowledge) Certain(k.Certainty, $"article « {a.Id} »");
            foreach (var id in a.Monuments.Where(id => !Catalogue.Any(m => m.Id == id))) e.Add($"article « {a.Id} » : monument « {id} » inconnu.");
        }
        foreach (var (id, b) in Books) e.AddRange(b.Errors(id, images));
        foreach (var (id, s) in Sheets)
        {
            if (s.Id != id) e.Add($"fiche « {id} » : l'id interne est « {s.Id} ».");
            if (s.Context.Hook.Length == 0 || s.Context.Paragraphs.Count == 0 || s.Context.Challenge.Length == 0) e.Add($"fiche « {id} » : contexte incomplet.");
            if (s.Discovery.Count == 0) e.Add($"fiche « {id} » : découverte manquante.");
            if (s.History.Count == 0) e.Add($"fiche « {id} » : histoire manquante.");
            if (s.Sources.Count == 0) e.Add($"fiche « {id} » : au moins une source.");
            if (s.Knowledge.Count == 0) e.Add($"fiche « {id} » : au moins un point de certitude.");
            foreach (var k in s.Knowledge) Certain(k.Certainty, $"fiche « {id} »");
            foreach (var i in s.Images.Where(i => !images.Contains(i))) e.Add($"fiche « {id} » : image « {i} » absente de images.json.");
            foreach (var list in new[] { s.Discovery, s.History })
                for (int n = 1; n < list.Count; n++)
                    if (list[n].Year < list[n - 1].Year) e.Add($"fiche « {id} » : « {list[n].Title} » n'est pas dans l'ordre chronologique.");
        }
        return e;
    }

    /// <summary>« 2667 av. J.-C. », « 1922 ».</summary>
    public static string FormatYear(int y) => y < 0 ? $"{-y} av. J.-C." : y.ToString();

    public static string FormatSpan(int start, int end) =>
        start == end ? FormatYear(start) : start < 0 && end < 0 ? $"{-start} à {-end} av. J.-C." : $"{FormatYear(start)} à {FormatYear(end)}";
}

public sealed class Period
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("debut")] public int Start { get; set; }
    [JsonPropertyName("fin")] public int End { get; set; }
    [JsonPropertyName("couleur")] public string Color { get; set; } = "#c9a66b";
    [JsonPropertyName("dynasties")] public string Dynasties { get; set; } = "";
    [JsonPropertyName("resume")] public string Summary { get; set; } = "";
}

public sealed class CatalogueEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    /// <summary>Numéros de la bibliothèque du cahier des charges (§4) couverts par ce projet.</summary>
    [JsonPropertyName("couvre")] public List<int> Covers { get; set; } = new();
    /// <summary>« monument », « ensemble », « necropole » ou « ville ».</summary>
    [JsonPropertyName("type")] public string Kind { get; set; } = "monument";
    [JsonPropertyName("silhouette")] public string Silhouette { get; set; } = "temple";
    [JsonPropertyName("debut")] public int Start { get; set; }
    [JsonPropertyName("fin")] public int End { get; set; }
    [JsonPropertyName("lieu")] public string Place { get; set; } = "";
    /// <summary>Personnages révélés par l'achèvement du monument.</summary>
    [JsonPropertyName("personnages")] public List<string> People { get; set; } = new();
    [JsonPropertyName("fiche")] public bool HasSheet { get; set; }
}

public sealed class Link
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("certitude")] public string Certainty { get; set; } = "atteste";
}

public sealed class Person
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    /// <summary>« pharaon », « reine », « prince », « batisseur » ou « explorateur ».</summary>
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    /// <summary>Règne pour un pharaon, période d'activité ou vie pour les autres (dates approchées). Pas de fin pour une personne vivante.</summary>
    [JsonPropertyName("debut")] public int Start { get; set; }
    [JsonPropertyName("fin")] public int? End { get; set; }

    [JsonIgnore] public string DisplayDates => End is int end ? KnowledgeBase.FormatSpan(Start, end) : $"né en {Start}";
    [JsonPropertyName("pere")] public Link? Father { get; set; }
    [JsonPropertyName("mere")] public Link? Mother { get; set; }
    [JsonPropertyName("conjoints")] public List<Link> Spouses { get; set; } = new();
    [JsonPropertyName("resume")] public string Summary { get; set; } = "";

    public IEnumerable<Link> Links()
    {
        if (Father != null) yield return Father;
        if (Mother != null) yield return Mother;
        foreach (var s in Spouses) yield return s;
    }
}

public sealed class Family
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("note")] public string Note { get; set; } = "";
    /// <summary>Place de chaque personnage dans l'arbre : [colonne, génération].</summary>
    [JsonPropertyName("cases")] public Dictionary<string, int[]> Cells { get; set; } = new();
}

/// <summary>Image d'archive livrée avec le jeu, toujours accompagnée de son auteur, de sa source et de sa licence.</summary>
public sealed class ArchiveImage
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>Nom du fichier dans game/data/savoir/images.</summary>
    [JsonPropertyName("fichier")] public string File { get; set; } = "";
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    [JsonPropertyName("auteur")] public string Author { get; set; } = "";
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("licence")] public string Licence { get; set; } = "";
}

/// <summary>Un fait historique raconté au moment où le joueur le vit, puis relu dans la fiche des monuments liés.</summary>
public sealed class Story
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("accroche")] public string Hook { get; set; } = "";
    [JsonPropertyName("etapes")] public List<Step> Steps { get; set; } = new();
    [JsonPropertyName("certitudes")] public List<MonumentSheet.KnowledgePoint> Knowledge { get; set; } = new();
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    /// <summary>Ce que l'image montre du récit ; son titre, son auteur et sa licence viennent de images.json.</summary>
    [JsonPropertyName("legende")] public string Caption { get; set; } = "";
    [JsonPropertyName("monuments")] public List<string> Monuments { get; set; } = new();
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();

    public sealed class Step
    {
        [JsonPropertyName("date")] public string Date { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }
}

/// <summary>Un article du puits de savoir, illustré par les dessins du jeu.</summary>
public sealed class Article
{
    /// <summary>Rubriques, dans l'ordre d'affichage.</summary>
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
        { ["dieux"] = "Les dieux", ["funeraire"] = "Mourir et renaître", ["temples"] = "Le temple", ["vivre"] = "Vivre et travailler" };

    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("groupe")] public string Group { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    /// <summary>Le nom en hiéroglyphes ; dessiné d'avance dans illustrations/signes_(id).webp.</summary>
    [JsonPropertyName("signes")] public string Signs { get; set; } = "";
    [JsonPropertyName("accroche")] public string Hook { get; set; } = "";
    [JsonPropertyName("texte")] public List<string> Paragraphs { get; set; } = new();
    [JsonPropertyName("reperes")] public Dictionary<string, string> Facts { get; set; } = new();
    [JsonPropertyName("certitudes")] public List<MonumentSheet.KnowledgePoint> Knowledge { get; set; } = new();
    [JsonPropertyName("monuments")] public List<string> Monuments { get; set; } = new();
    [JsonPropertyName("illustrations")] public List<Picture> Pictures { get; set; } = new();
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();

    public sealed class Picture
    {
        /// <summary>Nom, sans extension, dans data/savoir/illustrations.</summary>
        [JsonPropertyName("fichier")] public string File { get; set; } = "";
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
    }
}

public sealed class MonumentSheet
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("contexte")] public ContextDef Context { get; set; } = new();
    [JsonPropertyName("reperes")] public Dictionary<string, string> Facts { get; set; } = new();
    [JsonPropertyName("decouverte")] public List<Milestone> Discovery { get; set; } = new();
    [JsonPropertyName("histoire")] public List<Milestone> History { get; set; } = new();
    [JsonPropertyName("certitudes")] public List<KnowledgePoint> Knowledge { get; set; } = new();
    [JsonPropertyName("images")] public List<string> Images { get; set; } = new();
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();

    /// <summary>Présenté avant la construction : ne dévoile ni la découverte ni l'histoire du monument.</summary>
    public sealed class ContextDef
    {
        [JsonPropertyName("accroche")] public string Hook { get; set; } = "";
        [JsonPropertyName("texte")] public List<string> Paragraphs { get; set; } = new();
        [JsonPropertyName("defi")] public string Challenge { get; set; } = "";
    }

    public sealed class Milestone
    {
        [JsonPropertyName("annee")] public int Year { get; set; }
        /// <summary>Remplace l'année à l'affichage quand la date est approchée ou longue (« vers 832 »).</summary>
        [JsonPropertyName("date")] public string? DateText { get; set; }
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        [JsonIgnore] public string DisplayDate => DateText ?? KnowledgeBase.FormatYear(Year);
    }

    public sealed class KnowledgePoint
    {
        [JsonPropertyName("certitude")] public string Certainty { get; set; } = "atteste";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }
}
