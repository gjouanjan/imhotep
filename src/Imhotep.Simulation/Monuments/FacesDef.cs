using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Faces d'une pyramide lisse dont la pente n'est pas celle de Khéops. Sans « controles », une seule pente (« recul »). Sinon deux,
/// et le recul se compte en neuvièmes de bloc par assise, pour que la pente soit
/// exacte alors que les blocs, eux, tombent sur une grille. La hauteur du coude est un choix du joueur : à chaque contrôle,
/// il adoucit la pente ou la garde jusqu'au contrôle suivant. Tant qu'il n'a pas tranché, le coude est supposé là.
/// </summary>
public sealed class FacesDef
{
    /// <summary>La pente peut changer en cours de chantier.</summary>
    [JsonIgnore] public bool CanBend => Checks.Count > 0;
    /// <summary>Un bloc vaut neuf unités de recul.</summary>
    public const int Unit = 9;

    /// <summary>Finesse du recul : parts d'un bloc. Neuf suffisent d'ordinaire ; une pente que des neuvièmes ne donnent pas en demande davantage.</summary>
    [JsonPropertyName("unite"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FineUnit { get; set; }
    [JsonIgnore] public int Grain => FineUnit > 0 ? FineUnit : Unit;
    /// <summary>Recul de la face au ras du sol : la base réelle ne tombe pas toujours sur un nombre pair de blocs.</summary>
    [JsonPropertyName("recul_base"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Start { get; set; }

    [JsonPropertyName("recul")] public int Steep { get; set; } = 4;
    [JsonPropertyName("recul_adouci")] public int Soft { get; set; } = 6;
    /// <summary>Première assise de la pente adoucie ; 0 : la pente ne change jamais.</summary>
    [JsonPropertyName("coude_assise")] public int Bend { get; set; }
    /// <summary>Assises devant lesquelles le chantier attend un ordre.</summary>
    [JsonPropertyName("controles")] public List<int> Checks { get; set; } = new();
    /// <summary>Plus rien à demander : la pente est adoucie, ou le dernier contrôle est passé.</summary>
    [JsonPropertyName("tranche")] public bool Decided { get; set; }
    /// <summary>Les chambres ont été étayées et les fissures colmatées.</summary>
    [JsonPropertyName("etayee")] public bool Shored { get; set; }

    /// <summary>Chance que le sol cède sous chaque assise montée en pente raide après le premier contrôle ; ce qu'il en reste une fois étayée.</summary>
    [JsonPropertyName("tassement")] public float Risk { get; set; } = 0.3f;
    [JsonPropertyName("tassement_etaye")] public float ShoredFactor { get; set; } = 0.35f;
    /// <summary>Part de l'assise du sommet à redresser après un tassement, puis à reprendre pour étayer, et minutes de chantier par bloc.</summary>
    [JsonPropertyName("redresser")] public float[] Tilt { get; set; } = { 0.35f, 240f };
    [JsonPropertyName("etayer")] public float[] Shoring { get; set; } = { 0.4f, 300f };

    /// <summary>Ce que l'on sait du vrai changement de pente, pour l'écran de la décision.</summary>
    [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();

    /// <summary>Recul exact au bas de l'assise k, en unités, pour un coude donné.</summary>
    public int RecessAt(int k, int bend) => Start + (bend <= 0 || k <= bend ? Steep * k : Steep * bend + Soft * (k - bend));
    public int Recess(int k) => RecessAt(k, Bend);
    /// <summary>Recul de l'assise k, en blocs entiers.</summary>
    public int Inset(int k) => Recess(k) / Grain;
    /// <summary>Recul pris par une assise, du bas au haut.</summary>
    public int Slope(int k) => Bend > 0 && k >= Bend ? Soft : Steep;
    /// <summary>Assises d'une pyramide de cette base, pour un coude donné.</summary>
    public int CoursesFor(int width, int bend)
    {
        int k = 0;
        while (2 * (RecessAt(k, bend) / Grain) < width) k++;
        return k;
    }
    /// <summary>Hauteur exacte de la pointe, en assises, pour un coude donné.</summary>
    public float HeightFor(int width, int bend)
    {
        float left = width / 2f * Grain - Start;
        return bend <= 0 || Steep * bend >= left ? left / Steep : bend + (left - Steep * bend) / Soft;
    }
}
