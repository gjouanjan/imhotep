using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.World;

/// <summary>
/// Courts événements du décor (data/evenements.json) : vent de sable, feux du nouvel an, vol d'ibis… Rien ici n'agit sur le
/// chantier. Le mois où chacun arrive est fixé par la graine, comme tout le reste (voir <see cref="Fate"/>).
/// </summary>
public sealed class SiteMoments
{
    public static readonly string[] PyramidSights = { "vent", "nuit", "anes", "barques", "ibis" }, TombSights = { "chauves_souris", "souffle", "orage", "scribe", "porteurs_eau", "garde" }, TempleSights = { "vent", "ibis", "scribe", "garde" }, HallSights = { "vent", "ibis", "scribe", "garde", "porteurs_eau" }, GateSights = { "vent", "ibis", "scribe", "garde", "porteurs_eau" }, StatueSights = { "vent", "ibis", "scribe", "garde", "porteurs_eau" };
    /// <summary>Genres de chantier : chacun a ses événements et sa fin.</summary>
    public const string Pyramid = "pyramide", Tomb = "tombe", Temple = "temple", Statue = "statue", Hall = "salle", Gate = "porte", Domain = "domaine";

    /// <summary>Silence entre deux événements, en secondes du joueur : à grande vitesse, les années passent vite.</summary>
    [JsonPropertyName("ecart_min_s")] public float Gap { get; set; }
    [JsonPropertyName("evenements")] public List<Moment> Moments { get; set; } = new();

    /// <summary>La scène qui clôt un chantier, avant le jugement du roi : une pour les pyramides, une pour les tombes, une pour les temples.</summary>
    [JsonPropertyName("fins")] public List<Ending> Endings { get; set; } = new();

    public Ending EndingFor(string kind) => Endings.Find(f => f.For == kind)!;

    public sealed class Ending
    {
        [JsonPropertyName("pour")] public string For { get; set; } = "";
        [JsonPropertyName("duree_s")] public float Seconds { get; set; }
        [JsonPropertyName("lignes")] public List<string> Lines { get; set; } = new();
        [JsonPropertyName("certitude")] public string Certainty { get; set; } = "";
        [JsonPropertyName("sait")] public string Known { get; set; } = "";
    }

    public sealed class Moment
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("visuel")] public string Sight { get; set; } = "";
        /// <summary>« pyramide », « tombe », « temple », « statue », « salle », « porte » ou « domaine ».</summary>
        [JsonPropertyName("pour")] public string For { get; set; } = "";
        [JsonPropertyName("saison"), JsonConverter(typeof(JsonStringEnumConverter))] public Season Season { get; set; }
        /// <summary>Mois de la saison ; vide pour les cinq jours ajoutés à l'année.</summary>
        [JsonPropertyName("mois")] public List<int> Months { get; set; } = new();
        /// <summary>Seulement les années de recensement du bétail, une sur deux.</summary>
        [JsonPropertyName("recensement")] public bool CountYears { get; set; }
        [JsonPropertyName("chance")] public float Chance { get; set; }
        [JsonPropertyName("duree_s")] public float Seconds { get; set; }
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        [JsonPropertyName("certitude")] public string Certainty { get; set; } = "";
        [JsonPropertyName("sait")] public string Known { get; set; } = "";

        internal bool Fits(ReignDate d) => d.Season == Season && (Season == Season.Epagomenal || Months.Contains(d.Month)) && (!CountYears || d.Year % 2 == 1);
    }

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static SiteMoments FromJson(string json)
    {
        SiteMoments? m;
        try { m = JsonSerializer.Deserialize<SiteMoments>(json, Options); }
        catch (JsonException e) { throw new FormatException($"Événements illisibles : {e.Message}"); }
        var errors = m?.Validate() ?? new List<string> { "fichier vide." };
        if (errors.Count > 0) throw new FormatException("Événements invalides :\n- " + string.Join("\n- ", errors));
        return m!;
    }

    public List<string> Validate()
    {
        var e = new List<string>();
        if (Gap < 30) e.Add("« ecart_min_s » : au moins 30 secondes.");
        if (Moments.Select(m => m.Id).Distinct().Count() != Moments.Count) e.Add("deux événements ont le même identifiant.");
        foreach (var m in Moments)
        {
            if (!(m.For switch { Pyramid => PyramidSights, Tomb => TombSights, Temple => TempleSights, Statue => StatueSights, Hall => HallSights, Gate or Domain => GateSights, _ => Array.Empty<string>() }).Contains(m.Sight)) e.Add($"« {m.Id} » : visuel « {m.Sight} » inconnu pour « {m.For} ».");
            if (m.Season == Season.Epagomenal ? m.Months.Count > 0 : m.Months.Count == 0 || m.Months.Any(x => x is < 1 or > 4)) e.Add($"« {m.Id} » : mois de 1 à 4, et aucun pour les jours épagomènes.");
            if (m.Chance is <= 0 or > 1 || m.Seconds is < 5 or > 180) e.Add($"« {m.Id} » : chance de 0 à 1, durée de 5 à 180 s.");
            if (m.Text.Length is 0 or > 110) e.Add($"« {m.Id} » : une seule ligne, 110 signes au plus.");
            if (m.Certainty is not ("atteste" or "discute" or "hypothese") || m.Known.Length == 0) e.Add($"« {m.Id} » : dire ce que l'on sait, et avec quelle certitude.");
        }
        if (!Endings.Select(f => f.For).Order().SequenceEqual(new[] { Domain, Gate, Pyramid, Hall, Statue, Temple, Tomb })) e.Add("« fins » : une fin pour « pyramide », une pour « tombe », une pour « temple », une pour « statue », une pour « salle », une pour « porte ».");
        foreach (var f in Endings)
        {
            if (f.Seconds is < 18 or > 60) e.Add($"fin « {f.For} » : durée de 18 à 60 s.");
            if (f.Lines.Count is 0 or > 4 || f.Lines.Any(l => l.Length is 0 or > 110)) e.Add($"fin « {f.For} » : une à quatre lignes, 110 signes au plus chacune.");
            if (f.Certainty is not ("atteste" or "discute" or "hypothese") || f.Known.Length == 0) e.Add($"fin « {f.For} » : dire ce que l'on sait, et avec quelle certitude.");
        }
        return e;
    }

    /// <summary>Un numéro par mois du calendrier, les jours épagomènes comptant pour un treizième.</summary>
    public static int MonthOf(ReignDate d) => d.Year * 13 + (d.Season == Season.Epagomenal ? 12 : (int)d.Season * 4 + d.Month - 1);

    /// <summary>L'événement de ce mois, ou null.</summary>
    public Moment? In(ReignDate date, uint seed, string kind)
    {
        for (int k = 0; k < Moments.Count; k++)
            if (Moments[k].For == kind && Moments[k].Fits(date) && Fate.Of(seed, MonthOf(date) * 64 + k, 40) < Moments[k].Chance) return Moments[k];
        return null;
    }
}
