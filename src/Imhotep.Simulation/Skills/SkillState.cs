namespace Imhotep.Simulation.Skills;

/// <summary>Résultat d'un apprentissage, à annoncer au joueur.</summary>
public readonly record struct SkillNews(int Skill, bool Acquired, string Text);

/// <summary>Avancement des connaissances d'un chantier et essai en cours.</summary>
public sealed class SkillState
{
    /// <summary>Part apprise quand un essai échoue.</summary>
    public const float FailureLesson = 0.45f;

    public SkillCatalogue Catalogue { get; }
    /// <summary>De 0 à 1 ; 1 = acquise.</summary>
    public readonly float[] Progress;
    /// <summary>Essai en cours, -1 si aucun.</summary>
    public int Trial = -1;
    public float TrialLeft;
    /// <summary>Annonces pas encore affichées (non sauvegardées).</summary>
    public readonly Queue<SkillNews> News = new();
    private readonly float[] _boost = new float[SkillCatalogue.EffectKeys.Length];

    public SkillState(SkillCatalogue catalogue)
    {
        Catalogue = catalogue;
        Progress = catalogue.Skills.Select(s => s.Known ? 1f : 0f).ToArray();
        RefreshBoosts();
    }

    public bool Has(int k) => Progress[k] >= 1f;
    /// <summary>Une connaissance absente du catalogue ne bloque jamais rien.</summary>
    public bool Has(string id) => Catalogue.IndexOf(id) is var k && (k < 0 || Has(k));
    public bool Reachable(int k) => Catalogue.Skills[k].Requires.All(Has);

    /// <summary>Facteur d'amélioration (1 = aucun) ; pour « qualite », somme de points (0 = aucun).</summary>
    public float Boost(string effect) => _boost[Array.IndexOf(SkillCatalogue.EffectKeys, effect)];

    /// <summary>Fait progresser une connaissance ; vrai si elle vient d'être acquise.</summary>
    public bool Learn(int k, float amount, string how)
    {
        if (Has(k) || !Reachable(k)) return false;
        Progress[k] = Math.Min(1f, Progress[k] + amount);
        if (Progress[k] < 0.9999f) return false;
        Progress[k] = 1f;
        RefreshBoosts();
        News.Enqueue(new SkillNews(k, true, how));
        return true;
    }

    /// <summary>Un nouveau chantier part de ce que les hommes ont appris ailleurs. À appeler avant le premier coup de ciseau. Rend les savoir-faire avancés.</summary>
    public List<int> Inherit(IReadOnlyCollection<string> learnt)
    {
        var helped = new List<int>();
        for (int k = 0; k < Progress.Length; k++)
        {
            float part = Has(k) ? 0 : (Catalogue.Skills[k].Inherits ?? new()).Where(p => learnt.Contains(p.Key)).Sum(p => p.Value);
            if (part <= Progress[k]) continue;
            Progress[k] = Math.Min(1f, part);
            helped.Add(k);
        }
        RefreshBoosts();
        return helped;
    }

    /// <summary>Le chantier voit faire quelque chose : les connaissances qui s'observent progressent.</summary>
    public void Observe(string what)
    {
        for (int k = 0; k < Progress.Length; k++)
            if (Catalogue.Skills[k].Observation is { } o && o.Event == what) Learn(k, 1f / o.Count, "À force de voir faire, le chantier a compris.");
    }

    internal void RefreshBoosts()
    {
        for (int e = 0; e < _boost.Length; e++)
        {
            string key = SkillCatalogue.EffectKeys[e];
            bool sum = key == "qualite";
            _boost[e] = sum ? 0f : 1f;
            for (int k = 0; k < Progress.Length; k++)
                if (Has(k) && Catalogue.Skills[k].Effects.TryGetValue(key, out float v)) _boost[e] = sum ? _boost[e] + v : _boost[e] * v;
        }
    }
}
