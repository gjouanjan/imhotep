using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Ce qu'une scène de chantier (pyramide, tombe…) expose au savoir. Il suffit de l'implémenter et d'ajouter un KnowledgeLayer.</summary>
public interface IMonumentScene
{
    /// <summary>Identifiant du monument, le même que dans data/monuments et data/savoir.</summary>
    string MonumentId { get; }
    bool MonumentComplete { get; }
    /// <summary>Vrai si le chantier est repris là où on l'avait laissé.</summary>
    bool MonumentResumed { get; }
    /// <summary>Vitesse de la simulation, 0 = pause.</summary>
    int GameSpeed { get; set; }
    /// <summary>Vrai si cette salle est finie : le livre de la tombe l'ouvre alors à la visite.</summary>
    bool RoomFinished(string room) => MonumentComplete;
    /// <summary>Le roi rend son jugement : les autres annonces attendent qu'il soit refermé.</summary>
    bool Judging => false;
    /// <summary>Faux tant qu'un écran du savoir couvre le chantier.</summary>
    bool CameraControl { set; }
}

/// <summary>Écran sans chantier (carte, vallée) : le panthéon s'y consulte, rien ne s'y achève.</summary>
public sealed class KnowledgeBrowser : IMonumentScene
{
    private readonly Action<bool> _control;
    /// <param name="control">Reçoit faux quand le panthéon couvre l'écran, vrai quand il se ferme.</param>
    public KnowledgeBrowser(Action<bool> control) => _control = control;
    public string MonumentId => "";
    public bool MonumentComplete => false;
    public bool MonumentResumed => false;
    public int GameSpeed { get; set; }
    public bool CameraControl { set => _control(value); }
}

/// <summary>
/// Relie le savoir au jeu : contexte présenté avant de poser la première pierre, déblocage quand le
/// monument est achevé, et panthéon consultable à tout moment (touche P), partie en cours ou en pause (§27.3).
///
/// Arguments de démonstration : --savoir contexte|frise|familles|monuments[:id]|recit:id|livre:id[:chapitre[:étape[:secondes]]] --unlock all|id1,id2
/// (avec --unlock, rien n'est enregistré).
/// </summary>
public partial class KnowledgeLayer : CanvasLayer
{
    private IMonumentScene _main = null!;
    private Dictionary<string, string> _args = null!;
    private KnowledgeBase _kb = null!;
    private PantheonProgress _progress = null!;
    private HudFrame _frame = null!;
    private PantheonScreen _pantheon = null!;
    private BriefingScreen? _briefing;
    private StoryScreen? _story;
    private TombBook? _book;
    private string _waiting = "";
    private readonly HashSet<string> _told = new();
    private PanelContainer? _toast;
    private bool _demo;
    private string _handled = "";

    private static string ProgressPath => ProjectSettings.GlobalizePath("user://pantheon.json");

    public void Init(IMonumentScene main, Dictionary<string, string> args) => (_main, _args) = (main, args);

