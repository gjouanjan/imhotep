using Godot;
using Imhotep.Simulation.Skills;

namespace Imhotep.Game;

/// <summary>
/// Onglets des connaissances et des mini-jeux ; vues et outils autour de la mini-carte ; légende des projets,
/// fiche de la salle choisie dans les appartements et annonces des découvertes.
/// </summary>
public partial class SiteTools : CanvasLayer
{
    private Main _main = null!;
    private bool _quiet;
    private VBoxContainer _column = null!;
    private readonly Button?[] _views = new Button?[3];
    private Button? _open, _skills;
    private PanelContainer _legend = null!, _room = null!;
    private Label _roomTitle = null!, _roomText = null!, _roomState = null!;
    private ProgressBar _roomDug = null!;
    private SkillsScreen? _screen;
    private VBoxContainer _toasts = null!;
    private double _refresh;

    public void Init(Main main) => _main = main;

    public override void _Ready()
    {
        Layer = 10;
        _column = new VBoxContainer { AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = MiniMap.Bottom + 10, Theme = WoodStyle.Theme };
        _column.AddThemeConstantOverride("separation", 6);
        var frame = HudFrame.On(this);
        frame.AddChild(_column);

        var map = MiniMap.Of(_main);
        string[] icons = { "oeil", "coupe", "salles" }, names = { "Extérieur", "Coupe", "Intérieur" };
        var cut = _main.Cutaway;
        string[] tips = { "le chantier vu du dehors", cut?.Tips.cutaway ?? "", cut?.Tips.inside ?? "la galerie d'essai" };
        for (int k = 0; k < 3; k++)
        {
            if (cut == null && k == 1) continue;
            var view = (SiteView)k;
            _views[k] = map.AddView(icons[k], $"{names[k]} : {char.ToLower(tips[k][0])}{tips[k][1..]} (Tab)", () => _main.Show(view));
            _views[k]!.ToggleMode = true;
        }
        if (cut != null) { _open = map.AddView("ouvrir", "", _main.ToggleOpened); _open.ToggleMode = true; }
        map.AddView("pyramide", "Centrer sur le monument", () => _main.Look(MainPlace.Monument));
        map.AddView("bateau", "Centrer sur le quai du Nil", () => _main.Look(MainPlace.Quay));
        map.AddTool("plus", "Approcher (molette)", () => _main.Camera.Step(1));
        map.AddTool("moins", "Reculer (molette)", () => _main.Camera.Step(-1));
        map.AddTool("sauver", "Sauvegarde rapide (F5)", _main.QuickSave);
        map.AddTool("liste", "Montrer ou cacher le panneau du bas", _main.ToggleDock);

        var tabs = SideTabs.Of(_main);
        if (_main.Sim.Skills != null) _skills = tabs.Add(10, "connaissances", "Connaissances", "", ToggleSkills);
        tabs.Add(40, "jeux", "Mini-jeux", "Atelier du tailleur : dresser une face de calcaire (T). Le chantier s'arrête et reprend au même instant.", _main.ToggleWorkshop);

        _legend = TombUi.Panel();
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 4);
        _legend.AddChild(lines);
        lines.AddChild(KnowledgeTheme.Label("Trois projets, une pyramide", 18, WoodStyle.Title, KnowledgeTheme.TitleFont));
        var plan = _main.Sim.Plan;
        for (int s = plan.Stages.Count - 1; s >= 0; s--)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            var swatch = new Panel { CustomMinimumSize = new Vector2(22, 16), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            swatch.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(new Color("dccfae") * BlockRenderer.StageTint(s, plan.Stages.Count), KnowledgeTheme.Border, 1, 0, 1));
            line.AddChild(swatch);
            string name = plan.StageName(s);
            line.AddChild(KnowledgeTheme.Label($"{s + 1}. {char.ToUpper(name[0])}{name[1..]}", 16, TombUi.Ink));
            lines.AddChild(line);
        }
        _legend.Visible = false;
        _legend.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        _column.AddChild(_legend);

        _room = TombUi.Panel();
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        box.AddThemeConstantOverride("separation", 8);
        _room.AddChild(box);
        _roomTitle = KnowledgeTheme.Label("", 24, WoodStyle.Title, KnowledgeTheme.TitleFont);
        _roomText = KnowledgeTheme.Label("", 18, TombUi.Ink, wrap: true);
        _roomDug = TombUi.Progress(box);
        _roomState = KnowledgeTheme.Label("", 17, TombUi.Soft, KnowledgeTheme.ItalicFont, true);
        foreach (var c in new Control[] { _roomTitle, _roomText, _roomState }) box.AddChild(c);
        box.MoveChild(_roomDug, 2);
        _room.Visible = false;
        frame.AddChild(_room);

        _toasts = new VBoxContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 100, GrowHorizontal = Control.GrowDirection.Both, MouseFilter = Control.MouseFilterEnum.Ignore };
        frame.AddChild(_toasts);
    }

    /// <summary>Captures sans interface.</summary>
    public void HideHud() { Visible = false; _quiet = true; }

    public bool SkillsOpen => _screen != null;

    public void ToggleSkills()
    {
        if (_main.Sim.Skills == null) return;
        if (_screen != null)
        {
            _screen.GetParent().QueueFree();
            _screen = null;
            _main.Camera.UserControl = true;
            return;
        }
        _screen = new SkillsScreen();
        _screen.Init(_main, ToggleSkills);
        var layer = new CanvasLayer { Layer = 55 };
        layer.AddChild(_screen);
        AddChild(layer);
        _main.Camera.UserControl = false;
    }

    public override void _Input(InputEvent e)
    {
        if (_screen == null || e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.K }) return;
        ToggleSkills();
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (sim.Skills != null)
            while (sim.Skills.News.TryDequeue(out var news)) Announce(sim.Skills, news);
        if (sim.Supply != null)
            while (sim.Supply.News.TryDequeue(out var word)) Announce(WoodStyle.Picture(word.Bad ? "grain" : "stock_grain_1x1_lvl4", new Vector2(72, 72)), word.Title, word.Text, !word.Bad);
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.15;

        var view = _main.Cutaway?.View ?? SiteView.Outside;
        for (int k = 0; k < 3; k++) _views[k]?.SetPressedNoSignal(_main.Cutaway == null ? _main.Underground == (k == 2) : k == (int)view);
        if (_open != null)
        {
            _open.Disabled = !(view == SiteView.Outside || _main.Cutaway is CutawayView { View: SiteView.Cutaway });
            _open.Modulate = new Color(1, 1, 1, _open.Disabled ? 0.5f : 1);
            _open.SetPressedNoSignal(_main.Opened);
            _open.TooltipText = $"{(_main.Opened ? "Refermer" : "Ouvrir")} la pyramide (C). {_main.Cutaway!.Tips.open}";
        }
        _legend.Visible = _main.Opened && view != SiteView.Inside && _main.Sim.Plan.Stages.Count > 1;
        if (_skills != null && sim.Skills != null)
        {
            _skills.TooltipText = $"Ce que le chantier sait faire, et ce qu'il peut essayer (K) : {sim.Skills.Progress.Count(p => p >= 1f)}/{sim.Skills.Progress.Length} acquis";
            // Le chantier attend un savoir-faire : l'onglet bat doucement.
            _skills.SelfModulate = _skills.Modulate = sim.BlockingSkill >= 0 ? Colors.White.Lerp(new Color("ffb45a"), 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 250f)) : Colors.White;
        }
        ShowRoom();
    }

    private void ShowRoom()
    {
        int r = _main.Cutaway is { Mix: > 0.5f } cut ? cut.SelectedRoom : -1;
        _room.Visible = r >= 0;
        TombUi.AboveDock(_room, _main.DockTop);
        if (r < 0) return;
        var card = _main.Cutaway!.Card(r);
        (_roomTitle.Text, _roomText.Text, _roomDug.Value, _roomState.Text) = (card.Title, card.Text, card.Progress, card.State);
    }

    private void Announce(SkillState skills, SkillNews news)
    {
        var s = skills.Catalogue.Skills[news.Skill];
        Announce(new SkillEmblem { Skill = s.Id, CustomMinimumSize = new Vector2(72, 72) }, news.Acquired ? $"Le chantier a compris : {s.Name}" : $"Essai manqué : {s.Name}", news.Text, news.Acquired);
    }

    private void Announce(Control picture, string title, string text, bool good)
    {
        if (_quiet) { picture.QueueFree(); return; }
        var card = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 14);
        card.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        card.MouseFilter = Control.MouseFilterEnum.Ignore;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        card.AddChild(row);
        row.AddChild(picture);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        row.AddChild(box);
        box.AddChild(KnowledgeTheme.Label(title, 22, good ? KnowledgeTheme.GoldDark : KnowledgeTheme.Alert, KnowledgeTheme.TitleFont));
        box.AddChild(KnowledgeTheme.Label(text, 18, KnowledgeTheme.Ink, wrap: true));
        _toasts.AddChild(card);
        var t = card.CreateTween();
        card.Modulate = Colors.Transparent;
        t.TweenProperty(card, "modulate", Colors.White, 0.4);
        t.TweenInterval(8);
        t.TweenProperty(card, "modulate", Colors.Transparent, 0.8);
        t.TweenCallback(Callable.From(card.QueueFree));
    }
}
