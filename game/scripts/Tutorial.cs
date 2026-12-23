using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Ce qu'une scène prête au tutoriel. Les noms de conditions, de lieux et d'écrans sont ceux de data/tutoriel.json.</summary>
public sealed class TutorialScene
{
    /// <summary>Visite et conseils de cette scène : carte, vallee, pyramide ou tombe.</summary>
    public required string Tour { get; init; }
    /// <summary>Monument dont on montre les premiers objectifs.</summary>
    public string Monument { get; init; } = "";
    public required Camera2D Camera { get; init; }
    /// <summary>Une condition est-elle remplie ?</summary>
    public Func<string, bool> Is { get; init; } = _ => false;
    /// <summary>Ouvre un écran ou une page.</summary>
    public Action<string> Open { get; init; } = _ => { };
    /// <summary>Fait glisser la caméra vers un lieu.</summary>
    public Action<string, float> Look { get; init; } = (_, _) => { };
    /// <summary>Un écran couvre la scène : Imhotep attend son tour.</summary>
    public Func<bool> Covered { get; init; } = () => false;
    public Func<int>? Speed { get; init; }
    public Action<int>? SetSpeed { get; init; }
}

/// <summary>
/// Imhotep guide le joueur : une visite la première fois que l'on entre dans un genre d'écran, un conseil la première fois
/// qu'une décision se présente, et les premiers objectifs. La touche H ouvre le guide, qui redit tout.
///
/// Rien n'est bloqué : le joueur peut cliquer partout, sauter une étape ou toute la visite. Ce qui a été vu est noté dans
/// user://tutoriel.cfg. Captures : --tutoriel ETAPE (--carte-tutoriel sur la carte) montre une étape sans rien enregistrer.
/// </summary>
public partial class Tutorial : CanvasLayer
{
    private const string NodeName = "Tutoriel", SeenPath = "user://tutoriel.cfg", MarkPrefix = "guide:";
    private static GuideBook? _book;
    public static GuideBook Book => _book ??= GuideBook.FromJson(Godot.FileAccess.GetFileAsString("res://data/tutoriel.json"));
    public static Texture2D Picture(string name) => GD.Load<Texture2D>($"res://assets/tutoriel/{name}.{(name == "imhotep" || name.StartsWith("metier_") ? "png" : "jpg")}");

