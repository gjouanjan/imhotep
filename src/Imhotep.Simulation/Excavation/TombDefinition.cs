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
    /// <summary>Endroits où la roche trahit et où le joueur décide ; null = le chantier se creuse sans surprise.</summary>
    [JsonPropertyName("incidents"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<IncidentDef>? Incidents { get; set; }
    [JsonPropertyName("palette")] public PaletteDef Palette { get; set; } = new();
    /// <summary>Temple : la falaise se sculpte d'abord, du haut vers le bas ; null = une tombe, sans façade.</summary>
    [JsonPropertyName("facade"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FacadeDef? Facade { get; set; }
    /// <summary>Nom d'une salle qui désigne la façade dans « incidents ».</summary>
    public const string FacadeRoom = "facade";
    [JsonPropertyName("salles")] public List<RoomDef> Rooms { get; set; } = new();

    /// <summary>La falaise où se taillent les colosses, en colonnes de deux mètres et en rangs d'un mètre. Durées : réglages de jeu.</summary>
    public sealed class FacadeDef
    {
        [JsonPropertyName("largeur")] public int Width { get; set; } = 38;
        [JsonPropertyName("hauteur")] public int Height { get; set; } = 33;
        /// <summary>Parvis devant la falaise : longueur vers le Nil, et largeur de chaque côté de l'axe.</summary>
        [JsonPropertyName("parvis")] public int ApronLength { get; set; } = 24;
        [JsonPropertyName("demi_parvis")] public int ApronHalfWidth { get; set; } = 24;
        /// <summary>Secondes de travail d'un homme : pour abattre un mètre cube, puis pour sculpter et peindre deux mètres carrés.</summary>
        [JsonPropertyName("abattre_s")] public float CutSeconds { get; set; } = 2.4f;
        [JsonPropertyName("sculpter_s")] public float CarveSeconds { get; set; } = 40f;
        [JsonPropertyName("peindre_s")] public float PaintSeconds { get; set; } = 12f;
        /// <summary>Milieu de chaque colosse, en mètres depuis l'axe du temple.</summary>
        [JsonPropertyName("colosses")] public List<float> Colossi { get; set; } = new();
        /// <summary>L'ouvrage n'est pas une façade mais une statue dégagée de tous côtés, avec son temple bâti devant elle ; null pour un temple rupestre.</summary>
        [JsonPropertyName("statue"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StatueDef? Statue { get; set; }
        /// <summary>L'ouvrage est une salle à colonnes montée dans la terre, puis vidée et décorée ; null ailleurs.</summary>
        [JsonPropertyName("salle"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public HallDef? Hall { get; set; }
        /// <summary>L'ouvrage est un pylône monté par une rampe, puis ses colosses et ses obélisques ; null ailleurs.</summary>
        [JsonPropertyName("porte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GateDef? Gate { get; set; }
        /// <summary>Le chantier et ses traîneaux, autour d'une statue, d'une salle à colonnes ou d'un pylône.</summary>
        [JsonIgnore] public StatueDef? Yard => Statue ?? Works;
        /// <summary>Un ouvrage bâti de pierres et de terre, et non taillé dans la roche.</summary>
        [JsonIgnore] public WorksDef? Works => Hall ?? (WorksDef?)Gate;
    }

    /// <summary>Une salle hypostyle : le plan est dans <see cref="HallShape"/>.</summary>
    public sealed class HallDef : WorksDef { }

    /// <summary>L'entrée d'un temple, pylône, colosses et obélisques : le plan est dans <see cref="GateShape"/>.</summary>
    public sealed class GateDef : WorksDef
    {
        /// <summary>« louxor » : l'entrée seule ; « ramesseum » : le temple entier et ses magasins.</summary>
        [JsonPropertyName("plan")] public string Plan { get; set; } = "louxor";
        [JsonIgnore] public GateShape Shape => Plan == "ramesseum" ? GateShape.Ramesseum : GateShape.Louxor;
        /// <summary>Secondes de travail d'un maçon pour bâtir un magasin de brique, murs, voûte et enduit.</summary>
        [JsonPropertyName("magasin_s")] public float MagazineSeconds { get; set; } = 900;
        /// <summary>Secondes pour mettre un monolithe à sa place une fois qu'il est devant : colosse debout, colosse assis, obélisque, et le géant du Ramesséum.</summary>
        [JsonPropertyName("dresser_s")] public float[] RaiseSeconds { get; set; } = { 60, 80, 150 };
    }

    /// <summary>Un ouvrage bâti : mêmes traîneaux qu'autour d'une statue, plus la terre qui monte avec les pierres.</summary>
    public abstract class WorksDef : StatueDef
    {
        /// <summary>Paniers portés pour hausser d'un mètre la terre du chantier.</summary>
        [JsonPropertyName("paniers_par_metre")] public int BasketsPerMetre { get; set; } = 40;
        /// <summary>Secondes de travail d'un homme pour dresser les lits d'une charge de pierres.</summary>
        [JsonPropertyName("equarrir_s")] public float DressSeconds { get; set; } = 240;
    }

    /// <summary>Le chantier autour d'une statue : esplanade, place du temple, traîneaux. Mètres depuis le pied de la statue, x vers l'est, y vers le sud.</summary>
    public class StatueDef
    {
        /// <summary>Rectangles de sol plat où l'on circule : [x0, y0, x1, y1].</summary>
        [JsonPropertyName("esplanade")] public List<int[]> Ground { get; set; } = new();
        /// <summary>Où s'ouvre la rampe qui descend dans le temple.</summary>
        [JsonPropertyName("rampe")] public int[] Ramp { get; set; } = { 67, 27 };
        [JsonPropertyName("deblais")] public int[] Dump { get; set; } = { 42, 32 };
        [JsonPropertyName("depot")] public int[] Store { get; set; } = { 20, 32 };
        [JsonPropertyName("equipes")] public int Teams { get; set; } = 2;
        [JsonPropertyName("tireurs")] public int Men { get; set; } = 24;
        /// <summary>Une pierre tirée à l'écran en pose autant dans les murs.</summary>
        [JsonPropertyName("pierres_par_trajet")] public int StonesPerTrip { get; set; } = 4;
        /// <summary>Part de la butte abattue quand part la première pierre, puis quand on entame le sol du temple.</summary>
        [JsonPropertyName("premiere_pierre")] public float FirstStoneAt { get; set; } = 0.2f;
        [JsonPropertyName("temple_a")] public float TempleAt { get; set; } = 0.35f;
    }

    public sealed class DepositDef
    {
        [JsonPropertyName("nombre")] public int Count { get; set; } = 5;
        /// <summary>Durée du rite pour chaque dépôt, en secondes de simulation.</summary>
        [JsonPropertyName("secondes")] public float Seconds { get; set; } = 12f;
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
    }

    /// <summary>La roche change dans une salle : le front s'y arrête jusqu'à un ordre. Durées en secondes de simulation, réglages de jeu.</summary>
    public sealed class IncidentDef
    {
        [JsonPropertyName("salle")] public string Room { get; set; } = "";
        /// <summary>« creusement » : la roche arrête le front ; « decor » : une question arrête les peintres. Le reste du chantier continue.</summary>
        [JsonPropertyName("etape")] public string Step { get; set; } = "creusement";
        [JsonIgnore] public bool Decor => Step == "decor";
        /// <summary>Part de la salle déjà creusée, ou déjà peinte ou prise par un peintre, quand l'incident arrive.</summary>
        [JsonPropertyName("part")] public float Part { get; set; } = 0.4f;
        [JsonPropertyName("titre")] public string Title { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        /// <summary>Ce que dit le contremaître. Il décrit, il ne choisit pas pour le joueur.</summary>
        [JsonPropertyName("avis")] public string Advice { get; set; } = "";
        /// <summary>Temps laissé au joueur avant que le contremaître ne tranche.</summary>
        [JsonPropertyName("delai_s")] public float DelaySeconds { get; set; } = 90f;
        /// <summary>Arrêt du front si le plafond tombe, en plus des déblais à sortir.</summary>
        [JsonPropertyName("degager_s")] public float ClearSeconds { get; set; } = 75f;
        [JsonPropertyName("ordres")] public List<RockOrderDef> Orders { get; set; } = new();
        /// <summary>Façade : partie touchée, en mètres depuis l'axe ; sans elle, toute la falaise.</summary>
        [JsonPropertyName("de"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? From { get; set; }
        [JsonPropertyName("a"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? To { get; set; }
        /// <summary>Le nom de l'homme qui conseille n'est plus celui du front : on parle ici de l'axe du temple, non de la roche.</summary>
        [JsonPropertyName("visee"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Aim { get; set; }
        /// <summary>Ouvrage bâti : ce qui cède si l'ordre était dangereux (« colonne », « rampe », « obelisque », « colosse » ou « voute »), et l'avancement à partir duquel il l'est.</summary>
        [JsonPropertyName("cede"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Yields { get; set; }
        [JsonPropertyName("cede_a"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? YieldsAt { get; set; }
        /// <summary>« magasins » : « part » et « cede_a » se comptent sur l'avancement des magasins de brique, et non sur le gros œuvre.</summary>
        [JsonPropertyName("compte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Counts { get; set; }
        [JsonIgnore] public bool OfStores => Counts == "magasins";
        [JsonIgnore] public bool OnFacade => Room == FacadeRoom;
        [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();
    }

    public sealed class RockOrderDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("texte")] public string Text { get; set; } = "";
        /// <summary>Temps pendant lequel on ne creuse plus dans la salle.</summary>
        [JsonPropertyName("arret_s")] public float HaltSeconds { get; set; }
        /// <summary>Temps de creusement du reste de la salle : 2 = deux fois plus long.</summary>
        [JsonPropertyName("lenteur")] public float Slowness { get; set; } = 1f;
        [JsonPropertyName("platre")] public int Plaster { get; set; }
        /// <summary>Chance que le plafond tombe avant la fin de la salle.</summary>
        [JsonPropertyName("risque")] public float Risk { get; set; }
        /// <summary>Des étais de bois soutiennent la salle jusqu'à ce qu'elle soit creusée et dégagée.</summary>
        [JsonPropertyName("etais")] public bool Props { get; set; }
        /// <summary>Savoir que l'équipe retire de ce geste (data/savoirs_tombes.json), ou vide.</summary>
        [JsonPropertyName("apprend"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Teaches { get; set; }
        /// <summary>Ce que le roi verra sur les murs après cet ordre, dit en quelques mots ; null si rien ne se voit.</summary>
        [JsonPropertyName("defaut"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Fault { get; set; }
        /// <summary>Degrés dont l'axe du temple peut dévier après cet ordre.</summary>
        [JsonPropertyName("derive"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Drift { get; set; }
        /// <summary>Matins où le soleil entrera jusqu'au fond, si cet ordre fixe l'axe du temple.</summary>
        [JsonPropertyName("matins"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Mornings { get; set; }
        /// <summary>L'ordre que donne le contremaître si le joueur tarde. Il ne coûte pas de plâtre.</summary>
        [JsonPropertyName("contremaitre")] public bool Foreman { get; set; }
        /// <summary>Ce que cet ordre change à l'image de l'ouvrage (barbe, habille, nu, granit, calcaire), ou vide.</summary>
        [JsonPropertyName("aspect"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Look { get; set; }
    }

    private IEnumerable<string> IncidentErrors()
    {
        foreach (var i in Incidents ?? new())
        {
            string who = $"incident « {i.Room} »";
            if (i.OnFacade ? Facade == null || i.Decor : !Rooms.Any(r => r.Id == i.Room)) yield return $"{who} : salle inconnue.";
            if (!i.OnFacade && Incidents!.Count(o => o.Room == i.Room && o.Decor == i.Decor) > 1) yield return $"{who} : un seul incident par salle pour le creusement, et un pour le décor.";
            if (i.Step is not ("creusement" or "decor")) yield return $"{who} : « etape » vaut creusement ou decor.";
            if (i.Decor && (Rooms.Find(r => r.Id == i.Room) is { Decorated: false } or { SketchOnly: true } || i.Orders.Any(o => o.Risk > 0 || o.Props))) yield return $"{who} : un incident de décor va dans une salle peinte, sans danger ni étais.";
            if (!i.Decor && Facade?.Yard == null && i.Orders.Any(o => o.Fault != null)) yield return $"{who} : « defaut » ne concerne que le décor.";
            if (i.Part is not (> 0 and < 1) || i.DelaySeconds <= 0 || i.ClearSeconds < 0) yield return $"{who} : « part » entre 0 et 1, délais positifs.";
            if (i.Title.Length == 0 || i.Text.Length == 0) yield return $"{who} : titre et texte.";
            if (i.Orders.Count is < 2 or > 4 || i.Orders.Any(o => o.Name.Length == 0 || o.HaltSeconds < 0 || o.Slowness < 1 || o.Plaster is < 0 or > (int)TombSimulation.StockMax || o.Risk is not (>= 0 and <= 1)))
                yield return $"{who} : deux à quatre ordres, avec un nom, un arrêt positif, une lenteur d'au moins 1 et un risque entre 0 et 1.";
            if (i.Orders.Count(o => o.Foreman) != 1 || i.Orders.Any(o => o.Foreman && o.Plaster > 0)) yield return $"{who} : le contremaître a un seul ordre, sans plâtre.";
            if (i.Known.Any(k => !Knowledge.KnowledgeBase.Certainties.Contains(k.Certainty) || k.Text.Length == 0)) yield return $"{who} : certitude inconnue ou texte vide.";
        }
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
        /// <summary>entree, couloir, escalier, puits, salle, annexe, chambre_funeraire, ou sanctuaire dans un temple.</summary>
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
        /// <summary>Porte plus large ou plus haute que celles des tombes, en mètres ; 0 = la taille ordinaire.</summary>
        [JsonPropertyName("porte_largeur"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int GateWidth { get; set; }
        [JsonPropertyName("porte_hauteur"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float GateHeight { get; set; }
        /// <summary>Côté d'un pilier, en cases ; les piliers de deux mètres portent des statues du roi.</summary>
        [JsonPropertyName("pilier_cases"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PillarCells { get; set; }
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
        [JsonIgnore] public bool OpenAir => Type == "entree" || Unroofed;
        /// <summary>Salle à ciel ouvert, taillée dans le sol : les murs montent jusqu'à lui.</summary>
        [JsonPropertyName("ciel_ouvert"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Unroofed { get; set; }
        [JsonIgnore] public bool Stepped => Type == "entree" && Drop > 0 || Type == "escalier" || Drop / Math.Max(1f, Length) > 0.42f;
    }

    private static readonly string[] Types = { "entree", "couloir", "escalier", "puits", "salle", "annexe", "chambre_funeraire", "sanctuaire" };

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
        if (Reign is { } g) e.AddRange(g.Errors());
        if (Deposits is { } f && (f.Count is < 1 or > 12 || f.Seconds <= 0)) e.Add("« depots_de_fondation » : 1 à 12 dépôts, durée positive.");
        if (Rooms.Count == 0) { e.Add("« salles » : au moins une salle."); return e; }
        var known = new HashSet<string>();
        for (int i = 0; i < Rooms.Count; i++)
        {
            var r = Rooms[i];
            string who = $"salle « {r.Id} »";
            if (!known.Add(r.Id)) e.Add($"{who} : identifiant en double.");
            if (i == 0 ? r.Type != "entree" || r.Parent != "" : r.Type == "entree") e.Add($"{who} : seule la première salle est l'entrée, sans « depuis ».");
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
        string last = Facade == null ? "chambre_funeraire" : "sanctuaire";
        if (Rooms.Count(r => r.Type is "chambre_funeraire" or "sanctuaire") != 1 || Rooms.All(r => r.Type != last)) e.Add(Facade == null ? "il faut exactement une chambre funéraire." : "un temple a exactement un sanctuaire.");
        if (Facade is { } h && (h.Width is < 6 or > 80 || h.Width % 2 != 0 || h.Height is < 4 or > 60 || h.Yard == null && h.ApronHalfWidth * 2 < h.Width || h.ApronLength < 10 || h.CutSeconds <= 0 || h.CarveSeconds <= 0 || h.PaintSeconds <= 0)) e.Add("« facade » : largeur paire, parvis au moins aussi large, durées positives.");
        if (Facade?.Yard is { } st && (st.Ground.Count == 0 || st.Ground.Any(g => g.Length != 4 || g[2] <= g[0] || g[3] <= g[1]) || st.Ramp.Length != 2 || st.Dump.Length != 2 || st.Store.Length != 2 || st.Teams is < 1 or > 8 || st.Men is < 4 or > 40 || st.StonesPerTrip < 1 || st.FirstStoneAt is < 0 or > 0.9f || st.TempleAt is < 0 or > 1))
            e.Add("« statue » : esplanade en rectangles [x0, y0, x1, y1], points à deux nombres, 1 à 8 équipes de 4 à 40 hommes.");
        if (Facade?.Gate is { } gate && (gate.Plan is not ("louxor" or "ramesseum") || Facade.Width != gate.Shape.Bands * 2 || Facade.Height != gate.Shape.High || gate.BasketsPerMetre < 1 || gate.DressSeconds <= 0 || gate.MagazineSeconds <= 0 || gate.RaiseSeconds.Length != (gate.Shape.IsDomain ? 4 : 3) || gate.RaiseSeconds.Any(t => t <= 0)))
            e.Add($"« porte » : « plan » vaut louxor ou ramesseum, largeur de {gate.Shape.Bands * 2} (deux par tranche), hauteur de {gate.Shape.High}, paniers, équarrissage et trois durées positives (quatre au Ramesséum).");
        if (Facade?.Hall is { } hall && (Facade.Width != HallShape.Rows * 2 || Facade.Height != HallShape.NaveTop || hall.BasketsPerMetre < 1 || hall.DressSeconds <= 0))
            e.Add($"« salle » : largeur de {HallShape.Rows * 2} (deux par rangée), hauteur de {HallShape.NaveTop}, paniers et équarrissage positifs.");
        if (Facade != null && (StartHeading != 270 || TrueAngles)) e.Add("« facade » : la falaise regarde le spectateur, « cap_depart » vaut 270.");
        e.AddRange(IncidentErrors());
        if (e.Count == 0) e.AddRange(new TombPlan(this).Errors);
        return e;
    }
}
