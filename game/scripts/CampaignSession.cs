using System.Text.Json;
using Godot;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Knowledge;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Ce qui survit au changement de scène entre la carte et un chantier : campagne, progression, monument en cours.
/// Fichiers : user://saves/campagne.json (progression) et user://saves/chantier_&lt;id&gt;.imhsave (chantier interrompu).
/// </summary>
public static class CampaignSession
{
    public const string MapScene = "res://scenes/CampaignMap.tscn";
    public const string SiteScene = "res://scenes/Main.tscn";

    private const string TombScene = "res://scenes/Tombe.tscn";

    private static readonly Dictionary<string, bool> _playable = new();
    private static CampaignDefinition? _definition;
    private static CampaignProgress? _progress;

    /// <summary>Monument ouvert depuis la carte ; null si le chantier a été lancé directement.</summary>
    public static string? CurrentMonument { get; private set; }

    /// <summary>Monument achevé depuis la dernière visite de la carte : elle joue alors l'animation d'éveil.</summary>
    public static string? JustCompleted { get; set; }
    /// <summary>Titre gagné ou perdu depuis la dernière visite de la carte, qui l'annonce.</summary>
    public static (string Title, bool Higher)? NewTitle { get; set; }

    /// <summary>Vrai si la progression était illisible (elle a été mise de côté, pas effacée).</summary>
    public static bool ProgressWasDamaged { get; private set; }

    public static CampaignDefinition Definition =>
        _definition ??= CampaignDefinition.FromJson(Godot.FileAccess.GetFileAsString("res://data/campagne/egypte.json"));

    public static CampaignProgress Progress
    {
        get
        {
            if (_progress != null) return _progress;
            _progress = new CampaignProgress(Definition, IsPlayable);
            ProgressWasDamaged = !_progress.LoadFromFile(ProgressPath);
            _progress.AdoptOpened(Definition.Monuments.Select(m => m.Id).Where(HasSavedSite));
            return _progress;
        }
    }

    private static Dictionary<string, (int Start, int End)>? _dates;

    /// <summary>Dates d'un monument, celles du panthéon : la carte, le chantier et les fiches disent la même chose.</summary>
    private static (int Start, int End) DatesOf(CampaignMonument m)
    {
        if (_dates == null)
        {
            using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://data/savoir/catalogue.json"), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            _dates = doc.RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!, e => (e.GetProperty("debut").GetInt32(), e.GetProperty("fin").GetInt32()));
        }
        return _dates.TryGetValue(m.Id, out var d) ? d : (m.Year, m.Year);
    }

    /// <summary>Année où commence la construction, négative avant notre ère.</summary>
    public static int YearOf(CampaignMonument m) => DatesOf(m).Start;

    /// <summary>« 2667 à 2648 av. J.-C. »</summary>
    public static string SpanOf(CampaignMonument m) => DatesOf(m) is var (start, end) ? KnowledgeBase.FormatSpan(start, end) : "";

    /// <summary>« vers 2667 av. J.-C. »</summary>
    public static string DateOf(CampaignMonument m) => $"vers {KnowledgeBase.FormatYear(DatesOf(m).Start)}";

    /// <summary>Parties rangées et partie en cours (écran d'accueil).</summary>
    public static GameSlots Slots => new(SaveDir, ProjectSettings.GlobalizePath("user://pantheon.json"));

    /// <summary>À appeler quand les fichiers de la partie ont changé : tout sera relu.</summary>
    public static void Forget() => (_progress, CurrentMonument, JustCompleted, NewTitle, ProgressWasDamaged) = (null, null, null, null, false);

    public static string NameOf(string id) => Definition.Has(id) ? Definition.Monument(id).Name : id;

    /// <summary>Nombre de monuments achevés dans une partie rangée.</summary>
    public static int CompletedIn(GameSlots.Slot slot)
    {
        var p = new CampaignProgress(Definition, IsPlayable);
        string path = Path.Combine(slot.Folder, GameSlots.ProgressFile);
        return File.Exists(path) && p.LoadFromFile(path) ? p.Completed.Count : 0;
    }

    private static string SaveDir => ProjectSettings.GlobalizePath("user://saves");
    private static string ProgressPath => Path.Combine(SaveDir, "campagne.json");
    /// <summary>Fichier du chantier interrompu de ce monument.</summary>
    public static string SitePath(string id) => Path.Combine(SaveDir, $"chantier_{id}.imhsave");

    /// <summary>Un monument devient jouable dès que sa définition et la scène de son genre existent : rien à déclarer ailleurs.</summary>
    public static bool IsPlayable(string id)
    {
        if (!_playable.TryGetValue(id, out bool ok)) _playable[id] = ok = SceneOf(id) is { } scene && ResourceLoader.Exists(scene);
        return ok;
    }

    /// <summary>Scène qui joue ce monument selon son « genre » (maçonnerie par défaut), ou null sans définition.</summary>
    private static string? SceneOf(string id)
    {
        string path = $"res://data/monuments/{id}.json";
        if (!Godot.FileAccess.FileExists(path)) return null;
        using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return doc.RootElement.TryGetProperty("genre", out var g) && g.GetString() == "excavation" ? TombScene : SiteScene;
    }

