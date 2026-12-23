using System.Text.Json;
using Godot;
using Imhotep.Simulation.MiniGames;

namespace Imhotep.Game;

/// <summary>
/// Atelier du tailleur : mini-jeu « Dresser le bloc » (§11). Facultatif, à tout moment (touche T). Tant qu'il est ouvert,
/// <see cref="Main"/> ne fait plus avancer le chantier : on le retrouve dans l'état exact où on l'a laissé.
/// </summary>
public partial class WorkshopScreen : CanvasLayer
{
    private static readonly (DressingTool Tool, string Name, string Hint)[] Tools =
    {
        (DressingTool.Point, "Pointerolle", "Creuse profond, sur un point. Pour les grosses bosses."),
        (DressingTool.Chisel, "Ciseau plat", "Rase ce qui dépasse. L'outil principal."),
        (DressingTool.Polisher, "Polissoir", "Maintenir et frotter. Pour finir, sans creuser."),
    };

    private Action _close = null!;
    private Control _root = null!, _menu = null!, _play = null!;
    private StoneFace _stone = null!;
    private StoneDressing? _game;
    private DressingTool _tool = DressingTool.Chisel;
    private readonly Button[] _toolButtons = new Button[3];
    private Label _level = null!, _flat = null!, _time = null!, _edges = null!, _tip = null!;
    private ProgressBar _flatBar = null!;
    private Button _check = null!;
    private PanelContainer? _result;
    private readonly Dictionary<string, int> _best = Load();

    private static string SavePath => ProjectSettings.GlobalizePath("user://savoir_faire.json");

    public void Init(Action close) => _close = close;

