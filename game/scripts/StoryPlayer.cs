using Godot;
using Imhotep.Simulation.Story;

namespace Imhotep.Game;

/// <summary>
/// Conduit le récit : le temps, la voix, les sous-titres, la caméra, et les commandes de lecture. Chaque image se déduit de l'étape
/// et de la seconde : on peut mettre en pause, reculer ou sauter un chapitre à tout moment.
/// </summary>
public partial class StoryPlayer : CanvasLayer
{
    private const float VoiceDelay = 0.7f, Fade = 0.4f;

    private Main _main = null!;
    private StoryBook _book = null!;
    private StorySession.Record _record = null!;
    private int _at;
    private float _time, _pause;
    private bool _playing = true, _free, _ended;
    private int _leader = -1;
    private Vector2 _camFrom;
    private float _zoomFrom = 1, _blend = 1, _dark = 1, _hold;
    private int _next = -1;
    private AudioStreamPlayer _voice = null!;
    private int _said = -1;
    private double _clock;
    private bool _dragging, _seeking;
    private Vector2 _pressed;

    private ColorRect _veil = null!, _lamp = null!;
    private ShaderMaterial _lampLight = null!;
    private float _night;
    private HudFrame _frame = null!;
    private Control _glints = null!, _track = null!, _face = null!;
    private Label _line = null!, _head = null!, _step = null!, _count = null!, _hint = null!;
    private PanelContainer _box = null!;
    private Control _title = null!, _controls = null!;
    private Label _titleChapter = null!, _titleStep = null!;
    private Button _back = null!, _play = null!, _subs = null!, _notebookButton = null!;
    private StoryPaper _paper = null!;
    private StoryTableau _tableau = null!;
    private StoryNotebook? _notebook;
    private TextureRect _portrait = null!;
    // Six visages : repos, bouche entrouverte, ouverte, arrondie, yeux clos, sourire.
    private readonly AtlasTexture _faces = new() { Atlas = GD.Load<Texture2D>("res://assets/recit/djeser/visages.webp") };
    private float _mouth, _shape;

    private StoryBook.Step Step => _book.Steps[_at];
    public string StepName => $"{Step.Chapter}.{Step.Index} « {Step.Title} »";
    private float Part => Step.Seconds <= 0 ? 1 : Mathf.Clamp(_time / Step.Seconds, 0, 1);

    public void Init(Main main, StoryBook book, int step, Dictionary<string, string> args)
    {
        (_main, _book, _record) = (main, book, StorySession.Of(book.Monument));
        _at = Math.Clamp(step, 0, book.Steps.Count - 1);
        if (args.TryGetValue("instant", out var at)) _time = Main.ParseFloat(at) * Step.Seconds;
        if (args.ContainsKey("fige")) _playing = false;
        if (args.ContainsKey("carnet")) Callable.From(OpenNotebook).CallDeferred();
        if (args.TryGetValue("fiche", out var card)) Callable.From(() => { OpenNotebook(); _notebook!.Show(card); }).CallDeferred();
        if (args.ContainsKey("nohud")) _bare = true;
    }

    private bool _bare;

