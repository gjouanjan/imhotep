using Godot;
using Imhotep.Simulation.Skills;

namespace Imhotep.Game;

/// <summary>
/// Onglets du savoir-faire et de l'atelier ; en haut à droite, les trois vues et la pyramide ouverte ; légende des projets,
/// fiche de la salle choisie dans les appartements et annonces des découvertes.
/// </summary>
public partial class SiteTools : CanvasLayer
{
    private Main _main = null!;
    private bool _quiet;
    private VBoxContainer _column = null!;
    private readonly Button[] _views = new Button[3];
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
        _column = new VBoxContainer { AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 10, Theme = WoodStyle.Theme };
        _column.AddThemeConstantOverride("separation", 6);
        var frame = HudFrame.On(this);
        frame.AddChild(_column);

        if (_main.Cutaway != null)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 2);
            row.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            _column.AddChild(row);
            string[] names = { "Extérieur", "Coupe", "Intérieur" };
            string[] tips = { "Le chantier vu du dehors", _main.Cutaway.Tips.cutaway, _main.Cutaway.Tips.inside };
            var group = new ButtonGroup();
            for (int k = 0; k < 3; k++)
            {
                var view = (SiteView)k;
                _views[k] = TombUi.Button(row, names[k], () => _main.Show(view), 17);
                _views[k].ToggleMode = true;
                _views[k].ButtonGroup = group;
                _views[k].TooltipText = tips[k] + " (Tab)";
            }
            _open = Add("Ouvrir la pyramide (C)", _main.Cutaway.Tips.open, _main.ToggleOpened);
        }
        var tabs = SideTabs.Of(_main);
        tabs.Add(0, "block_dressed_0", "Chantier", "Montrer ou cacher le panneau du chantier", _main.ToggleDock);
        if (_main.Sim.Skills != null) _skills = tabs.Add(10, "tool_aframe_level", "Savoir-faire", "", ToggleSkills);
        tabs.Add(20, "tailleur_chisel_e_0", "Atelier", "Mini-jeu : dresser une face de calcaire (T). Le chantier s'arrête et reprend au même instant.", _main.ToggleWorkshop);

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

    private Button Add(string text, string tip, Action pressed)
    {
        var b = TombUi.Button(_column, text, pressed, 17);
        b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        b.TooltipText = tip;
        return b;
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
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.15;

        var view = _main.Cutaway?.View ?? SiteView.Outside;
        if (_main.Cutaway != null) _views[(int)view].SetPressedNoSignal(true);
        if (_open != null)
        {
            _open.Visible = view == SiteView.Outside || _main.Cutaway is CutawayView { View: SiteView.Cutaway };
            _open.Text = _main.Opened ? "Refermer la pyramide (C)" : "Ouvrir la pyramide (C)";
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
        if (_quiet) return;
        var s = skills.Catalogue.Skills[news.Skill];
        var card = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 14);
        card.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        card.MouseFilter = Control.MouseFilterEnum.Ignore;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        card.AddChild(row);
        row.AddChild(new SkillEmblem { Skill = s.Id, CustomMinimumSize = new Vector2(72, 72) });
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        row.AddChild(box);
        box.AddChild(KnowledgeTheme.Label(news.Acquired ? $"Le chantier a compris : {s.Name}" : $"Essai manqué : {s.Name}", 22, news.Acquired ? KnowledgeTheme.GoldDark : KnowledgeTheme.Alert, KnowledgeTheme.TitleFont));
        box.AddChild(KnowledgeTheme.Label(news.Text, 18, KnowledgeTheme.Ink, wrap: true));
        _toasts.AddChild(card);
        var t = card.CreateTween();
        card.Modulate = Colors.Transparent;
        t.TweenProperty(card, "modulate", Colors.White, 0.4);
        t.TweenInterval(8);
        t.TweenProperty(card, "modulate", Colors.Transparent, 0.8);
        t.TweenCallback(Callable.From(card.QueueFree));
    }
}