    private static Dictionary<string, int> Load()
    {
        try { return File.Exists(SavePath) ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(SavePath)) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException) { return new(); } // des scores illisibles ne bloquent pas le jeu
    }

    public override void _Ready()
    {
        Layer = 60;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        HudFrame.On(this).AddChild(_root);
        var back = new WorkshopBackdrop { MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(back);

        _stone = new StoneFace { Of = this };
        _stone.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _stone.OffsetLeft = 316; _stone.OffsetRight = -316; _stone.OffsetTop = 84; _stone.OffsetBottom = -84;
        _root.AddChild(_stone);

        var head = new StarryPanel { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        head.OffsetBottom = 64;
        _root.AddChild(head);
        var title = KnowledgeTheme.Label("Atelier du tailleur : dresser le bloc", 30, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont);
        title.Position = new Vector2(28, 12);
        _root.AddChild(title);
        var close = KnowledgeTheme.Button("Retour au chantier (T)");
        close.AnchorLeft = close.AnchorRight = 1;
        close.GrowHorizontal = Control.GrowDirection.Begin;
        close.OffsetLeft = close.OffsetRight = -24; close.OffsetTop = 11;
        close.Pressed += () => _close();
        _root.AddChild(close);

        BuildPlay();
        BuildMenu();
        ShowMenu();
    }

    private void BuildPlay()
    {
        _play = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _play.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_play);
        var left = Column(false);
        var group = new ButtonGroup();
        for (int k = 0; k < 3; k++)
        {
            var (tool, name, hint) = Tools[k];
            var b = KnowledgeTheme.Button("", size: 18);
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.CustomMinimumSize = new Vector2(260, 112);
            b.Pressed += () => Select(tool);
            left.AddChild(b);
            _toolButtons[k] = b;
            var icon = new ToolIcon { Tool = tool, Position = new Vector2(8, 16), Size = new Vector2(76, 80) };
            b.AddChild(icon);
            var words = new VBoxContainer { Position = new Vector2(90, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
            words.AddThemeConstantOverride("separation", 0);
            b.AddChild(words);
            words.AddChild(KnowledgeTheme.Label($"{k + 1}. {name}", 20, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont));
            var text = KnowledgeTheme.Label(hint, 15, KnowledgeTheme.InkSoft, wrap: true);
            text.CustomMinimumSize = new Vector2(160, 0);
            words.AddChild(text);
        }
        _check = KnowledgeTheme.Button("", true, 18);
        _check.Pressed += Check;
        left.AddChild(_check);
        var rule = KnowledgeTheme.Label("La règle enduite d'ocre laisse du rouge partout où la pierre dépasse encore.", 16, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont, true);
        rule.CustomMinimumSize = new Vector2(260, 0);
        left.AddChild(rule);

        var right = Column(true);
        var card = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 16);
        right.AddChild(card);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(228, 0) };
        box.AddThemeConstantOverride("separation", 8);
        card.AddChild(box);
        _level = KnowledgeTheme.Label("", 24, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont);
        _flat = KnowledgeTheme.Label("", 18, KnowledgeTheme.Ink);
        _flatBar = SkillsScreen.Bar(new Color("4f8a5b"), 14);
        _edges = KnowledgeTheme.Label("", 18, KnowledgeTheme.Ink, wrap: true);
        _time = KnowledgeTheme.Label("", 18, KnowledgeTheme.Ink);
        foreach (var c in new Control[] { _level, _flat, _flatBar, _edges, _time }) box.AddChild(c);
        var done = KnowledgeTheme.Button("Présenter le bloc", true, 20);
        done.Pressed += () => { _game?.Finish(); };
        right.AddChild(done);
        _tip = KnowledgeTheme.Label("", 16, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont, true);
        _tip.CustomMinimumSize = new Vector2(260, 0);
        right.AddChild(_tip);
    }

    private VBoxContainer Column(bool right)
    {
        var c = new VBoxContainer { AnchorTop = 0, OffsetTop = 92, OffsetLeft = 28 };
        if (right)
        {
            c.AnchorLeft = c.AnchorRight = 1;
            c.GrowHorizontal = Control.GrowDirection.Begin;
            c.OffsetLeft = c.OffsetRight = -28;
        }
        c.AddThemeConstantOverride("separation", 14);
        _play.AddChild(c);
        return c;
    }

    private void BuildMenu()
    {
        _menu = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _menu.OffsetTop = 64;
        _root.AddChild(_menu);
    }

    private void ShowMenu()
    {
        _game = null;
        _result?.QueueFree();
        _result = null;
        _play.Visible = _stone.Visible = false;
        _menu.Visible = true;
        foreach (var c in _menu.GetChildren()) c.QueueFree();
        var panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 32);
        _menu.AddChild(panel);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(860, 0) };
        box.AddThemeConstantOverride("separation", 16);
        panel.AddChild(box);
        box.AddChild(KnowledgeTheme.Label("Une face parfaitement plane, au maillet et au ciseau de cuivre", 26, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont, true));
        box.AddChild(KnowledgeTheme.Label("Abats les bosses sans creuser sous le plan, ménage les arêtes, contrôle à la règle, puis polis. Maintiens le clic pour armer le coup, relâche pour frapper. Le chantier t'attend : rien n'y bouge pendant que tu travailles.", 19, KnowledgeTheme.Ink, wrap: true));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        box.AddChild(row);
        foreach (var level in DressingLevel.All)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(KnowledgeTheme.Papyrus, KnowledgeTheme.GoldDark, 1, 14));
            row.AddChild(card);
            var inner = new VBoxContainer();
            inner.AddThemeConstantOverride("separation", 8);
            card.AddChild(inner);
            inner.AddChild(KnowledgeTheme.Label(level.Name, 24, KnowledgeTheme.Ink, KnowledgeTheme.TitleFont));
            bool played = _best.TryGetValue(level.Id, out int best);
            inner.AddChild(new Stars { Count = played ? StoneDressing.StarsFor(best) : 0, CustomMinimumSize = new Vector2(120, 38) });
            inner.AddChild(KnowledgeTheme.Label(played ? $"Meilleure note : {best}/100" : "Pas encore essayé", 16, KnowledgeTheme.InkSoft));
            var text = KnowledgeTheme.Label(level.Text, 17, KnowledgeTheme.Ink, wrap: true);
            text.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            text.CustomMinimumSize = new Vector2(0, 76);
            inner.AddChild(text);
            var go = KnowledgeTheme.Button("Prendre le maillet", true);
            go.Pressed += () => Start(level, GD.Randi());
            inner.AddChild(go);
        }
        var history = KnowledgeTheme.RichText(16);
        history.Text = $"[color=#{KnowledgeTheme.CertaintyColor("atteste").ToHtml(false)}][b]Attesté.[/b][/color] Les tailleurs égyptiens contrôlaient leurs faces avec trois bâtonnets et un cordeau, et marquaient à l'ocre rouge ce qui restait à abattre. Des bâtonnets et des ciseaux de cuivre ont été retrouvés.";
        box.AddChild(history);
    }

    public void Start(DressingLevel level, uint seed)
    {
        _result?.QueueFree();
        _result = null;
        _menu.Visible = false;
        _play.Visible = _stone.Visible = true;
        _game = new StoneDressing(level, seed);
        _stone.Begin(_game);
        _level.Text = level.Name;
        Select(DressingTool.Chisel);
        Refresh();
    }

    private void Select(DressingTool tool)
    {
        _tool = tool;
        _stone.Tool = tool;
        for (int k = 0; k < 3; k++) _toolButtons[k].SetPressedNoSignal((int)tool == k);
    }

    private void Check()
    {
        if (_game?.Check() == true) _stone.Sweep();
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_game == null) return;
        _game.Advance((float)delta);
        if (_game.Finished && _result == null) ShowResult();
        else if (_result == null) Refresh();
    }

    private double _next;

    private void Refresh()
    {
        if (_game == null) return;
        _time.Text = float.IsInfinity(_game.TimeLeft) ? $"Temps : {_game.Elapsed / 60:0}:{(int)_game.Elapsed % 60:00}".Replace($"{_game.Elapsed / 60:0}:", $"{(int)(_game.Elapsed / 60)}:") : $"Temps restant : {(int)(_game.TimeLeft / 60)}:{(int)_game.TimeLeft % 60:00}";
        if (Time.GetTicksMsec() < _next) return;
        _next = Time.GetTicksMsec() + 120;
        float flat = _game.Flatness;
        _flat.Text = $"Face au plan : {flat * 100:F0} %";
        _flatBar.Value = flat;
        _edges.Text = _game.Chips == 0 ? "Arêtes intactes" : _game.Chips == 1 ? "Une arête a sauté" : $"{_game.Chips} éclats sur les arêtes";
        _check.Text = _game.ChecksLeft == int.MaxValue ? "Passer la règle à l'ocre (R)" : $"Passer la règle (R) : {_game.ChecksLeft}";
        _check.Disabled = _game.ChecksLeft == 0;
        _tip.Text = _game.TooDeep > 0.08f ? "Doucement : ce qui est creusé sous le plan ne revient pas."
            : flat < 0.35f ? "Cherche les bosses que la lumière accroche et attaque-les au ciseau, plein centre."
            : flat < 0.8f ? "Des coups plus légers, maintenant. Près d'une arête, arme à peine le maillet."
            : "Le plan est presque là : passe au polissoir et frotte les dernières marques rouges.";
    }

    private void ShowResult()
    {
        int score = _game!.Score;
        bool record = !_best.TryGetValue(_game.Level.Id, out int old) || score > old;
        if (record && !Demo)
        {
            _best[_game.Level.Id] = score;
            try { File.WriteAllText(SavePath, JsonSerializer.Serialize(_best)); } catch (IOException e) { GD.PushWarning($"Scores non enregistrés : {e.Message}"); }
        }
        _result = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 26);
        _result.AnchorLeft = _result.AnchorRight = 0.5f; _result.AnchorTop = _result.AnchorBottom = 0.5f;
        _result.GrowHorizontal = Control.GrowDirection.Both; _result.GrowVertical = Control.GrowDirection.Both;
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(520, 0) };
        box.AddThemeConstantOverride("separation", 12);
        _result.AddChild(box);
        var stars = new Stars { Count = _game.Stars, CustomMinimumSize = new Vector2(0, 84) };
        box.AddChild(stars);
        var note = KnowledgeTheme.Label($"{score}/100" + (record && old > 0 ? " : ton meilleur bloc" : ""), 32, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont);
        note.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(note);
        box.AddChild(KnowledgeTheme.Label(_game.Verdict, 20, KnowledgeTheme.Ink, wrap: true));
        box.AddChild(KnowledgeTheme.Label($"{_game.Flatness * 100:F0} % de la face au plan, {_game.TooDeep * 100:F0} % trop creusée, {_game.Chips} éclat{(_game.Chips > 1 ? "s" : "")}, {_game.Strikes} coups de maillet.", 17, KnowledgeTheme.InkSoft, wrap: true));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        box.AddChild(row);
        var level = _game.Level;
        var again = KnowledgeTheme.Button("Un autre bloc", true);
        again.Pressed += () => Start(level, GD.Randi());
        var menu = KnowledgeTheme.Button("Changer de niveau");
        menu.Pressed += ShowMenu;
        var back = KnowledgeTheme.Button("Retour au chantier");
        back.Pressed += () => _close();
        foreach (var b in new[] { again, menu, back }) row.AddChild(b);
        _root.AddChild(_result);
        Refresh();
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        GetViewport().SetInputAsHandled(); // le chantier, figé derrière, ne reçoit aucune touche
        if (key.Echo) return;
        switch (key.Keycode)
        {
            case Key.T: case Key.Escape: _close(); break;
            case Key.Key1: case Key.Key2: case Key.Key3: if (_game != null) Select((DressingTool)(key.Keycode - Key.Key1)); break;
            case Key.R: Check(); break;
        }
    }

    /// <summary>Démonstration : les scores ne sont pas enregistrés.</summary>
    public bool Demo { get; set; }

    /// <summary>Mesures : le polissoir parcourt la face sans arrêt, la pierre change à chaque image.</summary>
    internal void BenchPolish(float t) => _game?.Polish(StoneDressing.Width * (0.5f + 0.4f * Mathf.Sin(t * 2)), StoneDressing.Height * (0.5f + 0.4f * Mathf.Cos(t * 3)), 0.016f);

    /// <summary>Captures : une partie avancée de « strikes » coups bien placés, polie si « polish ».</summary>
    public void Play(int level, int strikes, bool polish, bool check, bool finish)
    {
        Demo = true;
        Start(DressingLevel.All[level], 5);
        var g = _game!;
        for (int n = 0; n < strikes; n++)
        {
            float best = 0, bx = 0, by = 0;
            for (int y = 6; y < StoneDressing.Height; y += 7)
                for (int x = 6; x < StoneDressing.Width; x += 7) if (g.MeanAt(x, y, 12) is var m && m > best) (best, bx, by) = (m, x, y);
            if (best < 1) break;
            g.Strike(DressingTool.Chisel, bx, by, Math.Min(0.4f + (Math.Abs(bx - 72) < 60 && Math.Abs(by - 48) < 36 ? 0.6f : 0), best / 2.8f));
        }
        for (int y = 5; polish && y < StoneDressing.Height; y += 9)
            for (int x = 5; x < StoneDressing.Width; x += 9) g.Polish(x, y, 0.4f);
        if (check) Check();
        if (finish) g.Finish();
    }
}

