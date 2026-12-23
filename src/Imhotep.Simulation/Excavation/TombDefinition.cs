using System.Text.Json;
using System.Text.Json.Serialization;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Simulation.Excavation;

/// <summary>
/// Définition d'une tombe creusée dans la roche (genre « excavation »), lue depuis data/monuments/*.json.
/// Une pyramide s'empile assise par assise ; une tombe est un arbre de salles : chaque salle s'ouvre
/// sur une autre (« depuis »), devant elle ou sur un côté. Unité : le mètre ; une case de jeu = 1 m².
/// </summary>
public sealed class TombDefinition
{
    public const int CurrentFormat = 1;
    public const string GenreKey = "excavation";

    [JsonPropertyName("format")] public int Format { get; set; } = CurrentFormat;
    [JsonPropertyName("genre")] public string Genre { get; set; } = GenreKey;
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("numero")] public string Number { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("occupant")] public string Occupant { get; set; } = "";
    [JsonPropertyName("periode")] public string Period { get; set; } = "";
    [JsonPropertyName("lieu")] public string Location { get; set; } = "";
    [JsonPropertyName("contexte")] public string Context { get; set; } = "";
    /// <summary>Ce qui est mesuré, estimé ou simplifié (§4 : distinguer faits, hypothèses et simplifications).</summary>
    [JsonPropertyName("precision")] public string Accuracy { get; set; } = "";
    [JsonPropertyName("sources")] public List<string> Sources { get; set; } = new();
    /// <summary>Direction de l'entrée sur la grille, en degrés horaires depuis l'axe x (choisie pour que la tombe avance vers le joueur).</summary>
    [JsonPropertyName("cap_depart")] public float StartHeading { get; set; }
    /// <summary>Vrai : garder les angles relevés (tombe courbe). Faux : ramener chaque salle à l'angle droit.</summary>
    [JsonPropertyName("angles_reels")] public bool TrueAngles { get; set; }
    [JsonPropertyName("aire_reelle_m2")] public float? RealArea { get; set; }
    [JsonPropertyName("longueur_reelle_m")] public float? RealLength { get; set; }
    /// <summary>Calendrier du chantier, comme pour les monuments construits.</summary>
    [JsonPropertyName("regne"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MonumentDefinition.ReignDef? Reign { get; set; }
    /// <summary>Dépôts de fondation enfouis devant l'entrée avant le premier coup de pic ; null = aucun n'est connu.</summary>
    [JsonPropertyName("depots_de_fondation"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DepositDef? Deposits { get; set; }
    [JsonPropertyName("palette")] public PaletteDef Palette { get; set; } = new();
    [JsonPropertyName("salles")] public List<RoomDef> Rooms { get; set; } = new();

    public sealed class DepositDef
    {
        [JsonPropertyName("nombre")] public int Count { get; set; } = 5;
        /// <summary>Durée du rite pour chaque dépôt, en secondes de simulation.</summary>
        [JsonPropertyName("secondes")] public float Seconds { get; set; } = 12f;
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    public sealed class PaletteDef
    {
        [JsonPropertyName("fond")] public string Background { get; set; } = "#efe6cf";
        /// <summary>« papyrus » (figures cursives), « ocre », « bleu » ou « ramesside » (polychromie sur fond clair).</summary>
        [JsonPropertyName("style")] public string Style { get; set; } = "ramesside";
    }

    public sealed class RoomDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>entree, couloir, escalier, puits, salle, annexe ou chambre_funeraire.</summary>
        [JsonPropertyName("type")] public string Type { get; set; } = "salle";
        [JsonPropertyName("depuis")] public string Parent { get; set; } = "";
        /// <summary>Paroi du parent où s'ouvre la porte : avant, gauche ou droite.</summary>
        [JsonPropertyName("cote")] public string Side { get; set; } = "avant";
        /// <summary>Paroi « avant » : décalage de la porte par rapport à l'axe du parent (positif à droite).</summary>
        [JsonPropertyName("porte_a")] public float DoorOffset { get; set; }
        /// <summary>Paroi latérale : distance de la porte depuis l'entrée du parent (milieu par défaut).</summary>
        [JsonPropertyName("position")] public float? DoorPosition { get; set; }
        /// <summary>Décalage de l'axe de la salle par rapport à sa porte (positif à droite).</summary>
        [JsonPropertyName("decalage")] public float AxisOffset { get; set; }
        /// <summary>« fond » : on entre par le petit côté ; « flanc » : par le long côté, la salle tournant à gauche ou à droite.</summary>
        [JsonPropertyName("entre_par")] public string EnterBy { get; set; } = "fond";
        [JsonPropertyName("tourne")] public string Turn { get; set; } = "";
        [JsonPropertyName("entree_a")] public float EnterAt { get; set; }
        /// <summary>Angle relevé par rapport au parent, utilisé seulement si « angles_reels ».</summary>
        [JsonPropertyName("angle")] public float Angle { get; set; }
        [JsonPropertyName("largeur")] public float Width { get; set; }
        [JsonPropertyName("longueur")] public float Length { get; set; }
        [JsonPropertyName("hauteur")] public float Height { get; set; }
        /// <summary>Mètres descendus entre la porte et le fond de la salle.</summary>
        [JsonPropertyName("descente")] public float Drop { get; set; }
        /// <summary>[rangées en largeur, piliers en longueur], laissés dans la roche.</summary>
        [JsonPropertyName("piliers")] public int[]? Pillars { get; set; }
        /// <summary>« cartouche » : angles arrondis, comme la chambre de Thoutmosis III.</summary>
        [JsonPropertyName("forme")] public string Shape { get; set; } = "";
        /// <summary>Programme décoratif. Vide = salle seulement dressée, ni enduite ni peinte.</summary>
        [JsonPropertyName("decor")] public string Decoration { get; set; } = "";
        /// <summary>Vrai si le décor est resté à l'état de dessin.</summary>
        [JsonPropertyName("esquisse")] public bool SketchOnly { get; set; }
        /// <summary>« mesure » ou « estime ».</summary>
        [JsonPropertyName("cotes")] public string Dimensions { get; set; } = "mesure";

        [JsonIgnore] public bool Decorated => Decoration.Length > 0;
        [JsonIgnore] public bool OpenAir => Type == "entree";
        [JsonIgnore] public bool Stepped => Type is "entree" or "escalier" || Drop / Math.Max(1f, Length) > 0.42f;
    }

    private static readonly string[] Types = { "entree", "couloir", "escalier", "puits", "salle", "annexe", "chambre_funeraire" };

    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Lit, valide et vérifie la géométrie. Lève <see cref="MonumentDefinitionException"/> si la tombe est incohérente.</summary>
    public static TombDefinition FromJson(string json)
    {
        TombDefinition? def;
        try { def = JsonSerializer.Deserialize<TombDefinition>(json, Options); }
        catch (JsonException e) { throw new MonumentDefinitionException(new[] { $"JSON illisible : {e.Message}" }); }
        if (def is null) throw new MonumentDefinitionException(new[] { "Fichier vide." });
        var errors = def.Validate();
        if (errors.Count > 0) throw new MonumentDefinitionException(errors);
        return def;
    }

    public List<string> Validate()
    {
        var e = new List<string>();
        if (Format != CurrentFormat) e.Add($"format {Format} non géré (attendu : {CurrentFormat}).");
        if (Genre != GenreKey) e.Add($"genre « {Genre} » : une tombe est de genre « {GenreKey} ».");
        if (string.IsNullOrWhiteSpace(Id)) e.Add("« id » manquant.");
        if (string.IsNullOrWhiteSpace(Name)) e.Add("« nom » manquant.");
        if (!MonumentDefinition.TryParseColor(Palette.Background, out _, out _, out _)) e.Add($"palette : couleur « {Palette.Background} » invalide (#rrggbb).");
        if (Palette.Style is not ("papyrus" or "ocre" or "bleu" or "ramesside")) e.Add($"palette : style « {Palette.Style} » inconnu.");
        if (Reign is { } g && (g.FirstYear < 1 || g.Years <= 0 || g.SiteSeconds <= 0 || g.ShortageYear < 0)) e.Add("« regne » : première année à partir de 1, durées positives.");
        if (Deposits is { } f && (f.Count is < 1 or > 12 || f.Seconds <= 0)) e.Add("« depots_de_fondation » : 1 à 12 dépôts, durée positive.");
        if (Rooms.Count == 0) { e.Add("« salles » : au moins une salle."); return e; }
        var known = new HashSet<string>();
        for (int i = 0; i < Rooms.Count; i++)
        {
            var r = Rooms[i];
            string who = $"salle « {r.Id} »";
            if (!known.Add(r.Id)) e.Add($"{who} : identifiant en double.");
            if (i == 0 ? !r.OpenAir || r.Parent != "" : r.OpenAir) e.Add($"{who} : seule la première salle est l'entrée, sans « depuis ».");
            if (i > 0 && (r.Parent == r.Id || !known.Contains(r.Parent))) e.Add($"{who} : « depuis » doit nommer une salle déjà décrite (« {r.Parent} »).");
            if (!Types.Contains(r.Type)) e.Add($"{who} : type « {r.Type} » inconnu.");
            if (r.Side is not ("avant" or "gauche" or "droite")) e.Add($"{who} : côté « {r.Side} » inconnu.");
            if (r.EnterBy is not ("fond" or "flanc")) e.Add($"{who} : « entre_par » vaut fond ou flanc.");
            if (r.EnterBy == "flanc" && r.Turn is not ("gauche" or "droite")) e.Add($"{who} : « tourne » vaut gauche ou droite.");
            if (r.Dimensions is not ("mesure" or "estime")) e.Add($"{who} : « cotes » vaut mesure ou estime.");
            if (!(r.Width >= 1 && r.Width <= 30 && r.Length >= 1 && r.Length <= 80)) e.Add($"{who} : largeur ou longueur hors limites.");
            if (!(r.Height > 0 && r.Height <= 12)) e.Add($"{who} : hauteur hors limites.");
            if (!(r.Drop >= 0 && r.Drop <= r.Length)) e.Add($"{who} : descente impossible (plus de 45 degrés).");
            if (r.Pillars is { } p && (p.Length != 2 || p[0] < 1 || p[1] < 1)) e.Add($"{who} : « piliers » attend deux nombres.");
        }
        if (Rooms.Count(r => r.Type == "chambre_funeraire") != 1) e.Add("il faut exactement une chambre funéraire.");
        if (e.Count == 0) e.AddRange(new TombPlan(this).Errors);
        return e;
    }
}
