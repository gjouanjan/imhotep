using Godot;
using Imhotep.Simulation.Story;

namespace Imhotep.Game;

/// <summary>
/// Le carnet de découvreur : un livre ouvert. À gauche, toutes les trouvailles par famille, en silhouette tant qu'on ne les a pas ;
/// à droite, la fiche choisie. Ni note, ni limite de temps.
/// </summary>
public partial class StoryNotebook : CanvasLayer
{
    private StoryBook _book = null!;
    private StorySession.Record _record = null!;
    private Action<int> _go = null!;
    private Action _close = null!;
    private VBoxContainer _card = null!;
    private readonly Dictionary<string, Button> _marks = new();
    private HudFrame _frame = null!;

    private string _back = "";

    public void Init(StoryBook book, StorySession.Record record, Action<int> go, Action close, string back = "Reprendre la visite") => (_book, _record, _go, _close, _back) = (book, record, go, close, back);

    public override void _Ready()
    {
        Layer = 20;
        var veil = new ColorRect { Color = new Color(0.05f, 0.025f, 0.01f, 0.72f) };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veil.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _close(); };
        AddChild(veil);
        _frame = HudFrame.On(this);

        var book = new Panel { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, OffsetLeft = -660, OffsetRight = 660, OffsetTop = -390, OffsetBottom = 390 };
        book.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        book.Draw += () => Cover(book);
        _frame.AddChild(book);

