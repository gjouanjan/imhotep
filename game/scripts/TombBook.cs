using System.Text;
using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>
/// Le grand livre animé d'une tombe royale : à gauche les chapitres, au centre une scène qui s'anime, à droite le récit de l'étape.
/// Il ne s'ouvre que si le joueur le demande. Le règne se lit toujours ; la visite suit les salles finies ; le reste attend que la tombe soit achevée.
/// </summary>
public partial class TombBook : Control
{
    private sealed record Chapter(string Id, string Name, string Icon, List<RoyalBook.Step> Steps, Func<BookStage>? Stage, bool Open);

    public Action? Closed;
    private RoyalBook _book = null!;
    private CatalogueEntry _entry = null!;
    private KnowledgeBase _kb = null!;
    private Func<string, bool> _roomOpen = null!;
    private bool _open, _playing = true;
    private string _close = "";
    private string _start = "";

    private readonly List<Chapter> _chapters = new();
    private readonly List<Button> _nav = new();
    private int _chapter = -1;
    private Control _slot = null!, _controls = null!;
    private Label _title = null!, _count = null!, _credit = null!;
    private RichTextLabel _text = null!, _known = null!;
    private ScrollContainer _scroll = null!, _knownScroll = null!;
    private Button _play = null!, _back = null!, _next = null!;
    private StepDots _dots = null!;
    private BookStage? _stage;

    /// <param name="open">Vrai si la tombe est achevée, ou si « Tout révéler » est choisi.</param>
    /// <param name="start">Chapitre et étape de départ, pour les captures : « scene:3 ».</param>
    public void Init(KnowledgeBase kb, RoyalBook book, bool open, Func<string, bool> roomOpen, string close, string start = "")
    {
        (_kb, _book, _open, _roomOpen, _close, _start) = (kb, book, open, roomOpen, close, start);
        _entry = kb.Entry(book.Id)!;
        var tour = open ? book.Tour : book.Tour.Where(s => roomOpen(s.Room)).ToList();
        _chapters.Add(new("regne", "Le règne", "couronne", book.Reign, () => new ReignStage(), true));
        _chapters.Add(new("visite", "Visite à la lampe", "lampe", tour, () => new VisitStage(), tour.Count > 0));
        _chapters.Add(new("scene", book.Scene.Title, "scene", book.Scene.Steps, () => BookScenes.Of(book.Scene.Kind), open));
        _chapters.Add(new("voyage", book.Id == "kv62" ? "Le voyage du trésor" : "Le voyage du roi", "voyage", book.Journey, () => new JourneyStage(), open));
        _chapters.Add(new("galerie", "Les images", "images", book.Gallery, () => new GalleryStage(), open));
        _chapters.Add(new("savoir", "Ce que l'on sait", "savoir", new(), null, true));
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var veil = new ColorRect { Color = new Color(KnowledgeTheme.Night, 0.88f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(veil);
        var frame = new HudFrame();
        AddChild(frame);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        frame.AddChild(center);
        var panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 2);
        center.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        panel.AddChild(column);
        column.AddChild(Header());

        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 14);
        column.AddChild(margin);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        margin.AddChild(row);
        row.AddChild(Nav());
        row.AddChild(Middle());
        row.AddChild(Reading());

        var start = _start.Split(':');
        int first = Math.Max(0, _chapters.FindIndex(c => c.Id == start[0]));
        Go(first);
        if (start.Length > 1 && _stage != null && int.TryParse(start[1], out int step)) { _stage.Jump(Math.Min(step, _stage.Steps.Count - 1)); if (start.Length > 2) _stage.T = float.Parse(start[2], System.Globalization.CultureInfo.InvariantCulture); }
        Modulate = Colors.Transparent;
        CreateTween().TweenProperty(this, "modulate", Colors.White, 0.35);
    }

    // ------------------------------------------------------------------ mise en page