/// <summary>La pierre : relief éclairé, coups, éclats, poussière, jauge de force et outil au bout du curseur.</summary>
public partial class StoneFace : Control
{
    public WorkshopScreen Of = null!;
    public DressingTool Tool;
    private StoneDressing _game = null!;
    private Image _image = null!;
    private ImageTexture _texture = null!;
    private ShaderMaterial _material = null!;
    private ColorRect _face = null!;
    private Overlay _overlay = null!;
    private int _version = -1;
    private float _rubSound;
    private float _charge = -1, _shake, _sweep = 2;
    private bool _rubbing;
    private Vector2 _mouse;
    private readonly float[] _pixels = new float[StoneDressing.Width * StoneDressing.Height * 2];
    private readonly List<(Vector2 pos, Vector2 vel, float life, float size, Color color)> _chips = new();
    private readonly Random _rng = new(1);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _image = Image.CreateEmpty(StoneDressing.Width, StoneDressing.Height, false, Image.Format.Rgf);
        _texture = ImageTexture.CreateFromImage(_image);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pierre.gdshader") };
        _material.SetShaderParameter("relief", _texture);
        _face = new ColorRect { Material = _material, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_face);
        _overlay = new Overlay { Of = this, MouseFilter = MouseFilterEnum.Ignore };
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_overlay);
    }

    public void Begin(StoneDressing game)
    {
        _game = game;
        _version = -1;
        _charge = -1; _rubbing = false; _sweep = 2;
        _chips.Clear();
        _material.SetShaderParameter("tolerance", game.Level.Tolerance);
    }

    public void Sweep() => _sweep = 0;

    /// <summary>Rectangle de la face à l'écran : la plus grande taille au bon format, un peu relevée pour laisser voir le dessous du bloc.</summary>
    private Rect2 Face()
    {
        float k = Math.Min((Size.X - 40) / StoneDressing.Width, (Size.Y - 70) / StoneDressing.Height);
        var s = new Vector2(StoneDressing.Width, StoneDressing.Height) * k;
        return new Rect2((Size - s) / 2 - new Vector2(0, 14), s);
    }

    private Vector2 ToStone(Vector2 p) { var f = Face(); return (p - f.Position) / f.Size * new Vector2(StoneDressing.Width, StoneDressing.Height); }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) _mouse = m.Position;
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b || _game.Finished) return;
        _mouse = b.Position;
        if (b.Pressed)
        {
            if (Tool == DressingTool.Polisher) _rubbing = true; else _charge = 0;
        }
        else
        {
            _rubbing = false;
            if (_charge < 0) return;
            Hit(Power(_charge));
            _charge = -1;
        }
    }

    /// <summary>La jauge monte en huit dixièmes de seconde, puis redescend : la pleine force demande de bien relâcher.</summary>
    private static float Power(float t) => Math.Max(0.08f, 1 - Math.Abs(t / 0.8f % 2 - 1));

    private void Hit(float power)
    {
        var at = ToStone(_mouse);
        var r = _game.Strike(Tool, at.X, at.Y, power);
        if (r.Removed <= 0 && !r.Chipped) return;
        Sounds.Gesture("chantier/burin", 5, 0.4f + 0.6f * power);
        _shake = r.Chipped ? 9 : 2 + 4 * power;
        int n = (int)Math.Min(r.Chipped ? 60 : 34, 5 + r.Removed / 14);
        for (int k = 0; k < n; k++)
        {
            float a = -Mathf.Pi * (float)_rng.NextDouble(), v = 60 + 260 * power * (float)_rng.NextDouble();
            _chips.Add((_mouse, new Vector2(Mathf.Cos(a) * v, Mathf.Sin(a) * v), 0.5f + 0.6f * (float)_rng.NextDouble(), 2 + 5 * (float)_rng.NextDouble(), new Color("efe2c4").Darkened(0.35f * (float)_rng.NextDouble())));
        }
    }

    public override void _Process(double delta)
    {
        if (_game == null || !IsVisibleInTree()) return;
        float dt = (float)delta;
        if (_charge >= 0) _charge += dt;
        if (_game.Finished) { _charge = -1; _rubbing = false; }
        if (_rubbing)
        {
            var at = ToStone(_mouse);
            float rubbed = _game.Polish(at.X, at.Y, dt);
            _rubSound -= dt;
            if (rubbed > 0 && _rubSound <= 0) { Sounds.Gesture("chantier/polir", 2, 0.6f); _rubSound = 0.7f; }
            if (rubbed > 0.4f && _rng.NextDouble() < 0.6)
                _chips.Add((_mouse + new Vector2(_rng.Next(-40, 40), _rng.Next(-30, 30)), new Vector2(_rng.Next(-16, 16), -14), 0.7f, 9, new Color("f6ecd6", 0.22f)));
        }
        for (int k = _chips.Count - 1; k >= 0; k--)
        {
            var c = _chips[k];
            c.life -= dt;
            if (c.life <= 0) { _chips.RemoveAt(k); continue; }
            if (c.color.A > 0.5f) c.vel.Y += 900 * dt;
            c.pos += c.vel * dt;
            _chips[k] = c;
        }
        if (_version != _game.Version)
        {
            _version = _game.Version;
            for (int i = 0; i < _game.H.Length; i++) { _pixels[2 * i] = _game.H[i]; _pixels[2 * i + 1] = _game.Ochre[i]; }
            _image.SetData(StoneDressing.Width, StoneDressing.Height, false, Image.Format.Rgf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(_pixels.AsSpan()));
            _texture.Update(_image);
        }
        _shake = Mathf.MoveToward(_shake, 0, 40 * dt);
        _sweep += dt * 1.6f;
        var f = Face();
        _face.Position = f.Position + new Vector2((float)_rng.NextDouble() - 0.5f, (float)_rng.NextDouble() - 0.5f) * _shake;
        _face.Size = f.Size;
        QueueRedraw();
        _overlay.QueueRedraw();
    }

    public override void _Draw()
    {
        // Le bloc a une épaisseur : dessous dans l'ombre, flanc droit, ombre portée sur le sable, cales de bois.
        var f = Face();
        Vector2 a = f.Position, b = new(f.End.X, a.Y), c = f.End, d = new(a.X, f.End.Y), depth = new(20, 30);
        DrawColoredPolygon(new[] { d + new Vector2(-10, 16), c + new Vector2(40, 16), c + new Vector2(60, 50), d + new Vector2(16, 50) }, new Color(0.10f, 0.05f, 0.03f, 0.55f));
        DrawPolygon(new[] { d, c, c + depth, d + depth }, new[] { new Color("8d7655"), new Color("7c6648"), new Color("4a3a28"), new Color("5a4731") });
        DrawPolygon(new[] { b, b + depth, c + depth, c }, new[] { new Color("8a7352"), new Color("5e4c35"), new Color("44351f"), new Color("6f5b3f") });
    }

    /// <summary>Tout ce qui passe devant la pierre.</summary>
    private partial class Overlay : Control
    {
        public StoneFace Of = null!;

        public override void _Draw()
        {
            var o = Of;
            if (o._game == null) return;
            var f = o.Face();
            foreach (var c in o._chips) DrawRect(new Rect2(c.pos, new Vector2(c.size, c.size * 0.8f)), new Color(c.color, c.color.A * Math.Min(1, c.life * 3)));
            if (o._sweep < 1)
            {
                float x = f.Position.X + f.Size.X * o._sweep;
                DrawRect(new Rect2(x - 13, f.Position.Y - 26, 30, f.Size.Y + 52), new Color(0, 0, 0, 0.25f));
                DrawRect(new Rect2(x - 16, f.Position.Y - 30, 28, f.Size.Y + 56), new Color("9a6a3c"));
                DrawRect(new Rect2(x - 16, f.Position.Y - 30, 8, f.Size.Y + 56), new Color("c08a52"));
                DrawRect(new Rect2(x + 6, f.Position.Y - 30, 6, f.Size.Y + 56), new Color("b5402a"));
            }
            if (!f.Grow(24).HasPoint(o._mouse) && o._charge < 0 || o._game.Finished) return;
            float r = StoneDressing.Radius(o.Tool) * f.Size.X / StoneDressing.Width;
            DrawArc(o._mouse, r, 0, Mathf.Tau, 48, new Color(0.16f, 0.10f, 0.06f, 0.75f), 3, true);
            DrawArc(o._mouse, r, 0, Mathf.Tau, 48, new Color("ffe9b0"), 1.4f, true);
            if (o._charge < 0) return;
            float p = Power(o._charge);
            var hue = p < 0.45f ? new Color("7fbf6a") : p < 0.75f ? new Color("f0b83e") : new Color("d8452c");
            DrawArc(o._mouse, r + 11, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau, 48, new Color(0, 0, 0, 0.45f), 10, true);
            DrawArc(o._mouse, r + 11, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * p, 48, hue, 7, true);
        }
    }
}

