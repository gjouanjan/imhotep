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

    private readonly Dictionary<string, Judgement> _judgements = new();

    public bool IsCompleted(string id) => _completed.Contains(id);

    /// <summary>Bilan du dernier chantier mené à bien sur ce monument ; null s'il fut achevé avant l'arrivée du jugement.</summary>
    public Judgement? JudgementOf(string id) => _judgements.GetValueOrDefault(id);

    /// <summary>Garde le bilan d'un monument achevé. Renvoie faux si rien ne change.</summary>
    public bool Judge(string id, Judgement judgement)
    {
        if (!IsCompleted(id) || JudgementOf(id) == judgement) return false;
        _judgements[id] = judgement;
        return true;
    }

    private readonly Dictionary<string, string> _foremen = new();
    private readonly HashSet<string> _skills = new();

    /// <summary>Maison du contremaître qui a mené ce monument à bien, ou null.</summary>
    public string? ForemanOf(string id) => _foremen.GetValueOrDefault(id);
    /// <summary>Savoir-faire acquis sur les chantiers achevés, tous monuments confondus.</summary>
    public IReadOnlyCollection<string> Skills => _skills;

    /// <summary>Ce que le joueur emporte d'un monument achevé : la maison qui l'a servi et les savoir-faire appris. Renvoie faux si rien ne change.</summary>
    public bool Remember(string id, string? house, IEnumerable<string> skills)
    {
        if (!IsCompleted(id)) return false;
        bool changed = house != null && ForemanOf(id) != house;
        if (changed) _foremen[id] = house!;
        foreach (string s in skills) changed |= _skills.Add(s);
        return changed;
    }

    private readonly Dictionary<string, List<string>> _oaths = new();

    /// <summary>Serments déjà tenus sur ce monument, tous chantiers confondus.</summary>
    public IReadOnlyList<string> OathsKept(string id) => _oaths.TryGetValue(id, out var o) ? o : Array.Empty<string>();

    /// <summary>Garde les serments tenus. Refaire un chantier en ajoute, sans jamais en ôter. Renvoie faux si rien ne change.</summary>
    public bool KeepOaths(string id, IEnumerable<string> kept)
    {
        var added = kept.Except(OathsKept(id)).ToList();
        if (!IsCompleted(id) || added.Count == 0) return false;
        _oaths[id] = OathsKept(id).Concat(added).ToList();
        return true;
    }

    private readonly HashSet<string> _opened = new();

    /// <summary>
    /// Note qu'un chantier permis s'ouvre : il le reste, même si une version plus récente du jeu place un nouveau monument avant lui.
    /// Renvoie faux pour un essai hors campagne, ou si rien ne change.
    /// </summary>
    public bool Open(string id) => StateOf(id) == MonumentState.Available && _opened.Add(id);

    /// <summary>
    /// Une progression écrite avant que l'on note les chantiers ouverts : dès qu'un monument est achevé, ceux qui sont déjà
    /// commencés sont tenus pour permis. Sans effet sur une progression plus récente.
    /// </summary>
    public void AdoptOpened(IEnumerable<string> started) { if (_openedUnknown && _completed.Count > 0) _opened.UnionWith(started.Where(_def.Has)); }
    private bool _openedUnknown;

    public MonumentState StateOf(string id)
    {
        if (IsCompleted(id)) return MonumentState.Completed;
        if (_opened.Contains(id) && _playable(id)) return MonumentState.Available;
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
        /// <summary>Absent des parties plus anciennes, ignoré par les versions plus anciennes du jeu : le format ne change pas.</summary>
        [JsonPropertyName("jugements")] public Dictionary<string, Judgement>? Judgements { get; set; }
        [JsonPropertyName("contremaitres")] public Dictionary<string, string>? Foremen { get; set; }
        [JsonPropertyName("savoirs")] public List<string>? Skills { get; set; }
        [JsonPropertyName("serments")] public Dictionary<string, List<string>>? Oaths { get; set; }
        [JsonPropertyName("ouverts")] public List<string>? Opened { get; set; }
    }

    public string ToJson() => JsonSerializer.Serialize(new FileFormat { Format = CurrentFormat, Completed = _completed, Judgements = _judgements, Foremen = _foremen, Skills = _skills.ToList(), Oaths = _oaths, Opened = _opened.ToList() });

    /// <summary>Recharge une progression. Les monuments inconnus (renommés ou retirés) sont ignorés.</summary>
    public void LoadJson(string json)
    {
        FileFormat f;
        try { f = JsonSerializer.Deserialize<FileFormat>(json) ?? new(); }
        catch (JsonException e) { throw new SaveCorruptedException($"Progression de campagne illisible : {e.Message}"); }
        if (f.Format != CurrentFormat) throw new SaveCorruptedException($"Progression de campagne : format {f.Format} non géré.");
        _completed.Clear();
        _judgements.Clear();
        _foremen.Clear();
        _skills.Clear();
        _oaths.Clear();
        _opened.Clear();
        foreach (var id in f.Completed) Complete(id);
        foreach (var (id, j) in f.Judgements ?? new()) if (j != null) Judge(id, j);
        foreach (var (id, house) in f.Foremen ?? new()) Remember(id, house, Array.Empty<string>());
        foreach (string s in f.Skills ?? new()) _skills.Add(s);
        foreach (var (id, kept) in f.Oaths ?? new()) if (kept != null) KeepOaths(id, kept);
        _openedUnknown = f.Opened == null;
        _opened.UnionWith((f.Opened ?? new()).Where(_def.Has));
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