    /// <summary>Silhouette d'un métier au travail.</summary>
    public static TextureRect Figure(string trade, Vector2 size) => new()
    {
        Texture = Picture("metier_" + trade), CustomMinimumSize = size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>Le métier d'un ouvrier, dans data/tutoriel.json.</summary>
    public static string TradeOf(Role role, bool tomb) => role switch
    {
        Role.Quarryman => "carrier", Role.Hauler => "haleur", Role.Mason => "macon", Role.RampBuilder => "remblayeur", Role.Digger => tomb ? "creuseur" : "terrassier",
        Role.Baker => "boulanger", Role.Boatman => "batelier", Role.RubblePorter => "porteur", Role.WallDresser => "tailleur", Role.Plasterer => "platrier", Role.Painter => "peintre", Role.Envoy => "envoye",
        _ => "reserve",
    };

    private TutorialScene _scene = null!;
    private Dictionary<string, string> _args = null!;
    private bool _enabled, _demo, _tour;
    private List<GuideStep> _steps = new();
    private int _step = -1;
    private readonly HashSet<string> _seen = new(), _done = new();
    private Spotlight _light = null!;
    private HudFrame _frame = null!;
    private TutorialBubble? _bubble;
    private GoalCard? _goals;
    private double _check, _advance = -1, _settle;
    private Vector2 _lastPosition;
    private float _lastZoom, _travelled, _zoomed;

    /// <summary>Signale un élément de l'interface au tutoriel ; plusieurs éléments peuvent partager un nom, on éclaire alors leur ensemble.</summary>
    public static T Mark<T>(T control, string name) where T : Control
    {
        control.AddToGroup(MarkPrefix + name);
        return control;
    }

    public static Tutorial On(Node parent, TutorialScene scene, Dictionary<string, string> args)
    {
        var t = new Tutorial { Name = NodeName, Layer = 40, _scene = scene, _args = args };
        parent.AddChild(t);
        return t;
    }

    /// <summary>Une visite est en cours ou va commencer : les écrans de décision ne s'ouvrent pas d'eux-mêmes.</summary>
    public bool Touring => _tour || _enabled && !_demo && Steps.Count > 0 && !_seen.Contains(TourKey);

    public override void _Ready()
    {
        string? shown = _args.GetValueOrDefault("tutoriel") ?? _args.GetValueOrDefault("carte-tutoriel");
        _demo = shown != null;
        // Mesures et captures : personne à guider, sauf si on le demande.
        _enabled = _demo || GameSettings.Tips && !_args.Keys.Any(k => k is "screenshot" or "advance" or "mesures" or "nohud" or "savoir" || k.StartsWith("bench") || k.StartsWith("carte-"));
        if (!_demo) ReadSeen();
        _light = new Spotlight();
        AddChild(_light);
        _frame = HudFrame.On(this);
        if (GetParent().GetNodeOrNull<SiteMenu>("Menu") is { } menu)
        {
            menu.Add(1, "Guide du bâtisseur (H)", () => GuideScreen.Open(GetTree()));
            menu.Add(2, "Revoir le tutoriel", () => { _enabled = true; StartTour(); });
        }
        if (shown is not null and not "1") JumpTo(shown);
    }

    /// <summary>Le conseil ou l'étape demandés, pour les captures.</summary>
    private void JumpTo(string id)
    {
        if (id == "objectifs") { _seen.Add(TourKey); return; }
        if (Book.Tips.GetValueOrDefault(_scene.Tour)?.Find(s => s.Id == id && s.When.Length > 0) is { } tip && !Steps.Exists(s => s.Id == id)) { _seen.Add(TourKey); Show(new() { tip }, 0); }
        else { StartTour(); Go(Math.Max(0, _steps.FindIndex(s => s.Id == id))); }
    }

    private string TourKey => "visite:" + _scene.Tour;
    private static string TipKey(string id) => "conseil:" + id;
    private List<GuideStep> Steps => Book.Tours.GetValueOrDefault(_scene.Tour) ?? new();

    // ------------------------------------------------------------------ ce qui a déjà été vu

    private void ReadSeen()
    {
        var f = new ConfigFile();
        if (f.Load(SeenPath) == Error.Ok && f.HasSection("vu")) foreach (var key in f.GetSectionKeys("vu")) _seen.Add(key);
    }

    private void Note(string key)
    {
        if (!_seen.Add(key) || _demo) return;
        var f = new ConfigFile();
        f.Load(SeenPath);
        f.SetValue("vu", key, true);
        f.Save(SeenPath);
    }

    /// <summary>Tout redevient à montrer.</summary>
    public static void Forget()
    {
        if (Godot.FileAccess.FileExists(SeenPath)) DirAccess.RemoveAbsolute(SeenPath);
    }

    // ------------------------------------------------------------------ déroulement

    private void StartTour()
    {
        _tour = true;
        _scene.SetSpeed?.Invoke(0); // le chantier attend la fin des explications
        Show(Steps.FindAll(s => s.When.Length == 0 || _scene.Is(s.When)), 0); // sans objet (pas de crue, pas de réserve…), une étape est sautée
    }

    private void Show(List<GuideStep> steps, int from)
    {
        _steps = steps;
        Go(from);
    }

    private void Go(int index)
    {
        _bubble?.QueueFree();
        _bubble = null;
        _light.Target = null;
        _done.Clear();
        _advance = -1;
        if (index >= _steps.Count) { Finish(); return; }
        _step = index;
        var s = _steps[index];
        if (_tour && index == _steps.Count - 1) Note(TourKey);
        if (!_tour) Note(TipKey(s.Id));
        else if (Book.Tips.GetValueOrDefault(_scene.Tour)?.Exists(t => t.Id == s.Id) == true) Note(TipKey(s.Id));
        if (_tour && s.Opens.Length > 0) _scene.Open(s.Opens);
        if (s.LooksAt.Length > 0) _scene.Look(s.LooksAt, s.Zoom);
        (_lastPosition, _lastZoom, _travelled, _zoomed, _settle) = (_scene.Camera.Position, _scene.Camera.Zoom.X, 0, 0, 1);
        _bubble = new TutorialBubble(s, _tour ? index + 1 : 0, _steps.Count, Next, Skip);
        _frame.AddChild(_bubble);
        _bubble.Visible = false; // placée puis montrée à l'image suivante, une fois sa taille connue
    }

    private void Next() => Go(_step + 1);

    private void Skip()
    {
        if (_tour) Note(TourKey);
        Finish();
    }

    private void Finish()
    {
        bool toured = _tour;
        (_tour, _step, _steps) = (false, -1, new());
        _bubble?.QueueFree();
        _bubble = null;
        _light.Target = null;
        _light.Dim = false;
        if (toured && _scene.Speed?.Invoke() == 0) _scene.SetSpeed?.Invoke(1);
    }

    public override void _Process(double delta)
    {
        bool covered = _scene.Covered();
        _light.Visible = !covered;
        _frame.Visible = !covered;
        if (covered) return;
        if (_step >= 0) { Follow(delta); return; }
        if (!_enabled || (_check -= delta) > 0) return;
        _check = 0.3;
        if (!_seen.Contains(TourKey) && Steps.Count > 0) { StartTour(); return; }
        if (Book.Tips.GetValueOrDefault(_scene.Tour)?.Find(t => !_seen.Contains(TipKey(t.Id)) && _scene.Is(t.When)) is { } tip) { Show(new() { tip }, 0); return; }
        ShowGoals();
    }

    /// <summary>Tâches cochées, élément éclairé, bulle bien placée.</summary>
    private void Follow(double delta)
    {
        var step = _steps[_step];
        var camera = _scene.Camera;
        // Seul un geste du joueur compte : on laisse d'abord finir le mouvement de l'étape précédente.
        _settle -= delta;
        if (_settle > 0) (_lastPosition, _lastZoom) = (camera.Position, camera.Zoom.X);
        _travelled += camera.Position.DistanceTo(_lastPosition) * camera.Zoom.X;
        _zoomed += Math.Abs(Mathf.Log(camera.Zoom.X / _lastZoom));
        (_lastPosition, _lastZoom) = (camera.Position, camera.Zoom.X);
        if (step.Tasks.Count > 0)
        {
            foreach (var t in step.Tasks)
                if (!_done.Contains(t.Id) && (t.Id switch { "deplacer" => _travelled > 120, "zoomer" => _zoomed > 0.12f, _ => _scene.Is(t.Id) })) { _done.Add(t.Id); _bubble!.Tick(t.Id); }
            if (_done.Count == step.Tasks.Count && _advance < 0) _advance = 0.9; // le temps de voir la coche
            if (_advance >= 0 && (_advance -= delta) < 0) { Next(); return; }
        }
        // Un conseil suit son écran : l'écran fermé, il n'a plus lieu d'être.
        if (!_tour && !_demo && (step.When.EndsWith("_ouverte") || step.When == "jugement_rendu") && !_scene.Is(step.When)) { Finish(); return; }

        var target = Locate(step.Target);
        bool lost = target == null && step.Target.Length > 0 && step.Opens.Length > 0;
        _light.Target = target;
        _light.Dim = target != null || step.Image.Length > 0;
        _bubble!.OfferReopen(lost && _advance < 0 ? () => _scene.Open(step.Opens) : null);
        _bubble.Place(target is { } r ? new Rect2(r.Position / _frame.Scale, r.Size / _frame.Scale) : null, _frame.Size);
    }

    private Rect2? Locate(string name)
    {
        if (name.Length == 0) return null;
        Rect2? all = null;
        foreach (var node in GetTree().GetNodesInGroup(MarkPrefix + name))
            if (node is Control c && c.IsVisibleInTree() && !c.IsQueuedForDeletion())
                all = all is { } a ? a.Merge(c.GetGlobalRect()) : c.GetGlobalRect();
        return all;
    }

    // ------------------------------------------------------------------ premiers objectifs

    private void ShowGoals()
    {
        string key = "objectifs:" + _scene.Monument;
        if (_seen.Contains(key) || !Book.Goals.TryGetValue(_scene.Monument, out var goals)) return;
        if (_goals == null)
        {
            if (goals.All(g => _scene.Is(g.Id))) { Note(key); return; }
            _goals = new GoalCard(goals, () => { Note(key); _goals!.QueueFree(); _goals = null; });
            _frame.AddChild(_goals);
            _frame.MoveChild(_goals, 0);
        }
        _goals.Visible = !_scene.Is("place_prise");
        if (_goals.Update(_scene.Is)) Note(key); // tout est fait : la carte reste jusqu'à ce qu'on la ferme ou quitte le chantier
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || _scene.Covered()) return;
        if (key.Keycode == Key.H) GuideScreen.Open(GetTree());
        else if (key.Keycode is Key.Enter or Key.KpEnter && _step >= 0 && _steps[_step].Tasks.Count == 0) Next();
        else return;
        GetViewport().SetInputAsHandled();
    }
}