/// <summary>Outil dessiné : pointerolle, ciseau plat ou polissoir.</summary>
public partial class ToolIcon : Control
{
    public DressingTool Tool;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var c = Size / 2;
        Color copper = new("c5713a"), bright = new("eba56b"), dark = new("6d3517"), ink = KnowledgeTheme.Border;
        if (Tool == DressingTool.Polisher)
        {
            Vector2[] p = { new(-30, 10), new(-24, -10), new(-6, -20), new(16, -18), new(30, -4), new(30, 12), new(16, 20), new(-18, 20) };
            var body = p.Select(q => c + q).ToArray();
            DrawColoredPolygon(body, new Color("8c8478"));
            DrawColoredPolygon(new[] { body[0], body[1], body[2], body[3], c + new Vector2(6, -4), c + new Vector2(-18, 0) }, new Color("b9b1a2"));
            DrawPolyline(body.Append(body[0]).ToArray(), ink, 2, true);
            return;
        }
        DrawSetTransform(c, Mathf.Pi / 5);
        bool flat = Tool == DressingTool.Chisel;
        Vector2[] blade = flat
            ? new Vector2[] { new(-7, -34), new(7, -34), new(8, 14), new(14, 32), new(-14, 32), new(-8, 14) }
            : new Vector2[] { new(-7, -34), new(7, -34), new(6, 14), new(1.5f, 36), new(-1.5f, 36), new(-6, 14) };
        DrawColoredPolygon(blade, copper);
        DrawColoredPolygon(new[] { blade[0], blade[0] + new Vector2(5, 0), blade[5] + new Vector2(5, 0), blade[4] + new Vector2(flat ? 6 : 1, 0), blade[4], blade[5] }, bright);
        DrawRect(new Rect2(-9, -38, 18, 8), dark);
        DrawPolyline(blade.Append(blade[0]).ToArray(), ink, 2, true);
        DrawSetTransform(Vector2.Zero);
    }
}