    public static bool HasSavedSite(string id) => File.Exists(SitePath(id));

    /// <summary>Le chantier de ce monument peut-il être recommencé depuis la carte ? (les tombes ont leur bouton dans la vallée)</summary>
    public static bool CanRestart(string id) => HasSavedSite(id) && SceneOf(id) == SiteScene;

    /// <summary>Met de côté le chantier interrompu, sans l'effacer : chantier_&lt;id&gt;.precedent.imhsave.</summary>
    public static void ShelveSite(string id)
    {
        if (HasSavedSite(id)) File.Move(SitePath(id), Path.Combine(SaveDir, $"chantier_{id}.precedent.imhsave"), overwrite: true);
    }

    public static void OpenSite(SceneTree tree, string monumentId)
    {
        if (Progress.Open(monumentId)) Progress.SaveToFile(ProgressPath);
        Visit(tree, monumentId);
    }

    /// <summary>Ouvre la scène d'un chantier sans rien noter dans la progression (mesures).</summary>
    internal static void Visit(SceneTree tree, string monumentId)
    {
        CurrentMonument = monumentId;
        string scene = SceneOf(monumentId) ?? SiteScene;
        var art = new List<string> { "entites.png", "sols.png" };
        if (scene == SiteScene) art.AddRange(new[] { "blocs_lisse.png", "pistes.png" });
        if (monumentId is "kheops" or "mykerinos") art.Add("pyramides_reines.png");
        Loading.Open(tree, scene, $"Ouverture du chantier : {NameOf(monumentId)}", art.Select(f => "res://assets/sprites/" + f).ToArray());
    }

    /// <summary>Chantier interrompu de ce monument, ou null (absent, ou refusé car abîmé ou trop ancien).</summary>
    public static Simulation.Simulation? LoadSavedSite(string id)
    {
        if (!HasSavedSite(id)) return null;
        try { return SaveSystem.LoadFromFile(SitePath(id)); }
        catch (SaveCorruptedException e)
        {
            GD.PushWarning($"Chantier sauvegardé refusé ({id}) : {e.Message}");
            return null;
        }
    }

    private static List<Simulation.Excavation.TombLore>? _tombLore;
    /// <summary>Gestes que les équipes des tombes peuvent apprendre.</summary>
    public static List<Simulation.Excavation.TombLore> TombLore => _tombLore ??= Simulation.Excavation.TombLore.FromJson(Godot.FileAccess.GetFileAsString("res://data/savoirs_tombes.json"));

    private static ForemanBook? _foremen;
    /// <summary>Maisons de contremaîtres et titres du bâtisseur.</summary>
    private static OathBook? _oaths;
    public static OathBook Oaths => _oaths ??= OathBook.FromJson(Godot.FileAccess.GetFileAsString("res://data/serments.json"));
    public static ForemanBook Foremen => _foremen ??= ForemanBook.FromJson(Godot.FileAccess.GetFileAsString("res://data/contremaitres.json"));

    /// <param name="house">Maison du contremaître qui a mené le chantier, ou null.</param>
    /// <param name="skills">Savoir-faire acquis à la fin du chantier.</param>
    public static void MarkCompleted(string id, Simulation.Judgement? judgement, Foreman? foreman, IEnumerable<string> skills)
    {
        if (Progress.StateOf(id) == MonumentState.Locked) return; // essayé hors campagne : rien à enregistrer
        int title = Foremen.TitleAt(Renown.Of(Progress));
        bool first = Progress.Complete(id), judged = judgement != null && Progress.Judge(id, judgement);
        if (first) JustCompleted = id;
        bool learnt = Progress.Remember(id, foreman?.House, skills);
        learnt |= judgement != null && Progress.KeepOaths(id, Oaths.Kept(foreman, id, judgement));
        if (first || judged || learnt) Progress.SaveToFile(ProgressPath);
        if (Foremen.TitleAt(Renown.Of(Progress)) is var now && now != title) NewTitle = (Foremen.Titles[now].Name, now > title);
    }

    /// <summary>La Vallée des Rois, d'où s'ouvrent les tombes.</summary>
    public static void OpenValley(SceneTree tree) => Loading.Open(tree, ValleyScene.ScenePath, "En route pour la Vallée des Rois", "res://assets/vallee/relief.png");

    public static void ReturnHome(SceneTree tree) => ReturnHome(tree, "Retour à l'accueil");

    public static void ReturnHome(SceneTree tree, string caption)
    {
        CurrentMonument = null;
        Loading.Open(tree, HomeScreen.ScenePath, caption, "res://assets/habillage/accueil.jpg", "res://assets/habillage/accueil_choix.png", "res://assets/sprites/entites.png");
    }

    public static void ReturnToMap(SceneTree tree, string caption = "La carte d'Égypte se déroule")
    {
        CurrentMonument = null;
        Loading.Open(tree, MapScene, caption, new[] { "carte_couleur", "carte_papyrus", "carte_eau", "vignettes", "habillage/illustrations" }.Select(f => $"res://assets/carte/{f}.png").ToArray());
    }
}