    private Control Header()
    {
        var header = new StarryPanel { CustomMinimumSize = new Vector2(0, 82) };
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 16);
        header.AddChild(margin);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        margin.AddChild(row);
        var plate = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        plate.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Night, KnowledgeTheme.Night, 0, 6));
        row.AddChild(plate);
        var names = new VBoxContainer();
        names.AddThemeConstantOverride("separation", -2);
        plate.AddChild(names);
        names.AddChild(KnowledgeTheme.Label(_entry.Name, 29, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont));
        names.AddChild(KnowledgeTheme.Label(_book.Hook, 17, KnowledgeTheme.Papyrus, KnowledgeTheme.ItalicFont));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        foreach (var k in new[] { "1", "2" })
        {
            string key = $"{_book.King}:{k}";
            if (Cartouches.Of(key) is not { } name) continue;
            var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = $"{name.Reading} : {name.Meaning}" };
            card.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.PapyrusLight, KnowledgeTheme.Gold, 1, 5, 6));
            card.AddChild(new TextureRect { Texture = Cartouches.Image(key, _book.Id), CustomMinimumSize = new Vector2(150, 46), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore });
            row.AddChild(card);
        }
        var close = KnowledgeTheme.Button(_close, size: 17);
        close.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
        return header;
    }

    private Control Nav()
    {
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(196, 0) };
        box.AddThemeConstantOverride("separation", 8);
        for (int i = 0; i < _chapters.Count; i++)
        {
            int k = i;
            var c = _chapters[i];
            var b = KnowledgeTheme.Button(c.Name, size: 17);
            b.CustomMinimumSize = new Vector2(196, 62);
            b.ToggleMode = true;
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.Alignment = HorizontalAlignment.Left;
            if (!c.Open)
            {
                b.AddThemeStyleboxOverride("normal", KnowledgeTheme.Box(KnowledgeTheme.PapyrusDark, KnowledgeTheme.InkSoft, 1, 8));
                b.AddThemeColorOverride("font_color", KnowledgeTheme.InkSoft);
                b.TooltipText = c.Id == "visite" ? "S'ouvre dès que la première salle est finie." : "S'ouvre quand la tombe est achevée.";
            }
            b.Pressed += () => { Sounds.Interface("clic"); Go(k); };
            box.AddChild(b);
            _nav.Add(b);
        }
        box.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        box.AddChild(KnowledgeTheme.Label("Flèches : changer d'étape\nEspace : pause\nÉchap : fermer", 14, KnowledgeTheme.InkSoft));
        return box;
    }

    private Control Middle()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var edge = new PanelContainer();
        edge.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Ink, KnowledgeTheme.GoldDark, 3, 3, 2));
        box.AddChild(edge);
        _slot = new Control { CustomMinimumSize = new Vector2(BookStage.W, BookStage.H), ClipContents = true };
        edge.AddChild(_slot);
        _credit = KnowledgeTheme.Label("", 14, KnowledgeTheme.InkSoft);
        _credit.CustomMinimumSize = new Vector2(BookStage.W, 20);
        _credit.ClipText = true;
        box.AddChild(_credit);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _controls = row;
        box.AddChild(row);
        _back = KnowledgeTheme.Button("Précédent", size: 17);
        _back.Pressed += () => Step(-1);
        row.AddChild(_back);
        _play = KnowledgeTheme.Button("Pause", size: 17);
        _play.CustomMinimumSize = new Vector2(96, 0);
        _play.Pressed += TogglePlay;
        row.AddChild(_play);
        _dots = new StepDots { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        _dots.Chosen = k => _stage?.Jump(k);
        row.AddChild(_dots);
        _next = KnowledgeTheme.Button("Suivant", true, 17);
        _next.CustomMinimumSize = new Vector2(176, 0);
        _next.Pressed += () => Step(1);
        row.AddChild(_next);
        return box;
    }

    private Control Reading()
    {
        const float wide = 330;
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(wide, 0) };
        box.AddThemeConstantOverride("separation", 6);
        _title = KnowledgeTheme.Label("", 25, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont, true);
        _title.CustomMinimumSize = new Vector2(wide, 0);
        box.AddChild(_title);
        _count = KnowledgeTheme.Label("", 15, KnowledgeTheme.InkSoft);
        box.AddChild(_count);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        _text = KnowledgeTheme.RichText(22);
        _text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll.AddChild(_text);
        box.AddChild(_scroll);
        return box;
    }

    // ------------------------------------------------------------------ chapitres et étapes

    private void Go(int chapter)
    {
        _chapter = chapter;
        for (int i = 0; i < _nav.Count; i++) _nav[i].SetPressedNoSignal(i == chapter);
        foreach (var child in _slot.GetChildren()) { _slot.RemoveChild(child); child.QueueFree(); }
        _stage = null;
        var c = _chapters[chapter];
        _title.Text = c.Name;
        _controls.Modulate = c.Open && c.Stage != null ? Colors.White : Colors.Transparent;
        _back.Disabled = _next.Disabled = _play.Disabled = !(c.Open && c.Stage != null);
        _credit.Text = "";
        _scroll.ScrollVertical = 0;
        if (!c.Open) { Shut(c); return; }
        if (c.Stage == null) { Known(); return; }
        _stage = c.Stage();
        _stage.Setup(_kb, _book, c.Steps, _roomOpen);
        _stage.Changed = Show;
        _stage.Finished = () => { _playing = false; Buttons(); };
        _slot.AddChild(_stage);
        _playing = true;
        _dots.Count = c.Steps.Count;
        _stage.Jump(0);
    }

    /// <summary>Un chapitre encore fermé : on dit ce qu'il contiendra, et comment l'ouvrir.</summary>
    private void Shut(Chapter c)
    {
        _count.Text = "Chapitre fermé";
        _text.Text = c.Id == "visite"
            ? "Chaque salle que tu finis de creuser et de décorer s'ouvre ici à la visite, lampe à la main."
            : "Achève la tombe pour ouvrir ce chapitre. Tu peux aussi le lire tout de suite avec « Tout révéler », dans le panthéon du savoir.";
        var door = new SealedDoor();
        _slot.AddChild(door);
    }

    private void Known()
    {
        _count.Text = "Certitudes, débats et sources";
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var ground = new ColorRect { Color = KnowledgeTheme.Papyrus };
        ground.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _slot.AddChild(ground);
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 26);
        _slot.AddChild(scroll);
        var text = KnowledgeTheme.RichText(20);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(text);
        var t = new StringBuilder();
        var sheet = _kb.Sheet(_book.Id)!;
        foreach (var k in _book.Knowledge)
            t.Append($"[color=#{KnowledgeTheme.CertaintyColor(k.Certainty).ToHtml(false)}][b]{KnowledgeTheme.CertaintyLabel(k.Certainty)}.[/b][/color] {KnowledgeTheme.Esc(k.Text)}\n\n");
        t.Append(KnowledgeTheme.Heading("Sources")).Append($"\n[font_size=16]{string.Join("\n", _book.Sources.Concat(sheet.Sources).Distinct().Select(KnowledgeTheme.Esc))}[/font_size]");
        text.Text = t.ToString();
        var facts = new StringBuilder("Tout ce que raconte ce livre n'est pas également sûr. Voici ce qui est écrit sur la pierre, ce que l'on suppose, et ce dont on discute encore.\n");
        foreach (var (k, v) in sheet.Facts) facts.Append($"\n[font_size=16][color=#{KnowledgeTheme.InkSoft.ToHtml(false)}]{KnowledgeTheme.Esc(k)}[/color][/font_size]\n[b]{KnowledgeTheme.Esc(v)}[/b]\n");
        _text.Text = facts.ToString();
    }

    private void Show(int step)
    {
        var s = _stage!.Steps[step];
        _title.Text = s.Title;
        string where = s.Room.Length > 0 && _chapters[_chapter].Id == "visite" ? $"Salle {s.Room}" : Capital(s.Date);
        _count.Text = $"{_chapters[_chapter].Name}, {step + 1} sur {_stage.Steps.Count}";
        _text.Text = (where.Length > 0 ? $"[color=#{KnowledgeTheme.GoldDark.ToHtml(false)}][b]{KnowledgeTheme.Esc(where)}[/b][/color]\n" : "") + KnowledgeTheme.Esc(s.Text);
        _scroll.ScrollVertical = 0;
        _dots.Current = step;
        _dots.QueueRedraw();
        _credit.Text = s.Image.StartsWith("archive:") && _kb.Image(s.Image[8..]) is { } i ? $"{i.Title}. {i.Author}, {i.Date}. {i.Licence}." : _stage.Note;
        Buttons();
    }

    public static string Capital(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private void Buttons()
    {
        if (_stage == null) return;
        bool last = _stage.Index == _stage.Steps.Count - 1;
        _play.Text = _playing ? "Pause" : last ? "Revoir" : "Lire";
        _back.Disabled = _stage.Index == 0;
        int after = NextOpen();
        _next.Text = !last ? "Suivant" : after >= 0 ? "Chapitre suivant" : "Suivant";
        _next.Disabled = last && after < 0;
    }

    private int NextOpen() => _chapters.FindIndex(_chapter + 1, c => c.Open);

    public void Step(int by)
    {
        if (_stage == null) return;
        if (by > 0 && _stage.Index == _stage.Steps.Count - 1) { if (NextOpen() is >= 0 and var k) Go(k); return; }
        _stage.Jump(Math.Clamp(_stage.Index + by, 0, _stage.Steps.Count - 1));
    }

    public void TogglePlay()
    {
        if (_stage == null) return;
        if (!_playing && _stage.Index == _stage.Steps.Count - 1 && _stage.T >= _stage.Steps[^1].Seconds) _stage.Jump(0);
        _playing = !_playing;
        Buttons();
    }

    public override void _Process(double delta)
    {
        if (_stage == null) return;
        _stage.Advance((float)Math.Min(delta, 0.1), _playing);
        _dots.Part = Mathf.Clamp(_stage.T / _stage.Steps[_stage.Index].Seconds, 0, 1);
        _dots.QueueRedraw();
    }
}

