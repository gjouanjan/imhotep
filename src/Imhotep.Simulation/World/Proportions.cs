using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.World;

/// <summary>
/// Vraie taille de chaque dessin (data/proportions.json). Un repère est mesuré sur l'image (une porte, un batelier, le garrot
/// d'une bête) et sa taille réelle est connue : l'échelle s'en déduit, à côté d'un ouvrier de 1,70 m. Une maison trop petite
/// ne peut donc plus revenir sans qu'un test le signale.
/// </summary>
public sealed class Proportions
{
    public sealed class Measure
    {
        [JsonPropertyName("genre")] public string Kind { get; set; } = "";
        [JsonPropertyName("repere")] public string Mark { get; set; } = "";
        /// <summary>Mesure du repère sur le dessin, en pixels, puis sa vraie taille en mètres.</summary>
        [JsonPropertyName("px")] public float Px { get; set; }
        [JsonPropertyName("m")] public float Meters { get; set; }
        [JsonIgnore] public float MetersPerPixel => Meters / Px;
    }

    /// <summary>Hauteurs admises pour un dessin entier, en mètres, selon son genre.</summary>
    public static readonly IReadOnlyDictionary<string, (float Min, float Max)> Heights = new Dictionary<string, (float, float)>
    {
        // Une maison dépasse toujours nettement un homme.
        ["maison"] = (3.2f, 16f), ["atelier"] = (1.7f, 12.5f), ["monument"] = (2.2f, 30f), ["terrain"] = (3f, 22f), ["bateau"] = (2f, 14f),
        ["animal"] = (0.15f, 2.2f), ["champ"] = (5f, 14f), ["arbre"] = (0.8f, 20f), ["objet"] = (0.15f, 4f), ["homme"] = (0.6f, 2.4f), ["a_hauteur_d_homme"] = (0f, 6f),
    };

    [JsonPropertyName("ouvrier")] public Measure Worker { get; set; } = new();
    [JsonPropertyName("dessins")] public Dictionary<string, Measure> Drawings { get; set; } = new();

    private readonly Dictionary<string, Measure?> _known = new();

    public static Proportions FromJson(string json)
    {
        var p = JsonSerializer.Deserialize<Proportions>(json, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            ?? throw new InvalidDataException("proportions.json est vide.");
        var wrong = p.Drawings.Append(new("ouvrier", p.Worker)).Where(d => d.Value.Px <= 0 || d.Value.Meters <= 0 || d.Value != p.Worker && !Heights.ContainsKey(d.Value.Kind)).Select(d => d.Key).ToList();
        if (wrong.Count > 0) throw new InvalidDataException($"proportions.json : mesure ou genre incorrect pour {string.Join(", ", wrong)}.");
        return p;
    }

    /// <summary>Mesure d'un dessin : le préfixe le plus long l'emporte ; null si personne ne l'a mesuré.</summary>
    public Measure? Find(string sprite)
    {
        if (_known.TryGetValue(sprite, out var m)) return m;
        string? best = null;
        foreach (string prefix in Drawings.Keys) if (sprite.StartsWith(prefix, StringComparison.Ordinal) && prefix.Length > (best?.Length ?? 0)) best = prefix;
        return _known[sprite] = best == null ? null : Drawings[best];
    }

    /// <summary>Taille d'un dessin par rapport à celui de l'ouvrier : 1 quand les deux sont à la même échelle.</summary>
    public float RelativeToWorker(string sprite) => Find(sprite) is { } m ? m.MetersPerPixel / Worker.MetersPerPixel : 1f;
}
