using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Knowledge;

/// <summary>Un nom de roi écrit dans un cartouche (data/cartouches.json). Clé : le roi, puis 1 pour le nom de couronnement, 2 pour le nom de naissance.</summary>
public sealed record RoyalName
{
    [JsonPropertyName("roi")] public required string King { get; init; }
    /// <summary>Comment les égyptologues le lisent à voix haute.</summary>
    [JsonPropertyName("lecture")] public required string Reading { get; init; }
    [JsonPropertyName("sens")] public required string Meaning { get; init; }
    /// <summary>Ce que l'on reconnaît parmi les signes.</summary>
    [JsonPropertyName("signes")] public required string Signs { get; init; }

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public static Dictionary<string, RoyalName> FromJson(string json) => JsonSerializer.Deserialize<Dictionary<string, RoyalName>>(json, Options)!;
    /// <summary>Lequel des deux noms du roi porte cette clé.</summary>
    public static string KindOf(string key) => key.EndsWith(":1") ? "Nom de couronnement" : "Nom de naissance";
}
