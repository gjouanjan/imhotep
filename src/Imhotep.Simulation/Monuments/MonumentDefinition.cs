using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imhotep.Simulation.Monuments;

public sealed class MonumentDefinitionException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public MonumentDefinitionException(IReadOnlyList<string> errors)
        : base("Définition de monument invalide :\n- " + string.Join("\n- ", errors)) => Errors = errors;
}

/// <summary>
/// Définition d'un monument, lue depuis un fichier JSON (§18 : architecture data-driven).
/// Ajouter un monument = écrire un nouveau fichier, sans toucher au code de simulation ni au rendu.
/// Les clés JSON sont en français pour pouvoir être éditées sans connaître le code.
///
/// Unités : la « case bloc » est la moitié d'une tuile de sol (4 blocs par tuile). Une « assise » est
/// une rangée horizontale de blocs ; un « gradin » regroupe plusieurs assises de même emprise.
/// </summary>
public sealed class MonumentDefinition
{
    public const int CurrentFormat = 1;

    [JsonPropertyName("format")] public int Format { get; set; } = CurrentFormat;
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nom")] public string Name { get; set; } = "";
    [JsonPropertyName("periode")] public string Period { get; set; } = "";
    [JsonPropertyName("lieu")] public string Location { get; set; } = "";
    [JsonPropertyName("architecte")] public string Architect { get; set; } = "";
    [JsonPropertyName("contexte")] public string Context { get; set; } = "";
    [JsonPropertyName("echelle")] public string Scale { get; set; } = "";

    /// <summary>Emprise au sol en blocs : largeur selon l'axe est-ouest (x), profondeur selon l'axe nord-sud (y).</summary>
    [JsonPropertyName("base")] public BaseDef Base { get; set; } = new();