        var left = new VBoxContainer { Position = new Vector2(46, 34), Size = new Vector2(580, 712) };
        left.AddThemeConstantOverride("separation", 4);
        book.AddChild(left);
        left.AddChild(KnowledgeTheme.Label("Carnet de découvreur", 34, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        int found = _book.Finds.Count(f => _record.Finds.Contains(f.Id));
        left.AddChild(KnowledgeTheme.Label(found == 0 ? $"{_book.Title}. Dans la visite, cliquez sur ce qui brille." : found == _book.Finds.Count ? $"{_book.Title}. Carnet complet !" : $"{_book.Title}. {found} trouvailles sur {_book.Finds.Count}.", 18, KnowledgeTheme.InkSoft));
        foreach (string family in StoryBook.Families)
        {
            var finds = _book.Finds.Where(f => f.Family == family).ToList();
            if (finds.Count == 0) continue;
            left.AddChild(KnowledgeTheme.Label(family, 20, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            left.AddChild(row);
            foreach (var f in finds) row.AddChild(Mark(f));
        }

        _card = new VBoxContainer { Position = new Vector2(702, 40), Size = new Vector2(570, 640) };
        _card.AddThemeConstantOverride("separation", 8);
        book.AddChild(_card);
        var close = KnowledgeTheme.Button(_back, true, 20);
        (close.AnchorLeft, close.AnchorRight, close.AnchorTop, close.AnchorBottom, close.GrowHorizontal, close.GrowVertical, close.OffsetRight, close.OffsetBottom) = (1, 1, 1, 1, Control.GrowDirection.Begin, Control.GrowDirection.Begin, -48, -34);
        close.Pressed += _close;
        book.AddChild(close);
        var first = _book.Finds.FirstOrDefault(f => _record.Finds.Contains(f.Id)) ?? _book.Finds[0];
        Show(first.Id);
    }

    /// <summary>Couverture de cuir, tranche de feuilles et deux pages de papyrus.</summary>
    private static void Cover(Panel p)
    {
        var all = new Rect2(Vector2.Zero, p.Size);
        p.DrawStyleBox(new StyleBoxFlat { BgColor = new Color("4b2914"), BorderColor = new Color("2b1709"), BorderWidthBottom = 6, BorderWidthTop = 3, BorderWidthLeft = 4, BorderWidthRight = 4, CornerRadiusTopLeft = 16, CornerRadiusTopRight = 16, CornerRadiusBottomLeft = 16, CornerRadiusBottomRight = 16, ShadowColor = new Color(0, 0, 0, 0.55f), ShadowSize = 26 }, all);
        float mid = p.Size.X / 2;
        for (int k = 4; k >= 0; k--)
        {
            var tone = new Color("cdb589").Lerp(new Color("f1e2c0"), 1 - k / 4f);
            p.DrawRect(new Rect2(16 - k, 14 + k, mid - 16 + k, p.Size.Y - 30), tone);
            p.DrawRect(new Rect2(mid, 14 + k, mid - 16 + k, p.Size.Y - 30), tone);
        }
        // Fibres du papyrus, et creux de la reliure.
        var rng = new RandomNumberGenerator { Seed = 7 };
        for (int k = 0; k < 90; k++)
        {
            float y = rng.RandfRange(18, p.Size.Y - 20), x = rng.RandfRange(20, p.Size.X - 220);
            p.DrawLine(new Vector2(x, y), new Vector2(x + rng.RandfRange(60, 200), y + rng.RandfRange(-1, 1)), new Color(0.55f, 0.42f, 0.22f, 0.07f), 1);
        }
        for (int k = 0; k < 26; k++)
        {
            float a = 0.20f * (1 - k / 26f) * (1 - k / 26f);
            p.DrawRect(new Rect2(mid + k, 14, 1, p.Size.Y - 30), new Color(0.2f, 0.1f, 0.03f, a));
            p.DrawRect(new Rect2(mid - k - 1, 14, 1, p.Size.Y - 30), new Color(0.2f, 0.1f, 0.03f, a));
        }
    }

    private Button Mark(StoryBook.Find f)
    {
        bool known = _record.Finds.Contains(f.Id);
        var b = new Button { CustomMinimumSize = new Vector2(77, 77), FocusMode = Control.FocusModeEnum.None, ToggleMode = true, TooltipText = known ? f.Name : "Pas encore trouvé", MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        foreach (var (name, bg, edge) in new[] { ("normal", known ? "fbf0d4" : "dcc8a0", "9c7a47"), ("hover", "fff8e4", "8a5f14"), ("pressed", "f5cf72", "8a5f14"), ("hover_pressed", "f8d885", "8a5f14") })
            b.AddThemeStyleboxOverride(name, KnowledgeTheme.Box(new Color(bg), new Color(edge), name == "normal" ? 1 : 2, 4, 8));
        var picture = Picture(f, known);
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: 6);
        b.AddChild(picture);
        b.Pressed += () => Show(f.Id);
        _marks[f.Id] = b;
        return b;
    }

    private static TextureRect Picture(StoryBook.Find f, bool known) => new()
    {
        Texture = GD.Load<Texture2D>(f.Picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, SelfModulate = known ? Colors.White : new Color(0.16f, 0.09f, 0.04f, 0.42f),
    };

    /// <param name="fresh">Trouvée à l'instant : la fiche arrive en grand.</param>
    public void Show(string id, bool fresh = false)
    {
        var f = _book.Finds.First(x => x.Id == id);
        bool known = _record.Finds.Contains(id);
        foreach (var (key, b) in _marks) b.SetPressedNoSignal(key == id);
        foreach (var c in _card.GetChildren()) c.QueueFree();
        if (fresh) _card.AddChild(Centered("Trouvé !", 26, KnowledgeTheme.Alert));
        var picture = Picture(f, known);
        picture.CustomMinimumSize = new Vector2(570, fresh ? 250 : 290);
        _card.AddChild(picture);
        if (!known)
        {
            var step = _book.Chapters[f.At.Chapter].Steps[f.At.Step];
            _card.AddChild(Centered("Pas encore trouvé", 32, KnowledgeTheme.GoldDark));
            _card.AddChild(Body($"À chercher dans le chapitre « {_book.Chapters[f.At.Chapter].Title} ».", 21));
            var go = KnowledgeTheme.Button($"Aller à « {step.Title} »", false, 19);
            go.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            go.Pressed += () => _go(_book.IndexOf(f.At.Chapter, f.At.Step));
            _card.AddChild(go);
            return;
        }
        _card.AddChild(Centered(f.Name, 34, KnowledgeTheme.GoldDark));
        _card.AddChild(Body(f.Text, 21));
        _card.AddChild(new HSeparator());
        _card.AddChild(KnowledgeTheme.Label("Où le voir en vrai", 19, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        _card.AddChild(Body(f.Where, 19));
        if (!fresh) return;
        picture.PivotOffset = new Vector2(285, 125);
        picture.Scale = Vector2.One * 0.6f;
        picture.CreateTween().TweenProperty(picture, "scale", Vector2.One, 0.5).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private static Label Centered(string text, int size, Color ink)
    {
        var l = KnowledgeTheme.Label(text, size, ink, KnowledgeTheme.TitleFont);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        return l;
    }

    private static Label Body(string text, int size)
    {
        var l = KnowledgeTheme.Label(text, size, KnowledgeTheme.Ink, null, true);
        l.CustomMinimumSize = new Vector2(570, 0);
        return l;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.C or Key.Space or Key.Enter }) { GetViewport().SetInputAsHandled(); _close(); }
    }
}

/// <summary>Réglages d'une visite : quatre volumes, les sous-titres et le plein écran.</summary>
public static class StorySettings
{
    public static void Open(Node on, Action closed)
    {
        var layer = new CanvasLayer { Layer = 30 };
        on.AddChild(layer);
        void Close() { layer.QueueFree(); closed(); }
        var veil = new ColorRect { Color = new Color(0.05f, 0.025f, 0.01f, 0.6f) };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veil.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Close(); };
        layer.AddChild(veil);
        var frame = HudFrame.On(layer);
        var panel = new PanelContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Both, CustomMinimumSize = new Vector2(620, 0) };
        panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 26));
        frame.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        panel.AddChild(box);
        WoodStyle.Caption(box, "Réglages");
        GameSettings.FillStory(box);
        var close = WoodStyle.Carve(new Button { Text = "Fermer", SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter }, true, 24, 8);
        close.AddThemeFontSizeOverride("font_size", 22);
        close.Pressed += Close;
        box.AddChild(close);
    }
}
