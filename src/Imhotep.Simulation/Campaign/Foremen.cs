using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Campaign;

/// <summary>Contremaître placé à la tête d'un chantier. Il est gardé dans la sauvegarde du chantier, avec le rang qu'avait alors sa maison.</summary>
public sealed record Foreman
{
    [JsonPropertyName("maison")] public string House { get; init; } = "";
    [JsonPropertyName("nom")] public string Name { get; init; } = "";
    [JsonPropertyName("nom_maison")] public string HouseName { get; init; } = "";
    [JsonPropertyName("rang")] public string Rank { get; init; } = "";
    /// <summary>Facteurs, rang compris : 1,08 = 8 % de plus ; sauf pour « qualite » et « creusement », moins vaut mieux.</summary>
    [JsonPropertyName("effets")] public Dictionary<string, float> Effects { get; init; } = new();

    /// <summary>Serments que le joueur a prêtés devant lui, le premier jour (voir <see cref="OathBook"/>).</summary>
    [JsonPropertyName("serments")] public List<string> Oaths { get; init; } = new();

    public float Factor(string effect) => Effects.GetValueOrDefault(effect, 1f);
    public string ToJson() => JsonSerializer.Serialize(this);
    public static Foreman? FromJson(string json) => json.Length == 0 ? null : JsonSerializer.Deserialize<Foreman>(json);
}

/// <summary>
/// Maisons de contremaîtres (data/contremaitres.json) : ce qui suit le joueur d'un chantier au suivant. Une maison gagne en rang
/// à chaque monument achevé avec elle ; en choisir une, c'est ne pas faire grandir les autres.
/// </summary>
public sealed class ForemanBook
{
    /// <summary>Ce qu'une maison peut améliorer sur une pyramide, puis dans une tombe.</summary>
    public static readonly string[] PyramidEffects = { "qualite", "cordes", "malfacon", "accidents", "guerison" };
    public static readonly string[] TombEffects = { "creusement", "danger", "guerison", "arret" };

    [JsonPropertyName("rangs")] public List<StepDef> Ranks { get; set; } = new();
    [JsonPropertyName("maisons")] public List<HouseDef> Houses { get; set; } = new();
    [JsonPropertyName("titres")] public List<TitleDef> Titles { get; set; } = new();
    [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();

    /// <summary>Un palier : son nom, et les chantiers qu'il faut pour l'atteindre.</summary>
    public sealed class StepDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("chantiers")] public int Sites { get; set; }
    }

    /// <summary>Un titre du bâtisseur, et le renom qu'il demande (voir <see cref="Renown"/>).</summary>
    public sealed class TitleDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("renom")] public int Renown { get; set; }
    }

    public sealed class HouseDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>Métier dont on montre le visage (images metier_*).</summary>
        [JsonPropertyName("metier")] public string Trade { get; set; } = "";
        [JsonPropertyName("noms")] public Dictionary<string, string> Names { get; set; } = new();
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        [JsonPropertyName("pyramide")] public Dictionary<string, float> Pyramid { get; set; } = new();
        [JsonPropertyName("tombe")] public Dictionary<string, float> Tomb { get; set; } = new();
    }

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static ForemanBook FromJson(string json)
    {
        ForemanBook? book;
        try { book = JsonSerializer.Deserialize<ForemanBook>(json, Options); }
        catch (JsonException e) { throw new FormatException($"Contremaîtres illisibles : {e.Message}"); }
        var errors = book?.Validate() ?? new List<string> { "fichier vide." };
        if (errors.Count > 0) throw new FormatException("Contremaîtres invalides :\n- " + string.Join("\n- ", errors));
        return book!;
    }

    public List<string> Validate()
    {
        var e = new List<string>();
        foreach (var (steps, name) in new[] { (Ranks.Select(r => r.Sites).ToList(), "rangs"), (Titles.Select(t => t.Renown).ToList(), "titres") })
            if (steps.Count == 0 || steps[0] != 0 || steps.Zip(steps.Skip(1)).Any(p => p.Second <= p.First)) e.Add($"« {name} » : le premier palier à 0, puis de plus en plus.");
        if (Houses.Count < 2 || Houses.Select(h => h.Id).Distinct().Count() != Houses.Count) e.Add("« maisons » : au moins deux, sans doublon.");
        foreach (var h in Houses)
        {
            if (h.Id.Length == 0 || h.Name.Length == 0 || !h.Names.ContainsKey("pyramide") || !h.Names.ContainsKey("tombe")) e.Add($"« {h.Id} » : nom de la maison, et du contremaître pour une pyramide et pour une tombe.");
            foreach (var (effects, keys) in new[] { (h.Pyramid, PyramidEffects), (h.Tomb, TombEffects) })
            {
                if (effects.Count == 0) e.Add($"« {h.Id} » : au moins un effet partout.");
                foreach (var (k, v) in effects) if (!keys.Contains(k) || v is < 0.5f or > 1.25f) e.Add($"« {h.Id} » : effet « {k} » inconnu, ou facteur hors de 0,5 à 1,25.");
            }
        }
        return e;
    }

    private static int Step(List<StepDef> steps, int sites) => steps.FindLastIndex(s => s.Sites <= sites);

    /// <summary>Rang du titre que donne ce renom, à partir de 0.</summary>
    public int TitleAt(int renown) => Titles.FindLastIndex(t => t.Renown <= renown);

    /// <summary>Titre du bâtisseur, d'après son renom.</summary>
    public string TitleOf(CampaignProgress progress) => Titles[TitleAt(Renown.Of(progress))].Name;

    /// <summary>Le titre suivant, ou null au plus haut.</summary>
    public TitleDef? TitleAfter(int renown) => Titles.Find(t => t.Renown > renown);

    /// <summary>Le contremaître que cette maison enverrait aujourd'hui.</summary>
    public Foreman Send(HouseDef house, bool tomb, CampaignProgress progress)
    {
        int rank = Step(Ranks, SitesOf(house, progress).Count);
        return new Foreman
        {
            House = house.Id, HouseName = house.Name, Name = house.Names[tomb ? "tombe" : "pyramide"], Rank = Ranks[rank].Name,
            Effects = (tomb ? house.Tomb : house.Pyramid).ToDictionary(p => p.Key, p => MathF.Pow(p.Value, rank + 1)),
        };
    }

    /// <summary>Monuments achevés avec cette maison.</summary>
    public static IReadOnlyList<string> SitesOf(HouseDef house, CampaignProgress progress) => progress.Completed.Where(id => progress.ForemanOf(id) == house.Id).ToList();

    /// <summary>Un effet en clair : « creusement 8 % plus vite ».</summary>
    public static string Describe(string effect, float factor)
    {
        int percent = (int)MathF.Round(MathF.Abs(factor - 1f) * 100f);
        return effect switch
        {
            "malfacon" => $"malfaçons {percent} % plus rares",
            "danger" => $"plafonds {percent} % moins dangereux",
            "arret" => $"arrêts du front {percent} % plus courts",
            "guerison" => $"blessés guéris {percent} % plus vite",
            "cordes" => $"cordes {percent} % plus sûres",
            "accidents" => $"accidents d'épuisement : − {percent} %",
            "qualite" => $"qualité des pierres : + {percent} %",
            "creusement" => $"creusement {percent} % plus vite",
            _ => $"{effect} {percent} %",
        };
    }
}
