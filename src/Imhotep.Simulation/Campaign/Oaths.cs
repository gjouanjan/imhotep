using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Campaign;

/// <summary>
/// Serments (data/serments.json) : des défis que le joueur prête s'il le veut, le premier jour d'un chantier. Ils ne changent
/// aucune règle ; ils se lisent dans le bilan du chantier (voir <see cref="Judgement"/>) et restent notés sur la carte.
/// </summary>
public sealed class OathBook
{
    public static readonly string[] Rules = { "sans_blesse", "sans_defaut", "en_couleurs", "qualite", "avance" };

    [JsonPropertyName("serments")] public List<OathDef> Oaths { get; set; } = new();

    public sealed class OathDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>« {0} » y est remplacé par la qualité ou par l'année à tenir.</summary>
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        [JsonPropertyName("regle")] public string Rule { get; set; } = "";
        /// <summary>« pyramide », « tombe », ou les deux.</summary>
        [JsonPropertyName("pour")] public List<string> For { get; set; } = new();
        /// <summary>Valeur à tenir, par monument ; le serment n'est pas proposé ailleurs.</summary>
        [JsonPropertyName("seuils")] public Dictionary<string, int>? Limits { get; set; }

        /// <summary>Le serment en clair, pour un monument attendu cette année-là.</summary>
        public string Describe(string monument, int expected)
        {
            int limit = LimitOn(monument);
            return Text.Replace("{0}", (Rule == "avance" ? expected - limit : limit).ToString());
        }

        internal int LimitOn(string monument) => Limits?.GetValueOrDefault(monument) ?? 0;
    }

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static OathBook FromJson(string json)
    {
        OathBook? book;
        try { book = JsonSerializer.Deserialize<OathBook>(json, Options); }
        catch (JsonException e) { throw new FormatException($"Serments illisibles : {e.Message}"); }
        var errors = book?.Validate() ?? new List<string> { "fichier vide." };
        if (errors.Count > 0) throw new FormatException("Serments invalides :\n- " + string.Join("\n- ", errors));
        return book!;
    }

    public List<string> Validate()
    {
        var e = new List<string>();
        if (Oaths.Select(o => o.Id).Distinct().Count() != Oaths.Count) e.Add("deux serments ont le même identifiant.");
        foreach (var o in Oaths)
        {
            if (o.Id.Length == 0 || o.Name.Length == 0 || o.Text.Length == 0) e.Add($"« {o.Id} » : identifiant, nom et texte.");
            if (!Rules.Contains(o.Rule)) e.Add($"« {o.Id} » : règle « {o.Rule} » inconnue.");
            if (o.For.Count == 0 || o.For.Any(f => f is not ("pyramide" or "tombe"))) e.Add($"« {o.Id} » : « pour » attend pyramide, tombe ou les deux.");
            if (o.Rule is "qualite" or "avance" != o.Limits is { Count: > 0 }) e.Add($"« {o.Id} » : « seuils » va avec les règles qualite et avance, et seulement avec elles.");
            if (o.Limits?.Any(l => l.Value <= 0 || o.Rule == "qualite" && l.Value > 100) == true) e.Add($"« {o.Id} » : seuil impossible.");
        }
        return e;
    }

    /// <summary>Serments que l'on peut prêter sur ce monument.</summary>
    public List<OathDef> On(string monument, bool tomb) => Oaths.Where(o => o.For.Contains(tomb ? "tombe" : "pyramide") && (o.Limits == null || o.Limits.ContainsKey(monument))).ToList();

    /// <summary>Serments prêtés avec ce contremaître. Un serment retiré du fichier depuis est oublié.</summary>
    public List<OathDef> SwornWith(Foreman? foreman) => foreman == null ? new() : Oaths.Where(o => foreman.Oaths.Contains(o.Id)).ToList();

    /// <summary>
    /// Ce que le chantier a déjà fait rend-il le serment impossible à tenir ? La qualité ne se juge qu'à la fin,
    /// car les pierres à venir peuvent encore relever la moyenne.
    /// </summary>
    public static bool Broken(OathDef oath, string monument, Judgement facts, bool complete) =>
        facts.Promise is Promise.Late or Promise.Successor || oath.Rule switch
        {
            "sans_blesse" => facts.Hurt > 0,
            "sans_defaut" => facts.Hidden + facts.Wedged + facts.Opened > 0,
            "en_couleurs" => facts.Sketched > 0 || facts.WallFaults.Length > 0,
            "avance" => facts.Year > facts.Expected - oath.LimitOn(monument),
            _ => complete && facts.Quality < oath.LimitOn(monument),
        };

    /// <summary>Serments prêtés et tenus sur un monument achevé.</summary>
    public List<string> Kept(Foreman? foreman, string monument, Judgement judgement) =>
        SwornWith(foreman).Where(o => !Broken(o, monument, judgement, true)).Select(o => o.Id).ToList();
}