    public override void _Ready()
    {
        Layer = 6;
        ProcessPriority = -10; // avant la caméra
        _voice = new AudioStreamPlayer { Bus = Sounds.VoiceBus };
        AddChild(_voice);
        if (_main.Cutaway != null) _main.Cutaway.CameraFree = true;

        _lampLight = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lampe_visite.gdshader") };
        _lamp = new ColorRect { Material = _lampLight, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _lamp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_lamp);
        _tableau = new StoryTableau { Visible = false };
        _tableau.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_tableau);
        _veil = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_veil);
        _glints = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _glints.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _glints.Draw += DrawGlints;
        AddChild(_glints);

        _frame = HudFrame.On(this);
        BuildTop();
        BuildBottom();
        _paper = new StoryPaper { Book = _book };
        _frame.AddChild(_paper);
        _frame.Visible = !_bare;
        MoveChild(_glints, -1);
        Begin(_at, _time, true);
    }

    // ------------------------------------------------------------------ interface

    private static StyleBoxFlat Glass(float alpha, int margin, int radius = 10)
    {
        var s = KnowledgeTheme.Box(new Color(0.10f, 0.055f, 0.03f, alpha), new Color(0.90f, 0.71f, 0.30f, 0.35f), 1, margin, radius);
        return s;
    }

    private void BuildTop()
    {
        var corner = new PanelContainer { Position = new Vector2(18, 16) };
        corner.AddThemeStyleboxOverride("panel", Glass(0.66f, 12));
        _frame.AddChild(corner);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", -2);
        corner.AddChild(rows);
        rows.AddChild(_head = KnowledgeTheme.Label("", 17, WoodStyle.Soft, KnowledgeTheme.TitleFont));
        rows.AddChild(_step = KnowledgeTheme.Label("", 24, WoodStyle.Title, KnowledgeTheme.TitleFont));

        var right = new HBoxContainer { AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetRight = -18, OffsetTop = 16 };
        right.AddThemeConstantOverride("separation", 8);
        _frame.AddChild(right);
        _notebookButton = Text("Carnet", "Le carnet de découvreur (C)", OpenNotebook);
        right.AddChild(_notebookButton);
        right.AddChild(Text("Réglages", "Volumes, sous-titres, plein écran", OpenSettings));
        right.AddChild(Text("Quitter la visite", "Revenir à la frise du temps ; le récit reprendra ici (Échap)", Leave));

        // Grand titre, au début de chaque chapitre et de chaque étape.
        var plate = new PanelContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 120, GrowHorizontal = Control.GrowDirection.Both, MouseFilter = Control.MouseFilterEnum.Ignore };
        plate.AddThemeStyleboxOverride("panel", Glass(0.72f, 26, 14));
        _title = plate;
        _frame.AddChild(plate);
        var lines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        plate.AddChild(lines);
        lines.AddChild(_titleChapter = KnowledgeTheme.Label("", 24, WoodStyle.Soft, KnowledgeTheme.TitleFont));
        lines.AddChild(_titleStep = KnowledgeTheme.Label("", 46, WoodStyle.Title, KnowledgeTheme.TitleFont));
        _titleChapter.HorizontalAlignment = _titleStep.HorizontalAlignment = HorizontalAlignment.Center;
    }

    private Button Text(string text, string tip, Action go)
    {
        var b = WoodStyle.Carve(new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand }, false, 14, 7);
        b.AddThemeFontSizeOverride("font_size", 19);
        b.Pressed += go;
        return b;
    }

    private void BuildBottom()
    {
        _box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _box.AddThemeStyleboxOverride("panel", Glass(0.74f, 16, 12));
        _frame.AddChild(_box);
        _line = KnowledgeTheme.Label("", 27, new Color("fff3d8"), KnowledgeTheme.BodyFont, true);
        (_line.CustomMinimumSize, _line.HorizontalAlignment, _line.MouseFilter) = (new Vector2(1010, 0), HorizontalAlignment.Center, Control.MouseFilterEnum.Ignore);
        _box.AddChild(_line);

        // Imhotep, à gauche du sous-titre.
        _face = new Control { AnchorTop = 1, AnchorBottom = 1, OffsetLeft = 10, OffsetTop = -322, OffsetRight = 260, OffsetBottom = -72, MouseFilter = Control.MouseFilterEnum.Ignore, ClipContents = true };
        _frame.AddChild(_face);
        _portrait = new TextureRect { Texture = _faces, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        _portrait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _face.AddChild(_portrait);
        _frame.MoveChild(_face, _box.GetIndex());

        var bar = new PanelContainer { AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, GrowVertical = Control.GrowDirection.Begin, OffsetLeft = 18, OffsetRight = -18, OffsetBottom = -12 };
        bar.AddThemeStyleboxOverride("panel", Glass(0.80f, 8));
        _controls = bar;
        _frame.AddChild(bar);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        bar.AddChild(row);
        row.AddChild(Glyph("recule", "Étape précédente (flèche gauche)", () => Jump(_time > 4 ? _at : _at - 1)));
        row.AddChild(_play = Glyph("lecture", "Pause ou reprise (espace)", Toggle));
        row.AddChild(Glyph("avance", "Étape suivante (flèche droite)", () => Jump(_at + 1)));
        _track = new Control { CustomMinimumSize = new Vector2(200, 46), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        _track.Draw += DrawTrack;
        _track.GuiInput += OnTrack;
        row.AddChild(_track);
        _subs = Text("Sous-titres", "Afficher ou cacher les sous-titres (S)", ToggleSubtitles);
        (_subs.ToggleMode, _subs.SizeFlagsVertical) = (true, Control.SizeFlags.ShrinkCenter);
        _subs.SetPressedNoSignal(GameSettings.Subtitles);
        row.AddChild(_subs);

        _back = KnowledgeTheme.Button("Revenir à la scène", true, 20);
        (_back.AnchorLeft, _back.AnchorRight, _back.OffsetTop, _back.GrowHorizontal, _back.Visible) = (0.5f, 0.5f, 18, Control.GrowDirection.Both, false);
        _back.Pressed += Rejoin;
        _frame.AddChild(_back);
        _hint = KnowledgeTheme.Label("", 19, WoodStyle.Title, KnowledgeTheme.BoldFont);
        (_hint.AnchorLeft, _hint.AnchorRight, _hint.AnchorTop, _hint.AnchorBottom, _hint.OffsetTop, _hint.OffsetBottom, _hint.GrowHorizontal, _hint.HorizontalAlignment, _hint.MouseFilter) = (0.5f, 0.5f, 0, 0, 70, 100, Control.GrowDirection.Both, HorizontalAlignment.Center, Control.MouseFilterEnum.Ignore);
        _hint.AddThemeConstantOverride("outline_size", 8);
        _hint.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.05f, 0.02f, 0.85f));
        _frame.AddChild(_hint);
        _count = KnowledgeTheme.Label("", 1, Colors.Transparent);
    }

    /// <summary>Bouton rond portant un signe dessiné : lecture, pause, étape précédente ou suivante.</summary>
    private Button Glyph(string sign, string tip, Action go)
    {
        var b = new Button { CustomMinimumSize = new Vector2(46, 46), FocusMode = Control.FocusModeEnum.None, TooltipText = tip, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        foreach (var s in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(s, KnowledgeTheme.Box(s == "hover" ? new Color("7a4d22") : new Color("52321a"), KnowledgeTheme.Gold, 2, 0, 23));
        b.Pressed += go;
        b.Draw += () =>
        {
            var c = b.Size / 2;
            var ink = WoodStyle.Title;
            void Tri(float x, int way) => b.DrawColoredPolygon(new[] { c + new Vector2(x - 6 * way, -10), c + new Vector2(x + 8 * way, 0), c + new Vector2(x - 6 * way, 10) }, ink);
            switch (sign)
            {
                case "lecture" when _playing: b.DrawRect(new Rect2(c.X - 8, c.Y - 9, 6, 18), ink); b.DrawRect(new Rect2(c.X + 2, c.Y - 9, 6, 18), ink); break;
                case "lecture": Tri(1, 1); break;
                case "avance": Tri(-3, 1); b.DrawRect(new Rect2(c.X + 6, c.Y - 10, 4, 20), ink); break;
                default: Tri(3, -1); b.DrawRect(new Rect2(c.X - 10, c.Y - 10, 4, 20), ink); break;
            }
        };
        return b;
    }

    // ------------------------------------------------------------------ frise des chapitres

    /// <summary>Bornes d'une étape sur la barre : un petit blanc sépare les chapitres.</summary>
    private (float From, float To) Span(int step)
    {
        const float Gap = 8;
        float wide = _track.Size.X - Gap * (_book.Chapters.Count - 1), before = 0;
        for (int k = 0; k < step; k++) before += _book.Steps[k].Seconds;
        float x = before / _book.Seconds * wide + Gap * _book.Steps[step].Chapter;
        return (x, x + _book.Steps[step].Seconds / _book.Seconds * wide);
    }

    private void DrawTrack()
    {
        float y = 32, mouse = _track.GetLocalMousePosition().X;
        bool over = new Rect2(Vector2.Zero, _track.Size).HasPoint(_track.GetLocalMousePosition());
        var font = KnowledgeTheme.TitleFont;
        for (int k = 0, c = -1; k < _book.Steps.Count; k++)
        {
            var (from, to) = Span(k);
            bool hot = over && mouse >= from && mouse < to;
            float h = hot ? 12 : 8;
            _track.DrawRect(new Rect2(from + 1, y - h / 2, to - from - 2, h), new Color(1, 0.92f, 0.75f, hot ? 0.5f : 0.25f));
            if (k <= _at) _track.DrawRect(new Rect2(from + 1, y - h / 2, (to - from - 2) * (k < _at ? 1 : Part), h), KnowledgeTheme.Gold);
            if (_book.Steps[k].Chapter == c) continue;
            c = _book.Steps[k].Chapter;
            int last = _book.IndexOf(c, _book.Chapters[c].Steps.Count - 1);
            float room = Span(last).To - from + 6;
            string name = _book.Chapters[c].Title;
            int size = 16;
            if (c == _book.Chapters.Count - 1)
            {
                // Le dernier chapitre est court : son nom s'appuie sur le bord droit.
                float wide = font.GetStringSize(name, HorizontalAlignment.Left, -1, 15).X;
                _track.DrawString(font, new Vector2(_track.Size.X - wide, 18), name, HorizontalAlignment.Left, -1, 15, c == Step.Chapter ? WoodStyle.Title : WoodStyle.Soft);
                continue;
            }
            while (size > 12 && font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X > room) size--;
            if (font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X <= room + 4)
                _track.DrawString(font, new Vector2(from + 1, 18), name, HorizontalAlignment.Left, -1, size, c == Step.Chapter ? WoodStyle.Title : WoodStyle.Soft);
        }
        var (a, b) = Span(_at);
        _track.DrawCircle(new Vector2(Mathf.Lerp(a, b, Part), y), 8, WoodStyle.Dark);
        _track.DrawCircle(new Vector2(Mathf.Lerp(a, b, Part), y), 6, WoodStyle.Title);
    }

    private void OnTrack(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            _seeking = click.Pressed;
            if (click.Pressed) Seek(click.Position.X);
        }
        else if (e is InputEventMouseMotion move)
        {
            for (int k = 0; k < _book.Steps.Count; k++)
                if (Span(k) is var (from, to) && move.Position.X >= from && move.Position.X < to) _track.TooltipText = $"{_book.Chapters[_book.Steps[k].Chapter].Title} : {_book.Steps[k].Title}";
            if (_seeking) Seek(move.Position.X);
        }
    }

    private void Seek(float x)
    {
        int step = 0;
        while (step < _book.Steps.Count - 1 && x > Span(step).To) step++;
        var (from, to) = Span(step);
        float part = Mathf.Clamp((x - from) / Math.Max(1, to - from), 0, 0.98f);
        // Près du début d'une étape, on la prend au début : la voix commence avec elle.
        if (part * _book.Steps[step].Seconds < 2) part = 0;
        Begin(step, part * _book.Steps[step].Seconds, false);
    }

    // ------------------------------------------------------------------ déroulement

    private void Toggle()
    {
        if (_ended) { Jump(0); return; }
        _playing = !_playing;
        _voice.StreamPaused = !_playing;
        _play.QueueRedraw();
    }

    private void ToggleSubtitles()
    {
        GameSettings.SetSubtitles(!GameSettings.Subtitles);
        _subs.SetPressedNoSignal(GameSettings.Subtitles);
    }

    private void Jump(int step)
    {
        if (step < 0 || step >= _book.Steps.Count) return;
        Begin(step, 0, false);
    }

    /// <summary>Ouvre une étape à cette seconde.</summary>
    private void Begin(int step, float at, bool first)
    {
        bool sameStep = step == _at && !first;
        var before = Step;
        (_camFrom, _zoomFrom) = (_main.Camera.Position, _main.Camera.Zoom.X);
        (_at, _time, _said, _ended, _next) = (step, at, -1, false, -1);
        _play.QueueRedraw();
        if (StorySession.Trial) GD.Print($"Étape {Step.Chapter}.{Step.Index} : {Step.Title}, {_record.Finds.Count} trouvailles");
        float clock = Step.Start + at;
        _main.Sim.Tell(Step.At(at), Step.Players, clock);
        _leader = -1;
        if (Step.Shots.Any(s => s.Place.StartsWith("attelage")))
        {
            // L'attelage que l'on suivra : celui qui sera chargé et bien visible au milieu de l'étape.
            float when = Step.Start + Step.Seconds * 0.5f;
            _main.Sim.Tell(Step.At(Step.Seconds * 0.5f), Step.Players, when);
            // Au milieu de l'étape, il attaque la rampe.
            for (float along = 0.06f; along < 0.5f && _leader < 0; along += 0.01f)
                if (_main.Sim.StoryLeader(when, along) is var s and >= 0 && _main.Sim.Site.RampSlope(_main.Sim.Sledges.X[s], _main.Sim.Sledges.Y[s]) != null) _leader = s;
            if (_leader < 0) _leader = _main.Sim.StoryLeader(when, 0.16f);
            _main.Sim.Tell(Step.At(at), Step.Players, clock);
        }
        var want = ViewAt(at);
        bool moved = _main.Cutaway != null && _main.Cutaway.View != want;
        if (moved) _main.Cutaway!.Go(want, first || !NextTo(before));
        var (pos, zoom) = Aim(at);
        // On glisse d'une étape à la suivante quand les deux lieux sont voisins ; sinon, un court fondu.
        bool near = !first && (pos - _camFrom).Length() * Math.Min(zoom, _zoomFrom) < 1700 && !moved && before.Era == Step.Era && before.Tableau == Step.Tableau;
        _blend = near && !_free ? 0 : 1;
        if (!near) _dark = 1;
        if (_blend >= 1 && !_free) Place(pos, zoom);
        _hold = 0;

        _voice.Stop();
        _voice.Stream = GD.Load<AudioStream>(Step.Voice);
        if (at > 0.2f || first) StartVoice();
        _head.Text = $"{Step.Chapter + 1}. {_book.Chapters[Step.Chapter].Title}";
        _step.Text = Step.Title;
        _titleChapter.Text = Step.Index == 0 ? $"Chapitre {Step.Chapter + 1}" : _book.Chapters[Step.Chapter].Title;
        _titleStep.Text = Step.Index == 0 ? _book.Chapters[Step.Chapter].Title : Step.Title;
        _titleStep.AddThemeFontSizeOverride("font_size", Step.Index == 0 ? 54 : 38);
        _tableau.Set(Step.Tableau, _main);
        _paper.Set(Step);
        if (sameStep) return;
        _record.Step = _at;
        if (!_bare) StorySession.Save();
    }

    /// <summary>Montre un instant précis, tout fondu terminé (images de contrôle).</summary>
    internal void Show(int step, float part)
    {
        Begin(step, part * _book.Steps[step].Seconds, false);
        (_blend, _dark, _hold, _night) = (1, 0, 1, Step.Lamp > 0 ? 1 - Step.Lamp * 0.45f : 0);
        _main.Cutaway?.Go(ViewAt(_time), true);
    }

    private bool NextTo(StoryBook.Step before) => Math.Abs(_book.IndexOf(before.Chapter, before.Index) - _at) <= 1;

    private void StartVoice()
    {
        if (!_playing || _voice.Playing || _time < VoiceDelay || _voice.Stream == null) return;
        float at = _time - VoiceDelay;
        if (at < _voice.Stream.GetLength() - 0.1) _voice.Play(at);
    }

    private SiteView ViewAt(float at)
    {
        if (at < Step.Switch * Step.Seconds) return SiteView.Outside;
        return Step.View switch { "coupe" => SiteView.Cutaway, "interieur" => SiteView.Inside, _ => SiteView.Outside };
    }

    /// <summary>Place voulue de la caméra à cette seconde.</summary>
    private (Vector2 Pos, float Zoom) Aim(float at)
    {
        var shots = Step.Shots;
        float t = Step.Seconds <= 0 ? 1 : at / Step.Seconds;
        int k = 0;
        while (k + 1 < shots.Count && shots[k + 1].At <= t) k++;
        var a = shots[k];
        float clock = Step.Start + at;
        var pa = _main.StoryPlace(a.Place, clock, _leader);
        float za = a.Zoom, zoom = za;
        var pos = pa;
        if (k + 1 < shots.Count)
        {
            var b = shots[k + 1];
            float u = Mathf.Clamp((t - a.At) / Math.Max(1e-3f, b.At - a.At), 0, 1);
            u = u * u * (3 - 2 * u);
            zoom = Mathf.Exp(Mathf.Lerp(Mathf.Log(za), Mathf.Log(b.Zoom), u));
            // En s'approchant, on vise d'abord ; en s'éloignant, on recule d'abord.
            float w = Mathf.Abs(b.Zoom - za) < 0.01f ? u : (1 / za - 1 / zoom) / (1 / za - 1 / b.Zoom);
            pos = pa.Lerp(_main.StoryPlace(b.Place, clock, _leader), float.IsFinite(w) ? Mathf.Clamp(w, 0, 1) : u);
        }
        zoom = _main.Camera.Fitted(zoom);
        // Le sous-titre occupe le bas : le sujet se tient un peu plus haut. Un croquis ouvert le pousse vers la gauche.
        float side = _paper.Shown * 210 * HudFrame.Factor(_main.GetViewportRect().Size);
        return (pos + new Vector2(side, 50) / zoom, zoom);
    }

    private void Place(Vector2 pos, float zoom)
    {
        var cam = _main.Camera;
        cam.Position = pos;
        cam.Zoom = new Vector2(zoom, zoom);
        cam.TargetZoom = zoom;
    }

    /// <summary>Le joueur prend la caméra ; le récit continue.</summary>
    private void Release()
    {
        if (_free || Step.Tableau.Length > 0 && _tableau.Visible) return;
        _free = true;
        _main.Camera.UserControl = true;
    }

    private void Rejoin()
    {
        if (!_free) return;
        _free = false;
        _main.Camera.UserControl = false;
        (_camFrom, _zoomFrom, _blend) = (_main.Camera.Position, _main.Camera.Zoom.X, 0);
    }

    private float Curtain()
    {
        if (Step.Curtain.Count == 0) return Step.Era == 1 ? 0 : 1;
        float t = Part;
        var c = Step.Curtain;
        for (int k = 1; k < c.Count; k++)
            if (t <= c[k][0]) { float u = Mathf.Clamp((t - c[k - 1][0]) / Math.Max(1e-3f, c[k][0] - c[k - 1][0]), 0, 1); return Mathf.Lerp(c[k - 1][1], c[k][1], u * u * (3 - 2 * u)); }
        return c[^1][1];
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.1);
        bool running = _playing && _notebook == null && !Loading.Busy && !_ended;
        _clock += delta;
        if (StorySession.Trial) Try();
        if (running)
        {
            _time += dt;
            StartVoice();
            // La voix donne l'heure : un ralentissement de l'image ne décale pas les sous-titres.
            if (!StorySession.Trial && _voice.Playing && _voice.GetPlaybackPosition() is > 0.3f and var said && Math.Abs(said + VoiceDelay - _time) is > 0.25f and < 3) _time = said + VoiceDelay;
            if (_time >= Step.Seconds)
            {
                if (_at + 1 < _book.Steps.Count) Begin(_at + 1, 0, false);
                else Finish();
            }
        }
        if (_voice.Stream != null && _voice.StreamPaused != !running) _voice.StreamPaused = !running;
        Sounds.Speaking = _voice.Playing && running;

        var want = ViewAt(_time);
        if (_main.Cutaway != null && _main.Cutaway.View != want) _main.Cutaway.Go(want);
        bool present = Curtain() < 0.999f;
        _main.TellStory(Step.At(_time), Step.Players, Step.Start + _time, Step.Season, Step.Opened, Curtain(), running, delta);
        if (!_free)
        {
            var (pos, zoom) = Aim(_time);
            if (_blend < 1)
            {
                _blend = Math.Min(1, _blend + dt / 2.4f);
                float u = _blend * _blend * (3 - 2 * _blend);
                pos = _camFrom.Lerp(pos, u);
                zoom = Mathf.Exp(Mathf.Lerp(Mathf.Log(_zoomFrom), Mathf.Log(zoom), u));
            }
            Place(pos, zoom);
        }

        _night = Mathf.MoveToward(_night, Step.Lamp > 0 && !_free ? 1 - Step.Lamp * 0.45f : 0, dt);
        _lamp.Visible = _night > 0;
        if (_lamp.Visible)
        {
            _lampLight.SetShaderParameter("ecran", _main.GetViewportRect().Size);
            _lampLight.SetShaderParameter("force", _night);
            _lampLight.SetShaderParameter("rayon", 0.30f + 0.42f * Step.Lamp);
            _lampLight.SetShaderParameter("temps", (float)_clock);
        }
        _dark = Mathf.MoveToward(_dark, 0, dt / 0.7f);
        _veil.Color = new Color(0.04f, 0.02f, 0.01f, _dark);
        _tableau.Tell(Part, _time, dt, _dark);
        _paper.Tell(Part, dt);
        ShowText(present);
        _glints.QueueRedraw();
        _track.QueueRedraw();
    }

    private void ShowText(bool present)
    {
        int k = Step.LineAt(_time - VoiceDelay);
        float voice = (float)(_voice.Stream?.GetLength() ?? 0);
        bool talks = k >= 0 && _time < voice + VoiceDelay + 0.8f;
        _box.Visible = GameSettings.Subtitles && talks;
        if (k != _said) { _said = k; _line.Text = k >= 0 ? Step.Lines[k].Text : ""; }
        _box.Size = Vector2.Zero; // se resserre sur son texte
        _box.Position = new Vector2((_frame.Size.X - _box.Size.X) / 2, _frame.Size.Y - 92 - _box.Size.Y);
        // La plaque du titre s'efface après quelques secondes.
        float seen = _ended ? 0 : Mathf.Clamp((Step.Index == 0 ? 4.2f : 3f) - _time, 0, 1) * Mathf.Clamp(_time * 3, 0, 1);
        _title.Modulate = new Color(1, 1, 1, seen);
        _title.Visible = seen > 0;
        _back.Visible = _free;
        _notebookButton.Text = $"Carnet {_record.Finds.Count}/{_book.Finds.Count}";
        // Il hoche doucement la tête en parlant, et se retire quand il se tait.
        float up = talks ? 1 : 0.0f;
        _hold = Mathf.MoveToward(_hold, up, 0.04f);
        _portrait.Position = new Vector2(0, (1 - _hold) * 250);
        Speak(talks);
        _hint.Text = _free ? "" : Pending().Any() && _time > 3 ? "Quelque chose brille : cliquez dessus" : "";
        _hint.Modulate = new Color(1, 1, 1, _record.Finds.Count < 3 ? 0.65f + 0.35f * Mathf.Sin((float)_clock * 3) : 0);
    }

    /// <summary>La bouche suit le volume de la voix ; les yeux clignent ; entre deux phrases, il se tait ou sourit.</summary>
    private void Speak(bool talks)
    {
        float loud = 0;
        int bus = AudioServer.GetBusIndex(Sounds.VoiceBus); // absent quand le jeu est lancé muet, pour un essai
        if (bus >= 0 && _voice.Playing && !_voice.StreamPaused)
        {
            float db = AudioServer.GetBusPeakVolumeLeftDb(bus, 0) - AudioServer.GetBusVolumeDb(bus);
            loud = Mathf.Clamp((db + 34) / 26, 0, 1);
        }
        _mouth = Mathf.Lerp(_mouth, loud, 0.45f);
        if ((_shape -= (float)GetProcessDeltaTime()) <= 0)
        {
            // Une nouvelle forme au plus dix fois par seconde : au-delà, les lèvres tremblent.
            _shape = 0.1f;
            float blink = Mathf.PosMod((float)_clock, 4.3f);
            int face = _mouth > 0.62f ? (int)(_clock * 3) % 4 == 0 ? 3 : 2 : _mouth > 0.22f ? 1 : blink < 0.16f ? 4 : !talks ? 5 : 0;
            float wide = _faces.Atlas.GetWidth() / 3f, high = _faces.Atlas.GetHeight() / 2f;
            _faces.Region = new Rect2(face % 3 * wide, face / 3 * high, wide, high);
        }
    }

    private void Finish()
    {
        if (StorySession.Trial) GD.Print($"Visite finie : {_record.Finds.Count} trouvailles sur {_book.Finds.Count}");
        (_ended, _playing) = (true, false);
        _record.Finished = true;
        _record.Step = 0;
        StorySession.Save();
        Leave();
    }

    private void Leave()
    {
        if (!_ended) _record.Step = _at;
        StorySession.Save();
        _voice.Stop();
        Sounds.Speaking = false;
        string id = _book.Monument;
        StorySession.Leave();
        CampaignMap.Focus = id;
        Loading.Open(GetTree(), CampaignSession.MapScene, "Retour à la frise du temps");
    }

    // ------------------------------------------------------------------ trouvailles

    private IEnumerable<StoryBook.Find> Pending() => _book.Finds.Where(f => f.At == (Step.Chapter, Step.Index) && !_record.Finds.Contains(f.Id) && FindAt(f) != null);

    private static readonly bool Screenless = DisplayServer.GetName() == "headless";

    /// <summary>Place d'une trouvaille à l'écran ; null si elle est cachée pour l'instant.</summary>
    private Vector2? FindAt(StoryBook.Find f)
    {
        var size = Screenless ? new Vector2(1600, 900) : _main.GetViewportRect().Size;
        if (f.Screen is { } s)
        {
            if (_paper.Find(f.Id) is { } onPaper) return onPaper;
            return Step.Tableau.Length > 0 && _tableau.Visible ? _tableau.At(new Vector2(s[0], s[1])) : null;
        }
        if (Step.Tableau.Length > 0 && _tableau.Covers) return null;
        bool below = f.Place.StartsWith("salle");
        if (below != (_main.Cutaway is { Mix: > 0.6f })) return null;
        var world = _main.StoryPlace(f.Place, Step.Start + _time, _leader);
        // Sans écran (essai automatique), Godot ne met pas à jour cette transformation : la refaire d'après la caméra.
        var at = Screenless ? (world - _main.Camera.GlobalPosition) * _main.Camera.Zoom + size / 2 : _main.GetViewport().CanvasTransform * world;
        return new Rect2(Vector2.Zero, size).Grow(-30).HasPoint(at) ? at : null;
    }

    /// <summary>Sous les sous-titres : la lueur attend qu'ils passent, au lieu de gêner la lecture.</summary>
    private bool Hidden(Vector2 at) => _box.IsVisibleInTree() && _box.GetGlobalRect().Grow(18).HasPoint(at);

    private void DrawGlints()
    {
        if (_bare || _notebook != null) return;
        float k = HudFrame.Factor(_main.GetViewportRect().Size), t = (float)_clock;
        foreach (var f in Pending())
        {
            if (FindAt(f) is not { } at || _time < 1.2f || Hidden(at)) continue;
            float beat = 0.5f + 0.5f * Mathf.Sin(t * 3.1f), r = (15 + 5 * beat) * k;
            bool over = at.DistanceTo(_glints.GetLocalMousePosition()) < 34 * k;
            for (int g = 4; g > 0; g--) _glints.DrawCircle(at, r * (0.7f + g * 0.45f), new Color(1, 0.86f, 0.42f, 0.09f));
            _glints.DrawArc(at, (over ? 27 : 23 + 5 * beat) * k, 0, Mathf.Tau, 40, new Color(1, 0.93f, 0.66f, over ? 0.95f : 0.35f + 0.35f * beat), 2.5f * k, true);
            for (int way = 0; way < 4; way++)
            {
                float a = way * Mathf.Pi / 2 + t * 0.25f, wide = 0.16f;
                Vector2 tip = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.5f, side = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * r * wide;
                _glints.DrawColoredPolygon(new[] { at + tip, at + side, at - side }, new Color(1, 0.98f, 0.86f, 0.95f));
            }
        }
    }

    private bool Pick(Vector2 mouse)
    {
        float k = HudFrame.Factor(_main.GetViewportRect().Size);
        foreach (var f in Pending().ToList())
        {
            if (FindAt(f) is not { } at || Hidden(at) || at.DistanceTo(mouse) > 38 * k) continue;
            _record.Finds.Add(f.Id);
            StorySession.Save();
            Sounds.Interface("clic");
            OpenNotebook();
            _notebook!.Show(f.Id, true);
            return true;
        }
        return false;
    }

    /// <summary>Essai automatique : clique chaque lueur dès qu'elle paraît, puis referme le carnet.</summary>
    private void Try()
    {
        if (_notebook != null) { CloseNotebook(); return; }
        if (_time > 1.2f) foreach (var f in Pending().ToList()) if (FindAt(f) is { } at && Pick(at)) { GD.Print($"  {f.Id} à {_time:F1} s sur {Step.Seconds:F0}, en {at}"); return; }
    }

    private void OpenNotebook()
    {
        if (_notebook != null) return;
        _notebook = new StoryNotebook();
        _notebook.Init(_book, _record, step => { CloseNotebook(); Jump(step); }, CloseNotebook);
        AddChild(_notebook);
    }

    private void CloseNotebook()
    {
        _notebook?.QueueFree();
        _notebook = null;
    }

    private void OpenSettings()
    {
        bool was = _playing;
        if (_playing) Toggle();
        StorySettings.Open(this, () => { _subs.SetPressedNoSignal(GameSettings.Subtitles); if (was && !_playing) Toggle(); });
    }

    // ------------------------------------------------------------------ souris et clavier

    public override void _UnhandledInput(InputEvent e)
    {
        if (_notebook != null || Loading.Busy) return;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                if (click.Pressed)
                {
                    if (Pick(click.Position)) break;
                    (_dragging, _pressed) = (true, click.Position);
                }
                else _dragging = false;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
                Release();
                if (_free) _main.Camera.Step(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                break;
            case InputEventMouseMotion move when _dragging:
                if (!_free && move.Position.DistanceTo(_pressed) < 8) return;
                Release();
                if (_free) _main.Camera.Position -= move.Relative / _main.Camera.Zoom.X;
                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                switch (key.Keycode)
                {
                    case Key.Space: Toggle(); break;
                    case Key.Left: Jump(_time > 4 ? _at : _at - 1); break;
                    case Key.Right: Jump(_at + 1); break;
                    case >= Key.Key1 and <= Key.Key9 when key.Keycode - Key.Key1 < _book.Chapters.Count: Jump(_book.IndexOf((int)(key.Keycode - Key.Key1), 0)); break;
                    case Key.C: OpenNotebook(); break;
                    case Key.S when !_free: ToggleSubtitles(); break;
                    case Key.Enter or Key.Backspace: Rejoin(); break;
                    case Key.Escape: if (_free) Rejoin(); else Leave(); break;
                    default: return;
                }
                break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        Sounds.Speaking = false;
        _voice.Stream = null;
    }
}
