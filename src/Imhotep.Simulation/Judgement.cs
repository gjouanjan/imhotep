using System.Text.Json.Serialization;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation;

/// <summary>Le roi a-t-il vu son monument à temps ? Sans échéance pour un chantier commencé avant cette règle.</summary>
public enum Promise : byte { None = 0, Kept = 1, Late = 2, Successor = 3 }

/// <summary>
/// Bilan d'un chantier achevé : l'année, la qualité, les blessés et les défauts cachés. Il n'y a ni note ni défaite ;
/// chaque ligne dit une chose, et le roi ne sait pas tout. La campagne garde ce bilan (voir <see cref="Campaign.CampaignProgress"/>).
/// </summary>
public sealed record Judgement
{
    /// <summary>Année d'achèvement, comptée dans le règne du premier roi.</summary>
    [JsonPropertyName("an")] public int Year { get; init; }
    [JsonPropertyName("attendu")] public int Expected { get; init; }
    [JsonPropertyName("promesse")] public Promise Promise { get; init; }
    /// <summary>Roi qui reçoit le monument à la place du premier, ou vide, et l'année de son propre règne.</summary>
    [JsonPropertyName("successeur")] public string Successor { get; init; } = "";
    [JsonPropertyName("an_du_successeur")] public int SuccessorYear { get; init; }
    /// <summary>Qualité moyenne des pierres, en pour cent ; -1 pour une tombe, où rien ne la mesure.</summary>
    [JsonPropertyName("qualite")] public int Quality { get; init; } = -1;
    /// <summary>Pierres abîmées par une chute ou par une assise qui s'est ouverte.</summary>
    [JsonPropertyName("abimees")] public int Damaged { get; init; }
    [JsonPropertyName("blesses")] public int Hurt { get; init; }
    [JsonPropertyName("hommes")] public int Men { get; init; }
    /// <summary>Le scribe contrôlait-il les assises ? Sinon, les trois nombres suivants ne veulent rien dire.</summary>
    [JsonPropertyName("controle")] public bool Inspected { get; init; }
    [JsonPropertyName("tus")] public int Hidden { get; init; }
    [JsonPropertyName("cales")] public int Wedged { get; init; }
    [JsonPropertyName("ouverts")] public int Opened { get; init; }

    /// <summary>Plafonds tombés dans une tombe ; -1 si sa roche ne pouvait pas trahir.</summary>
    [JsonPropertyName("eboulements")] public int RockFalls { get; init; } = -1;
    /// <summary>Salles d'une tombe laissées au dessin rouge sur ordre du joueur.</summary>
    [JsonPropertyName("esquisses")] public int Sketched { get; init; }

    /// <summary>Ce qui se voit d'imparfait sur les murs d'une tombe, après un choix du joueur.</summary>
    [JsonPropertyName("murs")] public string WallFaults { get; init; } = "";