/// <summary>Trois étoiles égyptiennes à cinq branches, dorées quand elles sont gagnées.</summary>
public partial class Stars : Control
{
    public int Count;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        float r = Size.Y / 2 - 2, step = r * 2.3f;
        for (int k = 0; k < 3; k++)
        {
            var c = new Vector2(Size.X / 2 + (k - 1) * step, Size.Y / 2 + r * 0.06f);
            var p = new Vector2[10];
            for (int i = 0; i < 10; i++) p[i] = c + Vector2.Up.Rotated(i * Mathf.Tau / 10) * (i % 2 == 0 ? r : r * 0.4f);
            DrawColoredPolygon(p, k < Count ? KnowledgeTheme.Gold : KnowledgeTheme.PapyrusDark);
            DrawPolyline(p.Append(p[0]).ToArray(), k < Count ? KnowledgeTheme.GoldDark : KnowledgeTheme.InkSoft, 2, true);
        }
    }
}

/// <summary>Sol de l'atelier à l'heure où la lumière rase : sable, nattes et outils en bordure.</summary>
public partial class WorkshopBackdrop : Control
{
    public override void _Ready()
    {
        TextureRepeat = TextureRepeatEnum.Enabled;
        TextureFilter = TextureFilterEnum.Nearest;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        DrawTextureRect(TombArt.Ground(3, 0.42f), new Rect2(Vector2.Zero, Size), true, new Color("b98a5c"));
        Color none = new(0.12f, 0.06f, 0.04f, 0), deep = new(0.12f, 0.06f, 0.04f, 0.88f);
        var c = Size / 2;
        Vector2[] outer = { Vector2.Zero, new(Size.X, 0), Size, new(0, Size.Y) }, inner = outer.Select(p => c + (p - c) * 0.42f).ToArray();
        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            DrawPolygon(new[] { outer[k], outer[n], inner[n], inner[k] }, new[] { deep, deep, none, none });
        }
        void Prop(string name, float x, float y, float scale)
        {
            var cell = SpriteBank.Get(name);
            DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(new Vector2(x, y) - cell.Anchor * scale, cell.Region.Size * scale), cell.Region, new Color(0.86f, 0.74f, 0.62f));
        }
        Prop("tool_basket", 120, Size.Y - 34, 2); Prop("stock_rope_1x1_lvl3", 236, Size.Y - 26, 2);
        Prop("tool_mortar_trough", Size.X - 230, Size.Y - 30, 2); Prop("tool_water_jar", Size.X - 110, Size.Y - 30, 2);
    }
}
