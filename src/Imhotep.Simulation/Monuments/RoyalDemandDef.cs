using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

/// <summary>
/// Demande du roi pendant le chantier (« demandes » du monument) : prêter des hommes à un autre ouvrage, ou bâtir le temple.
/// Chaque ordre possible dit combien d'hommes partent, combien d'années, et ce que le souverain en dira au jugement.
/// Rien n'est propre à un monument : un autre chantier écrit simplement ses demandes.
/// </summary>
public sealed class RoyalDemandDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>Nom court, pour le bilan du chantier.</summary>
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    /// <summary>Assise (hauteur) dont le début amène la demande ; -1 : quand la dernière pierre est posée.</summary>
    [JsonPropertyName("assise")] public int Course { get; set; }
    [JsonPropertyName("titre")] public string Title { get; set; } = "";
    [JsonPropertyName("texte")] public string Text { get; set; } = "";
    /// <summary>Ce qu'en dit le contremaître, sans désigner un ordre comme le bon.</summary>
    [JsonPropertyName("contremaitre")] public string Advice { get; set; } = "";
    /// <summary>Jours laissés au joueur ; ensuite, l'ordre « defaut » s'applique. Le chantier ne s'arrête pas pour attendre.</summary>
    [JsonPropertyName("jours")] public int Days { get; set; } = 60;
    [JsonPropertyName("defaut")] public int Default { get; set; }
    [JsonPropertyName("ordres")] public List<OrderDef> Orders { get; set; } = new();
    [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();

    public sealed class OrderDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>Ce que fait cet ordre, en une phrase.</summary>
        [JsonPropertyName("aide")] public string Tip { get; set; } = "";
        [JsonPropertyName("macons")] public int Masons { get; set; }
        [JsonPropertyName("haleurs")] public int Haulers { get; set; }
        [JsonPropertyName("ans")] public float Years { get; set; }
        /// <summary>« quai » : ils embarquent ; « sud » : ils partent à pied ; « temple » : ils bâtissent celui du monument, sous les yeux du joueur.</summary>
        [JsonPropertyName("lieu")] public string Place { get; set; } = "";
        /// <summary>Savoir-faire que les hommes rapportent, et la part apprise.</summary>
        [JsonPropertyName("apprend"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, float>? Teaches { get; set; }
        /// <summary>Temple de brique crue plutôt que de pierre.</summary>
        [JsonPropertyName("brique"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Brick { get; set; }
        /// <summary>Ligne du bilan, si le roi peut s'en réjouir, et ce qu'il en dit.</summary>
        [JsonPropertyName("bilan")] public string Result { get; set; } = "";
        [JsonPropertyName("bien")] public bool Good { get; set; }
        [JsonPropertyName("roi")] public string King { get; set; } = "";
        [JsonIgnore] public int Men => Masons + Haulers;
    }

    public static readonly string[] Places = { "quai", "sud", "temple" };

    internal static void Validate(List<RoyalDemandDef> demands, MonumentDefinition def, List<string> e)
    {
        var seen = new HashSet<string>();
        if (def.Reign == null) e.Add("« demandes » : il faut un calendrier (« regne »).");
        foreach (var d in demands)
        {
            string at = $"« demandes.{d.Id} »";
            if (d.Id.Length == 0 || !seen.Add(d.Id)) e.Add($"{at} : identifiant vide ou en double.");
            if (d.Name.Length == 0 || d.Title.Length == 0 || d.Text.Length == 0 || d.Advice.Length == 0) e.Add($"{at} : nom, titre, texte ou avis du contremaître manquant.");
            if (d.Course < -1 || d.Course >= def.Steps.Sum(s => s.Courses)) e.Add($"{at} : assise hors du monument.");
            if (d.Days < 1 || d.Orders.Count is < 2 or > 3 || d.Default < 0 || d.Default >= d.Orders.Count) e.Add($"{at} : deux ou trois ordres, un délai, et un ordre par défaut parmi eux.");
            if (d.Known.Count == 0 || d.Known.Any(k => !Knowledge.KnowledgeBase.Certainties.Contains(k.Certainty) || k.Text.Length == 0)) e.Add($"{at} : « sait » vide ou certitude inconnue.");
            foreach (var o in d.Orders)
            {
                if (o.Name.Length == 0 || o.Result.Length == 0 || o.King.Length == 0) e.Add($"{at} : un ordre demande un nom, un bilan et un mot du roi.");
                if (o.Result.Contains('|') || o.Result.Contains('\n')) e.Add($"{at} : « bilan » tient sur une ligne, sans barre verticale.");
                if (o.Masons < 0 || o.Haulers < 0 || o.Men > 0 != o.Years > 0 || o.Men > 0 && !Places.Contains(o.Place)) e.Add($"{at}, « {o.Name} » : des hommes partent pour une durée, vers quai, sud ou temple.");
                if (o.Place == "temple" && def.Annexes?.Any(a => a.Kind == Simulation.TempleKind) != true) e.Add($"{at} : le temple demande une annexe « {Simulation.TempleKind} ».");
                if (o.Teaches?.Values.Any(v => v is <= 0 or > 1) == true) e.Add($"{at} : une part apprise se compte entre 0 et 1.");
            }
        }
    }
}
