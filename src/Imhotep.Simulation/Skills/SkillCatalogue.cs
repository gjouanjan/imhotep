using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Skills;

/// <summary>
/// Connaissances du chantier (§9), lues dans data/connaissances.json. Une connaissance s'acquiert en observant le
/// travail, en menant un essai, ou en tâtonnant quand une phase l'exige : jamais en dépensant des points.
/// </summary>
public sealed class SkillCatalogue
{
    public static readonly string[] Families = { "architecture", "construction", "logistique", "arts" };
    public static readonly string[] Levels = { "obligatoire", "innovation", "maitrise" };
    /// <summary>Ce qu'une connaissance peut améliorer : un facteur (1.2 = 20 % plus vite), ou des points pour « qualite ».</summary>
    public static readonly string[] EffectKeys = { "traineau", "montee", "taille", "pose", "dressage", "remblai", "creusement", "qualite" };
    public static readonly string[] Events = { "bloc_taille", "bloc_livre", "bloc_pose", "bloc_dresse", "panier_verse", "case_creusee" };

    [JsonPropertyName("connaissances")] public List<SkillDef> Skills { get; set; } = new();

    public sealed class SkillDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("famille")] public string Family { get; set; } = "";
        [JsonPropertyName("niveau")] public string Level { get; set; } = "innovation";
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        /// <summary>Ce que l'on sait vraiment de cette technique, et avec quelle certitude (mêmes mots que le panthéon).</summary>
        [JsonPropertyName("histoire")] public string History { get; set; } = "";
        [JsonPropertyName("certitude")] public string Certainty { get; set; } = "hypothese";
        /// <summary>Déjà connue au début du chantier.</summary>
        [JsonPropertyName("acquise")] public bool Known { get; set; }
        /// <summary>Savoir-faire d'un chantier précédent, et la part de celui-ci qu'ils apprennent d'avance : on n'a jamais tout à refaire.</summary>
        [JsonPropertyName("herite"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, float>? Inherits { get; set; }
        [JsonPropertyName("prerequis")] public List<string> Requires { get; set; } = new();
        [JsonPropertyName("observation")] public ObservationDef? Observation { get; set; }
        [JsonPropertyName("essai")] public TrialDef? Trial { get; set; }
        [JsonPropertyName("effets")] public Dictionary<string, float> Effects { get; set; } = new();
    }

    public sealed class ObservationDef
    {
        [JsonPropertyName("evenement")] public string Event { get; set; } = "";
        /// <summary>Nombre de fois qu'il faut voir faire pour comprendre sans essai.</summary>
        [JsonPropertyName("nombre")] public int Count { get; set; } = 1;
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    public sealed class TrialDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("objectif")] public string Goal { get; set; } = "";
        [JsonPropertyName("ouvriers")] public int Workers { get; set; } = 4;
        [JsonPropertyName("gravats")] public int Rubble { get; set; }
        [JsonPropertyName("duree_s")] public float Seconds { get; set; } = 30;
        /// <summary>Probabilité d'échec (0 à 1) ; un échec apprend quand même quelque chose.</summary>
        [JsonPropertyName("risque")] public float Risk { get; set; }
        [JsonPropertyName("reussite")] public string Success { get; set; } = "";
        [JsonPropertyName("echec")] public string Failure { get; set; } = "";
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static SkillCatalogue FromJson(string json)
    {
        SkillCatalogue? c;
        try { c = JsonSerializer.Deserialize<SkillCatalogue>(json, Options); }
        catch (JsonException e) { throw new FormatException($"Connaissances illisibles : {e.Message}"); }
        var errors = c?.Validate() ?? new List<string> { "fichier vide." };
        if (errors.Count > 0) throw new FormatException("Connaissances invalides :\n- " + string.Join("\n- ", errors));
        return c!;
    }

    public int IndexOf(string id) => Skills.FindIndex(s => s.Id == id);

    public List<string> Validate()
    {
        var e = new List<string>();
        var seen = new HashSet<string>();
        foreach (var s in Skills)
        {
            string at = $"« {s.Id} »";
            // Un prérequis doit être déclaré plus haut : l'ordre du fichier exclut ainsi les boucles.
            foreach (var r in s.Requires) if (!seen.Contains(r)) e.Add($"{at} : prérequis « {r} » absent ou déclaré plus bas.");
            if (s.Id.Length == 0 || !seen.Add(s.Id)) e.Add($"{at} : identifiant vide ou en double.");
            if (s.Name.Length == 0) e.Add($"{at} : nom manquant.");
            if (!Families.Contains(s.Family)) e.Add($"{at} : famille « {s.Family} » inconnue.");
            if (!Levels.Contains(s.Level)) e.Add($"{at} : niveau « {s.Level} » inconnu.");
            foreach (var (k, v) in s.Effects) if (!EffectKeys.Contains(k) || v <= 0) e.Add($"{at} : effet « {k} » inconnu ou négatif.");
            if (s.Inherits != null && s.Inherits.Values.Any(v => v is <= 0 or > 1)) e.Add($"{at} : un héritage apprend une part entre 0 et 1.");
            if (s.Known) continue;
            if (s.Trial == null) { e.Add($"{at} : aucun essai pour l'acquérir."); continue; }
            if (s.Trial.Workers is < 1 or > 12) e.Add($"{at} : un essai occupe de 1 à 12 ouvriers.");
            if (s.Trial.Seconds <= 0 || s.Trial.Rubble < 0 || s.Trial.Risk is < 0 or > 0.9f) e.Add($"{at} : durée, coût ou risque incohérent.");
            if (s.Observation is { } o && (!Events.Contains(o.Event) || o.Count < 1)) e.Add($"{at} : observation « {o.Event} » inconnue.");
        }
        return e;
    }
}
