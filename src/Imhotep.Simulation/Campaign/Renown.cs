namespace Imhotep.Simulation.Campaign;

/// <summary>Ce qu'un monument achevé rapporte ou coûte sur un point : +1, 0 ou -1, et pourquoi, en clair.</summary>
public readonly record struct RenownMark(string Name, int Value, string Why)
{
    public string Sign => Signed(Value);
    public static string Signed(int n) => n > 0 ? $"+{n}" : n < 0 ? $"−{-n}" : "0";
}

/// <summary>
/// Le renom du bâtisseur, dont vient son titre. Chaque monument compte sur trois points : le temps, les hommes, l'ouvrage. La règle
/// est la même pour une pyramide et pour une tombe. Un défaut tu ne coûte rien tant qu'il ne s'ouvre pas : personne ne le sait.
/// </summary>
public static class Renown
{
    /// <summary>Un homme sur cent blessé reste un chantier prudent (un seul dans une petite équipe) ; plus d'un sur vingt, c'est trop.</summary>
    private const int CarefulShare = 100, HarshShare = 20;
    /// <summary>Qualité moyenne des pierres, en pour cent, à partir de laquelle l'ouvrage honore son bâtisseur.</summary>
    public const int FineQuality = 80;

    public static IReadOnlyList<RenownMark> Marks(Judgement j) => new[] { Time(j), Men(j), Work(j) };
    public static int Of(Judgement j) => Marks(j).Sum(m => m.Value);

    /// <summary>Renom de toute la campagne, jamais sous zéro. Refaire un monument remplace ce qu'il avait rapporté.</summary>
    /// <param name="with">Un bilan qui n'est peut-être pas encore noté dans la progression.</param>
    public static int Of(CampaignProgress progress, (string Monument, Judgement Judgement)? with = null) =>
        Math.Max(0, progress.Completed.Where(id => id != with?.Monument).Sum(id => progress.JudgementOf(id) is { } j ? Of(j) : 0) + (with is { } w ? Of(w.Judgement) : 0));

    private static RenownMark Time(Judgement j) => j.Promise switch
    {
        Promise.Kept => new("Le temps", 1, j.Year < j.Expected ? "avant l'année promise" : "dans l'année promise"),
        Promise.Late => new("Le temps", 0, "en retard, mais le roi l'a vu"),
        Promise.Successor => new("Le temps", -1, "le roi est mort sans le voir"),
        _ => new("Le temps", 0, "sans échéance"),
    };

    private static RenownMark Men(Judgement j)
    {
        string hurt = j.Hurt == 0 ? "aucun blessé" : $"{j.Hurt} blessé{S(j.Hurt)} pour {j.Men} hommes";
        return new("Les hommes", j.Hurt <= Math.Max(1, j.Men / CarefulShare) ? 1 : j.Hurt * HarshShare > j.Men ? -1 : 0, hurt);
    }

    /// <summary>Le pire défaut donne la raison ; un ouvrage manqué, c'est un défaut grave ou deux défauts différents.</summary>
    private static RenownMark Work(Judgement j)
    {
        var faults = new List<(bool Grave, string Why)>();
        if (j.Opened > 0) faults.Add((j.Opened > 2, $"{j.Opened} malfaçon{S(j.Opened)} ouverte{S(j.Opened)}"));
        if (j.Damaged > j.Men / 10) faults.Add((j.Damaged > j.Men, $"{j.Damaged} pierres abîmées"));
        if (j.Quality is >= 0 and < FineQuality) faults.Add((false, $"pierres à {j.Quality} %"));
        if (j.Settlings > 2) faults.Add((false, $"le sol a cédé {j.Settlings} fois"));
        if (j.EdgeMiss > Judgement.VisibleMiss) faults.Add((false, $"une pointe tordue de {j.EdgeMiss} cm"));
        if (j.GraniteFace == Monuments.GraniteFace.Rough) faults.Add((false, "granit laissé brut"));
        if (j.LitStatues is < 2) faults.Add((j.LitStatues == 0, j.LitStatues == 0 ? "le soleil n'atteint aucun dieu" : "le soleil n'éclaire qu'un dieu"));
        if (j.ColossusBroken) faults.Add((false, j.Domain != null ? "un colosse fendu" : j.Gate != null ? "un obélisque fendu" : j.Hall != null ? "une colonne cerclée" : j.Sphinx != null ? "une hanche brisée" : "un colosse brisé"));
        if (j.Sketched > 0) faults.Add((j.Sketched > 2, $"{j.Sketched} salle{S(j.Sketched)} en dessin"));
        if (j.WallFaults.Length > 0) faults.Add((false, j.WallFaults));
        if (faults.Count == 0) return new("L'ouvrage", 1, j.Quality >= 0 ? $"pierres à {j.Quality} %, sans fissure" : j.Sphinx != null ? "un Sphinx entier" : j.Hall != null ? "cent trente-quatre colonnes droites" : j.Domain != null ? "un colosse sans défaut" : j.Gate != null ? "deux obélisques sans défaut" : "murs achevés, sans défaut");
        return new("L'ouvrage", faults.Count > 1 || faults[0].Grave ? -1 : 0, string.Join(", ", faults.OrderByDescending(f => f.Grave).Take(2).Select(f => f.Why)));
    }

    private static string S(int n) => n > 1 ? "s" : "";
}
