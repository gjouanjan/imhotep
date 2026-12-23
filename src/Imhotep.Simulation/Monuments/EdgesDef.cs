using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Visée des arêtes (« aretes » du monument). Chaque assise tourne d'un rien par rapport à la précédente ; à chaque contrôle, le
/// joueur reprend l'assise, fait tourner les faces en montant, ou laisse faire. Réglages de jeu, sauf ce que dit « sait ».
/// </summary>
public sealed class EdgesDef
{
    /// <summary>Hauteurs, en assises posées, où l'on vise les quatre angles.</summary>
    [JsonPropertyName("controles")] public List<int> Checks { get; set; } = new();
    /// <summary>Écart gagné à chaque assise, au moins et au plus, en centimètres au bout des faces de la base.</summary>
    [JsonPropertyName("derive_cm")] public float[] Drift { get; set; } = { 0.3f, 1.1f };
    /// <summary>Écart en plus, en proportion, à fatigue entière.</summary>
    [JsonPropertyName("derive_fatigue")] public float TiredDrift { get; set; } = 1.5f;
    /// <summary>En dessous de cet écart, il n'y a rien à demander au joueur.</summary>
    [JsonPropertyName("ecart_min_cm")] public float Least { get; set; } = 1.5f;
    /// <summary>Savoir-faire qui rend la visée plus juste, et part de la dérive qui reste avec lui.</summary>
    [JsonPropertyName("savoir")] public string Skill { get; set; } = "";
    [JsonPropertyName("savoir_reste")] public float SkilledDrift { get; set; } = 0.5f;
    /// <summary>Reprendre l'assise : part des blocs, minutes par bloc, et le plus grand écart qu'une seule assise peut rattraper sans marche visible.</summary>
    [JsonPropertyName("reprendre")] public float[] Redo { get; set; } = { 0.25f, 180f };
    [JsonPropertyName("reprendre_cm")] public float RedoMost { get; set; } = 3f;
    /// <summary>Tourner en montant : écart rattrapé par assise, sur combien d'assises, et ce que cela coûte au parement (temps de pose, qualité).</summary>
    [JsonPropertyName("tourner_cm")] public float TurnPerCourse { get; set; } = 0.8f;
    [JsonPropertyName("tourner_assises")] public int TurnCourses { get; set; } = 8;
    [JsonPropertyName("tourner_pose")] public float TurnSlowness { get; set; } = 2f;
    [JsonPropertyName("tourner_qualite")] public float TurnQuality { get; set; } = 0.92f;
    /// <summary>Minutes de chantier laissées au joueur avant que le contremaître ne tranche.</summary>
    [JsonPropertyName("delai_min")] public float DelayMinutes { get; set; } = 60f;
    [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();

    internal void Validate(List<string> e, MonumentDefinition def)
    {
        if (!def.Smooth || def.Projects != null) e.Add("« aretes » : demande une pyramide lisse bâtie d'un seul projet.");
        if (Checks.Count == 0 || Checks[0] < 2 || Checks.Zip(Checks.Skip(1)).Any(p => p.First >= p.Second) || Checks[^1] >= def.Steps.Sum(s => s.Courses)) e.Add("« aretes.controles » : hauteurs croissantes, sous le sommet.");
        if (Drift.Length != 2 || Drift[0] < 0 || Drift[1] < Drift[0] || TiredDrift < 0 || Least < 0 || SkilledDrift is < 0 or > 1) e.Add("« aretes » : dérive positive, du plus petit au plus grand écart.");
        if (Redo.Length != 2 || Redo[0] is <= 0 or > 1 || Redo[1] <= 0 || RedoMost <= 0) e.Add("« aretes.reprendre » : une part de l'assise, des minutes par bloc et un écart positifs.");
        if (TurnPerCourse <= 0 || TurnCourses < 1 || TurnSlowness < 1 || TurnQuality is <= 0 or > 1 || DelayMinutes <= 0) e.Add("« aretes.tourner » : écart et assises positifs, pose ralentie, qualité entre 0 et 1.");
        if (Known.Count == 0 || Known.Any(k => !Knowledge.KnowledgeBase.Certainties.Contains(k.Certainty) || k.Text.Length == 0)) e.Add("« aretes.sait » : vide ou certitude inconnue.");
    }
}