    public override void _Ready()
    {
        Layer = 50;
        _kb = KnowledgeBase.Load(f => Godot.FileAccess.GetFileAsString($"res://data/savoir/{f}"));
        // Hors d'un chantier, le savoir est ouvert en entier : on vient découvrir, rien n'est à débloquer.
        bool browse = _main is KnowledgeBrowser && !_args.ContainsKey("unlock");
        _demo = browse || _args.ContainsKey("unlock");
        _progress = _demo ? new PantheonProgress() : PantheonProgress.LoadFromFile(ProgressPath);
        if (_demo)
            foreach (var id in browse || _args["unlock"] == "all" ? _kb.Catalogue.Select(m => m.Id) : _args["unlock"].Split(',')) _progress.Complete(_kb, id);

        else
        {
            // La campagne fait foi : ce qui y est achevé est débloqué ici, même achevé avant l'arrivée du panthéon.
            int before = _progress.Completed.Count;
            foreach (var id in CampaignSession.Progress.Completed) _progress.Complete(_kb, id);
            if (_progress.Completed.Count > before) _progress.SaveToFile(ProgressPath);
        }

        // La carte, la vallée et l'accueil ont leur propre bouton.
        if (_main is not KnowledgeBrowser) SideTabs.Of(GetParent()).Add(30, "savoir", "Savoir\nhistorique", "Panthéon du savoir (P)", () => OpenPantheon());
        if (_kb.Book(_main.MonumentId) != null) SideTabs.Of(GetParent()).Add(31, "lecture", "Livre de\nla tombe", "Le livre animé de cette tombe : le roi, la visite, l'histoire (L)", () => OpenBook(_main.MonumentId));

        _pantheon = new PantheonScreen { Visible = false };
        _pantheon.Init(_kb, _progress);
        _pantheon.Closed += ClosePantheon;
        _pantheon.StoryChosen += ShowStory;
        _pantheon.BookChosen += (id, open) => OpenBook(id, open);
        _frame = HudFrame.On(this);
        _frame.AddChild(_pantheon);

        string monument = _main.MonumentId;
        bool automated = _args.Keys.Any(k => k.StartsWith("bench")) || _args.ContainsKey("screenshot") || _args.ContainsKey("advance");
        if (_args.TryGetValue("savoir", out var view))
        {
            var parts = view.Split(':');
            if (parts[0] == "contexte") ShowBriefing(parts.Length > 1 ? parts[1] : monument);
            else if (parts[0] == "recit") ShowStory(parts[1]);
            else if (parts[0] == "livre") Callable.From(() => OpenBook(parts[1], start: string.Join(':', parts.Skip(2)))).CallDeferred(); // après « --advance »
            else { OpenPantheon(); _pantheon.CallDeferred(PantheonScreen.MethodName.Go, parts[0], parts.Length > 1 ? parts[1] : ""); }
        }
        else if (!automated && !_main.MonumentResumed) ShowBriefing(monument);
    }

    /// <summary>Captures sans interface : pas d'annonce.</summary>
    public void HideHud() => _quiet = true;
    /// <summary>Un livre couvre l'écran : contexte du monument, récit ou panthéon.</summary>
    public bool Reading => _briefing != null || _story != null || _book != null || _pantheon.Visible;
    /// <summary>Écarte l'annonce d'une fiche nouvelle : elle reste à lire dans le panthéon.</summary>
    public void Later()
    {
        _toast?.QueueFree();
        _toast = null;
    }
    private bool _quiet;

    private void ShowBriefing(string monumentId)
    {
        if (_kb.Sheet(monumentId) is not { } sheet) return;
        int speed = Math.Max(1, _main.GameSpeed);
        _main.GameSpeed = 0;
        _main.CameraControl = false;
        _briefing = new BriefingScreen();
        _briefing.Init(_kb.Entry(monumentId)!, sheet);
        _briefing.Started += () =>
        {
            _briefing!.QueueFree();
            _briefing = null;
            _main.CameraControl = true;
            _main.GameSpeed = speed;
        };
        _frame.AddChild(_briefing);
    }

    /// <summary>Raconte un fait historique au moment où le chantier le rejoint, une fois par partie et dès qu'aucun écran ne le gêne.</summary>
    public void Tell(string story)
    {
        if (!_quiet && _kb.Story(story) != null && _told.Add(story)) _waiting = story;
    }

    private void ShowStory(string id)
    {
        if (_story != null || _kb.Story(id) is not { } story) return;
        // Relu depuis le panthéon, le récit se pose par-dessus et laisse le chantier dans l'état où il est.
        bool pause = !_pantheon.Visible;
        int speed = _main.GameSpeed;
        if (pause) { _main.GameSpeed = 0; _main.CameraControl = false; }
        _story = new StoryScreen();
        _story.Init(story, _kb.Image(story.Image)!, pause ? "Reprendre le chantier" : "Fermer");
        _story.Closed += () =>
        {
            _story!.QueueFree();
            _story = null;
            if (pause) { _main.CameraControl = true; _main.GameSpeed = speed; }
        };
        AddChild(_story);
    }

