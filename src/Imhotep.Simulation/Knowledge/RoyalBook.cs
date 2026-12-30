using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Knowledge;

/// <summary>
/// Le grand livre animé d'une tombe royale (data/savoir/tombes/(id).json) : la vie du roi, la visite salle par salle, une scène propre
/// à la tombe, le voyage de la momie ou du trésor, puis les images. Chaque chapitre est une suite d'étapes jouées l'une après l'autre.
/// </summary>
public sealed class RoyalBook
{
    /// <summary>Scènes que l'écran sait jouer.</summary>
    public static readonly string[] Scenes = { "descente", "douze_heures", "cachette", "visages", "chapelles", "relief", "ciel", "crues", "collision", "nout" };

    /// <summary>Lieux de la carte, en points de assets/vallee/relief.png. Les villes lointaines sont posées au bord de la carte.</summary>
    public static readonly IReadOnlyDictionary<string, Place> Places = new Dictionary<string, Place>
    {
        ["kv7"] = new("KV7", 828, 866), ["kv9"] = new("KV9", 809, 837), ["kv10"] = new("KV10", 790, 829), ["kv11"] = new("KV11", 803, 820), ["kv14"] = new("KV14", 817, 694),
        ["kv17"] = new("KV17", 741, 840), ["kv20"] = new("KV20", 578, 858), ["kv34"] = new("KV34", 704, 706), ["kv35"] = new("KV35", 869, 752), ["kv38"] = new("KV38", 778, 659),
        ["kv55"] = new("KV55", 799, 864), ["kv57"] = new("KV57", 828, 801), ["kv60"] = new("KV60", 597, 844), ["kv62"] = new("KV62", 818, 852), ["wv22"] = new("WV22", 1334, 825),
        ["cachette"] = new("Cachette royale (TT320)", 290, 862), ["deir_el_bahari"] = new("Deir el-Bahari", 300, 1004),
        ["nil"] = new("Le Nil", 560, 1215), ["caire"] = new("Le Caire", 330, 330), ["alexandrie"] = new("Alexandrie", 270, 480), ["louxor"] = new("Louxor", 1010, 1215),
        ["paris"] = new("Paris", 1560, 1000), ["londres"] = new("Londres", 1640, 1100), ["cambridge"] = new("Cambridge", 1500, 1200), ["boston"] = new("Boston", 1700, 1180), ["tokyo"] = new("Tokyo", 1640, 900),
    };

    public readonly record struct Place(string Name, float X, float Y);

    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>Clé du roi dans data/cartouches.json, sans « :1 » ni « :2 ».</summary>
    [JsonPropertyName("roi")] public string King { get; set; } = "";
    [JsonPropertyName("accroche")] public string Hook { get; set; } = "";
    [JsonPropertyName("regne")] public List<Step> Reign { get; set; } = new();
    [JsonPropertyName("visite")] public List<Step> Tour { get; set; } = new();
    [JsonPropertyName("scene")] public SceneDef Scene { get; set; } = new();
    [JsonPropertyName("voyage")] public List<Step> Journey { get; set; } = new();
    [JsonPropertyName("galerie")] public List<Step> Gallery { get; set; } = new();
    [JsonPropertyName("certitudes")] public List<MonumentSheet.KnowledgePoint> Knowledge { get; set; } = new();
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();
    /// <summary>Illustrations dont les scènes ont besoin sans qu'une étape les cite : cercueils, outils.</summary>
    [JsonPropertyName("decor")] public List<string> Props { get; set; } = new();

    /// <summary>Toutes les illustrations du savoir que ce livre montre.</summary>
    [JsonIgnore] public IEnumerable<string> Pictures => Steps.Select(s => s.Picture).OfType<string>().Concat(Props);
    [JsonIgnore] public IEnumerable<Step> Steps => Reign.Concat(Tour).Concat(Scene.Steps).Concat(Journey).Concat(Gallery);

    public sealed class SceneDef
    {
        [JsonPropertyName("genre")] public string Kind { get; set; } = "";
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("etapes")] public List<Step> Steps { get; set; } = new();
    }

    public sealed class Step
    {
        [JsonPropertyName("date")] public string Date { get; set; } = "";
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        /// <summary>« nom » d'une illustration du savoir, « archive:id » d'une image de images.json, ou « paroi:salle/côté » d'une paroi peinte de la tombe.</summary>
        [JsonPropertyName("image")] public string Image { get; set; } = "";
        /// <summary>Salle de la tombe (visite), ou jusqu'où la scène avance dans la tombe.</summary>
        [JsonPropertyName("salle")] public string Room { get; set; } = "";
        [JsonPropertyName("lieu")] public string Place { get; set; } = "";
        /// <summary>Ce que l'étape fait dans la scène : un mot ou un nombre que seule la scène comprend.</summary>
        [JsonPropertyName("effet")] public string Effect { get; set; } = "";
        /// <summary>Noms ou objets qui arrivent à cette étape.</summary>
        [JsonPropertyName("noms")] public List<string> Names { get; set; } = new();

        /// <summary>Temps laissé pour lire avant de passer à la suite : environ seize signes par seconde, jamais moins de six secondes.</summary>
        [JsonIgnore] public float Seconds => Math.Max(6f, (Title.Length + Text.Length) / 16f);

        /// <summary>Illustration du savoir citée par cette étape, ou null.</summary>
        [JsonIgnore] public string? Picture => Image.Length > 0 && !Image.Contains(':') ? Image : null;
    }

    internal IEnumerable<string> Errors(string file, HashSet<string> images)
    {
        string who = $"livre « {file} »";
        if (Id != file) yield return $"{who} : l'id interne est « {Id} ».";
        if (King.Length == 0 || Hook.Length == 0) yield return $"{who} : roi et accroche sont obligatoires.";
        if (!Scenes.Contains(Scene.Kind)) yield return $"{who} : scène « {Scene.Kind} » inconnue.";
        if (Scene.Title.Length == 0) yield return $"{who} : la scène n'a pas de titre.";
        foreach (var (name, list) in new[] { ("regne", Reign), ("visite", Tour), ("scene", Scene.Steps), ("voyage", Journey), ("galerie", Gallery) })
            if (list.Count < 2) yield return $"{who} : chapitre « {name} » trop court.";
        foreach (var s in Steps)
        {
            if (s.Title.Length == 0 || s.Text.Length == 0) yield return $"{who} : une étape sans titre ou sans texte (« {s.Title} »).";
            if (s.Image.StartsWith("archive:") && !images.Contains(s.Image[8..])) yield return $"{who} : image « {s.Image[8..]} » absente de images.json.";
            if (s.Image.Contains(':') && !s.Image.StartsWith("archive:") && !s.Image.StartsWith("paroi:")) yield return $"{who} : image « {s.Image} » incomprise.";
        }
        foreach (var s in Tour.Where(s => s.Room.Length == 0)) yield return $"{who} : « {s.Title} » ne dit pas dans quelle salle.";
        foreach (var s in Journey.Where(s => !Places.ContainsKey(s.Place))) yield return $"{who} : lieu « {s.Place} » inconnu.";
        foreach (var s in Gallery.Where(s => s.Image.Length == 0)) yield return $"{who} : « {s.Title} » est dans la galerie sans image.";
        if (Knowledge.Count == 0 || Sources.Count == 0) yield return $"{who} : au moins un point de certitude et une source.";
        foreach (var k in Knowledge.Where(k => !KnowledgeBase.Certainties.Contains(k.Certainty))) yield return $"{who} : certitude « {k.Certainty} » inconnue.";
    }
}
