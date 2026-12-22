using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Campaign;

public sealed class CampaignDefinitionException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public CampaignDefinitionException(IReadOnlyList<string> errors)
        : base("Définition de campagne invalide :\n- " + string.Join("\n- ", errors)) => Errors = errors;
}

/// <summary>
/// Géographie et ordre de la campagne, lus depuis game/data/campagne/egypte.json (§3.1 et §4).
/// Ne contient ni règle de progression (voir <see cref="CampaignProgress"/>) ni position à l'écran
/// (carte.json, généré par outils/carte).
/// </summary>
public sealed class CampaignDefinition
{
    public const int CurrentFormat = 1;

    [JsonPropertyName("format")] public int Format { get; set; }
    [JsonPropertyName("eres")] public List<EraDef> Eras { get; set; } = new();
    [JsonPropertyName("regions")] public List<RegionDef> Regions { get; set; } = new();
    [JsonPropertyName("sites")] public List<SiteDef> Sites { get; set; } = new();
    [JsonPropertyName("reperes")] public List<LandmarkDef> Landmarks { get; set; } = new();
    [JsonPropertyName("monuments")] public List<CampaignMonument> Monuments { get; set; } = new();

    private Dictionary<string, CampaignMonument> _byId = new();

    public sealed class EraDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("dates")] public string Dates { get; set; } = "";
    }

    public sealed class RegionDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
    }

    public sealed class SiteDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("region")] public string Region { get; set; } = "";
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lon")] public double Lon { get; set; }
        [JsonPropertyName("vignette")] public string Vignette { get; set; } = "";
        /// <summary>Scène Godot à explorer sur place (facultatif, ex. la Vallée des Rois).</summary>
        [JsonPropertyName("scene")] public string Scene { get; set; } = "";
    }

    /// <summary>Carrière, mine ou port : repère visible sur la carte, sans chantier.</summary>
    public sealed class LandmarkDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("genre")] public string Kind { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    public static CampaignDefinition FromJson(string json)
    {
        var opts = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        CampaignDefinition def;
        try { def = JsonSerializer.Deserialize<CampaignDefinition>(json, opts) ?? new(); }
        catch (JsonException e) { throw new CampaignDefinitionException(new[] { $"JSON illisible : {e.Message}" }); }
        var errors = def.Validate();
        if (errors.Count > 0) throw new CampaignDefinitionException(errors);
        def._byId = def.Monuments.ToDictionary(m => m.Id);
        return def;
    }

    public CampaignMonument Monument(string id) => _byId[id];
    public bool Has(string id) => _byId.ContainsKey(id);
    public IEnumerable<CampaignMonument> MonumentsAt(string siteId) => Monuments.Where(m => m.Site == siteId);

    public List<string> Validate()
    {
        var e = new List<string>();
        if (Format != CurrentFormat) e.Add($"« format » : {Format} non géré (attendu {CurrentFormat}).");
        Unique(e, "ère", Eras.Select(x => x.Id));
        Unique(e, "région", Regions.Select(x => x.Id));
        Unique(e, "site", Sites.Select(x => x.Id));
        Unique(e, "repère", Landmarks.Select(x => x.Id));
        Unique(e, "monument", Monuments.Select(x => x.Id));
        var regions = Regions.Select(r => r.Id).ToHashSet();
        var sites = Sites.Select(s => s.Id).ToHashSet();
        var eras = Eras.Select(x => x.Id).ToHashSet();
        foreach (var s in Sites)
        {
            if (!regions.Contains(s.Region)) e.Add($"site « {s.Id} » : région « {s.Region} » inconnue.");
            if (s.Lat is < 21.9 or > 31.8 || s.Lon is < 24.8 or > 36.0) e.Add($"site « {s.Id} » : coordonnées hors de la carte.");
        }
        // Un prérequis doit être déclaré plus haut dans le fichier : l'ordre reste lisible et les cycles sont impossibles.
        var seen = new Dictionary<string, CampaignMonument>();
        foreach (var m in Monuments)
        {
            if (!sites.Contains(m.Site)) e.Add($"monument « {m.Id} » : site « {m.Site} » inconnu.");
            if (!eras.Contains(m.Era)) e.Add($"monument « {m.Id} » : ère « {m.Era} » inconnue.");
            if (string.IsNullOrWhiteSpace(m.Context)) e.Add($"monument « {m.Id} » : « contexte » manquant.");
            foreach (var a in m.After)
            {
                if (!seen.TryGetValue(a, out var p)) e.Add($"monument « {m.Id} » : prérequis « {a} » inconnu ou déclaré après lui.");
                else if (p.Year > m.Year) e.Add($"monument « {m.Id} » : prérequis « {a} » plus récent que lui.");
            }
            seen.TryAdd(m.Id, m);
        }
        return e;
    }

    private static void Unique(List<string> errors, string kind, IEnumerable<string> ids)
    {
        foreach (var g in ids.GroupBy(x => x))
        {
            if (g.Key.Length == 0) errors.Add($"{kind} sans « id ».");
            else if (g.Count() > 1) errors.Add($"{kind} « {g.Key} » en double.");
        }
    }
}

public sealed class CampaignMonument
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("site")] public string Site { get; set; } = "";
    [JsonPropertyName("ere")] public string Era { get; set; } = "";
    /// <summary>Année approximative, négative avant J.-C.</summary>
    [JsonPropertyName("annee")] public int Year { get; set; }
    [JsonPropertyName("pharaon")] public string Pharaoh { get; set; } = "";
    [JsonPropertyName("apres")] public List<string> After { get; set; } = new();
    [JsonPropertyName("contexte")] public string Context { get; set; } = "";

    public string DateText => Year < 0 ? $"vers {-Year} av. J.-C." : $"vers {Year} apr. J.-C.";
}
