using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Knowledge;

/// <summary>
/// Ce que le joueur a débloqué. Appartient au joueur et non à une partie : le panthéon survit
/// à une nouvelle partie ou au chargement d'une ancienne sauvegarde. Les personnages révélés se
/// déduisent des monuments achevés : une fiche ajoutée plus tard profite aux anciens joueurs.
/// </summary>
public sealed class PantheonProgress
{
    private sealed class FileDef
    {
        [JsonPropertyName("format")] public int Format { get; set; } = 1;
        [JsonPropertyName("monuments")] public List<string> Monuments { get; set; } = new();
    }

    private readonly List<string> _completed = new();

    /// <summary>Monuments achevés, dans l'ordre où le joueur les a construits.</summary>
    public IReadOnlyList<string> Completed => _completed;

    public bool IsUnlocked(string monumentId) => _completed.Contains(monumentId);

    public bool IsRevealed(KnowledgeBase kb, string personId) => kb.MonumentsOf(personId).Any(m => IsUnlocked(m.Id));

    /// <summary>Enregistre un monument achevé. Renvoie les personnages nouvellement révélés, ou null si rien ne change.</summary>
    public IReadOnlyList<Person>? Complete(KnowledgeBase kb, string monumentId)
    {
        var entry = kb.Entry(monumentId);
        if (entry == null || IsUnlocked(monumentId)) return null;
        var fresh = entry.People.Where(p => !IsRevealed(kb, p)).Select(p => kb.Person(p)!).ToList();
        _completed.Add(monumentId);
        return fresh;
    }

    public string ToJson() => JsonSerializer.Serialize(new FileDef { Monuments = _completed });

    public static PantheonProgress FromJson(string json)
    {
        var p = new PantheonProgress();
        var file = JsonSerializer.Deserialize<FileDef>(json);
        if (file != null) p._completed.AddRange(file.Monuments.Distinct());
        return p;
    }

    public void SaveToFile(string path) => SaveSystem.WriteAtomic(System.Text.Encoding.UTF8.GetBytes(ToJson()), path);

    /// <summary>Un fichier absent donne un panthéon vide ; un fichier illisible est mis de côté, jamais écrasé.</summary>
    public static PantheonProgress LoadFromFile(string path)
    {
        if (!File.Exists(path)) return new PantheonProgress();
        try { return FromJson(File.ReadAllText(path)); }
        catch (JsonException)
        {
            File.Move(path, path + ".illisible", overwrite: true);
            return new PantheonProgress();
        }
    }
}
