using System.Text.Json;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Genre d'un monument, lu dans la clé « genre » de son fichier : il décide du système de construction.
/// Absente = maçonnerie (blocs empilés). « excavation » = tombe creusée dans la roche.
/// </summary>
public static class MonumentGenre
{
    public const string Masonry = "maconnerie";
    public const string Excavation = "excavation";

    public static string Of(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("genre", out var g) ? g.GetString() ?? Masonry : Masonry;
        }
        catch (JsonException e) { throw new MonumentDefinitionException(new[] { $"JSON illisible : {e.Message}" }); }
    }
}
