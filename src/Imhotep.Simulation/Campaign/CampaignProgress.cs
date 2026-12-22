using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Save;

namespace Imhotep.Simulation.Campaign;

public enum MonumentState
{
    /// <summary>Des monuments plus anciens restent à achever.</summary>
    Locked,
    /// <summary>Prérequis remplis, mais le chantier n'est pas encore jouable dans cette version.</summary>
    ComingSoon,
    Available,
    Completed,
}

/// <summary>
/// Progression de la campagne : la liste des monuments achevés, et les états qui en découlent.
/// Un prérequis sans chantier jouable ne bloque pas ; il est remplacé par ses propres prérequis.
/// </summary>
public sealed class CampaignProgress
{
    public const int CurrentFormat = 1;

    private readonly CampaignDefinition _def;
    private readonly Func<string, bool> _playable;
    private readonly List<string> _completed = new();

    /// <summary>Monuments achevés, dans l'ordre où le joueur les a terminés.</summary>
    public IReadOnlyList<string> Completed => _completed;

    /// <param name="playable">Indique si un chantier existe pour ce monument (fichier data/monuments/&lt;id&gt;.json).</param>
    public CampaignProgress(CampaignDefinition def, Func<string, bool> playable)
    {
        _def = def;
        _playable = playable;
    }

    public bool IsCompleted(string id) => _completed.Contains(id);

    public MonumentState StateOf(string id)
    {
        if (IsCompleted(id)) return MonumentState.Completed;
        if (MissingFor(id).Count > 0) return MonumentState.Locked;
        return _playable(id) ? MonumentState.Available : MonumentState.ComingSoon;
    }

    /// <summary>Monuments jouables qu'il faut encore achever avant celui-ci.</summary>
    public IReadOnlyList<string> MissingFor(string id)
    {
        var missing = new List<string>();
        var seen = new HashSet<string>();
        void Visit(string m)
        {
            foreach (var p in _def.Monument(m).After)
            {
                if (!seen.Add(p) || IsCompleted(p)) continue;
                if (_playable(p)) missing.Add(p);
                else Visit(p);
            }
        }
        Visit(id);
        return missing;
    }

    /// <summary>État affiché pour un site : le plus avancé utile au joueur (un chantier ouvert passe avant tout).</summary>
    public MonumentState SiteState(string siteId)
    {
        var states = _def.MonumentsAt(siteId).Select(m => StateOf(m.Id)).ToList();
        if (states.Contains(MonumentState.Available)) return MonumentState.Available;
        if (states.Contains(MonumentState.Completed)) return MonumentState.Completed;
        return states.Contains(MonumentState.ComingSoon) ? MonumentState.ComingSoon : MonumentState.Locked;
    }

    /// <summary>Marque un monument achevé. Renvoie faux s'il est inconnu ou l'était déjà.</summary>
    public bool Complete(string id)
    {
        if (!_def.Has(id) || IsCompleted(id)) return false;
        _completed.Add(id);
        return true;
    }

    // ------------------------------------------------------------------ sauvegarde

    private sealed class FileFormat
    {
        [JsonPropertyName("format")] public int Format { get; set; }
        [JsonPropertyName("acheves")] public List<string> Completed { get; set; } = new();
    }

    public string ToJson() => JsonSerializer.Serialize(new FileFormat { Format = CurrentFormat, Completed = _completed });

    /// <summary>Recharge une progression. Les monuments inconnus (renommés ou retirés) sont ignorés.</summary>
    public void LoadJson(string json)
    {
        FileFormat f;
        try { f = JsonSerializer.Deserialize<FileFormat>(json) ?? new(); }
        catch (JsonException e) { throw new SaveCorruptedException($"Progression de campagne illisible : {e.Message}"); }
        if (f.Format != CurrentFormat) throw new SaveCorruptedException($"Progression de campagne : format {f.Format} non géré.");
        _completed.Clear();
        foreach (var id in f.Completed) Complete(id);
    }

    public void SaveToFile(string path) => SaveSystem.WriteAtomic(Encoding.UTF8.GetBytes(ToJson()), path);

    /// <summary>
    /// Lit le fichier s'il existe. Un fichier abîmé est mis de côté (.abime), jamais effacé, et la campagne repart de zéro.
    /// Renvoie faux dans ce seul cas.
    /// </summary>
    public bool LoadFromFile(string path)
    {
        if (!File.Exists(path)) return true;
        try { LoadJson(File.ReadAllText(path)); return true; }
        catch (SaveCorruptedException)
        {
            File.Copy(path, path + ".abime", overwrite: true);
            return false;
        }
    }
}
