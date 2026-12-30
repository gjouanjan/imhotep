using System.Globalization;
using Godot;
using Imhotep.Simulation.Today;

namespace Imhotep.Game;

/// <summary>
/// « Le monument aujourd'hui » : l'ouvrage achevé d'un côté, le même lieu de nos jours de l'autre. Un rideau se tire à la souris,
/// une loupe montre l'autre époque là où elle passe, et deux boutons donnent l'une ou l'autre en entier. Les deux mondes partagent
/// la caméra : on se promène et on s'approche des deux à la fois.
/// </summary>
public partial class TodayScreen : CanvasLayer
{
    /// <summary>Ce que l'écran demande à la scène du monument.</summary>
    public sealed record Stage(string Monument, string Name, IsoCamera Camera, Func<object> Site, Func<TodayWorld> Build, Func<bool> Complete, Func<bool> Busy, Action<bool> ShowHud, Action Calm, Func<(Vector2 At, float Zoom)> Whole, CanvasItem Past);

    private const float Bar = 6;
    private Stage _stage = null!;
    private TodayEntry _entry = null!;
    private SubViewport? _view;
    private TodayWorld? _world;
    private object? _site;
    private ShaderMaterial _curtain = null!;
    private TextureRect _picture = null!;
    private Control _screen = null!, _line = null!, _labels = null!;
    private Label _then = null!, _now = null!;
    private HudFrame _frame = null!;
    private PanelContainer? _changes;
    private Button _entrance = null!;
    private readonly Dictionary<string, Button> _modes = new();
    private Tween? _slide;
    private float _part = 1;
    private bool _lens, _dragging, _panning;
    private Vector2 _mouse;
    private double _timer;

    public bool Shown { get; private set; }

    public void Init(Stage stage) => (_stage, _entry) = (stage, TodayWorld.Book.Of(stage.Monument) ?? new TodayEntry());

    public override void _Ready()
    {
        Layer = 9;
        ProcessPriority = 100; // après la caméra : les deux mondes bougent ensemble
        _curtain = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rideau.gdshader") };
        _screen = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_screen);
        _picture = new TextureRect { Material = _curtain, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        _picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _screen.AddChild(_picture);
        _line = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _line.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _line.Draw += DrawLine;
        _screen.AddChild(_line);

        var outside = HudFrame.On(this);
        _entrance = KnowledgeTheme.Button("Voir le monument aujourd'hui (O)", true, 18);
        _entrance.TooltipText = "Comparer l'ouvrage achevé et le même lieu de nos jours";
        (_entrance.AnchorLeft, _entrance.AnchorRight, _entrance.GrowHorizontal, _entrance.OffsetTop) = (0.5f, 0.5f, Control.GrowDirection.Both, TopBar.Height + 16);
        _entrance.Pressed += () => Open();
        _entrance.Visible = false;
        outside.AddChild(_entrance);

        _frame = HudFrame.On(this);
        _frame.Visible = false;
        BuildBar();
    }

