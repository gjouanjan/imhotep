using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// La frise du temps, sous la carte d'Égypte : les monuments du plus ancien au plus récent. Choisir l'un d'eux déplace la carte ;
/// cliquer sur la carte déplace la frise. À gauche, sa fiche et le bouton qui ouvre la découverte.
/// </summary>
public partial class CampaignMapHud : CanvasLayer
{
    private const float PanelWidth = 420, InnerWidth = 340, CardWidth = 118, CardHeight = 154;

    private static readonly Dictionary<string, string> Short = new()
    {
        ["djeser"] = "Djéser", ["rhomboidale"] = "Rhomboïdale", ["pyramide_rouge"] = "Rouge", ["kheops"] = "Khéops", ["khephren"] = "Khéphren", ["sphinx"] = "Sphinx", ["mykerinos"] = "Mykérinos",
        ["kv20"] = "Hatchepsout", ["kv34"] = "Thoutmosis III", ["kv35"] = "Amenhotep II", ["wv22"] = "Amenhotep III", ["kv62"] = "Toutânkhamon", ["kv57"] = "Horemheb", ["karnak_hypostyle"] = "Karnak",
        ["kv17"] = "Séthi Ier", ["louxor"] = "Louxor", ["abou_simbel"] = "Abou Simbel", ["ramesseum"] = "Ramesséum", ["kv7"] = "Ramsès II", ["kv11"] = "Ramsès III", ["kv9"] = "Ramsès VI",
    };

    private CampaignMap _map = null!;
    private HudFrame _frame = null!;
    private Control _names = null!, _line = null!;
    private Label _site = null!, _monument = null!, _facts = null!, _context = null!, _status = null!;
    private PanelContainer _sitePanel = null!;
    private TextureRect _image = null!;
    private Button _action = null!, _again = null!, _return = null!, _notebook = null!;
    private ScrollContainer _scroll = null!;
    private readonly Dictionary<string, Button> _cards = new();
    private readonly List<Control> _panels = new();
    private StoryNotebook? _open;

    public void Init(CampaignMap map) => _map = map;

    public bool MouseOverPanel => _open != null || GetViewport().GetMousePosition() is var m && _panels.Any(p => p.Visible && p.GetGlobalRect().HasPoint(m));

