using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>
/// Guide du bâtisseur : une page illustrée par sujet, avec des numéros posés sur les captures. S'ouvre partout (touche H)
/// et met le jeu en pause. Une seule image est en mémoire à la fois.
/// </summary>
public partial class GuideScreen : CanvasLayer
{
    private const string NodeName = "Guide";
    private const int PageWidth = 860, PageHeight = 770;
    /// <summary>Ce que le panneau prend en plus de la page : le cadre de bois et la rangée de boutons.</summary>
    private const int Around = 112;
    private ScrollContainer _list = null!, _sheet = null!;
    private readonly List<Button> _chapters = new();
    private VBoxContainer _page = null!;
    private Button _previous = null!, _next = null!;
    private int _shown;
    private bool _wasPaused;

    /// <param name="page">Identifiant de la page, la première à défaut.</param>
    public static void Open(SceneTree tree, string page = "")
    {
        if (tree.Root.HasNode(NodeName)) return;
        Sounds.Interface("ouvrir");
        tree.Root.AddChild(new GuideScreen { Name = NodeName, Layer = 70, ProcessMode = ProcessModeEnum.Always, _shown = Math.Max(0, Tutorial.Book.Pages.FindIndex(p => p.Id == page)) });
    }

    public override void _Ready()
    {
        _wasPaused = GetTree().Paused;
        GetTree().Paused = true;
        var veil = new ColorRect { Color = new Color("140a04", 0.62f), MouseFilter = Control.MouseFilterEnum.Stop };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(veil);
        var frame = HudFrame.On(this);
        frame.Theme = WoodStyle.Theme;
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        frame.AddChild(center);
        var wood = new PanelContainer();
        wood.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 20));
        center.AddChild(wood);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        wood.AddChild(row);

        var left = new VBoxContainer();
        row.AddChild(left);
        WoodStyle.Caption(left, "Guide du bâtisseur", 24);
        // Au-delà d'une vingtaine de pages, la liste défile au lieu de pousser le panneau hors de l'écran.
        _list = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        left.AddChild(_list);
        var index = new VBoxContainer { CustomMinimumSize = new Vector2(262, 0) };
        index.AddThemeConstantOverride("separation", 4);
        _list.AddChild(index);
        for (int k = 0; k < Tutorial.Book.Pages.Count; k++)
        {
            int page = k;
            var b = TombUi.Button(index, Tutorial.Book.Pages[k].Title, () => Show(page));
            (b.ToggleMode, b.Alignment) = (true, HorizontalAlignment.Left);
            _chapters.Add(b);
        }

        var side = new VBoxContainer();
        side.AddThemeConstantOverride("separation", 12);
        row.AddChild(side);
        var paper = new PanelContainer { CustomMinimumSize = new Vector2(0, PageHeight), ClipContents = true };
        paper.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.PapyrusLight, new Color("3a2012"), 3, 3));
        side.AddChild(paper);
        _page = new VBoxContainer();
        _page.AddThemeConstantOverride("separation", 0);
        // Une page plus longue que le papier défile : les boutons du bas restent toujours à l'écran. La place de l'ascenseur est
        // gardée sur toutes les pages, pour que le panneau ne change pas de largeur de l'une à l'autre.
        _sheet = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        paper.AddChild(_sheet);
        _sheet.AddChild(_page);
        void Fit() => paper.CustomMinimumSize = new Vector2(0, Math.Clamp(frame.Size.Y - Around, 200, PageHeight));
        frame.Resized += Fit;
        Fit();
        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 10);
        side.AddChild(foot);
        _previous = TombUi.Button(foot, "Page précédente", () => Show(_shown - 1));
        _next = TombUi.Button(foot, "Page suivante", () => Show(_shown + 1));
        foot.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var close = WoodStyle.Carve(new Button { Text = "Fermer le guide", FocusMode = Control.FocusModeEnum.None }, true);
        close.Pressed += Close;
        foot.AddChild(close);
        Show(_shown);
    }

    private void Show(int page)
    {
        _shown = Math.Clamp(page, 0, _chapters.Count - 1);
        for (int k = 0; k < _chapters.Count; k++) _chapters[k].SetPressedNoSignal(k == _shown);
        Callable.From(() => _list.EnsureControlVisible(_chapters[_shown])).CallDeferred();
        (_previous.Disabled, _next.Disabled) = (_shown == 0, _shown == _chapters.Count - 1);
        _sheet.ScrollVertical = 0;
        foreach (var c in _page.GetChildren()) { _page.RemoveChild(c); c.QueueFree(); }

        var p = Tutorial.Book.Pages[_shown];
        if (p.Trades.Count > 0) { ShowTrades(p); return; }
        const int high = PageWidth * 9 / 16;
        var image = new TextureRect
        {
            Texture = Tutorial.Picture(p.Image), CustomMinimumSize = new Vector2(PageWidth, high), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        _page.AddChild(image);
        for (int k = 0; k < p.Marks.Count; k++)
        {
            var dot = Number(k + 1, 34);
            dot.Position = new Vector2(p.Marks[k].X * PageWidth, p.Marks[k].Y * high) - dot.CustomMinimumSize / 2;
            image.AddChild(dot);
        }

        var margin = new MarginContainer();
        foreach (var (name, m) in new[] { ("left", 26), ("right", 26), ("top", 12), ("bottom", 10) }) margin.AddThemeConstantOverride($"margin_{name}", m);
        _page.AddChild(margin);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        margin.AddChild(box);
        box.AddChild(KnowledgeTheme.Label(p.Title, 28, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        box.AddChild(TutorialBubble.Rich(p.Text, 18, PageWidth - 60));
        if (p.Marks.Count == 0) return;
        var legend = new GridContainer { Columns = 2 };
        legend.AddThemeConstantOverride("h_separation", 24);
        legend.AddThemeConstantOverride("v_separation", 5);
        box.AddChild(legend);
        for (int k = 0; k < p.Marks.Count; k++)
        {
            var line = new HBoxContainer { CustomMinimumSize = new Vector2((PageWidth - 90) / 2, 0) };
            line.AddThemeConstantOverride("separation", 9);
            line.AddChild(Number(k + 1, 26));
            line.AddChild(KnowledgeTheme.Label(p.Marks[k].Text, 17, KnowledgeTheme.Ink));
            legend.AddChild(line);
        }
    }

    /// <summary>Un métier par fiche : sa silhouette, à quoi il sert, quand lui donner des hommes.</summary>
    private void ShowTrades(GuidePage p)
    {
        const int figure = 126, card = (PageWidth - 52 - 18) / 2;
        var margin = new MarginContainer();
        foreach (var (name, m) in new[] { ("left", 26), ("right", 26), ("top", 14), ("bottom", 10) }) margin.AddThemeConstantOverride($"margin_{name}", m);
        _page.AddChild(margin);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        margin.AddChild(box);
        box.AddChild(KnowledgeTheme.Label(p.Title, 28, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 12);
        box.AddChild(grid);
        foreach (var name in p.Trades)
        {
            var t = Tutorial.Book.Trades[name];
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(card, 150) };
            row.AddThemeConstantOverride("separation", 12);
            grid.AddChild(row);
            var frame = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
            frame.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(new Color("e6d3a8"), KnowledgeTheme.GoldDark, 1, 5, 4));
            row.AddChild(frame);
            frame.AddChild(Tutorial.Figure(name, new Vector2(figure, 138)));
            var words = new VBoxContainer();
            words.AddThemeConstantOverride("separation", 3);
            row.AddChild(words);
            words.AddChild(KnowledgeTheme.Label(t.Name, 20, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont));
            words.AddChild(TutorialBubble.Rich(t.Purpose, 16, card - figure - 24));
            words.AddChild(TutorialBubble.Rich($"**{t.When}**", 16, card - figure - 24));
        }
    }

    private static Control Number(int n, int size)
    {
        var dot = new PanelContainer { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var disc = KnowledgeTheme.Box(new Color("1f8480"), new Color("fff1d0"), 2, 0, size / 2);
        (disc.ShadowColor, disc.ShadowSize) = (new Color("140a04", 0.6f), size / 9);
        dot.AddThemeStyleboxOverride("panel", disc);
        var l = KnowledgeTheme.Label(n.ToString(), size * 5 / 9, new Color("fff6df"), KnowledgeTheme.TitleFont);
        (l.HorizontalAlignment, l.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        dot.AddChild(l);
        return dot;
    }

    private void Close()
    {
        GetTree().Paused = _wasPaused;
        Sounds.Interface("fermer");
        QueueFree();
        Name = "GuideFermé"; // la place est libre tout de suite
    }

    /// <summary>Fait défiler la page ; faux si elle est déjà au bout.</summary>
    private bool Scroll(float by)
    {
        int before = _sheet.ScrollVertical;
        _sheet.ScrollVertical = before + (int)by;
        return _sheet.ScrollVertical != before;
    }

    /// <summary>Le guide prend tout le clavier : rien ne doit bouger derrière lui.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey key) return;
        GetViewport().SetInputAsHandled();
        if (!key.Pressed) return;
        // Haut, bas et espace lisent d'abord la page jusqu'au bout ; ils ne la tournent qu'ensuite.
        if (key.Keycode is Key.Down or Key.Pagedown or Key.Space && Scroll(key.Keycode == Key.Down ? 90 : _sheet.Size.Y * 0.8f)) return;
        if (key.Keycode is Key.Up or Key.Pageup && Scroll(key.Keycode == Key.Up ? -90 : -_sheet.Size.Y * 0.8f)) return;
        if (key.Echo) return;
        switch (key.Keycode)
        {
            case Key.Escape or Key.H: Close(); break;
            case Key.Right or Key.Down or Key.Pagedown or Key.Enter or Key.Space: Show(_shown + 1); break;
            case Key.Left or Key.Up or Key.Pageup: Show(_shown - 1); break;
        }
    }
}
