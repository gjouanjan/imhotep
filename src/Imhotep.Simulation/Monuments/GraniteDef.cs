using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>État dans lequel le joueur laisse le granit du pied. None : la question ne s'est pas encore posée.</summary>
public enum GraniteFace : byte { None = 0, Polished = 1, Zones = 2, Rough = 3 }

/// <summary>
/// Le chantier du granit (« granit » du monument, avec « pierres.soubassement »). Deux questions, loin l'une de l'autre : jusqu'où
/// monter la pierre d'Assouan, puis, quand le ravalement redescend jusqu'à elle, faut-il la polir ? Réglages de jeu, sauf ce que dit « sait ».
/// </summary>
public sealed class GraniteDef
{
    /// <summary>Assises de granit posées avant toute question ; rien de plus haut ne quitte Assouan d'ici là.</summary>
    [JsonPropertyName("controle")] public int Check { get; set; } = 2;
    /// <summary>Hauteurs proposées, en assises, de la plus haute à la plus basse. La dernière s'arrête à ce qui est déjà posé.</summary>
    [JsonPropertyName("hauteurs")] public List<int> Heights { get; set; } = new();
    /// <summary>Temps de taille d'un bloc de granit, comparé au calcaire : poli, puis laissé brut (seuls les joints sont repris).</summary>
    [JsonPropertyName("polir")] public float PolishFactor { get; set; } = 6f;
    [JsonPropertyName("laisser")] public float RoughFactor { get; set; } = 0.4f;
    /// <summary>Largeur polie au milieu de la face nord (l'entrée) et de la face est (le temple), en blocs.</summary>
    [JsonPropertyName("abords")] public int ZoneWidth { get; set; } = 5;
    /// <summary>Minutes de chantier laissées au joueur avant que le contremaître ne tranche.</summary>
    [JsonPropertyName("delai_min")] public float DelayMinutes { get; set; } = 240f;
    [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();
    [JsonPropertyName("sait_polir")] public List<Knowledge.MonumentSheet.KnowledgePoint> KnownFace { get; set; } = new();

    /// <summary>Ordres déjà donnés dans cette partie ; la hauteur choisie est celle de « pierres.soubassement ».</summary>
    [JsonPropertyName("decide"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Decided { get; set; }
    [JsonPropertyName("face"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public GraniteFace Face { get; set; }

    internal void Validate(List<string> e, MonumentDefinition def)
    {
        if (def.Faces == null || def.Faces.CanBend || def.Projects != null || def.Stones.LowCasing is not { } low) { e.Add("« granit » : demande des « faces » d'une seule pente et un « pierres.soubassement »."); return; }
        if (Check < 1 || Heights.Count < 2 || Heights.Zip(Heights.Skip(1)).Any(p => p.First <= p.Second) || Heights[^1] < Check || Heights[0] >= def.Steps.Sum(s => s.Courses) || !Heights.Contains(low.Courses))
            e.Add("« granit.hauteurs » : décroissantes, au-dessus du contrôle, avec celle de « pierres.soubassement ».");
        if (PolishFactor < 1 || RoughFactor is <= 0 or > 1 || ZoneWidth < 1 || ZoneWidth > def.Base.Width - 2 * Heights[0] || DelayMinutes <= 0) e.Add("« granit » : poli plus long que le calcaire, brut plus court, et des abords plus étroits que la face.");
        foreach (var known in new[] { Known, KnownFace })
            if (known.Count == 0 || known.Any(k => !Knowledge.KnowledgeBase.Certainties.Contains(k.Certainty) || k.Text.Length == 0)) e.Add("« granit.sait » et « granit.sait_polir » : vides ou certitude inconnue.");
    }
}