    private void BuildBar()
    {
        var top = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 12);
        (top.AnchorLeft, top.AnchorRight, top.GrowHorizontal, top.OffsetTop) = (0.5f, 0.5f, Control.GrowDirection.Both, 14);
        _frame.AddChild(top);
        var title = new VBoxContainer { CustomMinimumSize = new Vector2(620, 0) };
        title.AddThemeConstantOverride("separation", 0);
        top.AddChild(title);
        var name = KnowledgeTheme.Label(_stage.Name, 25, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddChild(name);
        var sum = KnowledgeTheme.Label(_entry.Summary, 18, KnowledgeTheme.Ink, null, true);
        sum.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddChild(sum);

        // Une étiquette de chaque côté du rideau : on sait toujours quelle époque on regarde.
        _labels = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _labels.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _frame.AddChild(_labels);
        _then = Tag($"Autrefois, {_entry.Then}");
        _now = Tag("De nos jours");

        var bottom = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 10);
        (bottom.AnchorLeft, bottom.AnchorRight, bottom.AnchorTop, bottom.AnchorBottom, bottom.GrowHorizontal, bottom.GrowVertical, bottom.OffsetBottom) = (0.5f, 0.5f, 1, 1, Control.GrowDirection.Both, Control.GrowDirection.Begin, -16);
        _frame.AddChild(bottom);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        bottom.AddChild(row);
        void Mode(string id, string text, string tip, Action go)
        {
            var b = KnowledgeTheme.Button(text, false, 18);
            (b.ToggleMode, b.TooltipText, b.FocusMode) = (true, tip, Control.FocusModeEnum.None);
            b.Pressed += go;
            row.AddChild(b);
            _modes[id] = b;
        }
        Mode("avant", "Autrefois", "Tout l'écran tel que tu l'as bâti", () => Slide(1));
        Mode("rideau", "Moitié-moitié", "Un rideau à tirer avec la souris", () => Slide(0.5f));
        Mode("loupe", "Loupe", "L'époque d'aujourd'hui dans un rond qui suit la souris", Lens);
        Mode("apres", "Aujourd'hui", "Tout l'écran tel que le lieu est de nos jours", () => Slide(0));
        row.AddChild(new VSeparator());
        Mode("savoir", $"Ce qui a changé ({_entry.Changes.Count})", "Les faits, et ce dont on est sûr", ToggleChanges);
        var close = KnowledgeTheme.Button("Revenir au chantier", true, 18);
        close.FocusMode = Control.FocusModeEnum.None;
        close.Pressed += Close;
        row.AddChild(close);
    }

    private Label Tag(string text)
    {
        var l = KnowledgeTheme.Label(text, 20, WoodStyle.Title, KnowledgeTheme.BoldFont);
        l.AddThemeStyleboxOverride("normal", KnowledgeTheme.Box(new Color(0.11f, 0.06f, 0.03f, 0.82f), KnowledgeTheme.GoldDark, 1, 8, 4));
        _labels.AddChild(l);
        return l;
    }

    // ------------------------------------------------------------------ ouvrir, fermer

    /// <param name="mode">Pour les captures : « loupe », ou la part d'autrefois, de 0 à 1.</param>
    public void Open(string? mode = null)
    {
        if (Shown) return;
        _stage.Calm();
        _stage.ShowHud(false);
        Shown = true;
        _entrance.Visible = false;
        if (_world == null || !ReferenceEquals(_site, _stage.Site())) Loading.During(GetTree(), "Quarante siècles passent…", () => { Raise(); Begin(mode); });
        else Begin(mode);
    }

    private void Raise()
    {
        _view?.QueueFree();
        _site = _stage.Site();
        _view = new SubViewport { Name = "Aujourdhui", World2D = new World2D(), HandleInputLocally = false, GuiDisableInput = true, Size = (Vector2I)GetViewport().GetVisibleRect().Size,
            CanvasItemDefaultTextureFilter = GetViewport().CanvasItemDefaultTextureFilter, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        AddChild(_view);
        _view.AddChild(_world = _stage.Build());
        _picture.Texture = _view.GetTexture();
    }

    private void Begin(string? mode)
    {
        _screen.Visible = _frame.Visible = true;
        _mouse = GetViewport().GetMousePosition();
        (_lens, _part) = (false, 1);
        if (mode != null)
        {
            if (mode.StartsWith("loupe")) { _lens = true; _mouse = GetViewport().GetVisibleRect().Size * new Vector2(0.5f, 0.5f); }
            else if (float.TryParse(mode.Split(':')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float part)) _part = part;
            if (mode.EndsWith(":savoir")) ToggleChanges();
            Mark();
            return;
        }
        var (at, zoom) = _stage.Whole();
        _stage.Camera.TargetZoom = zoom;
        CreateTween().TweenProperty(_stage.Camera, "position", at, 1.0).SetTrans(Tween.TransitionType.Sine);
        Slide(0.5f, 2.2f);
    }

    public void Close()
    {
        if (!Shown) return;
        Shown = _dragging = _panning = false;
        _slide?.Kill();
        _screen.Visible = _frame.Visible = false;
        _stage.Past.Visible = true;
        if (_view != null) _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _stage.ShowHud(true);
    }

    // ------------------------------------------------------------------ rideau et loupe

    private void Slide(float to, float seconds = 0.9f)
    {
        _lens = false;
        _slide?.Kill();
        _slide = CreateTween();
        _slide.TweenMethod(Callable.From((float v) => _part = v), _part, to, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        Mark(to);
    }

    private void Lens()
    {
        _slide?.Kill();
        _lens = true;
        Mark();
    }

    private void Mark(float? goal = null)
    {
        float p = goal ?? _part;
        _modes["avant"].SetPressedNoSignal(!_lens && p >= 0.999f);
        _modes["apres"].SetPressedNoSignal(!_lens && p <= 0.001f);
        _modes["rideau"].SetPressedNoSignal(!_lens && p is > 0.001f and < 0.999f);
        _modes["loupe"].SetPressedNoSignal(_lens);
        _modes["savoir"].SetPressedNoSignal(_changes != null);
    }

    private float LensRadius => GetViewport().GetVisibleRect().Size.Y * 0.27f;

    private void DrawLine()
    {
        var size = _line.Size;
        Color dark = new("2b1709"), gold = new("e5b54d");
        if (_lens)
        {
            _line.DrawArc(_mouse, LensRadius + 3, 0, Mathf.Tau, 96, dark, 10, true);
            _line.DrawArc(_mouse, LensRadius + 3, 0, Mathf.Tau, 96, gold, 4, true);
            return;
        }
        if (_part is <= 0.001f or >= 0.999f) return;
        float x = _part * size.X, k = HudFrame.Factor(size), r = 25 * k;
        var knob = new Vector2(x, size.Y * 0.5f);
        _line.DrawRect(new Rect2(x - Bar / 2 - 1, 0, Bar + 2, size.Y), dark);
        _line.DrawRect(new Rect2(x - Bar / 2 + 1, 0, Bar - 2, size.Y), gold);
        _line.DrawCircle(knob, r, dark);
        _line.DrawCircle(knob, r - 3 * k, gold);
        foreach (int way in new[] { -1, 1 })
            _line.DrawColoredPolygon(new[] { knob + new Vector2(way * 17, 0) * k, knob + new Vector2(way * 6, -9) * k, knob + new Vector2(way * 6, 9) * k }, dark);
    }

    public override void _Process(double delta)
    {
        if (!Shown)
        {
            if ((_timer -= delta) > 0) return;
            _timer = 0.25;
            _entrance.Visible = _stage.Complete() && !_stage.Busy() && !Loading.Busy;
            return;
        }
        if (_view == null || !_screen.Visible) return;
        var size = GetViewport().GetVisibleRect().Size;
        if (_view.Size != (Vector2I)size) _view.Size = (Vector2I)size;
        var camera = _stage.Camera;
        camera.ForceUpdateScroll();
        _view.CanvasTransform = GetViewport().CanvasTransform;
        bool past = !_lens && _part >= 0.999f, today = !_lens && _part <= 0.001f;
        _view.RenderTargetUpdateMode = past ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;
        _picture.Visible = !past;
        _stage.Past.Visible = !today;
        if (!past) _world!.Refresh((float)delta, camera.VisibleWorldRect(), camera.Zoom.X);
        _curtain.SetShaderParameter("ecran", size);
        _curtain.SetShaderParameter("part", _part);
        _curtain.SetShaderParameter("loupe", _lens ? new Vector3(_mouse.X, _mouse.Y, LensRadius) : Vector3.Zero);
        _line.QueueRedraw();

        float wide = _labels.Size.X, x = _part * wide, y = 128;
        _then.Visible = _lens || _part > 0.001f;
        _now.Visible = _lens || _part < 0.999f;
        if (_lens)
        {
            float k = HudFrame.Factor(size);
            _then.Position = new Vector2(24, y);
            _now.Position = new Vector2(_mouse.X / k - _now.Size.X / 2, (_mouse.Y + LensRadius) / k + 12);
        }
        else
        {
            _then.Position = new Vector2(Math.Min(24, x - _then.Size.X - 16), y);
            _now.Position = new Vector2(Math.Max(wide - _now.Size.X - 24, x + 16), y);
        }
        Input.SetDefaultCursorShape(_dragging || NearLine(_mouse) ? Input.CursorShape.Hsize : Input.CursorShape.Arrow);
    }

    private bool NearLine(Vector2 p) => !_lens && _part is > 0.001f and < 0.999f && Math.Abs(p.X - _part * GetViewport().GetVisibleRect().Size.X) < 26 * HudFrame.Factor(GetViewport().GetVisibleRect().Size);

    public override void _Input(InputEvent e)
    {
        if (!Shown) return;
        if (e is InputEventMouseMotion move)
        {
            _mouse = move.Position;
            if (_dragging) { _part = Mathf.Clamp(_mouse.X / GetViewport().GetVisibleRect().Size.X, 0, 1); Mark(); }
            else if (_panning) _stage.Camera.Position -= move.Relative / _stage.Camera.Zoom.X;
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) _dragging = _panning = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Shown)
        {
            if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.O } || !_stage.Complete() || _stage.Busy()) return;
            GetViewport().SetInputAsHandled();
            Open();
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } b:
                if (NearLine(b.Position)) { _slide?.Kill(); _dragging = true; } else _panning = true;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right }: break;
            case InputEventKey { Pressed: true, Echo: false } key:
                if (key.Keycode is Key.Escape or Key.O) Close();
                else if (key.Keycode is Key.Tab or Key.Space && !_lens) Slide(_part > 0.5f ? 0 : 1);
                else if (key.Keycode == Key.L) { if (_lens) Slide(0.5f); else Lens(); }
                break;
            default: return; // molette et clic du milieu : la caméra
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        Input.SetDefaultCursorShape();
        Visitors.Release();
    }

    // ------------------------------------------------------------------ ce qui a changé

    private void ToggleChanges()
    {
        if (_changes != null) { _changes.QueueFree(); _changes = null; Mark(); return; }
        _changes = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 16);
        (_changes.AnchorLeft, _changes.AnchorRight, _changes.GrowHorizontal, _changes.OffsetRight, _changes.OffsetTop) = (1, 1, Control.GrowDirection.Begin, -18, 176);
        _frame.AddChild(_changes);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(430, 0) };
        box.AddThemeConstantOverride("separation", 5);
        _changes.AddChild(box);
        box.AddChild(KnowledgeTheme.Label("Ce qui a changé", 23, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        foreach (var c in _entry.Changes)
        {
            var head = KnowledgeTheme.Label(c.Title, 18, KnowledgeTheme.Ink, KnowledgeTheme.BoldFont);
            box.AddChild(head);
            box.AddChild(Text($"{KnowledgeTheme.Esc(c.Text)}\n[color=#{KnowledgeTheme.CertaintyColor(c.Certainty).ToHtml(false)}][b]{KnowledgeTheme.CertaintyLabel(c.Certainty)}.[/b][/color] [color=#{KnowledgeTheme.InkSoft.ToHtml(false)}]{KnowledgeTheme.Esc(c.Source)}[/color]", 16));
        }
        if (_entry.Limits.Length > 0) box.AddChild(Text($"[i]À savoir : {KnowledgeTheme.Esc(_entry.Limits)}[/i]", 15));
        Mark();
    }

    private static RichTextLabel Text(string bb, int size)
    {
        var line = KnowledgeTheme.RichText(size);
        line.CustomMinimumSize = new Vector2(430, 0);
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        line.Text = bb;
        return line;
    }
}