    /// <summary>Le livre animé d'une tombe royale. Le chantier attend tant qu'il est ouvert ; rien ne l'ouvre à la place du joueur.</summary>
    public void OpenBook(string id, bool revealed = false, string start = "")
    {
        if (_book != null || _story != null || _kb.Book(id) is not { } book) return;
        bool pause = !_pantheon.Visible, here = _main.MonumentId == id;
        int speed = _main.GameSpeed;
        if (pause) { _main.GameSpeed = 0; _main.CameraControl = false; }
        Sounds.Interface("ouvrir");
        bool open = revealed || _progress.IsUnlocked(id) || here && _main.MonumentComplete;
        _book = new TombBook();
        _book.Init(_kb, book, open, room => open || here && _main.RoomFinished(room), !pause ? "Fermer" : here ? "Reprendre le chantier" : "Fermer", start);
        _book.Closed += () =>
        {
            _book!.QueueFree();
            _book = null;
            Sounds.Interface("fermer");
            if (pause) { _main.CameraControl = true; _main.GameSpeed = speed; }
        };
        AddChild(_book);
    }

    public void OpenPantheon(string monumentId = "")
    {
        _toast?.QueueFree();
        _toast = null;
        _main.CameraControl = false;
        if (!_pantheon.Visible) Sounds.Interface("ouvrir");
        _pantheon.Visible = true;
        _pantheon.Refresh();
        if (monumentId.Length > 0) _pantheon.Go("monuments", monumentId);
    }

    /// <summary>Ouvre le panthéon sur la frise du temps.</summary>
    public void OpenTimeline()
    {
        OpenPantheon();
        _pantheon.Go("frise", "");
    }

    private void ClosePantheon()
    {
        _pantheon.Visible = false;
        Sounds.Interface("fermer");
        _main.CameraControl = true;
    }

    public override void _Process(double delta)
    {
        if (_waiting.Length > 0 && _briefing == null && _book == null && !_pantheon.Visible) { ShowStory(_waiting); _waiting = ""; }
        string id = _main.MonumentId;
        if (!_main.MonumentComplete || _handled == id || _main.Judging) return;
        _handled = id;
        var fresh = _progress.Complete(_kb, id);
        if (fresh == null) return;
        if (!_demo) _progress.SaveToFile(ProgressPath);
        if (_pantheon.Visible) _pantheon.Refresh();
        ShowToast(_kb.Entry(id)!, fresh);
    }

    private void ShowToast(CatalogueEntry m, IReadOnlyList<Person> fresh)
    {
        if (_quiet) return;
        _toast = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 16);
        _toast.AnchorLeft = _toast.AnchorRight = 0.5f;
        _toast.AnchorTop = _toast.AnchorBottom = 1;
        _toast.GrowHorizontal = Control.GrowDirection.Both;
        _toast.GrowVertical = Control.GrowDirection.Begin;
        _toast.OffsetTop = _toast.OffsetBottom = -(SiteDock.Tall + 20);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(KnowledgeTheme.Label("Le panthéon du savoir s'enrichit", 24, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        string who = fresh.Count == 0 ? "" : $"\nPersonnages révélés : {string.Join(", ", fresh.Select(p => p.Name))}.";
        var text = KnowledgeTheme.Label($"{m.Name} : sa découverte et son histoire sont débloquées.{who}", 18, KnowledgeTheme.Ink, wrap: true);
        text.CustomMinimumSize = new Vector2(560, 0);
        box.AddChild(text);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var go = KnowledgeTheme.Button("Lire son histoire", true);
        go.Pressed += () => OpenPantheon(m.Id);
        var later = KnowledgeTheme.Button("Plus tard");
        later.Pressed += Later;
        row.AddChild(go);
        row.AddChild(later);
        box.AddChild(row);
        _toast.AddChild(box);
        _frame.AddChild(_toast);
        _frame.MoveChild(_toast, _pantheon.GetIndex());
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (_story != null)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter or Key.Escape) _story.Closed?.Invoke();
            GetViewport().SetInputAsHandled();
        }
        else if (_book != null)
        {
            if (key.Keycode is Key.Escape or Key.L) _book.Closed?.Invoke();
            else if (key.Keycode == Key.Right) _book.Step(1);
            else if (key.Keycode == Key.Left) _book.Step(-1);
            else if (key.Keycode == Key.Space) _book.TogglePlay();
            GetViewport().SetInputAsHandled();
        }
        else if (_briefing != null)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter or Key.Escape) _briefing.Started?.Invoke();
            // Tant que le contexte est affiché, aucune touche ne doit lancer ou charger la partie derrière.
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.L && _kb.Book(_main.MonumentId) != null && !_pantheon.Visible && !_main.Judging)
        {
            OpenBook(_main.MonumentId);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.P || (key.Keycode == Key.Escape && _pantheon.Visible))
        {
            if (!_pantheon.Visible) OpenPantheon();
            else if (!_pantheon.CloseViewer()) ClosePantheon();
            GetViewport().SetInputAsHandled();
        }
    }
}

