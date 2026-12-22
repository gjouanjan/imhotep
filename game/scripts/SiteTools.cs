using Godot;
using Imhotep.Simulation.Skills;

namespace Imhotep.Game;

/// <summary>
/// Boutons en haut à gauche du chantier : les trois vues, la pyramide ouverte et les connaissances ; légende des projets,
/// fiche de la salle choisie dans les appartements et annonces des découvertes.
/// </summary>
public partial class SiteTools : CanvasLayer
{
    private Main _main = null!;
    private bool _campaign, _quiet;
    private VBoxContainer _column = null!;
    private readonly Button[] _views = new Button[3];
    private Button? _open, _skills;
    private PanelContainer _legend = null!, _room = null!;
    private Label _roomTitle = null!, _roomText = null!, _roomState = null!;
    private ProgressBar _roomDug = null!;
    private SkillsScreen? _screen;
    private VBoxContainer _toasts = null!;
    private double _refresh;

    public void Init(Main main, bool campaign) => (_main, _campaign) = (main, campaign);

    public override void _Ready()
    {
        Layer = 10;
        _column = new VBoxContainer { Position = new Vector2(8, _campaign ? 96 : 54), Theme = MapStyle.Theme };
        _column.AddThemeConstantOverride("separation", 6);
        AddChild(_column);

        if (_main.Cutaway != null)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 0);
            _column.AddChild(row);
            string[] names = { "Extérieur", "Coupe", "Intérieur" };
            string[] tips = { "Le chantier vu du dehors", "Le monument et ses appartements, l'un au-dessus de l'autre", "Les appartements souterrains à leur vraie taille" };
            var group = new ButtonGroup();
            for (int k = 0; k < 3; k++)
            {
                var view = (SiteView)k;
                _views[k] = KnowledgeTheme.Button(names[k], size: 16);
                _views[k].ToggleMode = true;
                _views[k].ButtonGroup = group;
                _views[k].TooltipText = tips[k] + " (Tab)";
                _views[k].Pressed += () => _main.Show(view);
                row.AddChild(_views[k]);
            }
            _open = Add("Ouvrir la pyramide (C)", "Retire la moitié avant pour voir les projets emboîtés", () => _main.Opened = !_main.Opened);
        }
        if (_main.Sim.Skills != null) _skills = Add("Connaissances (K)", "Ce que le chantier sait faire, et ce qu'il peut essayer", ToggleSkills);

        Add("Atelier du tailleur (T)", "Mini-jeu : dresser une face de calcaire. Le chantier s'arrête et reprend au même instant.", _main.ToggleWorkshop);

        _legend = KnowledgeTheme.Panel(new Color(KnowledgeTheme.PapyrusLight, 0.95f), 10);
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 4);
        _legend.AddChild(lines);
        lines.AddChild(KnowledgeTheme.Label("Trois projets, une pyramide", 18, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont));
        var plan = _main.Sim.Plan;
        for (int s = plan.Stages.Count - 1; s >= 0; s--)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            var swatch = new Panel { CustomMinimumSize = new Vector2(22, 16), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            swatch.AddThemeStyleboxOverride("panel", KnowledgeTheme.Box(new Color("dccfae") * BlockRenderer.StageTint(s, plan.Stages.Count), KnowledgeTheme.Border, 1, 0, 1));
            line.AddChild(swatch);
            string name = plan.StageName(s);
            line.AddChild(KnowledgeTheme.Label($"{s + 1}. {char.ToUpper(name[0])}{name[1..]}", 16, KnowledgeTheme.Ink));
            lines.AddChild(line);
        }
        _legend.Visible = false;
        _legend.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _column.AddChild(_legend);

        _room = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 16);
        _room.AnchorTop = _room.AnchorBottom = 1;
        _room.GrowVertical = Control.GrowDirection.Begin;
        _room.OffsetLeft = 8; _room.OffsetTop = _room.OffsetBottom = -8;
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        box.AddThemeConstantOverride("separation", 8);
        _room.AddChild(box);
        _roomTitle = KnowledgeTheme.Label("", 24, KnowledgeTheme.GoldDark, KnowledgeTheme.TitleFont);
        _roomText = KnowledgeTheme.Label("", 18, KnowledgeTheme.Ink, wrap: true);
        _roomDug = SkillsScreen.Bar(KnowledgeTheme.Gold, 12);
        _roomState = KnowledgeTheme.Label("", 17, KnowledgeTheme.InkSoft, KnowledgeTheme.ItalicFont, true);
        foreach (var c in new Control[] { _roomTitle, _roomText, _roomDug, _roomState }) box.AddChild(c);
        _room.Visible = false;
        AddChild(_room);

        _toasts = new VBoxContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 48, GrowHorizontal = Control.GrowDirection.Both, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_toasts);
    }

    private Button Add(string text, string tip, Action pressed)
    {
        var b = KnowledgeTheme.Button(text, size: 16);
        b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        b.TooltipText = tip;
        b.Pressed += pressed;
        _column.AddChild(b);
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
            _open.Visible = view != SiteView.Inside;
            _open.Text = _main.Opened ? "Refermer la pyramide (C)" : "Ouvrir la pyramide (C)";
        }
        _legend.Visible = _main.Opened && view != SiteView.Inside && _main.Sim.Plan.Stages.Count > 1;
        if (_skills != null && sim.Skills != null)
            _skills.Text = $"Connaissances (K) : {sim.Skills.Progress.Count(p => p >= 1f)}/{sim.Skills.Progress.Length}" + (sim.BlockingSkill >= 0 ? "  !" : "");
        ShowRoom();
    }

    private void ShowRoom()
    {
        int r = _main.Cutaway is { Mix: > 0.5f } cut ? cut.Interior.SelectedRoom : -1;
        _room.Visible = r >= 0;
        if (r < 0) return;
        var sim = _main.Sim;
        var def = sim.Config.Monument.Substructure!;
        bool ramp = r == def.Rooms.Count;
        _roomTitle.Text = ramp ? def.Entrance.Name : def.Rooms[r].Name;
        _roomText.Text = ramp ? def.Entrance.Text : def.Rooms[r].Text;
        var (dug, adorned) = sim.RoomState(r);
        bool fine = !ramp && def.Rooms[r].Adorned;
        _roomDug.Value = fine ? (dug + adorned) / 2 : dug;
        string id = ramp ? "" : def.Rooms[r].Requires;
        int k = id.Length > 0 && sim.Skills != null ? sim.Skills.Catalogue.IndexOf(id) : -1;
        _roomState.Text = dug < 1 ? $"Creusement : {dug * 100:F0} % de la roche enlevée."
            : k >= 0 && !sim.Skills!.Has(k) ? $"Creusée. Pour la parer, le chantier doit d'abord maîtriser : {sim.Skills.Catalogue.Skills[k].Name}."
            : !fine ? "Creusée ; ce passage reste en roche nue."
            : adorned < 1 ? $"Creusée. Décor posé à {adorned * 100:F0} %." : "Creusée et parée.";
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