    public override void _Ready()
    {
        _frame = HudFrame.On(this);
        _names = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MapStyle.Theme };
        _names.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _names.Draw += DrawNames;
        _frame.AddChild(_names);
        BuildCard();
        BuildMenu();
        BuildLine();
    }

    private static Label Text(Node parent, int size, Color? color = null, bool wrap = false)
    {
        var l = new Label();
        l.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(InnerWidth, 0); }
        parent.AddChild(l);
        return l;
    }

    private PanelContainer Panel(StyleBox style)
    {
        var p = new PanelContainer { Theme = MapStyle.Theme };
        p.AddThemeStyleboxOverride("panel", style);
        _frame.AddChild(p);
        _panels.Add(p);
        return p;
    }

    private static Button Add(Node parent, string text, Action pressed, bool gold = false)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        MapStyle.Carve(b, gold: gold);
        b.Pressed += pressed;
        parent.AddChild(b);
        return b;
    }

    private void BuildCard()
    {
        _sitePanel = Panel(MapStyle.Framed("rouleau", 40, 44, (int)(PanelWidth - InnerWidth) / 2, 46, 44));
        _sitePanel.Position = new Vector2(10, 10);
        _sitePanel.CustomMinimumSize = new Vector2(PanelWidth, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        _sitePanel.AddChild(box);
        _monument = Text(box, 27, null, wrap: true);
        _monument.AddThemeFontOverride("font", MapStyle.TitleFont);
        _monument.HorizontalAlignment = HorizontalAlignment.Center;
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 2, 4));
        box.AddChild(frame);
        _image = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ClipContents = true, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(0, 150) };
        frame.AddChild(_image);
        _site = Text(box, 18, MapStyle.Faded, wrap: true);
        _facts = Text(box, 18, MapStyle.Faded, wrap: true);
        _context = Text(box, 20, null, wrap: true);
        _status = Text(box, 19, null, wrap: true);
        _action = Add(box, "", () => _map.Begin(), gold: true);
        (_action.CustomMinimumSize, _action.SizeFlagsHorizontal) = (new Vector2(280, 48), Control.SizeFlags.ShrinkCenter);
        _action.AddThemeFontSizeOverride("font_size", 24);
        _return = Add(box, "Revenir au monument achevé", () => _map.Return());
        _return.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 8);
        box.AddChild(row);
        _notebook = Add(row, "", OpenNotebook);
        _again = Add(row, "Depuis le début", () => _map.Begin(0));
    }

    private void BuildMenu()
    {
        var panel = Panel(MapStyle.Framed("mosaique", 24, 24, 28, 28, 28));
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        (panel.OffsetRight, panel.OffsetTop) = (-12, 12);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        panel.AddChild(box);
        Add(box, "Toute l'Égypte", () => _map.Camera.Overview());
        Add(box, "Puits de savoir (P)", () => _map.OpenPantheon());
        Add(box, "Réglages", () => StorySettings.Open(this, () => { }));
        Add(box, "Accueil", () => CampaignSession.ReturnHome(GetTree()));
    }

    /// <summary>L'image d'un monument, telle que le jeu la possède déjà.</summary>
    private static Texture2D? PictureOf(string id) =>
        MapStyle.MonumentPicture(id) ?? (ResourceLoader.Exists($"res://assets/habillage/tableaux/{id}.png") ? GD.Load<Texture2D>($"res://assets/habillage/tableaux/{id}.png") : null);

    private void BuildLine()
    {
        var bar = Panel(MapStyle.Framed("frise", 28, 16, 30, 14, 12, tiled: false));
        (bar.AnchorRight, bar.AnchorTop, bar.AnchorBottom, bar.GrowVertical) = (1, 1, 1, Control.GrowDirection.Begin);
        (bar.OffsetLeft, bar.OffsetRight, bar.OffsetBottom) = (10, -10, -8);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        bar.AddChild(row);
        var before = Add(row, "‹", () => _map.Step(-1));
        _scroll = new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, CardHeight + 32) };
        row.AddChild(_scroll);
        var after = Add(row, "›", () => _map.Step(1));
        foreach (var b in new[] { before, after }) { b.AddThemeFontSizeOverride("font_size", 40); b.CustomMinimumSize = new Vector2(46, 0); }
        _line = new Control { CustomMinimumSize = new Vector2(_map.Told.Count * CardWidth, CardHeight + 32), MouseFilter = Control.MouseFilterEnum.Pass };
        _line.Draw += DrawLine;
        _scroll.AddChild(_line);
        _scroll.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } w) { _scroll.ScrollHorizontal += w.ButtonIndex == MouseButton.WheelDown ? 180 : -180; _scroll.AcceptEvent(); }
        };
        for (int k = 0; k < _map.Told.Count; k++) _line.AddChild(Card(_map.Told[k], k));
    }

    private Button Card(CampaignMonument m, int k)
    {
        bool ready = StorySession.Exists(m.Id);
        var b = new Button { Position = new Vector2(k * CardWidth + 4, 30), Size = new Vector2(CardWidth - 8, CardHeight), ToggleMode = true, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand, MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = ready ? m.Name : $"{m.Name} : en préparation" };
        foreach (var (style, back, edge, width) in new[] { ("normal", ready ? "f6e3b8" : "cdb88f", ready ? "d8a23a" : "7d6238", ready ? 3 : 1), ("hover", "fff2d0", "f0c050", 3), ("pressed", "ffe7a8", "ffcf4a", 4), ("hover_pressed", "ffedb8", "ffcf4a", 4) })
            b.AddThemeStyleboxOverride(style, MapStyle.Box(new Color(back), new Color(edge), width, 3));
        var picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = PictureOf(m.Id), Position = new Vector2(6, 6), Size = new Vector2(CardWidth - 20, 88), StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, SelfModulate = ready ? Colors.White : new Color(0.72f, 0.66f, 0.56f, 0.7f) };
        b.AddChild(picture);
        Label Line(string text, float y, int size, Color ink)
        {
            var l = new Label { Text = text, Position = new Vector2(0, y), Size = new Vector2(CardWidth - 8, 22), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", ink);
            b.AddChild(l);
            return l;
        }
        Line(Short.GetValueOrDefault(m.Id, m.Name), 95, 17, MapStyle.Text);
        Line($"{-CampaignSession.YearOf(m)} av. J.-C.", 115, 14, MapStyle.Faded);
        Line(!ready ? "en préparation" : StorySession.Of(m.Id).Finished ? "découvert" : "à découvrir", 132, 14, ready ? MapStyle.Green : MapStyle.Faded);
        b.Pressed += () => _map.Choose(m.Id);
        _cards[m.Id] = b;
        return b;
    }

    /// <summary>Le fil du temps au-dessus des cartes : époques, puis les siècles sautés.</summary>
    private void DrawLine()
    {
        var font = MapStyle.TitleFont;
        _line.DrawLine(new Vector2(0, 24), new Vector2(_line.Size.X, 24), new Color(MapStyle.GoldLight, 0.5f), 2);
        string era = "";
        for (int k = 0; k < _map.Told.Count; k++)
        {
            var m = _map.Told[k];
            float x = k * CardWidth + CardWidth / 2;
            _line.DrawCircle(new Vector2(x, 24), m.Id == _map.Chosen ? 6 : 4, MapStyle.GoldLight);
            if (m.Era == era) continue;
            era = m.Era;
            var e = _map.Definition.Eras.First(e => e.Id == era);
            _line.DrawString(font, new Vector2(k * CardWidth + 6, 17), $"{e.Name}, {e.Dates}", HorizontalAlignment.Left, -1, 18, MapStyle.GoldLight);
        }
    }

    // ------------------------------------------------------------------ fiche

    public void Present(CampaignMonument m)
    {
        foreach (var (id, b) in _cards) b.SetPressedNoSignal(id == m.Id);
        _line.QueueRedraw();
        int at = _map.Told.FindIndex(t => t.Id == m.Id);
        Callable.From(() => _scroll.CreateTween().TweenProperty(_scroll, "scroll_horizontal", (int)((at + 0.5f) * CardWidth - _scroll.Size.X / 2), 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out)).CallDeferred();

        bool ready = StorySession.Exists(m.Id);
        var site = _map.Definition.Sites.First(s => s.Id == m.Site);
        _monument.Text = m.Name;
        _image.Texture = PictureOf(m.Id);
        _site.Text = $"{site.Name}, {_map.Definition.Regions.First(r => r.Id == site.Region).Name}";
        _facts.Text = $"{CampaignSession.SpanOf(m)}, {m.Pharaoh}";
        _context.Text = m.Context;
        _status.Visible = !ready;
        _status.Text = "Imhotep prépare encore ce récit.";
        _status.AddThemeColorOverride("font_color", MapStyle.Red);
        _action.Visible = _notebook.Visible = ready;
        _return.Visible = ready && StorySession.Of(m.Id).Finished;
        _again.Visible = ready && StorySession.Of(m.Id).Step > 0;
        if (ready)
        {
            var (book, record) = (StorySession.Book(m.Id), StorySession.Of(m.Id));
            _action.Text = record.Step > 0 ? "Reprendre la visite" : record.Finished ? "Recommencer la visite" : "Découvrir la construction";
            _notebook.Text = $"Carnet {record.Finds.Count}/{book.Finds.Count}";
        }
        _sitePanel.ResetSize();
    }

    public void OpenNotebook()
    {
        if (_open != null || !StorySession.Exists(_map.Chosen)) return;
        void Close() { _open?.QueueFree(); _open = null; }
        _open = new StoryNotebook();
        _open.Init(StorySession.Book(_map.Chosen), StorySession.Of(_map.Chosen), step => _map.Begin(step), Close, "Retour à la frise");
        AddChild(_open);
    }

    // ------------------------------------------------------------------ noms des lieux

    public override void _Process(double delta) => _names.QueueRedraw();

    private void DrawNames()
    {
        var xf = _map.GetViewport().CanvasTransform.Scaled(Vector2.One / _frame.Scale);
        var font = MapStyle.Theme.DefaultFont;
        var taken = new List<Rect2>();
        int Rank(CampaignMap.Place p) => p == _map.Selected ? 4 : p == _map.Hovered && (!p.IsSite || p.State != MonumentState.Locked) ? 3 : p.IsSite && p.State != MonumentState.Locked ? 2 : 0;
        foreach (var p in _map.Places.OrderByDescending(Rank))
        {
            int rank = Rank(p);
            if (rank == 0) continue;
            var at = xf * (p.Position + new Vector2(0, p.IsSite ? 14 : 9));
            int size = rank >= 3 ? 21 : 18;
            var s = font.GetStringSize(p.Name, HorizontalAlignment.Left, -1, size);
            var r = new Rect2((at - new Vector2(s.X / 2 + 6, 0)).Round(), new Vector2(s.X + 12, s.Y + 2).Round());
            if (rank < 3 && taken.Any(t => t.Intersects(r))) continue;
            taken.Add(r);
            _names.DrawRect(r.Grow(1.5f), new Color(MapStyle.Ink, 0.9f));
            _names.DrawRect(r, new Color(rank == 4 ? MapStyle.Gold : MapStyle.PapyrusLight, 0.94f));
            _names.DrawString(font, r.Position + new Vector2(6, font.GetAscent(size) + 1), p.Name, HorizontalAlignment.Left, -1, size, MapStyle.Text);
        }
        if (_map.Hovered is not { IsSite: false } h) return;
        var text = font.GetMultilineStringSize(h.Text, HorizontalAlignment.Left, 300, 18);
        var spot = (xf * h.Position + new Vector2(24, -text.Y / 2)).Min(_names.Size - text - new Vector2(24, 24)).Round();
        _names.DrawStyleBox(MapStyle.Box(MapStyle.PapyrusLight, MapStyle.Ink), new Rect2(spot - new Vector2(10, 8), text + new Vector2(20, 16)));
        _names.DrawMultilineString(font, spot + new Vector2(0, font.GetAscent(18)), h.Text, HorizontalAlignment.Left, 300, 18, -1, MapStyle.Text);
    }
}