    /// <summary>Pyramide à deux pentes : sa hauteur en mètres, si la pente a changé en chemin, et combien de fois le sol a cédé. Hauteur 0 pour les autres.</summary>
    [JsonPropertyName("hauteur"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Height { get; init; }
    [JsonPropertyName("coudee"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Bent { get; init; }
    [JsonPropertyName("tassements"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Settlings { get; init; }

    /// <summary>Temple creusé vers le soleil : statues du sanctuaire qu'il éclaire (3 au mieux), les matins choisis, et si un colosse s'est brisé. Null pour les autres.</summary>
    [JsonPropertyName("statues"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? LitStatues { get; init; }
    [JsonPropertyName("matins"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Mornings { get; init; }
    [JsonPropertyName("colosse_brise"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool ColossusBroken { get; init; }

    /// <summary>Statue taillée dans la roche : ce que l'on voit d'elle, en quelques mots. Null pour les autres.</summary>
    [JsonPropertyName("sphinx"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Sphinx { get; init; }

    /// <summary>Salle à colonnes : comment sont sculptées ses deux moitiés, en quelques mots. Null pour les autres. Sa colonne relevée se lit dans <see cref="ColossusBroken"/>.</summary>
    [JsonPropertyName("salle"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Hall { get; init; }
    /// <summary>À Louxor : ce que raconte la façade. Null ailleurs.</summary>
    [JsonPropertyName("porte"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Gate { get; init; }

    /// <summary>Le colosse et le puits du Ramesséum, tels que le joueur les a voulus ; null pour les autres monuments. Puis s'il a fallu relever une voûte.</summary>
    [JsonPropertyName("domaine"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Domain { get; init; }
    [JsonPropertyName("voute_tombee"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool VaultFell { get; init; }

    /// <summary>De combien les arêtes se manquent au sommet, en centimètres ; null quand personne ne les visait.</summary>
    [JsonPropertyName("aretes_cm"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? EdgeMiss { get; init; }
    /// <summary>Écart au-delà duquel la pointe se voit tordue d'en bas.</summary>
    public const int VisibleMiss = 8;

    /// <summary>Mètres de granit au pied de la pyramide, et état de ses faces ; null pour les autres monuments.</summary>
    [JsonPropertyName("granit_m"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? GraniteMeters { get; init; }
    [JsonPropertyName("granit_face"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public GraniteFace GraniteFace { get; init; }
    /// <summary>Hauteur de granit à partir de laquelle le roi trouve son compte.</summary>
    public const int ProudGranite = 15;

    /// <summary>Réponses aux demandes du roi : une ligne par demande, « nom|résultat|1 si le roi s'en réjouit ». Puis ce qu'il en dit.</summary>
    [JsonPropertyName("demandes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? Demands { get; init; }
    [JsonPropertyName("parole"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? KingOnDemands { get; init; }

    /// <summary>En dessous de cette qualité, une pierre porte la marque d'un accident : la taille seule ne descend jamais si bas.</summary>
    private const byte DamagedBelow = 128;

    /// <summary>Le bilan du chantier, ou null tant qu'il n'est pas achevé.</summary>
    public static Judgement? Of(Simulation sim) => sim.IsComplete ? SoFar(sim) : null;
    public static Judgement? Of(TombSimulation sim) => sim.IsComplete ? SoFar(sim) : null;

    /// <summary>Le même bilan à cette heure du chantier, achevé ou non.</summary>
    public static Judgement? SoFar(Simulation sim)
    {
        if (sim.Supply is not { } supply) return null;
        var asked = Enumerable.Range(0, sim.Demands.Count).Where(d => sim.AnswerTo(d) >= 0).Select(d => (Def: sim.Demands[d], Order: sim.Demands[d].Orders[sim.AnswerTo(d)])).ToList();
        var states = Enumerable.Range(0, sim.Plan.Courses.Count).Select(sim.FlawOf).ToList();
        double quality = 0;
        int damaged = 0;
        for (int b = 0; b < sim.Blocks.Count; b++)
        {
            quality += sim.Blocks.Quality[b];
            if (sim.Blocks.Quality[b] < DamagedBelow) damaged++;
        }
        return Dated(supply, sim.Config.Monument.Reign) with
        {
            Quality = (int)Math.Round(quality / Math.Max(1, sim.Blocks.Count) / 2.55), Damaged = damaged,
            Hurt = sim.Register.Where(e => e.Kind is SiteEventKind.RopeBroken or SiteEventKind.RampSlumped or SiteEventKind.Exhausted or SiteEventKind.FlawOpened or SiteEventKind.Settled).Sum(e => e.B),
            Men = sim.Workers.Count, Inspected = sim.Config.Monument.Flaws != null,
            Hidden = states.Count(f => f == FlawState.Silent), Wedged = states.Count(f => f == FlawState.Wedged), Opened = states.Count(f => f == FlawState.Opened),
            Height = sim.Config.Monument is { Faces: { CanBend: true } faces, Profile: { } profile } def ? (int)Math.Round(faces.HeightFor(def.Base.Width, faces.Bend) * profile.CourseMeters) : 0,
            Bent = sim.Config.Monument.Faces is { Bend: > 0 }, Settlings = sim.Settlings,
            EdgeMiss = sim.HasEdges ? (int)Math.Round(sim.EdgeMiss) : null,
            GraniteMeters = sim.HasGranite ? (int)Math.Round(sim.GraniteCourses * (sim.Config.Monument.Profile?.CourseMeters ?? 3.187f)) : null, GraniteFace = sim.Config.Monument.Granite?.Face ?? GraniteFace.None,
            Demands = asked.Count == 0 ? null : string.Join('\n', asked.Select(a => $"{a.Def.Name}|{a.Order.Result}|{(a.Order.Good ? 1 : 0)}")),
            KingOnDemands = asked.Count == 0 ? null : string.Join(' ', asked.Select(a => a.Order.King)),
        };
    }

    public static Judgement? SoFar(TombSimulation sim) =>
        sim.Supply is { } supply ? Dated(supply, sim.Config.Tomb.Reign) with
        {
            Men = sim.Workers.Count, Sketched = sim.SketchedRooms, WallFaults = string.Join(", ", sim.Faults),
            Hurt = sim.Register.Where(e => e.Kind == TombEventKind.RockFell).Sum(e => e.B),
            RockFalls = !sim.IsStatue && !sim.IsBuilt && sim.Config.Tomb.Incidents is { Count: > 0 } ? sim.Register.Count(e => e.Kind == TombEventKind.RockFell && sim.IncidentRoom(e.Incident) >= 0) : -1,
            Sphinx = sim.IsStatue ? $"{(sim.Looks("barbe") ? "barbe divine" : "sans barbe")}, corps {(sim.Looks("habille") ? "habillé de calcaire" : sim.Looks("nu") ? "en roche nue" : "peint")}" : null,
            Hall = sim.IsHall ? sim.Looks("leve") ? "relief levé du nord au sud" : $"relief levé au nord, {(sim.Looks("cartouches") ? "cartouches" : "creux")} au sud" : null,
            Domain = sim.IsDomain ? (sim.GiantInBlocks ? "colosse en trois blocs" : "colosse d'un seul bloc") + (sim.Looks("copie") ? ", rouleaux copiés" : "") : null, VaultFell = sim.VaultFell,
            Gate = sim.IsDomain ? null : sim.IsGate ? sim.Looks("massacre") ? "le roi frappe ses ennemis" : sim.Looks("offrande") ? "le roi offre à Amon" : "la bataille de Qadech" : null,
            LitStatues = sim.IsRockTemple ? sim.LitStatues : null, Mornings = sim.Mornings, ColossusBroken = sim.IsDomain ? sim.GiantCracked : sim.IsGate ? sim.ObeliskCracked : sim.IsHall ? sim.ColumnFell : sim.ColossusBroken,
        } : null;

    private static Judgement Dated(SupplyState supply, MonumentDefinition.ReignDef? reign)
    {
        int year = supply.Date.Year;
        if (reign?.Judgement is not { } j) return new Judgement { Year = year };
        var (successor, own) = reign.RulerIn(year);
        return new Judgement
        {
            Year = year, Expected = j.Expected, Successor = successor, SuccessorYear = successor.Length > 0 ? own : 0,
            Promise = successor.Length > 0 ? Promise.Successor : year > j.Expected ? Promise.Late : Promise.Kept,
        };
    }

    // ------------------------------------------------------------------ ce qu'on en dit

    /// <summary>
    /// Ce que dit le souverain qui reçoit le monument : le temps, l'ouvrage, les hommes. Les défauts tus lui échappent ;
    /// ils ne sont que dans le registre.
    /// </summary>
    public string Speech()
    {
        string time = Promise switch
        {
            Promise.Kept => Year < Expected ? $"J'attendais l'ouvrage pour l'an {Expected}. Le voici dès l'an {Year}." : $"Tu avais promis l'ouvrage pour l'an {Expected}. Le voici.",
            Promise.Late when Year <= Expected + 2 => $"J'attendais l'ouvrage pour l'an {Expected}. Nous sommes en l'an {Year} : un roi aussi apprend la patience.",
            Promise.Late => $"J'attendais l'ouvrage pour l'an {Expected}. Nous sommes en l'an {Year}, et j'ai craint de ne jamais le voir.",
            Promise.Successor => "Le souverain qui te l'a commandé n'a pas vu la fin de l'ouvrage. " + (Sphinx != null ? "Son visage, lui, attend chaque matin le soleil." : Hall != null ? "Son nom, lui, est gravé sur toutes les colonnes du nord." : Domain != null ? "Son culte, lui, ne s'arrêtera pas." : Gate != null ? "Ses colosses, eux, gardent la porte." : LitStatues != null ? "Son visage, lui, regarde le fleuve." : "Sa demeure l'attend enfin."),
            _ => "Te voilà au bout de l'ouvrage.",
        };
        string work = Opened > 0 ? $" On me montre {(Opened > 1 ? "des fissures" : "une fissure")} que l'on a dû reprendre en hâte." : Damaged > 0 && Damaged > Men / 10 ? " Je vois des pierres ébréchées." : Wedged > 0 ? " Mon scribe me dit que des cales tiennent quelques pierres." : Quality >= 0 ? " Les pierres sont droites." : "";
        if (Height > 0) work += Bent ? $" Ses faces changent de pente en chemin : on la reconnaîtra entre toutes. Mais je la voulais plus haute que {Height} mètres." : $" Une seule pente du sol au ciel, et {Height} mètres : aucun roi n'est monté si haut.";
        if (Settlings > 2) work += " On me dit aussi que le sol a gémi sous elle.";
        if (EdgeMiss is { } miss) work += miss <= 3 ? " Les quatre arêtes se rejoignent en un seul point." : miss <= VisibleMiss ? " On me dit que les faces tournent d'un rien en montant : personne ne le verra d'en bas." : " Mais lève les yeux : près de la pointe, les arêtes se cherchent et ne se trouvent pas.";
        if (GraniteMeters is { } red) work += (red >= ProudGranite ? $" Le granit d'Assouan monte à {red} mètres : aucun roi n'en a tant porté." : red > 8 ? $" Le granit d'Assouan monte à {red} mètres. J'en espérais davantage." : $" J'avais demandé une pyramide de granit. J'en vois {red} mètres, et puis du calcaire.")
            + GraniteFace switch { GraniteFace.Polished => " Il est lisse sur les quatre faces, et le soleil s'y couche deux fois.", GraniteFace.Zones => " Il est lisse là où passent les prêtres. Ailleurs, la pierre garde ses bosses.", GraniteFace.Rough => " Mais il est resté tel que sorti du bateau : on dirait que tes hommes sont partis avant la fin.", _ => "" };
        if (Sphinx != null) work += (Sphinx.StartsWith("barbe") ? " J'ai le corps d'un lion et la barbe des dieux." : " C'est mon visage, sur le corps d'un lion.") + (ColossusBroken ? " Mais sa hanche est ouverte comme une plaie." : " Aucune colline n'a jamais regardé ainsi le soleil.");
        else if (Hall != null) work += " On entre ici comme dans le marais du premier matin." + (Hall.EndsWith("creux au sud") ? " Au sud, c'est l'ombre qui dessine les dieux." : Hall.EndsWith("du nord au sud") ? " D'un bout à l'autre, les dieux sortent de la pierre." : "") + (ColossusBroken ? " Mais une colonne porte une bague de maçon : elle a voulu tomber." : "");
        else if (Domain != null) work += (Domain.StartsWith("colosse en") ? " On me dit que mon image est venue en trois voyages. Assis si haut, je me tiens pourtant bien droit." : " Seize mètres, un seul bloc : les étrangers demanderont quel géant est assis là.") + (ColossusBroken ? " Mais une fente court sur mon épaule, et le bronze ne la cache pas." : "")
            + (VaultFell ? " Une voûte est tombée avant d'être sèche, je le sais." : "") + (Domain.EndsWith("copiés") ? " Et mes scribes lisent des formules que l'on croyait perdues." : " Les greniers sont pleins : Thèbes mangera à ma table.");
        else if (Gate != null) work += " Deux aiguilles de granit et six fois mon image : Amon saura chez qui il entre." + (Gate.EndsWith("Qadech") ? " Tout Thèbes lira ma bataille." : "") + (ColossusBroken ? " Mais une fente court au pied d'un obélisque. On la voit, même bridée." : "");
        else if (ColossusBroken) work += " Quatre fois mon visage dans la montagne, et l'un d'eux gît dans le sable.";
        if (LitStatues is { } lit) work += lit switch { 3 => $" Le soleil est venu jusqu'au sanctuaire, {Mornings}, et il a trouvé les dieux.", 2 => $" Le soleil est entré, {Mornings}, mais l'un des dieux l'a attendu en vain.", 1 => $" Le soleil est entré, {Mornings}, et n'a salué qu'un seul dieu.", _ => $" J'ai attendu le soleil dans le sanctuaire, {Mornings}. Il n'est pas venu." };
        if (RockFalls > 0) work += " On me dit que la roche s'est abattue sur tes hommes.";
        if (Sketched > 0) work += Sketched > 1 ? $" Et {Sketched} salles n'ont que leur dessin rouge : où sont mes couleurs ?" : " Et une salle n'a que son dessin rouge : où sont mes couleurs ?";
        if (WallFaults.Length > 0) work += $" Je vois {WallFaults}.";
        string men = !CountsHurt ? "" : Hurt == 0 ? (WallFaults.Length > 0 ? " Mais" : " Et") + " aucun homme n'a été blessé." : Hurt > Men / 4 ? " Trop de tes hommes portent encore leurs blessures." : "";
        return time + work + (KingOnDemands is { } said ? " " + said : "") + men;
    }

    /// <summary>Un chantier sans accident possible n'a pas à se vanter de n'avoir blessé personne.</summary>
    private bool CountsHurt => Inspected || Sphinx != null || Hall != null || Gate != null || Domain != null || Hurt > 0 || RockFalls >= 0;

    /// <summary>« An 19, attendu pour l'an 19 ».</summary>
    public string YearLine => (Promise == Promise.Successor ? $"an {SuccessorYear} de {Successor}" : $"an {Year}") + (Promise == Promise.None ? "" : $", attendu pour l'an {Expected}");

    /// <summary>Les lignes du bilan, nom puis valeur.</summary>
    public IEnumerable<(string Name, string Value, bool Good)> Lines()
    {
        yield return ("Achevé", YearLine, Promise is Promise.Kept or Promise.None);
        if (Quality >= 0) yield return ("Qualité des pierres", $"{Quality} %" + (Damaged > 0 ? $", {Damaged} abîmée{S(Damaged)}" : ""), Damaged <= Men / 10);
        if (Height > 0) yield return ("Hauteur", $"{Height} m, {(Bent ? "deux pentes" : "une seule pente")}", true);
        if (Height > 0) yield return ("Tassements du sol", Settlings == 0 ? "aucun" : Settlings.ToString(), Settlings == 0);
        if (EdgeMiss is { } miss) yield return ("Arêtes au sommet", miss <= 1 ? "elles se rejoignent" : $"à {miss} cm près", miss <= VisibleMiss);
        if (GraniteMeters is { } red) yield return ("Granit d'Assouan", $"{red} m de haut", red >= ProudGranite);
        if (GraniteFace != GraniteFace.None) yield return ("Faces de granit", GraniteFace switch { GraniteFace.Polished => "polies de tous côtés", GraniteFace.Zones => "polies à l'entrée et au temple", _ => "laissées brutes" }, GraniteFace != GraniteFace.Rough);
        if (LitStatues is { } lit) yield return ("Dieux éclairés par le soleil", lit == 0 ? "aucun" : $"{lit} sur 3", lit >= 2);
        if (LitStatues != null) yield return ("Colosses", ColossusBroken ? "trois debout, un brisé" : "quatre, entiers", !ColossusBroken);
        if (Sphinx != null) yield return ("Le Sphinx", ColossusBroken ? $"{Sphinx}, une hanche brisée" : Sphinx, !ColossusBroken);
        if (Hall != null) yield return ("Colonnes", ColossusBroken ? "134, dont une redressée et cerclée" : "134, toutes droites", !ColossusBroken);
        if (Hall != null) yield return ("Décor", Hall, true);
        if (Domain != null) yield return ("Colosse", (Domain.StartsWith("colosse en") ? "en trois blocs" : "d'un seul bloc") + (ColossusBroken ? ", fendu et bridé" : ""), !ColossusBroken);
        if (Domain != null) yield return ("Magasins", VaultFell ? "tous couverts, une voûte rebâtie" : "tous couverts", !VaultFell);
        if (Domain != null && Domain.EndsWith("copiés")) yield return ("Vieux rouleaux", "copiés, puis remis en place", true);
        if (Gate != null) yield return ("Obélisques", ColossusBroken ? "deux, dont un fendu et bridé" : "deux, entiers", !ColossusBroken);
        if (Gate != null) yield return ("Façade", Gate, true);
        if (CountsHurt) yield return ("Blessés", Hurt == 0 ? "aucun" : $"{Hurt}, pour {Men} hommes", Hurt <= Men / 4);
        if (RockFalls >= 0) yield return ("Plafonds tombés", RockFalls == 0 ? "aucun" : RockFalls.ToString(), RockFalls == 0);
        if (RockFalls >= 0 || Sketched > 0) yield return ("Salles laissées en dessin", Sketched == 0 ? "aucune" : Sketched.ToString(), Sketched == 0);
        foreach (var line in Demands?.Split('\n') ?? Array.Empty<string>())
            if (line.Split('|') is { Length: 3 } p) yield return (p[0], p[1], p[2] == "1");
        if (WallFaults.Length > 0) yield return (Sphinx != null || Hall != null || Gate != null || Domain != null ? "Le roi remarque" : "Sur les murs", WallFaults, false);
        if (!Inspected) yield break;
        yield return ("Malfaçons ouvertes", Opened == 0 ? "aucune" : Opened.ToString(), Opened == 0);
        yield return ("Défauts cachés", Hidden + Wedged == 0 ? "aucun" : string.Join(", ", new[] { Hidden > 0 ? $"{Hidden} tu{S(Hidden)}" : "", Wedged > 0 ? $"{Wedged} calé{S(Wedged)}" : "" }.Where(t => t.Length > 0)), Hidden == 0);
    }

    /// <summary>Le bilan en deux phrases, pour la carte.</summary>
    public string Summary
    {
        get
        {
            var facts = new List<string>();
            if (Height > 0) facts.Add($"{Height} m de haut");
            if (GraniteMeters is { } red) facts.Add($"{red} m de granit{(GraniteFace == GraniteFace.Polished ? " poli" : GraniteFace == GraniteFace.Rough ? " brut" : "")}");
            if (Quality >= 0) facts.Add($"pierres à {Quality} %");
            if (LitStatues is { } lit) facts.Add(lit == 0 ? "le soleil n'atteint pas le sanctuaire" : $"le soleil éclaire {lit} dieu{(lit > 1 ? "x" : "")} sur 3");
            if (Sphinx != null) facts.Add(Sphinx);
            if (Hall != null) facts.Add(Hall);
            if (Gate != null) facts.Add($"façade : {Gate}");
            if (Domain != null) facts.Add(Domain);
            if (VaultFell) facts.Add("une voûte rebâtie");
            if (ColossusBroken) facts.Add(Domain != null ? "ce colosse est fendu" : Gate != null ? "un obélisque fendu" : Hall != null ? "une colonne cerclée" : Sphinx != null ? "une hanche brisée" : "un colosse brisé");
            if (CountsHurt) facts.Add(Hurt == 0 ? "aucun blessé" : $"{Hurt} blessé{S(Hurt)}");
            if (RockFalls > 0) facts.Add($"{RockFalls} plafond{S(RockFalls)} tombé{S(RockFalls)}");
            if (Sketched > 0) facts.Add($"{Sketched} salle{S(Sketched)} en dessin");
            if (WallFaults.Length > 0) facts.Add(WallFaults);
            if (Inspected && Opened > 0) facts.Add($"{Opened} malfaçon{S(Opened)}");
            if (Inspected && Hidden > 0) facts.Add($"{Hidden} défaut{S(Hidden)} tu{S(Hidden)}");
            string rest = string.Join(", ", facts);
            return $"Achevé en l'{YearLine}." + (rest.Length > 0 ? $" {char.ToUpper(rest[0])}{rest[1..]}." : "");
        }
    }

    private static string S(int n) => n > 1 ? "s" : "";

    // ------------------------------------------------------------------ pendant le chantier

    /// <summary>Une année commence : l'échéance approche ou passe, ou le roi meurt. Rien d'autre ne change sur le chantier.</summary>
    internal static void TellYear(SupplyState supply, MonumentDefinition.ReignDef? reign)
    {
        if (reign?.Judgement is not { } j) return;
        int year = supply.Date.Year;
        var (now, own) = reign.RulerIn(year);
        string before = reign.RulerIn(year - 1).Successor;
        if (now != before)
            supply.News.Enqueue(new SupplyNews(before.Length == 0 ? "Le roi est mort" : $"{before} est mort", $"{now} lui succède et te confirme à la tête du chantier. Les années se comptent maintenant selon son règne : an {own}.", true, Icon: "calendrier"));
        else if (year == j.Expected)
            supply.News.Enqueue(new SupplyNews("L'année promise", $"Le roi attend son monument pour l'an {j.Expected} : cette année commence.", false, Icon: "calendrier"));
        else if (year == j.Expected - 2)
            supply.News.Enqueue(new SupplyNews("Le roi compte les années", $"Il attend son monument pour l'an {j.Expected}. Il te reste cette année et les deux suivantes.", false, Icon: "calendrier"));
        else if (year == j.Expected + 1)
            supply.News.Enqueue(new SupplyNews("L'échéance est passée", "Le roi attend toujours. Le chantier continue, mais nul ne sait combien d'années il lui reste.", true, Icon: "calendrier"));
    }
}