/// <summary>Une pastille par étape ; celle qui se joue se remplit. On peut cliquer dessus.</summary>
public partial class StepDots : Control
{
    public Action<int>? Chosen;
    public int Count, Current;
    public float Part;
    private float Gap => Math.Min(44, Size.X / Math.Max(1, Count));
    private Vector2 At(int k) => new(Size.X / 2 + (k - (Count - 1) / 2f) * Gap, Size.Y / 2);

    public override void _Ready() => MouseDefaultCursorShape = CursorShape.PointingHand;

    public override void _Draw()
    {
        if (Count > 1) DrawLine(At(0), At(Count - 1), KnowledgeTheme.PapyrusDark, 3);
        for (int k = 0; k < Count; k++)
        {
            var c = At(k);
            float r = k == Current ? 11 : 7;
            DrawCircle(c, r, k < Current ? KnowledgeTheme.GoldDark : KnowledgeTheme.PapyrusDark, true, -1, true);
            if (k != Current) continue;
            if (Part > 0.01f) DrawArc(c, r - 3, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Part, 32, KnowledgeTheme.Alert, 6, true);
            DrawArc(c, r, 0, Mathf.Tau, 32, KnowledgeTheme.GoldDark, 2, true);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click || Count == 0) return;
        Chosen?.Invoke(Math.Clamp(Mathf.RoundToInt((click.Position.X - At(0).X) / Gap), 0, Count - 1));
        AcceptEvent();
    }
}