/// <summary>« Pourquoi ce monument ? » : le contexte, présenté avant de commencer la construction.</summary>
public partial class BriefingScreen : Control
{
    public Action? Started;
    private CatalogueEntry _entry = null!;
    private MonumentSheet _sheet = null!;

    public void Init(CatalogueEntry entry, MonumentSheet sheet) => (_entry, _sheet) = (entry, sheet);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var veil = new ColorRect { Color = new Color(KnowledgeTheme.Night, 0.82f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(veil);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 0);
        center.AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        panel.AddChild(row);
        row.AddChild(Portrait());

        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 40);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 32);
        row.AddChild(margin);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(640, 0) };
        box.AddThemeConstantOverride("separation", 12);
        margin.AddChild(box);

        box.AddChild(KnowledgeTheme.Label(_entry.Name, 36, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont, true));
        box.AddChild(KnowledgeTheme.Label($"{_entry.Place}, vers {KnowledgeBase.FormatYear(_entry.Start)}", 18, KnowledgeTheme.InkSoft));
        box.AddChild(KnowledgeTheme.Label(_sheet.Context.Hook, 24, KnowledgeTheme.GoldDark, KnowledgeTheme.ItalicFont, true));
        foreach (var p in _sheet.Context.Paragraphs) box.AddChild(KnowledgeTheme.Label(p, 19, KnowledgeTheme.Ink, wrap: true));

        var challenge = new PanelContainer();
        challenge.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Papyrus, KnowledgeTheme.GoldDark, 1, 14));
        var inner = new VBoxContainer();
        inner.AddChild(KnowledgeTheme.Label("Ton défi", 20, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        inner.AddChild(KnowledgeTheme.Label(_sheet.Context.Challenge, 19, KnowledgeTheme.Ink, wrap: true));
        challenge.AddChild(inner);
        box.AddChild(challenge);

        var start = KnowledgeTheme.Button("Commencer la construction", true, 20);
        start.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        start.Pressed += () => Started?.Invoke();
        box.AddChild(start);
    }

    /// <summary>Scène peinte du monument, ou de son genre (tombe), bordée d'un filet d'or ; à défaut, la silhouette dessinée.</summary>
    private Control Portrait()
    {
        var size = new Vector2(400, 0);
        string? path = new[] { _entry.Id, _entry.Silhouette }.Select(n => $"res://assets/habillage/portraits/{n}.jpg").FirstOrDefault(p => ResourceLoader.Exists(p));
        if (path == null) return new MonumentPortrait { Silhouette = _entry.Silhouette, CustomMinimumSize = size };
        var image = new TextureRect
        {
            Texture = GD.Load<Texture2D>(path), CustomMinimumSize = size, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
        };
        var edge = new ColorRect { Color = KnowledgeTheme.Gold, MouseFilter = MouseFilterEnum.Ignore };
        edge.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
        edge.OffsetLeft = -4;
        image.AddChild(edge);
        return image;
    }
}
