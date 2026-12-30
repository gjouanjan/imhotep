using System.Text;
using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>
/// Le panthéon du savoir : frise chronologique, familles, fiches des monuments, et articles sur les dieux et la vie.
/// Tout se remplit au fil des monuments achevés ; « Tout révéler » lève les secrets sans toucher à la progression.
/// </summary>
public partial class PantheonScreen : Control
{
    public Action? Closed;
    /// <summary>Un récit est choisi dans une fiche.</summary>
    public Action<string>? StoryChosen;
    /// <summary>Le livre animé d'une tombe est choisi ; vrai si « Tout révéler » l'ouvre en entier.</summary>
    public Action<string, bool>? BookChosen;

    private KnowledgeBase _kb = null!;
    private PantheonProgress _progress = null!;
    private bool _revealAll;
    private string _tab = "frise", _monument = "", _family = "", _article = "";

    private readonly Dictionary<string, Button> _tabs = new();
    private readonly Dictionary<string, Control> _pages = new();
    private Label _counter = null!;
    private TimelineView _timeline = null!;
    private FamilyTreeView _tree = null!;
    private Label _familyNote = null!;
    private VBoxContainer _familyList = null!, _monumentList = null!, _gallery = null!, _articleList = null!, _articleGallery = null!;
    private RichTextLabel _detail = null!, _sheet = null!, _legend = null!, _articleText = null!;
    private ScrollContainer _sheetScroll = null!, _listScroll = null!, _treeScroll = null!, _articleScroll = null!, _articleListScroll = null!;
    private PanelContainer _detailPanel = null!;
    private bool _focused;
    private ColorRect? _viewer;

    public void Init(KnowledgeBase kb, PantheonProgress progress) => (_kb, _progress) = (kb, progress);

    private bool Unlocked(string id) => _revealAll || _progress.IsUnlocked(id);
    private bool Revealed(string id) => _revealAll || _progress.IsRevealed(_kb, id);

    // ------------------------------------------------------------------ mise en page

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var bg = new ColorRect { Color = KnowledgeTheme.Papyrus, MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        root.AddChild(BuildHeader());

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 14);
        root.AddChild(margin);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        margin.AddChild(row);

        var pages = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(pages);
        pages.AddChild(_pages["frise"] = BuildTimeline());
        pages.AddChild(_pages["familles"] = BuildFamilies());
        pages.AddChild(_pages["monuments"] = BuildMonuments());
        pages.AddChild(_pages["articles"] = BuildArticles());