/// <summary>Porte murée et scellée, devant un chapitre que le joueur n'a pas encore gagné.</summary>
public partial class SealedDoor : Control
{
    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color("2a1c12"));
        var door = new Rect2(size.X / 2 - 120, size.Y - 420, 240, 420);
        DrawRect(door.Grow(26), new Color("8d6a44"));
        DrawRect(door, new Color("b99566"));
        var random = new Random(7);
        for (int y = 0; y < 14; y++)
            for (int x = 0; x < 5; x++)
            {
                var stone = new Rect2(door.Position + new Vector2(x * 48 + (y % 2) * 12 - 6, y * 30) + new Vector2(2, 2), new Vector2(44, 26)).Intersection(door);
                DrawRect(stone, new Color("c9a878").Darkened((float)random.NextDouble() * 0.2f));
            }
        for (int k = 0; k < 6; k++)
        {
            var c = door.Position + new Vector2(60 + k % 2 * 120, 90 + k / 2 * 110);
            DrawSetTransform(c, 0.05f * (k - 3), new Vector2(0.62f, 1));
            DrawCircle(Vector2.Zero, 38, new Color("8a5f3a"), true, -1, true);
            DrawArc(Vector2.Zero, 33, 0, Mathf.Tau, 40, new Color("5a3a20"), 2.5f, true);
            DrawSetTransform(Vector2.Zero);
            // Le sceau de la nécropole : le chacal couché.
            var ink = new Color("4a2e18");
            DrawPolyline(new[] { c + new Vector2(-15, 2), c + new Vector2(-9, -5), c + new Vector2(8, -5), c + new Vector2(11, -15), c + new Vector2(15, -9), c + new Vector2(18, -8) }, ink, 3, true);
            DrawLine(c + new Vector2(-15, 2), c + new Vector2(12, 2), ink, 3, true);
            for (int n = 0; n < 3; n++) for (int m = 0; m < 3; m++) DrawCircle(c + new Vector2(-10 + m * 10, 10 + n * 7), 1.8f, ink);
        }
    }
}
