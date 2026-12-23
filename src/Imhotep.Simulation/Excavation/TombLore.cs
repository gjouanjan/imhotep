using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Excavation;

/// <summary>
/// Un geste qu'une équipe a appris dans une tombe et refait mieux dans les suivantes (data/savoirs_tombes.json).
/// On ne l'apprend qu'en l'ordonnant : voir « apprend » dans les incidents d'une tombe. Facteurs : 0,7 = 30 % de moins.
/// </summary>
public sealed record TombLore
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("nom")] public string Name { get; init; } = "";
    [JsonPropertyName("texte")] public string Text { get; init; } = "";
    [JsonPropertyName("arret")] public float Halt { get; init; } = 1f;
    /// <summary>Porte sur le retard seulement : à 0,5, un travail deux fois plus long ne l'est plus qu'une fois et demie.</summary>
    [JsonPropertyName("lenteur")] public float Slowness { get; init; } = 1f;
    [JsonPropertyName("platre")] public float Plaster { get; init; } = 1f;
    [JsonPropertyName("risque")] public float Risk { get; init; } = 1f;

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static List<TombLore> FromJson(string json)
    {
        List<TombLore>? all;
        try { all = JsonSerializer.Deserialize<List<TombLore>>(json, Options); }
        catch (JsonException e) { throw new FormatException($"Savoirs des tombes illisibles : {e.Message}"); }
        var bad = (all ?? new()).Where(k => k.Id.Length == 0 || k.Name.Length == 0 || k.Text.Length == 0 || new[] { k.Halt, k.Slowness, k.Plaster, k.Risk } is var f && (f.Any(x => x is < 0.3f or > 1f) || f.All(x => x == 1f))).Select(k => k.Id).ToList();
        if (all is not { Count: > 0 } || bad.Count > 0 || all.Select(k => k.Id).Distinct().Count() != all.Count)
            throw new FormatException("Savoirs des tombes invalides : identifiant unique, nom, texte, et au moins un facteur de 0,3 à 1. " + string.Join(", ", bad));
        return all;
    }
}