    /// <summary>« lisse » : pyramide à faces planes, dont le parement est taillé en biais une fois le sommet posé. Absent : à gradins.</summary>
    [JsonPropertyName("forme"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Shape { get; set; }
    [JsonIgnore] public bool Smooth => Shape == "lisse";
    /// <summary>Pyramide lisse dont la pente n'est pas de 52° : reculs exacts, et changement de pente en cours de chantier. Absent : un bloc toutes les deux assises.</summary>
    [JsonPropertyName("faces"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FacesDef? Faces { get; set; }
    /// <summary>Largeur de la carte, en tuiles, quand la rampe demande plus de place ; absente : celle du prototype.</summary>
    [JsonPropertyName("largeur_carte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? MapWidth { get; set; }
    /// <summary>Profondeur de la carte, en tuiles, quand une pyramide voisine demande plus de place au sud ou au nord.</summary>
    [JsonPropertyName("profondeur_carte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? MapHeight { get; set; }
    /// <summary>Massif de roche naturelle laissé en place au centre, assise par assise à partir du sol.</summary>
    [JsonPropertyName("rocher"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<BaseDef>? Bedrock { get; set; }
    /// <summary>Effectifs au début du chantier ; absents : ceux du prototype.</summary>
    [JsonPropertyName("effectifs"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CrewDef? Crew { get; set; }
    /// <summary>Distance du monument au Nil, en tuiles.</summary>
    [JsonPropertyName("distance_nil")] public int RiverGap { get; set; } = 14;
    /// <summary>Bassin de port creusé entre le quai et le fleuve, avec la chaussée qui y descend ; absent : le quai borde le Nil.</summary>
    [JsonPropertyName("bassin"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BasinDef? Basin { get; set; }
    /// <summary>« sud » quand les bateaux de pierre descendent le Nil jusqu'au chantier, comme de Tourah à Gizeh ; absent : ils viennent du nord, comme de Tourah à Saqqarah et Dahchour.</summary>
    [JsonPropertyName("bateaux_du"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? BoatsFrom { get; set; }
    /// <summary>Constructions voisines ; absentes : les annexes de Djéser.</summary>
    [JsonPropertyName("annexes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<AnnexDef>? Annexes { get; set; }
    /// <summary>Couloirs et chambres bâtis dans la maçonnerie, vus de profil quand la pyramide est ouverte.</summary>
    [JsonPropertyName("profil"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ProfileDef? Profile { get; set; }

    /// <summary>
    /// Côté d'un bloc du jeu, en mètres. C'est lui qui met les personnages à l'échelle : un ouvrier mesure 1,70 m partout.
    /// Un monument décrit de profil le donne déjà dans « profil » ; absent des deux, les personnages gardent leur grande taille.
    /// </summary>
    [JsonPropertyName("bloc_m"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? BlockMetersOwn { get; set; }
    [JsonIgnore] public float? BlockMeters => Profile?.BlockMeters ?? BlockMetersOwn;

    /// <summary>Gradins, du bas vers le haut. Une pyramide lisse peut les omettre : ils se déduisent de sa base.</summary>
    [JsonPropertyName("gradins")] public List<StepDef> Steps { get; set; } = new();

    /// <summary>
    /// Projets antérieurs, dans l'ordre : le monument est d'abord achevé sous ces formes, puis enveloppé par la suivante.
    /// « base » et « gradins » décrivent la forme finale. Absent : le monument est bâti d'un seul jet.
    /// </summary>
    [JsonPropertyName("projets"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<ProjectDef>? Projects { get; set; }
    /// <summary>Nom et présentation de la forme finale, quand il y a des projets antérieurs.</summary>
    [JsonPropertyName("projet_final"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ProjectNameDef? FinalProject { get; set; }

    /// <summary>Catalogue des matériaux utilisés par ce monument.</summary>
    [JsonPropertyName("materiaux")] public Dictionary<string, MaterialDef> Materials { get; set; } = new();

    /// <summary>Matériau du cœur et du parement (anneau extérieur de chaque assise).</summary>
    [JsonPropertyName("pierres")] public StonesDef Stones { get; set; } = new();

    [JsonPropertyName("rampe")] public RampDef Ramp { get; set; } = new();
    [JsonPropertyName("techniques")] public TechniquesDef Techniques { get; set; } = new();
    /// <summary>Dégagement et nivellement du terrain ; null = le monument se pose directement sur le sol.</summary>
    [JsonPropertyName("terrain"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GroundworkDef? Groundwork { get; set; }
    /// <summary>Appartements souterrains ; null = une simple galerie d'essai près du tas de gravats.</summary>
    [JsonPropertyName("souterrain")] public SubstructureDef? Substructure { get; set; }
    /// <summary>Place du chantier dans le règne ; sans elle, ni calendrier ni ravitaillement.</summary>
    [JsonPropertyName("regne"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ReignDef? Reign { get; set; }
    [JsonPropertyName("phases")] public List<PhaseDef> Phases { get; set; } = new();

    public sealed class BaseDef
    {
        [JsonPropertyName("largeur")] public int Width { get; set; }
        [JsonPropertyName("profondeur")] public int Depth { get; set; }
    }

    public sealed class StepDef
    {
        /// <summary>Nombre d'assises du gradin.</summary>
        [JsonPropertyName("assises")] public int Courses { get; set; } = 1;
        /// <summary>Recul, en blocs et de chaque côté, par rapport au gradin précédent (0 pour le premier).</summary>
        [JsonPropertyName("retrait")] public int Setback { get; set; }
    }

    /// <summary>Tour de repos des cinq équipes. Une absence, et le chantier se joue sans fatigue.</summary>
    [JsonPropertyName("equipes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PhylesDef? Phyles { get; set; }
    [JsonPropertyName("malfacons"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FlawsDef? Flaws { get; set; }
    [JsonPropertyName("crue"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FloodDef? Flood { get; set; }
    /// <summary>Visée des quatre arêtes, qui doivent se rejoindre au sommet ; absente : elles tombent toujours juste.</summary>
    [JsonPropertyName("aretes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public EdgesDef? Edges { get; set; }
    /// <summary>Hauteur du granit au pied du parement, et état de ses faces ; absent : « pierres.soubassement » s'applique tel quel.</summary>
    [JsonPropertyName("granit"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GraniteDef? Granite { get; set; }
    /// <summary>Ce que le roi demande en cours de route ; absent : rien.</summary>
    [JsonPropertyName("demandes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<RoyalDemandDef>? Demands { get; set; }

    public sealed class PhylesDef
    {
        /// <summary>Équipes au repos à chaque décade, au départ : 0, 1 ou 2.</summary>
        [JsonPropertyName("au_repos")] public int Resting { get; set; } = 1;
        /// <summary>Fatigue gagnée par décade de travail, et perdue par décade de repos.</summary>
        [JsonPropertyName("fatigue_par_decade")] public float Tiring { get; set; } = 0.07f;
        [JsonPropertyName("repos_par_decade")] public float Recovery { get; set; } = 0.3f;
        /// <summary>Fatigue la plus haute : au-delà, les hommes s'arrêtent d'eux-mêmes.</summary>
        [JsonPropertyName("fatigue_max")] public float Worst { get; set; } = 0.5f;
        /// <summary>Fatigue que des hommes habitués portent sans ralentir : de quoi tenir quelques décades d'affilée.</summary>
        [JsonPropertyName("fatigue_sans_effet")] public float Margin { get; set; } = 0.2f;
        /// <summary>Allure perdue par point de fatigue au-delà de cette marge.</summary>
        [JsonPropertyName("allure_perdue")] public float Slowing { get; set; } = 1f;
        /// <summary>Danger de rupture de corde en plus à fatigue entière ; 0 : la fatigue n'y change rien.</summary>
        [JsonPropertyName("corde_et_fatigue")] public float RopeRisk { get; set; } = 4f;
        /// <summary>Accidents : fatigue à partir de laquelle ils arrivent, et chance par décade et par équipe pour chaque point de plus.</summary>
        [JsonPropertyName("accident_des")] public float AccidentFrom { get; set; } = 0.3f;
        [JsonPropertyName("accident")] public float Accident { get; set; } = 0.05f;
    }

    /// <summary>Malfaçons d'une assise (voir docs/conception/decisions-du-batisseur.md). Réglages de jeu.</summary>
    public sealed class FlawsDef
    {
        /// <summary>Chance qu'une assise achevée ait un défaut, et chance en plus à fatigue entière.</summary>
        [JsonPropertyName("chance")] public float Chance { get; set; } = 0.1f;
        [JsonPropertyName("chance_fatigue")] public float TiredChance { get; set; } = 0.6f;
        /// <summary>Assises encore à poser au-dessus, dans le même projet, pour que le scribe s'en inquiète.</summary>
        [JsonPropertyName("assises_dessus_min")] public int MinAbove { get; set; } = 3;
        /// <summary>Assises que porte le défaut avant de s'ouvrir, selon sa gravité (léger, net, grave).</summary>
        [JsonPropertyName("porte_sans_rien")] public float[] BearsSilent { get; set; } = { 12f, 7f, 4f };
        [JsonPropertyName("porte_cale")] public float[] BearsWedged { get; set; } = { 40f, 14f, 8f };
        /// <summary>Part de l'assise à reprendre, et minutes de chantier par bloc : démonter, caler, puis redresser le sommet.</summary>
        [JsonPropertyName("refaire")] public float[] Rebuild { get; set; } = { 0.15f, 180f };
        [JsonPropertyName("caler")] public float[] Wedge { get; set; } = { 0.08f, 30f };
        [JsonPropertyName("redresser")] public float[] Straighten { get; set; } = { 0.4f, 240f };
        /// <summary>Minutes de chantier laissées au joueur avant que le contremaître ne tranche.</summary>
        [JsonPropertyName("delai_min")] public float DelayMinutes { get; set; } = 60f;
    }

    /// <summary>Livraisons de pierre par la crue (voir docs/conception/decisions-du-batisseur.md). Réglages de jeu.</summary>
    public sealed class FloodDef
    {
        /// <summary>Bateaux envoyés au départ, et le plus que le quai puisse recevoir.</summary>
        [JsonPropertyName("bateaux")] public int Boats { get; set; } = 4;
        [JsonPropertyName("bateaux_max")] public int MostBoats { get; set; } = 8;
        /// <summary>Haleurs pris par bateau pendant toute la crue, et blocs qu'il rapporte par une crue ordinaire.</summary>
        [JsonPropertyName("equipage")] public int Crew { get; set; } = 40;
        [JsonPropertyName("pierres_par_bateau")] public int StonesPerBoat { get; set; } = 24;
        /// <summary>Blocs qu'un bateau léger apporte chaque mois quand le Nil est bas.</summary>
        [JsonPropertyName("basses_eaux_par_mois")] public int LowWaterStones { get; set; } = 3;
    }

    /// <summary>Port de Dahchour : un bassin en U aux murs de brique crue, ouvert vers le fleuve, au bout d'une chaussée à ciel ouvert. Longueurs en cases.</summary>
    public sealed class BasinDef
    {
        /// <summary>Eau entre le quai et le fleuve, d'ouest en est.</summary>
        [JsonPropertyName("longueur")] public int Length { get; set; }
        /// <summary>Chaussée entre l'enclos du temple bas et le mur ouest du bassin.</summary>
        [JsonPropertyName("chaussee")] public int Causeway { get; set; }
        /// <summary>De combien le port est plus au nord que l'axe de la pyramide ; 0 : en face d'elle, sans chaussée haute.</summary>
        [JsonPropertyName("nord")] public int North { get; set; }
        /// <summary>Côté du mur d'enceinte de la pyramide, en cases : la chaussée haute y aboutit, dans l'alignement de la face est.</summary>
        [JsonPropertyName("enceinte")] public float Precinct { get; set; }
    }

    public sealed class CrewDef
    {
        [JsonPropertyName("ouvriers")] public int Workers { get; set; } = 220;
        [JsonPropertyName("traineaux")] public int Sledges { get; set; } = 44;
        // Répartition de départ ; le reste attend en réserve.
        [JsonPropertyName("terrassiers")] public int Diggers { get; set; } = 13;
        [JsonPropertyName("carriers")] public int Quarrymen { get; set; } = 26;
        [JsonPropertyName("haleurs")] public int Haulers { get; set; } = 88;
        [JsonPropertyName("macons")] public int Masons { get; set; } = 26;
        [JsonPropertyName("remblayeurs")] public int RampBuilders { get; set; } = 33;
    }

    public sealed class AnnexDef
    {
        /// <summary>« pyramide » (petite pyramide lisse), ou le nom d'une annexe dessinée.</summary>
        [JsonPropertyName("genre")] public string Kind { get; set; } = "";
        /// <summary>Position, en tuiles, par rapport au coin nord-ouest du monument.</summary>
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        [JsonPropertyName("largeur")] public int Width { get; set; } = 1;
        [JsonPropertyName("profondeur")] public int Depth { get; set; } = 1;
    }

    public class ProjectNameDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>Annonce faite au joueur quand ce projet commence.</summary>
        [JsonPropertyName("annonce")] public string Announcement { get; set; } = "";
    }

    public sealed class ProjectDef : ProjectNameDef
    {
        /// <summary>Position, en blocs, par rapport au coin nord-ouest de l'emprise finale.</summary>
        [JsonPropertyName("decalage_x")] public int OffsetX { get; set; }
        [JsonPropertyName("decalage_y")] public int OffsetY { get; set; }
        [JsonPropertyName("base")] public BaseDef Base { get; set; } = new();
        [JsonPropertyName("gradins")] public List<StepDef> Steps { get; set; } = new();
    }

    public sealed class MaterialDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>« carriere » : extrait sur place par les carriers ; « bateau » : livré par le Nil.</summary>
        [JsonPropertyName("origine")] public string Origin { get; set; } = "carriere";
        [JsonPropertyName("dimensions")] public string Dimensions { get; set; } = "";
        [JsonPropertyName("poids_min")] public float WeightMin { get; set; } = 1f;
        [JsonPropertyName("poids_max")] public float WeightMax { get; set; } = 1.5f;
        /// <summary>Le parement de ce matériau doit être dressé (finition) après la pose.</summary>
        [JsonPropertyName("finition")] public bool NeedsFinish { get; set; }
        /// <summary>Teinte de la pierre une fois en place (#rrggbb), pour un calcaire qui n'a pas la couleur courante.</summary>
        [JsonPropertyName("teinte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Tint { get; set; }
        /// <summary>Haleurs venus en renfort : multiplie ce qu'une équipe peut tirer (poutres de granit).</summary>
        [JsonPropertyName("renfort")] public float Helpers { get; set; } = 1f;
        /// <summary>Couleur de teinte provisoire (#rrggbb), en attendant les sprites de la bible graphique.</summary>
        [JsonPropertyName("couleur")] public string Color { get; set; } = "#e8dcc0";
    }

    public sealed class StonesDef
    {
        [JsonPropertyName("coeur")] public string Core { get; set; } = "";
        [JsonPropertyName("parement")] public string Casing { get; set; } = "";
        /// <summary>Autre pierre pour le parement des premières assises.</summary>
        [JsonPropertyName("soubassement"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public LowCasingDef? LowCasing { get; set; }
        /// <summary>Volumes bâtis dans une autre pierre (chambre de granit).</summary>
        [JsonPropertyName("particulieres"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SpecialStoneDef>? Special { get; set; }
    }

    public sealed class LowCasingDef
    {
        [JsonPropertyName("materiau")] public string Material { get; set; } = "";
        [JsonPropertyName("assises")] public int Courses { get; set; } = 1;
    }

    public sealed class SpecialStoneDef
    {
        [JsonPropertyName("materiau")] public string Material { get; set; } = "";
        /// <summary>Premier bloc, compté depuis le centre du monument.</summary>
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        [JsonPropertyName("largeur")] public int Width { get; set; } = 1;
        [JsonPropertyName("profondeur")] public int Depth { get; set; } = 1;
        /// <summary>Première et dernière assise, comptées à partir de 0.</summary>
        [JsonPropertyName("de_assise")] public int FromCourse { get; set; }
        [JsonPropertyName("a_assise")] public int ToCourse { get; set; }
    }

    public sealed class RampDef
    {
        /// <summary>Seul « ouest » est géré pour l'instant (face tournée vers la carrière).</summary>
        [JsonPropertyName("cote")] public string Side { get; set; } = "ouest";
        /// <summary>Largeur de la rampe en blocs (paire).</summary>
        [JsonPropertyName("largeur")] public int Width { get; set; } = 4;
        /// <summary>Longueur horizontale, en blocs, pour monter d'une assise (3 = pente douce).</summary>
        [JsonPropertyName("pente")] public int Run { get; set; } = 3;
        /// <summary>Hauteur, en assises, où la rampe frontale s'arrête : au-dessus, les pierres montent au levier. 0 : elle va jusqu'au sommet.</summary>
        [JsonPropertyName("jusqu_a_assise"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int UntilCourse { get; set; }
        /// <summary>Hauteur où finit la rampe frontale, quelle que soit la suite.</summary>
        [JsonIgnore] public int FrontalLimit => Wrap?.StartCourse ?? (UntilCourse > 0 ? UntilCourse : int.MaxValue);
        /// <summary>Paniers de gravats pour élever une colonne de rampe d'une assise.</summary>
        [JsonPropertyName("paniers_par_assise")] public int LoadsPerCourse { get; set; } = 2;
        /// <summary>Paniers d'éclats que laisse au tas la taille d'un bloc de carrière.</summary>
        [JsonPropertyName("gravats_par_bloc")] public int RubblePerBlock { get; set; } = 1;
        /// <summary>Projets de rampe que le joueur peut choisir ; absent : la rampe est imposée.</summary>
        [JsonPropertyName("choix"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RampChoicesDef? Choices { get; set; }
        /// <summary>Pente la plus douce possible : elle fixe la place à réserver devant le monument.</summary>
        [JsonIgnore] public int LongestRun => Math.Max(Run, Choices?.Runs.DefaultIfEmpty(0).Max() ?? 0);
        [JsonIgnore] public int WidestWidth => Math.Max(Width, Choices?.Widths.DefaultIfEmpty(0).Max() ?? 0);
        /// <summary>Rampe qui s'enroule autour du monument à partir du sommet de la rampe frontale ; absente : la rampe frontale monte jusqu'en haut.</summary>
        [JsonPropertyName("enveloppante"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public WrapDef? Wrap { get; set; }
    }

    /// <summary>Pentes et largeurs offertes au joueur, et danger de chaque choix.</summary>
    public sealed class RampChoicesDef
    {
        /// <summary>Longueurs horizontales pour monter d'une assise, de la plus raide à la plus douce.</summary>
        [JsonPropertyName("pentes")] public List<int> Runs { get; set; } = new();
        [JsonPropertyName("largeurs")] public List<int> Widths { get; set; } = new();
        /// <summary>Chance qu'une corde cède pendant une montée, quand la pente laisse filer le traîneau.</summary>
        [JsonPropertyName("rupture_de_corde")] public float RopeBreak { get; set; } = 0.003f;
        /// <summary>Part de ce danger qui reste avec des poteaux de retenue.</summary>
        [JsonPropertyName("rupture_avec_poteaux")] public float PostsFactor { get; set; } = 0.15f;
        /// <summary>Hauteur, en largeurs de rampe, au-delà de laquelle le remblai peut s'affaisser.</summary>
        [JsonPropertyName("elancement_sur")] public float SafeSlenderness { get; set; } = 3.1f;
        /// <summary>Chance d'affaissement par assise gagnée, pour chaque largeur de trop.</summary>
        [JsonPropertyName("affaissement")] public float Slump { get; set; } = 0.3f;
    }

    public sealed class WrapDef
    {
        /// <summary>Hauteur, en assises, où la rampe frontale s'arrête et où l'autre commence.</summary>
        [JsonPropertyName("depart_assise")] public int StartCourse { get; set; }
        /// <summary>Hauteur visée ; les assises au-dessus se montent au levier.</summary>
        [JsonPropertyName("jusqu_a_assise")] public int UntilCourse { get; set; }
        [JsonPropertyName("largeur")] public int Width { get; set; } = 3;
        /// <summary>Longueur, en blocs, pour monter d'une assise.</summary>
        [JsonPropertyName("pente")] public int Run { get; set; } = 3;
    }

    /// <summary>Années de règne que dure le chantier. Le calendrier avance pour qu'elles tiennent dans la partie.</summary>
    public sealed class ReignDef
    {
        [JsonPropertyName("premiere_annee")] public int FirstYear { get; set; } = 1;
        [JsonPropertyName("annees")] public float Years { get; set; } = 18;
        /// <summary>Durée mesurée du chantier, en secondes de simulation (à ×1 sans échelle réelle).</summary>
        [JsonPropertyName("duree_simulee_s")] public float SiteSeconds { get; set; } = 9000;
        /// <summary>Roi dont on compte les années, quand le monument en a servi plusieurs.</summary>
        [JsonPropertyName("souverain")] public string Ruler { get; set; } = "";
        /// <summary>Année où les livraisons de grain s'effondrent ; 0 = jamais.</summary>
        [JsonPropertyName("disette")] public int ShortageYear { get; set; }
        /// <summary>Ce que le roi attend et jusqu'où va son règne ; null pour un chantier sans échéance.</summary>
        [JsonPropertyName("jugement"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JudgementDef? Judgement { get; set; }

        /// <summary>Qui règne cette année-là, compté en années du premier roi : son nom s'il s'agit d'un successeur, et l'année de son propre règne.</summary>
        public (string Successor, int Year) RulerIn(int year)
        {
            if (Judgement is not { } j || year <= j.LastYear) return ("", year);
            int left = year - j.LastYear;
            foreach (var s in j.Successors)
            {
                if (left <= s.Years || s == j.Successors[^1]) return (s.Name, left + s.CountFrom - 1);
                left -= s.Years;
            }
            return ("", year);
        }

        internal IEnumerable<string> Errors()
        {
            if (FirstYear < 1 || Years <= 0 || SiteSeconds <= 0 || ShortageYear < 0) yield return "« regne » : première année à partir de 1, durées positives.";
            if (Judgement is not { } j) yield break;
            if (j.Expected <= FirstYear || j.LastYear < j.Expected) yield return "« regne.jugement » : l'échéance vient après la première année, et avant la fin du règne.";
            if (j.Successors.Count == 0 || j.Successors.Any(s => s.Name.Length == 0 || s.Years < 1 || s.CountFrom < 1)) yield return "« regne.jugement » : au moins un successeur, avec un nom et des années de règne.";
            if (j.Known.Any(k => !Knowledge.KnowledgeBase.Certainties.Contains(k.Certainty) || k.Text.Length == 0)) yield return "« regne.jugement.sait » : certitude inconnue ou texte vide.";
        }
    }

    /// <summary>
    /// Jugement du roi. Deux dates, en années de son règne : celle pour laquelle il attend le monument, et la dernière où il vit.
    /// Au-delà, son successeur reprend le chantier et compte ses propres années ; le joueur ne perd jamais son site.
    /// </summary>
    public sealed class JudgementDef
    {
        [JsonPropertyName("attendu")] public int Expected { get; set; }
        [JsonPropertyName("dernier_an")] public int LastYear { get; set; }
        [JsonPropertyName("successeurs")] public List<SuccessorDef> Successors { get; set; } = new();
        /// <summary>D'où viennent ces dates, et ce que l'on suppose.</summary>
        [JsonPropertyName("sait")] public List<Knowledge.MonumentSheet.KnowledgePoint> Known { get; set; } = new();
    }

    public sealed class SuccessorDef
    {
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        /// <summary>Années de règne ; le dernier de la liste règne aussi longtemps qu'il le faut.</summary>
        [JsonPropertyName("ans")] public int Years { get; set; } = 1;
        /// <summary>Première année comptée : 23 pour Thoutmosis III, qui comptait déjà les siennes du temps d'Hatchepsout.</summary>
        [JsonPropertyName("des")] public int CountFrom { get; set; } = 1;
    }

    public sealed class TechniquesDef
    {
        /// <summary>
        /// Équipes calculées d'après le poids de la pierre, la pente et l'état du sol (voir Construction.Hauling), au lieu
        /// d'un effectif et d'une charge fixes.
        /// </summary>
        [JsonPropertyName("equipes_selon_poids")] public bool TeamsByWeight { get; set; }
        /// <summary>Haleurs par traîneau.</summary>
        [JsonPropertyName("equipage_traineau")] public int SledgeCrew { get; set; } = 3;
        /// <summary>Tonnes tirées à pleine vitesse par haleur ; au-delà, le traîneau ralentit.</summary>
        [JsonPropertyName("tonnes_par_haleur")] public float TonsPerHauler { get; set; } = 0.8f;
        /// <summary>Facteur de vitesse d'un traîneau qui monte la rampe.</summary>
        [JsonPropertyName("vitesse_en_montee")] public float UphillFactor { get; set; } = 0.55f;
        /// <summary>Heures de chantier (à ×1) qu'un maçon passe à tailler en biais un bloc de parement ; 0 = quelques secondes de jeu.</summary>
        [JsonPropertyName("ravalement_h")] public float PolishHours { get; set; }
        [JsonPropertyName("bateau_periode_s")] public float BoatPeriod { get; set; } = 45f;
        [JsonPropertyName("bateau_capacite")] public int BoatCapacity { get; set; } = 4;
    }

    public sealed class PhaseDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("nom")] public string Name { get; set; } = "";
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        /// <summary>« assises » (jusqu'à l'assise indiquée), « terrain » (préparation d'un projet), « souterrain » (puits et caveau), « demontage_rampe », « temple » ou « acheve ».</summary>
        [JsonPropertyName("type")] public string Type { get; set; } = "assises";
        /// <summary>Pour le type « assises » : dernière assise (comptée à partir de 0) de la phase.</summary>
        [JsonPropertyName("jusqu_a_assise")] public int UntilCourse { get; set; }
        /// <summary>Phase d'assises qui s'arrête au changement de pente : le jeu en déplace la fin si le joueur le retarde.</summary>
        [JsonPropertyName("au_coude"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool AtBend { get; set; }
        /// <summary>Pour le type « terrain » : projet préparé, compté à partir de 0.</summary>
        [JsonPropertyName("projet"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Stage { get; set; }
        /// <summary>Connaissances à maîtriser pour bâtir cette phase (identifiants de data/connaissances.json).</summary>
        [JsonPropertyName("exige")] public List<string> Requires { get; set; } = new();
    }

    // ------------------------------------------------------------------ lecture

    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Lit et valide une définition. Lève <see cref="MonumentDefinitionException"/> si elle est incohérente.</summary>
    public static MonumentDefinition FromJson(string json)
    {
        MonumentDefinition? def;
        try { def = JsonSerializer.Deserialize<MonumentDefinition>(json, Options); }
        catch (JsonException e) { throw new MonumentDefinitionException(new[] { $"JSON illisible : {e.Message}" }); }
        if (def is null) throw new MonumentDefinitionException(new[] { "Fichier vide." });
        if (def.Smooth && def.Steps.Count == 0)
            for (int s = 0; s < def.Base.Width / 2; s++) def.Steps.Add(new StepDef { Courses = 2, Setback = s == 0 ? 0 : 1 });
        def.ArrangeFaces();
        var errors = def.Validate();
        if (errors.Count > 0) throw new MonumentDefinitionException(errors);
        return def;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Validation automatique (§18) : renvoie la liste des problèmes, vide si tout va bien.</summary>
    public List<string> Validate()
    {
        var e = new List<string>();
        if (Format != CurrentFormat) e.Add($"format {Format} non géré (attendu : {CurrentFormat}).");
        if (string.IsNullOrWhiteSpace(Id)) e.Add("« id » manquant.");
        if (string.IsNullOrWhiteSpace(Name)) e.Add("« nom » manquant.");
        if (Base.Width < 2 || Base.Depth < 2 || Base.Width % 2 != 0 || Base.Depth % 2 != 0)
            e.Add("« base » : largeur et profondeur doivent être paires et au moins 2 (4 blocs par tuile).");
        if (Base.Width > 160 || Base.Depth > 160) e.Add("« base » : 160 blocs maximum par côté pour la carte du prototype.");
        if (Steps.Count == 0) e.Add("« gradins » : au moins un gradin.");
        int off = 0;
        for (int s = 0; s < Steps.Count; s++)
        {
            var st = Steps[s];
            if (st.Courses < 1) e.Add($"gradin {s + 1} : au moins une assise.");
            if (st.Setback < 0) e.Add($"gradin {s + 1} : retrait négatif.");
            if (s == 0 && st.Setback != 0) e.Add("le premier gradin doit avoir un retrait de 0.");
            off += st.Setback;
            if (Base.Width - 2 * off < 2 || Base.Depth - 2 * off < 2) e.Add($"gradin {s + 1} : les retraits cumulés font disparaître l'emprise.");
        }
        // Recul de la dernière assise que la rampe frontale dessert.
        int rampOff = off;
        if (Ramp.UntilCourse > 0 && Outline(0, 0, Base, Steps) is { Count: > 0 } outline) rampOff = outline[Math.Min(Ramp.UntilCourse, outline.Count - 1)].X0;
        ValidateProjects(e);
        ValidateSmooth(e);
        foreach (var (key, m) in Materials)
        {
            if (m.Origin is not ("carriere" or "bateau")) e.Add($"matériau « {key} » : origine « {m.Origin} » inconnue (carriere ou bateau).");
            if (m.WeightMin <= 0 || m.WeightMax < m.WeightMin) e.Add($"matériau « {key} » : poids incohérents.");
            if (!TryParseColor(m.Color, out _, out _, out _)) e.Add($"matériau « {key} » : couleur « {m.Color} » invalide (#rrggbb).");
            if (m.Tint != null && !TryParseColor(m.Tint, out _, out _, out _)) e.Add($"matériau « {key} » : teinte « {m.Tint} » invalide (#rrggbb).");
        }
        if (!Materials.ContainsKey(Stones.Core)) e.Add($"« pierres.coeur » : matériau « {Stones.Core} » absent du catalogue.");
        if (!Materials.ContainsKey(Stones.Casing)) e.Add($"« pierres.parement » : matériau « {Stones.Casing} » absent du catalogue.");
        if (Ramp.Side != "ouest") e.Add("« rampe.cote » : seul « ouest » est géré pour l'instant.");
        if (Ramp.Width < 2 || Ramp.Width % 2 != 0) e.Add("« rampe.largeur » : nombre pair d'au moins 2 blocs.");
        if (Ramp.Run < 1) e.Add("« rampe.pente » : au moins 1.");
        if (Ramp.Choices is { } ch)
        {
            if (BlockMeters == null || Ramp.Wrap != null) e.Add("« rampe.choix » : demande « bloc_m » et une rampe frontale seule.");
            if (!ch.Runs.Contains(Ramp.Run) || ch.Runs.Any(r => r < 1)) e.Add("« rampe.choix.pentes » : au moins 1, « rampe.pente » comprise.");
            if (!ch.Widths.Contains(Ramp.Width) || ch.Widths.Any(l => l < 2 || l % 2 != 0 || l > Base.Depth - 2 * rampOff)) e.Add("« rampe.choix.largeurs » : nombres pairs qui tiennent sur le gradin sommital, « rampe.largeur » comprise.");
        }
        if (Phyles is { } ph && (ph.Resting is < 0 or > 2 || ph.Tiring < 0 || ph.Recovery <= 0 || ph.Worst is <= 0 or >= 1 || ph.Slowing is < 0 or > 1 || ph.RopeRisk < 0 || ph.Accident < 0))
            e.Add("« equipes » : 0 à 2 équipes au repos, fatigue maximale entre 0 et 1, réglages positifs.");
        if (Flood is { } fd && (fd.Boats < 1 || fd.MostBoats < fd.Boats || fd.Crew < 1 || fd.StonesPerBoat < 1 || fd.LowWaterStones < 1))
            e.Add("« crue » : au moins un bateau, un homme et une pierre ; « bateaux_max » au moins égal à « bateaux ».");
        if (Flaws is { } fl && (fl.Chance is < 0 or > 1 || fl.TiredChance < 0 || fl.MinAbove < 1 || fl.BearsSilent.Length != 3 || fl.BearsWedged.Length != 3 || fl.DelayMinutes <= 0
            || new[] { fl.Rebuild, fl.Wedge, fl.Straighten }.Any(a => a.Length != 2 || a[0] is <= 0 or > 1 || a[1] <= 0)))
            e.Add("« malfacons » : trois gravités, et pour chaque travail une part de l'assise puis des minutes par bloc.");
        if (Ramp.LoadsPerCourse is < 1 or > 200) e.Add("« rampe.paniers_par_assise » : entre 1 et 200.");
        if (Ramp.RubblePerBlock < 1) e.Add("« rampe.gravats_par_bloc » : au moins 1.");
        if (Stones.LowCasing is { } low && (!Materials.ContainsKey(low.Material) || low.Courses < 1)) e.Add("« pierres.soubassement » : un matériau du catalogue, et au moins une assise.");
        foreach (var s in Stones.Special ?? new())
            if (!Materials.ContainsKey(s.Material)) e.Add($"« pierres.particulieres » : matériau « {s.Material} » absent du catalogue.");
        if (Ramp.Wrap == null && Ramp.Width > Base.Depth - 2 * rampOff) e.Add("« rampe.largeur » : la rampe doit tenir dans la largeur du gradin sommital.");
        if (Techniques.SledgeCrew < 1 || Techniques.SledgeCrew > 60) e.Add("« techniques.equipage_traineau » : entre 1 et 60.");
        if (Reign is { } r) e.AddRange(r.Errors());
        if (Techniques.TonsPerHauler <= 0) e.Add("« techniques.tonnes_par_haleur » : doit être positif.");
        if (Techniques.PolishHours < 0) e.Add("« techniques.ravalement_h » : ne peut pas être négatif.");
        if (Techniques.UphillFactor <= 0 || Techniques.UphillFactor > 1) e.Add("« techniques.vitesse_en_montee » : entre 0 et 1.");
        if (Techniques.BoatCapacity < 1) e.Add("« techniques.bateau_capacite » : au moins 1.");
        Substructure?.Validate(e);
        Groundwork?.Validate(e, this);
        Profile?.Validate(e, Steps.Sum(s => s.Courses));
        Edges?.Validate(e, this);
        Granite?.Validate(e, this);
        if (Demands != null) RoyalDemandDef.Validate(Demands, this, e);
        if (Phases.Count == 0) e.Add("« phases » : au moins une phase.");
        int courses = CourseCount;
        int last = -1;
        foreach (var p in Phases)
        {
            if (p.Type is not ("assises" or "terrain" or "souterrain" or "demontage_rampe" or "temple" or "acheve")) e.Add($"phase « {p.Id} » : type « {p.Type} » inconnu.");
            if (p.Type == "assises")
            {
                if (p.UntilCourse <= last) e.Add($"phase « {p.Id} » : les assises doivent être croissantes d'une phase à l'autre.");
                if (p.UntilCourse >= courses) e.Add($"phase « {p.Id} » : assise {p.UntilCourse} au-delà du sommet ({courses - 1}).");
                last = p.UntilCourse;
            }
        }
        if (courses > 0 && last != courses - 1) e.Add($"« phases » : la dernière phase d'assises doit finir à l'assise {courses - 1}.");
        return e;
    }

    /// <summary>Nombre d'assises à poser, tous projets confondus.</summary>
    /// <summary>Gradins et phases d'une pyramide à pentes exactes, d'après la hauteur du coude. À refaire dès qu'elle change.</summary>
    internal void ArrangeFaces()
    {
        if (Faces is not { } f || Base.Width < 2 || f.Steep < 1) return;
        Steps.Clear();
        for (int k = 0, last = 0; 2 * f.Inset(k) < Base.Width; k++)
        {
            int inset = f.Inset(k);
            if (k == 0 || inset > last) Steps.Add(new StepDef { Courses = 0, Setback = inset - last });
            Steps[^1].Courses++;
            last = inset;
        }
        int before = CourseCount - Steps.Sum(s => s.Courses);
        if (Phases.Find(p => p.AtBend) is { } steep) steep.UntilCourse = f.Bend > 0 ? before + f.Bend - 1 : CourseCount - 4;
        if (Phases.FindLast(p => p.Type == "assises") is { } top) top.UntilCourse = CourseCount - 1;
    }

    /// <summary>La même définition, que l'on peut modifier sans toucher à l'original.</summary>
    internal MonumentDefinition Copy() => FromJson(ToJson());

    [JsonIgnore]
    public int CourseCount => Steps.Sum(s => Math.Max(0, s.Courses)) + (Projects?.Sum(p => p.Steps.Sum(s => Math.Max(0, s.Courses))) ?? 0);

    /// <summary>Emprise de chaque assise d'une forme : [x0, x1) × [y0, y1) en blocs, relative au coin de l'emprise finale.</summary>
    internal static List<(int Step, int X0, int Y0, int X1, int Y1)> Outline(int ox, int oy, BaseDef b, List<StepDef> steps)
    {
        var list = new List<(int, int, int, int, int)>();
        int off = 0;
        for (int s = 0; s < steps.Count; s++)
        {
            off += steps[s].Setback;
            for (int c = 0; c < steps[s].Courses; c++) list.Add((s, ox + off, oy + off, ox + b.Width - off, oy + b.Depth - off));
        }
        return list;
    }

    /// <summary>Chaque projet doit tenir dans le suivant, en laissant à l'ouest de quoi circuler, et dans l'axe de la rampe.</summary>
    private void ValidateProjects(List<string> e)
    {
        if (Projects is null) return;
        int band0 = Base.Depth / 2 - Ramp.Width / 2, band1 = band0 + Ramp.Width;
        for (int p = 0; p < Projects.Count; p++)
        {
            var project = Projects[p];
            string who = $"projet {p + 1}";
            if (string.IsNullOrWhiteSpace(project.Name)) e.Add($"{who} : « nom » manquant.");
            if (project.Steps.Count == 0) { e.Add($"{who} : au moins un gradin."); continue; }
            if (project.Steps.Any(s => s.Courses < 1 || s.Setback < 0)) { e.Add($"{who} : gradins incohérents."); continue; }
            var mine = Outline(project.OffsetX, project.OffsetY, project.Base, project.Steps);
            var next = p + 1 < Projects.Count
                ? Outline(Projects[p + 1].OffsetX, Projects[p + 1].OffsetY, Projects[p + 1].Base, Projects[p + 1].Steps)
                : Outline(0, 0, Base, Steps);
            if (mine.Count > next.Count) { e.Add($"{who} : plus haut que le projet qui l'enveloppe."); continue; }
            for (int k = 0; k < mine.Count; k++)
            {
                var (a, b) = (mine[k], next[k]);
                if (a.X1 <= a.X0 || a.Y0 > band0 || a.Y1 < band1) e.Add($"{who}, assise {k + 1} : la rampe ne tient pas dans sa largeur.");
                if (a.X0 <= b.X0 || a.Y0 < b.Y0 || a.X1 > b.X1 || a.Y1 > b.Y1) e.Add($"{who}, assise {k + 1} : déborde du projet suivant (il faut au moins un bloc de marge à l'ouest).");
            }
        }
    }

    /// <summary>Pyramide lisse, rocher et rampe enveloppante : la géométrie doit laisser la rampe reposer sur le monument.</summary>
    private void ValidateSmooth(List<string> e)
    {
        if (Shape is not (null or "gradins" or "lisse")) e.Add($"« forme » : « {Shape} » inconnue (gradins ou lisse).");
        if (Faces is { } f)
        {
            if (!Smooth || Base.Width != Base.Depth) e.Add("« faces » : demande une forme lisse et une base carrée.");
            if (f.Steep < 1 || f.Steep > f.Grain || f.CanBend && (f.Soft <= f.Steep || f.Soft > f.Grain)) e.Add("« faces » : la seconde pente est plus douce que la première, et recule d'un bloc par assise au plus.");
            if (f.CanBend && (f.Checks[0] < 2 || f.Checks.Zip(f.Checks.Skip(1)).Any(p => p.First >= p.Second) || f.Checks.Any(c => c * f.Steep % 3 != 0 || c >= Steps.Sum(s => s.Courses)))) e.Add("« faces.controles » : assises croissantes, sous le sommet.");
            if (f.FineUnit is < 0 or > 1000 || f.Start < 0 || f.Start >= f.Grain || f.CanBend && (f.FineUnit > 0 || f.Start > 0)) e.Add("« faces.unite » et « faces.recul_base » : moins d'un bloc de recul au sol, et une seule pente.");
            if (f.Bend != 0 && !f.Checks.Contains(f.Bend)) e.Add("« faces.coude_assise » : l'une des assises de « controles », ou 0.");
            if (Ramp.UntilCourse <= 0 || Ramp.Wrap != null) e.Add("« faces » : demande une rampe frontale qui s'arrête avant le sommet (« rampe.jusqu_a_assise »).");
            if (f.Risk is < 0 or > 1 || f.ShoredFactor is < 0 or > 1 || new[] { f.Tilt, f.Shoring }.Any(a => a.Length != 2 || a[0] is <= 0 or > 1 || a[1] <= 0)) e.Add("« faces » : risques entre 0 et 1, et pour chaque travail une part de l'assise puis des minutes par bloc.");
        }
        else if (Smooth && (Base.Width != Base.Depth || Steps.Count != Base.Width / 2 || Steps.Where((s, k) => s.Courses != 2 || s.Setback != (k == 0 ? 0 : 1)).Any()))
            e.Add("« forme » lisse : base carrée, et un recul d'un bloc toutes les deux assises jusqu'à la pointe.");
        if (BoatsFrom is not (null or "nord" or "sud")) e.Add("« bateaux_du » : « nord » ou « sud » attendu.");
        if (Basin is { } port && (BlockMeters == null || port.Length is < 4 or > 20 || port.Causeway is < 4 or > 30 || RiverGap < port.Length + port.Causeway + 24 || port.North != 0 && (port.North < 30 || port.Precinct <= 0))) e.Add("« bassin » : à l'échelle réelle seulement, de 4 à 20 cases d'eau, de 4 à 30 cases de chaussée, la place de passer entre le monument et l'enclos ; un port décalé l'est d'au moins 30 cases vers le nord, et « enceinte » donne le côté du mur de la pyramide.");
        if (Smooth && Projects != null && Faces == null) e.Add("« forme » lisse : les projets successifs ne sont pas gérés.");
        for (int k = 0; k < Bedrock?.Count; k++)
        {
            var (b, under) = (Bedrock[k], k == 0 ? Base : Bedrock[k - 1]);
            if (Projects != null) e.Add("« rocher » : incompatible avec des projets successifs.");
            if (b.Width < 2 || b.Depth < 2 || b.Width % 2 != 0 || b.Depth % 2 != 0 || b.Width > under.Width - 2 || b.Depth > under.Depth - 2)
                e.Add($"« rocher », assise {k + 1} : dimensions paires, plus petites que ce qui l'entoure.");
        }
        if (Ramp.Wrap is not { } w) return;
        if (!Smooth) e.Add("« rampe.enveloppante » : réservée aux pyramides lisses.");
        else if (w.Width < 2 || w.Run < w.Width || Ramp.Run < w.Width) e.Add("« rampe.enveloppante » : largeur d'au moins 2 blocs, sans dépasser la pente.");
        else if (w.StartCourse / 2 < w.Width || w.UntilCourse <= w.StartCourse || w.UntilCourse >= Base.Width) e.Add("« rampe.enveloppante » : elle doit commencer assez haut pour reposer sur la pyramide, et finir avant le sommet.");
        else if (Ramp.Width > Base.Depth - 2 * (w.StartCourse / 2) - 2 * w.Run) e.Add("« rampe.largeur » : la rampe frontale est trop large là où l'autre commence.");
    }

    public static bool TryParseColor(string s, out float r, out float g, out float b)
    {
        r = g = b = 0;
        if (s.Length != 7 || s[0] != '#') return false;
        if (!int.TryParse(s.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
        r = ((v >> 16) & 0xFF) / 255f; g = ((v >> 8) & 0xFF) / 255f; b = (v & 0xFF) / 255f;
        return true;
    }
}