        _detailPanel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 18);
        _detailPanel.CustomMinimumSize = new Vector2(350, 0);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _detail = KnowledgeTheme.RichText(18);
        _detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _detail.MetaClicked += OnLink;
        scroll.AddChild(_detail);
        _detailPanel.AddChild(scroll);
        row.AddChild(_detailPanel);

        _family = _kb.Families[0].Id;
        _article = _kb.Articles[0].Id;
        _monument = _kb.Catalogue.First(m => m.HasSheet).Id;
        ShowTab("frise");
    }

    private Control BuildHeader()
    {
        var header = new StarryPanel { CustomMinimumSize = new Vector2(0, 74) };
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 14);
        header.AddChild(margin);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        margin.AddChild(row);

        // Fond uni sous les textes : les étoiles ne doivent pas gêner la lecture.
        var plate = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        plate.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Night, KnowledgeTheme.Night, 0, 8));
        var names = new HBoxContainer();
        names.AddThemeConstantOverride("separation", 18);
        names.AddChild(KnowledgeTheme.Label("Panthéon du savoir", 30, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont));
        _counter = KnowledgeTheme.Label("", 17, KnowledgeTheme.Papyrus);
        _counter.VerticalAlignment = VerticalAlignment.Center;
        names.AddChild(_counter);
        plate.AddChild(names);
        row.AddChild(plate);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        foreach (var (id, label) in new[] { ("frise", "Frise du temps"), ("familles", "Familles"), ("monuments", "Monuments"), ("articles", "Dieux et savoirs") })
        {
            var b = _tabs[id] = KnowledgeTheme.Button(label);
            b.ToggleMode = true;
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.Pressed += () => ShowTab(id);
            row.AddChild(b);
        }
        row.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0) });
        var reveal = KnowledgeTheme.Button("Tout révéler", size: 16);
        reveal.ToggleMode = true;
        reveal.TooltipText = "Affiche tout le savoir sans attendre. Ta progression reste enregistrée.";
        reveal.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        reveal.Toggled += on => { _revealAll = on; Refresh(); };
        reveal.Visible = _progress.Completed.Count < _kb.Catalogue.Count;
        row.AddChild(reveal);
        var close = KnowledgeTheme.Button("Fermer", size: 16);
        close.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
        return header;
    }

    private Control BuildTimeline()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        _timeline = new TimelineView { SizeFlagsVertical = SizeFlags.ExpandFill };
        _timeline.Init(_kb, Unlocked, Revealed);
        _timeline.MonumentPicked = ShowMonumentDetail;
        _timeline.PersonPicked = ShowPersonDetail;
        void Zoom(string label, float a, float b)
        {
            var z = KnowledgeTheme.Button(label, size: 16);
            z.Pressed += () => _timeline.Focus(a, b);
            bar.AddChild(z);
        }
        Zoom("Toute l'histoire", -3200, 450);
        foreach (var id in new[] { "ancien_empire", "moyen_empire", "nouvel_empire", "ptolemaique" })
        {
            var p = _kb.Periods.First(x => x.Id == id);
            Zoom(p.Name, p.Start, p.End);
        }
        bar.AddChild(KnowledgeTheme.Label("Molette : zoomer.  Glisser : voyager dans le temps.", 16, KnowledgeTheme.InkSoft));
        box.AddChild(bar);
        box.AddChild(_timeline);
        return box;
    }

    private Control BuildFamilies()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        _familyList = new VBoxContainer { CustomMinimumSize = new Vector2(200, 0) };
        _familyList.AddThemeConstantOverride("separation", 6);
        row.AddChild(_familyList);
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 8);
        _familyNote = KnowledgeTheme.Label("", 18, KnowledgeTheme.Ink, KnowledgeTheme.ItalicFont, true);
        box.AddChild(_familyNote);
        _treeScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _tree = new FamilyTreeView();
        _tree.Init(_kb, Revealed);
        _tree.PersonPicked = ShowPersonDetail;
        _treeScroll.AddChild(_tree);
        box.AddChild(_treeScroll);
        var legend = _legend = KnowledgeTheme.RichText(16);
        legend.Text = $"[color=#{KnowledgeTheme.Border.ToHtml(false)}]━━[/color] attesté     [color=#{KnowledgeTheme.Border.ToHtml(false)}]╸╸╸[/color] admis, non prouvé     [color=#{KnowledgeTheme.Alert.ToHtml(false)}]·····[/color] discuté     [color=#{KnowledgeTheme.GoldDark.ToHtml(false)}]══[/color] mariage";
        box.AddChild(legend);
        row.AddChild(box);
        return row;
    }

    private Control BuildMonuments() => Reader(330, out _listScroll, out _monumentList, out _sheetScroll, out _sheet, out _gallery);
    private Control BuildArticles() => Reader(260, out _articleListScroll, out _articleList, out _articleScroll, out _articleText, out _articleGallery);

    /// <summary>Une liste à gauche, un texte à lire, et ses images à droite.</summary>
    private Control Reader(int listWidth, out ScrollContainer listScroll, out VBoxContainer list, out ScrollContainer textScroll, out RichTextLabel text, out VBoxContainer gallery)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        listScroll = new ScrollContainer { CustomMinimumSize = new Vector2(listWidth, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        listScroll.AddChild(list);
        row.AddChild(listScroll);
        var panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 26);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        textScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var content = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 28);
        text = KnowledgeTheme.RichText(19);
        // Largeur de ligne confortable à lire, même sur un écran large.
        text.CustomMinimumSize = new Vector2(700, 0);
        text.MetaClicked += OnLink;
        content.AddChild(text);
        gallery = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gallery.AddThemeConstantOverride("separation", 18);
        content.AddChild(gallery);
        textScroll.AddChild(content);
        panel.AddChild(textScroll);
        row.AddChild(panel);
        return row;
    }

    // ------------------------------------------------------------------ navigation

    /// <summary>Ouvre un onglet, et si besoin une famille, un monument ou une période.</summary>
    public void Go(string tab, string id = "")
    {
        if (tab == "monuments" && _kb.Entry(id) != null) _monument = id;
        if (tab == "articles" && _kb.Article(id) != null) _article = id;
        if (tab == "familles" && _kb.Families.Any(f => f.Id == id)) _family = id;
        ShowTab(_pages.ContainsKey(tab) ? tab : "frise");
        if (tab == "frise" && _kb.Periods.FirstOrDefault(p => p.Id == id) is { } p) { _focused = true; _timeline.Focus(p.Start, p.End); }
    }

    private void ShowTab(string id)
    {
        _tab = id;
        foreach (var (k, page) in _pages) page.Visible = k == id;
        foreach (var (k, b) in _tabs) b.SetPressedNoSignal(k == id);
        _detailPanel.Visible = id is not ("monuments" or "articles");
        Refresh();
    }

    public override void _Process(double delta)
    {
        // Le premier cadrage attend que la mise en page ait donné sa taille à la frise.
        if (_focused || !IsVisibleInTree() || _tab != "frise" || _timeline.Size.X < 200) return;
        _focused = true;
        var last = _progress.Completed.Count > 0 ? _kb.Entry(_progress.Completed[^1]) : null;
        if (last == null || _progress.Completed.Count > 12) _timeline.ShowAll();
        else _timeline.Focus(last.Start - 130, last.Start + 260);
    }

    public void Refresh()
    {
        int monuments = _kb.Catalogue.Count(m => _progress.IsUnlocked(m.Id)), people = _kb.People.Count(p => _progress.IsRevealed(_kb, p.Id));
        _counter.Text = $"{monuments} / {_kb.Catalogue.Count} monuments   ·   {people} / {_kb.People.Count} personnages";
        _timeline.QueueRedraw();
        RefreshFamilies();
        RefreshMonuments();
        RefreshArticles();
        if (_tab is not ("monuments" or "articles")) ShowWelcome();
    }

    private static void Clear(Node n)
    {
        foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); }
    }

    private void RefreshFamilies()
    {
        Clear(_familyList);
        foreach (var f in _kb.Families)
        {
            var b = KnowledgeTheme.Button($"{f.Name}\n{f.Cells.Keys.Count(Revealed)} / {f.Cells.Count}", size: 17);
            b.ToggleMode = true;
            b.ButtonPressed = f.Id == _family;
            b.Alignment = HorizontalAlignment.Left;
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.Pressed += () => { _family = f.Id; _tree.Selected = ""; _treeScroll.ScrollHorizontal = _treeScroll.ScrollVertical = 0; Refresh(); };
            _familyList.AddChild(b);
        }
        var current = _kb.Families.First(f => f.Id == _family);
        _familyNote.Text = current.Note;
        _tree.Show(current);
        _legend.Visible = current.Cells.Keys.Any(id => _kb.Person(id)!.Links().Any());
    }

    private void RefreshMonuments()
    {
        Clear(_monumentList);
        Period? shown = null;
        Button? selected = null;
        foreach (var m in _kb.Catalogue)
        {
            var period = _kb.Periods.Last(p => m.Start >= p.Start);
            if (period != shown) _monumentList.AddChild(KnowledgeTheme.Label(period.Name, 19, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
            shown = period;
            var b = KnowledgeTheme.Button(m.Name, size: 16);
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            b.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            b.TooltipText = m.Name;
            b.ToggleMode = true;
            b.ButtonPressed = m.Id == _monument;
            if (!Unlocked(m.Id))
            {
                b.AddThemeStyleboxOverride("normal", KnowledgeTheme.Box(KnowledgeTheme.PapyrusDark, KnowledgeTheme.InkSoft, 1, 8));
                b.AddThemeColorOverride("font_color", KnowledgeTheme.InkSoft);
            }
            b.Pressed += () => { _monument = m.Id; _sheetScroll.ScrollVertical = 0; RefreshMonuments(); };
            _monumentList.AddChild(b);
            if (m.Id == _monument) selected = b;
        }
        Reveal(_listScroll, selected);
        ShowSheet(_kb.Entry(_monument)!);
    }

    private void RefreshArticles()
    {
        Clear(_articleList);
        Button? selected = null;
        foreach (var (group, title) in Article.Groups)
        {
            _articleList.AddChild(KnowledgeTheme.Label(title, 19, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
            foreach (var a in _kb.Articles.Where(a => a.Group == group))
            {
                var b = KnowledgeTheme.Button(a.Name, size: 16);
                b.Alignment = HorizontalAlignment.Left;
                b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                b.ToggleMode = true;
                b.ButtonPressed = a.Id == _article;
                b.Pressed += () => { _article = a.Id; _articleScroll.ScrollVertical = 0; RefreshArticles(); };
                _articleList.AddChild(b);
                if (a.Id == _article) selected = b;
            }
        }
        Reveal(_articleListScroll, selected);
        ShowArticle(_kb.Article(_article)!);
    }

    /// <summary>Fait défiler la liste jusqu'au bouton choisi ; il n'existe plus si elle a été reconstruite entre-temps.</summary>
    private static void Reveal(ScrollContainer scroll, Button? selected) =>
        Callable.From(() => { if (IsInstanceValid(selected) && selected!.IsInsideTree()) scroll.EnsureControlVisible(selected); }).CallDeferred();

    private void OnLink(Variant meta)
    {
        var parts = meta.AsString().Split(':');
        if (parts[0] == "recit") { StoryChosen?.Invoke(parts[1]); return; }
        if (parts[0] == "article") { Go("articles", parts[1]); _articleScroll.ScrollVertical = 0; return; }
        if (parts[0] == "monument") { Go("monuments", parts[1]); _sheetScroll.ScrollVertical = 0; return; }
        Go("familles", _kb.Families.First(f => f.Cells.ContainsKey(parts[1])).Id);
        _tree.Selected = parts[1];
        ShowPersonDetail(parts[1]);
    }

    // ------------------------------------------------------------------ contenus

    private static string Color(Color c, string s) => $"[color=#{c.ToHtml(false)}]{s}[/color]";
    private static string Esc(string s) => KnowledgeTheme.Esc(s);
    private string PersonLink(string id) => Revealed(id) ? $"[url=personne:{id}]{Color(KnowledgeTheme.GoldDark, $"[b]{Esc(_kb.Person(id)!.Name)}[/b]")}[/url]" : Color(KnowledgeTheme.InkSoft, "personnage à découvrir");
    private static string MonumentLink(CatalogueEntry m) => $"[url=monument:{m.Id}]{Color(KnowledgeTheme.GoldDark, $"[b]{Esc(m.Name)}[/b]")}[/url]";

    private void ShowWelcome()
    {
        _detail.Text = _progress.Completed.Count == 0 && !_revealAll
            ? KnowledgeTheme.Heading("Tout reste à écrire") + "\n\nChaque monument achevé prend sa place sur la frise. Il révèle ceux qui l'ont voulu, bâti et retrouvé.\n\nLes cercles vides sont les monuments qui t'attendent."
            : KnowledgeTheme.Heading("Explore ton panthéon") + "\n\nChoisis un monument ou un personnage pour lire son histoire.\n\nLes cercles vides et les cartes marquées « ? » se révéleront avec tes prochains chantiers.";
    }

    private void ShowMonumentDetail(string id)
    {
        var m = _kb.Entry(id)!;
        var t = new StringBuilder(KnowledgeTheme.Heading(m.Name)).Append('\n').Append(Color(KnowledgeTheme.InkSoft, $"{Esc(m.Place)}, {KnowledgeBase.FormatSpan(m.Start, m.End)}")).Append("\n\n");
        if (_kb.Sheet(id) is { } s) t.Append($"[i]{Esc(s.Context.Hook)}[/i]\n\n");
        if (Unlocked(id)) t.Append("Personnages liés : ").Append(string.Join(", ", m.People.Select(PersonLink))).Append(".\n\n");
        else t.Append("Achève ce monument pour révéler sa découverte, son histoire et ses personnages.\n\n");
        t.Append($"[url=monument:{id}]{Color(KnowledgeTheme.GoldDark, "[b]Ouvrir la fiche[/b]")}[/url]");
        _detail.Text = t.ToString();
    }

    private void ShowPersonDetail(string id)
    {
        var p = _kb.Person(id)!;
        var from = _kb.MonumentsOf(id).ToList();
        if (!Revealed(id))
        {
            _detail.Text = KnowledgeTheme.Heading("Personnage à découvrir") + "\n\nIl se révélera quand tu auras achevé l'un de ces monuments :\n\n" + string.Join("\n", from.Select(MonumentLink));
            return;
        }
        var t = new StringBuilder(KnowledgeTheme.Heading(p.Name)).Append('\n').Append(Color(KnowledgeTheme.InkSoft, $"{Esc(p.Title)}\n{p.DisplayDates}")).Append("\n\n").Append(Esc(p.Summary)).Append("\n\n");
        void Relation(string label, IEnumerable<Link> links)
        {
            var list = links.ToList();
            if (list.Count == 0) return;
            t.Append(label).Append(" : ").Append(string.Join(", ", list.Select(l => PersonLink(l.Id) + (l.Certainty == "atteste" ? "" : Color(KnowledgeTheme.CertaintyColor(l.Certainty), l.Certainty == "discute" ? " (discuté)" : " (probable)"))))).Append('\n');
        }
        Relation("Père", p.Father == null ? Array.Empty<Link>() : new[] { p.Father });
        Relation("Mère", p.Mother == null ? Array.Empty<Link>() : new[] { p.Mother });
        // Un mariage n'est écrit que d'un côté dans les données : on le lit dans les deux sens.
        Relation("Conjoint", p.Spouses.Concat(_kb.People.SelectMany(o => o.Spouses.Where(s => s.Id == id).Select(s => new Link { Id = o.Id, Certainty = s.Certainty }))).DistinctBy(l => l.Id));
        Relation("Enfants", _kb.People.SelectMany(c => new[] { c.Father, c.Mother }.Where(l => l?.Id == id).Select(l => new Link { Id = c.Id, Certainty = l!.Certainty })));
        t.Append("\nMonuments liés :\n").Append(string.Join("\n", from.Select(MonumentLink)));
        _detail.Text = t.ToString();
    }

    private void ShowSheet(CatalogueEntry m)
    {
        Clear(_gallery);
        var s = _kb.Sheet(m.Id);
        bool open = Unlocked(m.Id);
        var t = new StringBuilder($"{KnowledgeTheme.TitleTag}[font_size=36]{Esc(m.Name)}[/font_size][/font]\n");
        t.Append(Color(KnowledgeTheme.InkSoft, $"{Esc(m.Place)}, {KnowledgeBase.FormatSpan(m.Start, m.End)}")).Append("\n\n");
        if (_kb.Book(m.Id) != null)
        {
            var book = KnowledgeTheme.Button("Ouvrir le livre animé", true, 20);
            book.TooltipText = "Le roi, la visite à la lampe, l'histoire de la tombe et le voyage de la momie.";
            book.Pressed += () => BookChosen?.Invoke(m.Id, Unlocked(m.Id));
            _gallery.AddChild(book);
        }
        if (s == null)
        {
            t.Append("La fiche complète de ce monument n'est pas encore écrite. Sa place sur la frise et ses personnages sont déjà prêts.\n\n");
            if (open) t.Append(KnowledgeTheme.Heading("Personnages")).Append('\n').Append(string.Join(", ", m.People.Select(PersonLink)));
            _sheet.Text = t.ToString();
            return;
        }

        t.Append($"[i][font_size=23]{Color(KnowledgeTheme.GoldDark, Esc(s.Context.Hook))}[/font_size][/i]\n\n");
        t.Append(KnowledgeTheme.Heading("Pourquoi ce monument ?")).Append('\n').Append(string.Join("\n\n", s.Context.Paragraphs.Select(Esc))).Append("\n\n");
        if (!open)
        {
            t.Append(KnowledgeTheme.Heading("La suite t'attend")).Append("\nAchève ce monument pour révéler sa découverte, son histoire et ses personnages.");
            _sheet.Text = t.ToString();
            return;
        }
        void Milestones(string title, List<MonumentSheet.Milestone> list)
        {
            t.Append(KnowledgeTheme.Heading(title)).Append('\n');
            foreach (var e in list) t.Append($"{Color(KnowledgeTheme.GoldDark, Esc(e.DisplayDate))}  [b]{Esc(e.Title)}[/b]\n{Esc(e.Text)}\n\n");
        }
        Milestones("Sa découverte", s.Discovery);
        Milestones("Son histoire", s.History);
        foreach (var story in _kb.Stories.Where(x => x.Monuments.Contains(m.Id)))
            t.Append($"[url=recit:{story.Id}]{Color(KnowledgeTheme.GoldDark, $"[b]Lire le récit : {Esc(story.Title)}[/b]")}[/url]\n\n");
        Known(t, s.Knowledge);
        var read = _kb.Articles.Where(a => a.Monuments.Contains(m.Id)).ToList();
        if (read.Count > 0) t.Append('\n').Append(KnowledgeTheme.Heading("À lire aussi")).Append('\n').Append(string.Join(", ", read.Select(a => $"[url=article:{a.Id}]{Color(KnowledgeTheme.GoldDark, $"[b]{Esc(a.Name)}[/b]")}[/url]"))).Append('\n');
        t.Append('\n').Append(KnowledgeTheme.Heading("Personnages")).Append('\n').Append(string.Join(", ", m.People.Select(PersonLink))).Append("\n\n");
        t.Append(KnowledgeTheme.Heading("Sources")).Append($"\n[font_size=16]{string.Join("\n", s.Sources.Select(Esc))}[/font_size]");
        _sheet.Text = t.ToString();

        AddFacts(_gallery, s.Facts);
        foreach (var id in s.Images) AddImage(_kb.Image(id)!);
    }

    private static void Known(StringBuilder t, IEnumerable<MonumentSheet.KnowledgePoint> points)
    {
        t.Append(KnowledgeTheme.Heading("Ce que l'on sait vraiment")).Append('\n');
        foreach (var k in points) t.Append($"{Color(KnowledgeTheme.CertaintyColor(k.Certainty), $"[b]{KnowledgeTheme.CertaintyLabel(k.Certainty)}.[/b]")} {Esc(k.Text)}\n");
    }

    private static void AddFacts(VBoxContainer gallery, Dictionary<string, string> list)
    {
        if (list.Count == 0) return;
        var facts = new PanelContainer();
        facts.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Papyrus, KnowledgeTheme.Border, 1, 16));
        var box = new VBoxContainer();
        box.AddChild(KnowledgeTheme.Label("Repères", 24, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        foreach (var (k, v) in list)
        {
            box.AddChild(KnowledgeTheme.Label(k, 16, KnowledgeTheme.InkSoft));
            box.AddChild(KnowledgeTheme.Label(v, 18, KnowledgeTheme.Ink, KnowledgeTheme.BoldFont, true));
        }
        facts.AddChild(box);
        gallery.AddChild(facts);
    }

    private void ShowArticle(Article a)
    {
        Clear(_articleGallery);
        var t = new StringBuilder($"{KnowledgeTheme.TitleTag}[font_size=36]{Esc(a.Name)}[/font_size][/font]\n");
        if (a.Signs.Length > 0) t.Append($"[img=0x46]res://data/savoir/illustrations/signes_{a.Id}.webp[/img]\n");
        t.Append($"\n[i][font_size=23]{Color(KnowledgeTheme.GoldDark, Esc(a.Hook))}[/font_size][/i]\n\n");
        t.Append(string.Join("\n\n", a.Paragraphs.Select(Esc))).Append("\n\n");
        Known(t, a.Knowledge);
        var built = a.Monuments.Select(id => _kb.Entry(id)!).ToList();
        if (built.Count > 0) t.Append('\n').Append(KnowledgeTheme.Heading("Où le retrouver")).Append('\n').Append(string.Join(", ", built.Select(MonumentLink))).Append('\n');
        t.Append('\n').Append(KnowledgeTheme.Heading("Sources")).Append($"\n[font_size=16]{string.Join("\n", a.Sources.Select(Esc))}[/font_size]");
        _articleText.Text = t.ToString();
        for (int n = 0; n < a.Pictures.Count; n++)
        {
            AddDrawing(a.Pictures[n], n == 0 ? 470 : 260);
            if (n == 0) AddFacts(_articleGallery, a.Facts);
        }
    }

    /// <summary>Un dessin du jeu, sur fond transparent ; un clic l'agrandit.</summary>
    private void AddDrawing(Article.Picture p, int height)
    {
        var tex = GD.Load<Texture2D>($"res://data/savoir/illustrations/{p.File}.webp");
        if (tex == null) return;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        var picture = new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(0, height),
            MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Cliquer pour agrandir",
        };
        picture.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ShowViewer(tex, p.Title, "Dessin du jeu, d'après la bible graphique d'Imhotep"); };
        box.AddChild(picture);
        var label = KnowledgeTheme.Label(p.Title, 17, KnowledgeTheme.Ink, KnowledgeTheme.ItalicFont, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(label);
        _articleGallery.AddChild(box);
    }

    private void AddImage(ArchiveImage i)
    {
        var tex = GD.Load<Texture2D>($"res://data/savoir/images/{i.File}");
        if (tex == null) return;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        var picture = new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Pass,
            MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Cliquer pour agrandir",
        };
        // La hauteur suit la largeur de la colonne, sans dépasser celle d'un écran.
        picture.Resized += () => picture.CustomMinimumSize = new Vector2(0, Mathf.Min(picture.Size.X * tex.GetHeight() / tex.GetWidth(), 520));
        picture.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ShowViewer(tex, Caption(i), $"{i.Author}. {i.Licence}. Source : {new Uri(i.Source).Host}");
        };
        box.AddChild(picture);
        box.AddChild(KnowledgeTheme.Label(Caption(i), 17, KnowledgeTheme.Ink, KnowledgeTheme.ItalicFont, true));
        box.AddChild(KnowledgeTheme.Label($"{i.Author}. {i.Licence}.", 15, KnowledgeTheme.InkSoft, wrap: true));
        _gallery.AddChild(box);
    }

    private static string Caption(ArchiveImage i) => i.Title + (i.Date.Length > 0 ? $", {i.Date}" : "");

    /// <summary>Affiche l'image en grand ; un clic ou Échap la referme.</summary>
    private void ShowViewer(Texture2D tex, string caption, string credit)
    {
        CloseViewer();
        _viewer = new ColorRect { Color = new Color(KnowledgeTheme.Night, 0.94f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_viewer);
        _viewer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _viewer.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) CloseViewer();
        };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _viewer.AddChild(column);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 24);
        column.AddChild(new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill,
        });
        void Line(string text, int size, Color color)
        {
            var label = KnowledgeTheme.Label(text, size, color, wrap: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            column.AddChild(label);
        }
        Line(caption, 22, KnowledgeTheme.Papyrus);
        Line(credit, 16, new Color(KnowledgeTheme.Papyrus, 0.75f));
    }

    /// <summary>Referme l'image agrandie ; renvoie faux s'il n'y en avait pas.</summary>
    public bool CloseViewer()
    {
        if (_viewer == null) return false;
        _viewer.QueueFree();
        _viewer = null;
        return true;
    }
}