/// <summary>Assombrit l'écran autour de l'élément montré, cerclé d'or. Laisse passer tous les clics.</summary>
public partial class Spotlight : Control
{
    public Rect2? Target;
    public bool Dim;
    private float _dark;
    private Rect2 _hole;

    public Spotlight()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta)
    {
        float was = _dark;
        _dark = Mathf.MoveToward(_dark, Dim ? 1 : 0, (float)delta * 4);
        if (Target is { } t)
        {
            t = t.Grow(6).Intersection(new Rect2(Vector2.Zero, Size));
            // Le cadre glisse d'un élément à l'autre.
            float k = _hole.HasArea() ? 1 - Mathf.Exp(-14 * (float)delta) : 1;
            _hole = new Rect2(_hole.Position.Lerp(t.Position, k), _hole.Size.Lerp(t.Size, k));
        }
        else _hole = default;
        if (_dark > 0 || was > 0) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_dark <= 0) return;
        var veil = new Color("140a04", 0.52f * _dark);
        if (!_hole.HasArea()) { DrawRect(new Rect2(Vector2.Zero, Size), veil); return; }
        var (a, b) = (_hole.Position, _hole.End);
        DrawRect(new Rect2(0, 0, Size.X, a.Y), veil);
        DrawRect(new Rect2(0, b.Y, Size.X, Size.Y - b.Y), veil);
        DrawRect(new Rect2(0, a.Y, a.X, _hole.Size.Y), veil);
        DrawRect(new Rect2(b.X, a.Y, Size.X - b.X, _hole.Size.Y), veil);
        float beat = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 260f);
        DrawRect(_hole.Grow(3 + 4 * beat), new Color(KnowledgeTheme.Gold, (0.55f - 0.35f * beat) * _dark), false, 3);
        DrawRect(_hole, new Color("3a2012", _dark), false, 6);
        DrawRect(_hole, new Color(WoodStyle.Title, _dark), false, 3);
    }
}

/// <summary>Bulle d'Imhotep : son portrait, ce qu'il dit, ce qu'il y a à faire.</summary>
public partial class TutorialBubble : PanelContainer
{
    private const int TextWidth = 430, ImageWidth = 600, TradeWidth = 148, Gap = 26;
    private readonly Dictionary<string, CheckBox> _tasks = new();
    private readonly Button _reopen;
    private Action? _open;

    /// <param name="number">Rang de l'étape dans la visite, 0 pour un conseil isolé.</param>
    public TutorialBubble(GuideStep step, int number, int count, Action next, Action skip)
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.PapyrusLight, new Color("3a2012"), 3, 0, 5));
        bool large = step.Image.Length > 0;
        int width = large ? ImageWidth : step.Trades.Count > 0 ? step.Trades.Count * TradeWidth : TextWidth;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);

        var night = new PanelContainer { ClipContents = true };
        night.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = KnowledgeTheme.Night, BorderColor = KnowledgeTheme.Gold, BorderWidthRight = 3 });
        row.AddChild(night);
        night.AddChild(new TextureRect
        {
            Texture = Tutorial.Picture("imhotep"), CustomMinimumSize = large ? new Vector2(236, 286) : new Vector2(150, 182), SizeFlagsVertical = SizeFlags.ShrinkEnd,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
        });

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        row.AddChild(column);
        if (large)
            column.AddChild(new TextureRect
            {
                Texture = Tutorial.Picture(step.Image), CustomMinimumSize = new Vector2(width + 44, 300), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
            });
        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 22);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 14);
        column.AddChild(margin);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        box.AddThemeConstantOverride("separation", 8);
        margin.AddChild(box);

        var head = new HBoxContainer();
        box.AddChild(head);
        var title = KnowledgeTheme.Label(step.Title, large ? 30 : 24, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        if (number > 0) head.AddChild(KnowledgeTheme.Label($"{number} / {count}", 16, KnowledgeTheme.InkSoft));
        box.AddChild(Rich(step.Text, large ? 20 : 18, width));
        if (step.Trades.Count > 0)
        {
            var trades = new HBoxContainer();
            trades.AddThemeConstantOverride("separation", 0);
            box.AddChild(trades);
            foreach (var name in step.Trades)
            {
                var t = Tutorial.Book.Trades[name];
                var card = new VBoxContainer { CustomMinimumSize = new Vector2(TradeWidth, 0) };
                card.AddThemeConstantOverride("separation", 2);
                trades.AddChild(card);
                card.AddChild(Tutorial.Figure(name, new Vector2(TradeWidth, 116)));
                foreach (var l in new[] { KnowledgeTheme.Label(t.Name, 18, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont), KnowledgeTheme.Label(t.Short, 15, KnowledgeTheme.Ink) })
                {
                    (l.HorizontalAlignment, l.AutowrapMode, l.CustomMinimumSize) = (HorizontalAlignment.Center, TextServer.AutowrapMode.WordSmart, new Vector2(TradeWidth - 8, 0));
                    card.AddChild(l);
                }
            }
        }
        foreach (var t in step.Tasks) box.AddChild(_tasks[t.Id] = Tickbox(t.Text, KnowledgeTheme.Ink));

        var foot = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkEnd | SizeFlags.Expand };
        foot.AddThemeConstantOverride("separation", 10);
        box.AddChild(foot);
        bool last = number == 0 || number == count;
        if (!last) foot.AddChild(Quiet("Passer le tutoriel", skip));
        foot.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _reopen = KnowledgeTheme.Button("Montrer");
        _reopen.Visible = false;
        _reopen.Pressed += () => _open?.Invoke();
        foot.AddChild(_reopen);
        // Une étape à accomplir avance seule ; on peut toujours la laisser de côté.
        if (step.Tasks.Count > 0) foot.AddChild(Quiet("Plus tard", next));
        else
        {
            var go = KnowledgeTheme.Button(step.Button, true, 20);
            go.Pressed += next;
            foot.AddChild(go);
        }
    }

    /// <summary>Texte où **deux étoiles** mettent en gras.</summary>
    public static RichTextLabel Rich(string text, int size, float width)
    {
        var parts = KnowledgeTheme.Esc(text).Split("**");
        var r = KnowledgeTheme.RichText(size);
        r.CustomMinimumSize = new Vector2(width, 0);
        r.MouseFilter = MouseFilterEnum.Ignore;
        r.AddThemeColorOverride("default_color", KnowledgeTheme.Ink);
        r.Text = string.Concat(parts.Select((p, k) => k % 2 == 1 ? $"[b]{p}[/b]" : p));
        return r;
    }

    public static CheckBox Tickbox(string text, Color color, int size = 18)
    {
        var c = new CheckBox { Text = text, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, Theme = WoodStyle.Theme };
        c.AddThemeFontSizeOverride("font_size", size);
        foreach (var s in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" }) c.AddThemeColorOverride(s, color);
        return c;
    }

    private static Button Quiet(string text, Action pressed)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
        b.AddThemeFontOverride("font", KnowledgeTheme.BodyFont);
        b.AddThemeFontSizeOverride("font_size", 16);
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        b.AddThemeColorOverride("font_color", KnowledgeTheme.InkSoft);
        foreach (var c in new[] { "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(c, KnowledgeTheme.Alert);
        b.Pressed += pressed;
        return b;
    }

    public void Tick(string task)
    {
        _tasks[task].SetPressedNoSignal(true);
        _tasks[task].AddThemeColorOverride("font_pressed_color", KnowledgeTheme.CertaintyColor("atteste"));
    }

    /// <summary>L'écran dont on parle a été fermé : un bouton le rouvre.</summary>
    public void OfferReopen(Action? open) => (_open, _reopen.Visible) = (open, open != null);

    /// <summary>À côté de l'élément montré, du côté où il y a la place ; sinon au centre, ou en bas pour laisser voir le chantier.</summary>
    public void Place(Rect2? target, Vector2 screen)
    {
        var size = GetCombinedMinimumSize();
        Size = size;
        Vector2 at;
        if (target is { } t)
        {
            var c = t.GetCenter() - size / 2;
            var tries = new[] { new Vector2(t.End.X + Gap, c.Y), new Vector2(t.Position.X - Gap - size.X, c.Y), new Vector2(c.X, t.Position.Y - Gap - size.Y), new Vector2(c.X, t.End.Y + Gap) };
            // Contre une barre du haut ou du bas, la bulle se met dessous ou dessus : à côté, elle couvrirait le reste de la barre.
            if (t.End.Y < screen.Y * 0.15f || t.Position.Y > screen.Y * 0.8f) Array.Reverse(tries);
            at = tries.Select(Inside).Where(p => !new Rect2(p, size).Intersects(t.Grow(8))).DefaultIfEmpty(Inside(screen / 2 - size / 2)).First();
        }
        else at = Inside(size.Y > 400 ? (screen - size) / 2 : new Vector2((screen.X - size.X) / 2, screen.Y - SiteDock.Tall - Gap - size.Y));
        Position = at.Round();
        if (Visible) return;
        Visible = true;
        Modulate = Colors.Transparent;
        CreateTween().TweenProperty(this, "modulate", Colors.White, 0.25);

        Vector2 Inside(Vector2 p) => p.Clamp(new Vector2(12, 12), (screen - size - new Vector2(12, 12)).Max(new Vector2(12, 12)));
    }
}

/// <summary>Premiers objectifs, sous la mini-carte : cochés à mesure, fermés d'un clic.</summary>
public partial class GoalCard : PanelContainer
{
    private readonly List<(string Id, CheckBox Box)> _lines = new();

    public GoalCard(List<GuideTask> goals, Action close)
    {
        Theme = WoodStyle.Theme;
        AddThemeStyleboxOverride("panel", WoodStyle.Panel(false, 14));
        (AnchorLeft, AnchorRight, GrowHorizontal) = (1, 1, GrowDirection.Begin);
        (OffsetLeft, OffsetRight, OffsetTop) = (-TombUi.Edge, -TombUi.Edge, MiniMap.Bottom + 34);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(268, 0) };
        box.AddThemeConstantOverride("separation", 5);
        AddChild(box);
        var head = new HBoxContainer();
        box.AddChild(head);
        WoodStyle.Caption(head, "Tes premiers objectifs", 18).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        TombUi.Step(head, "×", "Fermer cette liste", close);
        foreach (var g in goals)
        {
            var line = TutorialBubble.Tickbox(g.Text, WoodStyle.Text, 17);
            box.AddChild(line);
            _lines.Add((g.Id, line));
        }
    }

    /// <summary>Coche ce qui est fait et met en avant le prochain objectif ; vrai si tout est fait.</summary>
    public bool Update(Func<string, bool> done)
    {
        bool next = true;
        foreach (var (id, box) in _lines)
        {
            if (!box.ButtonPressed && done(id)) box.SetPressedNoSignal(true);
            box.AddThemeColorOverride("font_color", next && !box.ButtonPressed ? WoodStyle.Title : WoodStyle.Text);
            box.AddThemeColorOverride("font_pressed_color", new Color(WoodStyle.Soft, 0.6f));
            if (!box.ButtonPressed) next = false;
        }
        return _lines.TrueForAll(l => l.Box.ButtonPressed);
    }
}
