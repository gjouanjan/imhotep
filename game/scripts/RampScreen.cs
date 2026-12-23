using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Decisions;

namespace Imhotep.Game;

/// <summary>
/// Première décision du bâtisseur : la rampe de chaque agrandissement. Le joueur choisit pente, largeur et poteaux ;
/// le projet se dessine sur le terrain, le panneau en donne le prix et le contremaître son avis, sans désigner la bonne réponse.
/// </summary>
public partial class RampScreen : CanvasLayer
{
    private const int Wide = 430;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private HudFrame _frame = null!;
    private PanelContainer _panel = null!;
    private Label _title = null!, _intro = null!, _advice = null!, _log = null!;
    private Label _length = null!, _fill = null!, _haulers = null!, _loose = null!, _hold = null!;
    private readonly List<(int Value, Button Button)> _runs = new(), _widths = new();
    private CheckBox _posts = null!;
    private Button _start = null!, _tab = null!;
    private Toasts _toasts = null!;
    private RampGhost _ghost = null!;
    private int _stage, _run, _width, _asked = -1, _told;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    public override void _Ready()
    {
        Layer = 11;
        _ghost = new RampGhost { Name = "Projet de rampe", ZIndex = 90, Visible = false };
        _main.AddChild(_ghost);
        _frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        _frame.AddChild(Tutorial.Mark(_panel, "rampe"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 9);
        _panel.AddChild(box);
        _title = WoodStyle.Caption(box, "La rampe", 24);
        _intro = Text(box, 17, TombUi.Soft);

        var def = _main.Sim.Config.Monument;
        var choices = def.Ramp.Choices!;
        float side = def.BlockMeters ?? 1f;
        Choices(box, "Pente", choices.Runs, r => $"{RampDesign.CourseRatio / r * 100:0} %", _runs, r => _run = r);
        Choices(box, "Largeur", choices.Widths, w => $"{w * side:0} m", _widths, w => _width = w);
        _posts = new CheckBox { Text = "Poteaux de retenue, comme à Hatnoub", FocusMode = Control.FocusModeEnum.None, TooltipText = "On y enroule la corde pour retenir la charge. Il faut les planter dans le remblai : un quart de travail en plus." };
        _posts.Toggled += _ => Update();
        box.AddChild(_posts);
        box.AddChild(new HSeparator());

        _length = Fact(box, "Longueur");
        _fill = Fact(box, "Remblai à monter, puis à retirer");
        _haulers = Fact(box, "Haleurs pour la plus lourde pierre");
        _loose = Fact(box, "Si une corde cède");
        _hold = Fact(box, "Tenue du remblai");
        box.AddChild(new HSeparator());

        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        _advice = Text(said, 17, TombUi.Ink, Wide - 80);
        _log = Text(box, 16, TombUi.Soft);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 10);
        box.AddChild(row);
        TombUi.Button(row, "Regarder le chantier", Close);
        _start = WoodStyle.Carve(new Button { Text = "Élever cette rampe", FocusMode = Control.FocusModeEnum.None }, true);
        _start.Pressed += Approve;
        row.AddChild(_start);

        _toasts = Toasts.On(_frame);
        _tab = SideTabs.Of(_main).Add(5, "stock_rubble_1x1_lvl3", "Rampe", "Dessiner la rampe de l'agrandissement en cours (R)", Toggle);
    }

    private static Label Text(Control parent, int size, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, size, "", true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    private void Choices(Control parent, string name, IReadOnlyList<int> values, Func<int, string> text, List<(int, Button)> into, Action<int> set)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);
        TombUi.Label(row, 18, name).CustomMinimumSize = new Vector2(80, 0);
        var group = new ButtonGroup();
        foreach (int v in values)
        {
            var b = TombUi.Button(row, text(v), () => { set(v); Update(); });
            (b.ToggleMode, b.ButtonGroup, b.SizeFlagsHorizontal) = (true, group, Control.SizeFlags.ExpandFill);
            into.Add((v, b));
        }
    }

    private static Label Fact(Control parent, string name)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        TombUi.Label(row, 17, name, color: TombUi.Soft).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var value = TombUi.Label(row, 17);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        return value;
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        var sim = _main.Sim;
        _stage = sim.Site.CurrentStage;
        var d = sim.Site.DesignOf(_stage);
        (_run, _width) = (d.Run, d.Width);
        _posts.SetPressedNoSignal(d.Posts);
        _panel.Visible = true;
        MiniMap.Of(_main).Visible = false;
        Update();
        Aim();
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = _ghost.Visible = false;
        MiniMap.Of(_main).Visible = true;
    }

    private void Approve()
    {
        if (_main.Sim.DesignRamp(_stage, _run, _width, _posts.ButtonPressed)) Close();
    }

    /// <summary>La rampe entière et le monument, dans la partie de l'écran que le panneau laisse libre.</summary>
    private void Aim()
    {
        var window = GetViewport().GetVisibleRect().Size;
        float k = HudFrame.Factor(window);
        var free = HudFrame.Free(window);
        free.Size = new Vector2(window.X - free.Position.X - (Wide + 60) * k, free.Size.Y);
        // Cadrée sur la rampe la plus longue : la vue ne saute pas quand on compare.
        var shape = RampGhost.Bounds(_main.Sim, _stage, _main.Sim.Config.Monument.Ramp.LongestRun);
        float zoom = Math.Clamp(Math.Min(free.Size.X / shape.Size.X, free.Size.Y / shape.Size.Y) * 0.9f, 0.2f, _main.Camera.Fitted(1));
        _main.Camera.TargetZoom = zoom;
        _main.Look(shape.GetCenter() - (free.GetCenter() - window / 2f) / zoom);
    }

    private void Update()
    {
        var sim = _main.Sim;
        var site = sim.Site;
        bool open = !site.AllPlaced && site.CanDesign(_stage), posts = _posts.ButtonPressed;
        var d = sim.Preview(_stage, _run, _width);
        _title.Text = WoodStyle.Caps(site.AllPlaced ? "La rampe" : $"La rampe, pour {sim.Plan.StageName(_stage)}");
        _intro.Text = !open ? "Le remblai est commencé : on n'y change plus rien avant le prochain agrandissement."
            : $"Elle portera les pierres jusqu'à l'assise {d.Courses + 1}. Au premier panier versé, le choix sera définitif.";
        foreach (var (v, b) in _runs) { b.SetPressedNoSignal(v == _run); b.Disabled = !open && v != _run; }
        foreach (var (v, b) in _widths) { b.SetPressedNoSignal(v == _width); b.Disabled = !open && v != _width; }
        _posts.Disabled = !open;
        _start.Visible = open;
        _start.Text = site.DesignOf(_stage).Decided ? "Garder ce projet" : "Élever cette rampe";

        _length.Text = $"{d.LengthMeters:0} m";
        _fill.Text = $"{sim.RampBaskets(d, posts):# ##0} paniers".Trim();
        float heaviest = sim.Config.Monument.Materials.Values.Max(m => m.WeightMax);
        int needed = d.Haulers(heaviest, sim.WetTrack), crew = Math.Min(needed, sim.Sledges.CrewSize);
        _haulers.Text = needed > crew ? $"{crew}, il en faudrait {needed}" : crew.ToString();
        bool runs = d.RunsAway(sim.WetTrack), later = !sim.WetTrack && d.RunsAway(true);
        _loose.Text = runs ? "le traîneau dévale" : later ? "il s'arrête, tant que le sable est sec" : "le traîneau s'arrête";
        _loose.AddThemeColorOverride("font_color", runs || later ? TombUi.Alert : TombUi.Ink);
        int slump = sim.SlumpFrom(d);
        _hold.Text = slump < 0 ? "tient jusqu'en haut" : $"douteuse dès l'assise {slump + 1}";
        _hold.AddThemeColorOverride("font_color", slump < 0 ? TombUi.Ink : TombUi.Alert);

        _advice.Text = "« " + Advice(d, posts, runs || later, slump >= 0) + " »";
        _log.Text = Log(sim);
        _log.Visible = _log.Text.Length > 0;
        _ghost.Show(sim, _stage, _run, _width, open);
    }

    /// <summary>Le contremaître dit ce que chaque choix donne et ce qu'il prend.</summary>
    private static string Advice(RampDesign d, bool posts, bool danger, bool thin)
    {
        string slope = d.Slope > 0.25f ? "Courte, donc vite élevée. Mais il faudra des bras pour chaque pierre."
            : danger ? "Des équipes raisonnables et un remblai raisonnable. Reste la corde, le jour où elle lâchera."
            : "Une pierre lâchée y reste où elle est. En échange, c'est une montagne de gravats à élever, puis à redescendre.";
        string width = thin ? " Si étroite et si haute, elle travaillera." : d.Wide ? "" : " Étroite, elle demande moitié moins de paniers, et à cette hauteur elle tient.";
        string held = !posts ? "" : danger ? " Les poteaux retiendront presque toutes les charges perdues, mais il faut les planter." : " Des poteaux, ici ? Ils ne retiendront pas grand-chose.";
        return slope + width + held;
    }

    private static string Log(Simulation.Simulation sim)
    {
        var last = sim.Register.Where(e => !Quiet(e)).TakeLast(2).Select(e => Line(e).Title);
        return string.Join("\n", last);
    }

    /// <summary>Ce que le joueur a décidé lui-même, ou qu'un autre écran lui montre déjà, ne s'annonce pas.</summary>
    private static bool Quiet(SiteEvent e) => e.Kind is SiteEventKind.RampDesigned or SiteEventKind.FlawFound or SiteEventKind.SlopeOrdered or SiteEventKind.DemandAnswered || e.Kind is SiteEventKind.FlawOrdered or SiteEventKind.EdgesOrdered or SiteEventKind.GraniteOrdered && e.B < Simulation.Simulation.ByForeman;

    private static (string Title, string Text) Line(SiteEvent e)
    {
        string hurt = e.B switch { 0 => "personne n'est blessé", 1 => "un homme est blessé", _ => $"{e.B} hommes sont blessés" };
        return e.Kind switch
        {
            SiteEventKind.RopeBroken => ($"Une corde a cédé : {hurt}", "Le traîneau a dévalé la rampe. La pierre est abîmée et bloque le passage le temps d'être rechargée."),
            SiteEventKind.RampSlumped => ($"La rampe s'est éboulée à l'assise {e.A + 1} : {hurt}", "Trop haute pour sa largeur, elle a cédé. Il faut remonter le remblai avant de livrer d'autres pierres."),
            SiteEventKind.Exhausted => ($"{RestChoice.Names[e.A]} est à bout : {hurt}", "Ces hommes travaillent depuis trop de décades sans souffler. Laisse des équipes au repos, onglet Ouvriers."),
            SiteEventKind.FlawOrdered => ("Le contremaître a tranché : on cale", "Ton ordre s'est fait attendre. Les maçons glissent des cales et du mortier sous l'assise."),
            SiteEventKind.EdgesOrdered => ("Le contremaître a tranché : on tourne", "Ton ordre s'est fait attendre. Les faces tournent d'un rien à chaque assise, pour ramener les arêtes vers la pointe."),
            SiteEventKind.GraniteOrdered => e.A > 0
                ? ("Le contremaître a tranché : du granit au quart de la hauteur", $"Ton ordre s'est fait attendre. Le granit d'Assouan montera sur {e.A} assises.")
                : ("Le contremaître a tranché : on polit l'entrée et le temple", "Ton ordre s'est fait attendre. Ailleurs, le granit gardera ses bosses."),
            SiteEventKind.FlawOpened => ($"Un défaut s'est ouvert : {hurt}", "Le poids a fendu une assise que l'on n'avait pas refaite. Celle du sommet penche : les maçons la redressent, pierre par pierre."),
            SiteEventKind.Settled => ($"Le sol a cédé : {hurt}", "Un coin s'est enfoncé, des pierres de la base se sont fendues et le sommet penche. Les maçons le redressent avant de poser la suite."),
            _ => ("Projet de rampe arrêté", ""),
        };
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = -1; _told = sim.Register.Count; Close(); }
        // Le chantier attend une décision : le temps revient à son vrai rythme, et l'écran s'ouvre une seule fois.
        if (sim.RampAwaitsOrders && _asked != sim.Site.CurrentStage)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = sim.Site.CurrentStage; Sounds.Announce("decision"); Open(); }
        }
        for (; _told < sim.Register.Count; _told++)
        {
            var e = sim.Register[_told];
            if (Quiet(e) || !_main.HudShown || sim.Tick - e.Tick > 30 * sim.Config.TickRate) continue; // après une avance rapide, on n'annonce pas le passé
            var (title, text) = Line(e);
            _toasts.Show(WoodStyle.Picture(e.Kind switch { SiteEventKind.RopeBroken => "corde", SiteEventKind.Exhausted => "ouvriers", SiteEventKind.FlawOrdered or SiteEventKind.EdgesOrdered or SiteEventKind.GraniteOrdered or SiteEventKind.FlawOpened or SiteEventKind.Settled => "ciseau", _ => "stock_rubble_1x1_lvl3" }, new Vector2(72, 72)), title, text, false);
        }
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.15;
        _tab.SetPressedNoSignal(Shown);
        _tab.Modulate = !Shown && sim.RampAwaitsOrders ? Colors.White.Lerp(new Color("ffb45a"), 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 250f)) : Colors.White;
        if (!Shown) return;
        if (_stage != sim.Site.CurrentStage) Open(); else Update();
    }
}

/// <summary>Rampe projetée, dessinée en transparence sur le terrain : dessus, flanc et arêtes.</summary>
public partial class RampGhost : Node2D
{
    private Vector2[] _top = Array.Empty<Vector2>(), _side = Array.Empty<Vector2>();
    private Vector2[] _steps = Array.Empty<Vector2>(), _monument = Array.Empty<Vector2>();
    private (int, int, int, bool) _drawn;

    private static Vector2 At(float bx, float by, float layer) => Iso.ToScreen(bx / 2f, by / 2f) - new Vector2(0, layer * Iso.BlockLayerH);

    /// <summary>Pied et sommet de la rampe, en colonnes de blocs, et assises à gravir.</summary>
    private static (int Foot, int Head, int Rise) Span(Simulation.Simulation sim, int stage, int run)
    {
        int rise = sim.Plan.FrontalTop(stage), head = rise == 0 ? sim.Plan.OriginBX : sim.Plan.Stages[stage][rise - 1].X0;
        return (head - run * rise, head, rise);
    }

    /// <summary>Emprise à l'écran du monument et de sa rampe.</summary>
    public static Rect2 Bounds(Simulation.Simulation sim, int stage, int run)
    {
        var (foot, _, rise) = Span(sim, stage, run);
        var c = sim.Plan.Stages[stage][0];
        int mid = sim.Plan.OriginBY + sim.Plan.Definition.Base.Depth / 2;
        var r = new Rect2(At(foot, mid - 2, 0), Vector2.Zero);
        foreach (var p in new[] { At(foot, mid + 2, 0), At(c.X0, c.Y1, 0), At(c.X1, c.Y1, 0), At(c.X1, c.Y0, 0), At(c.X0, c.Y0, 0), At((c.X0 + c.X1) / 2f, mid, rise + 1) }) r = r.Expand(p);
        return r;
    }

    public void Show(Simulation.Simulation sim, int stage, int run, int width, bool visible)
    {
        Visible = visible;
        if (!visible || _drawn == (stage, run, width, true)) return;
        _drawn = (stage, run, width, true);
        var (foot, head, rise) = Span(sim, stage, run);
        int y0 = sim.Plan.OriginBY + sim.Plan.Definition.Base.Depth / 2 - width / 2, y1 = y0 + width;
        _top = new[] { At(foot, y0, 0), At(head, y0, rise), At(head, y1, rise), At(foot, y1, 0) };
        _side = new[] { At(foot, y1, 0), At(head, y1, rise), At(head, y1, 0) };
        _steps = Enumerable.Range(1, Math.Max(0, rise - 1)).SelectMany(h => new[] { At(foot + run * h, y0, h), At(foot + run * h, y1, h) }).ToArray();
        // Silhouette de l'agrandissement : arêtes de chaque gradin tournées vers nous, et bord de son dessus.
        var courses = sim.Plan.Stages[stage];
        var edges = new List<Vector2>();
        for (int k = 0; k < courses.Count; k++)
        {
            var c = courses[k];
            void Edge(float ax, float ay, float az, float bx, float by, float bz) { edges.Add(At(ax, ay, az)); edges.Add(At(bx, by, bz)); }
            int z = c.Layer;
            foreach (var (x, y) in new[] { (c.X0, c.Y1), (c.X1, c.Y1), (c.X1, c.Y0) }) Edge(x, y, z, x, y, z + 1);
            bool low = k == 0 || courses[k - 1].X0 != c.X0, rim = k + 1 == courses.Count || courses[k + 1].X0 != c.X0;
            if (low) { Edge(c.X0, c.Y1, z, c.X1, c.Y1, z); Edge(c.X1, c.Y1, z, c.X1, c.Y0, z); }
            if (rim) { Edge(c.X0, c.Y1, z + 1, c.X1, c.Y1, z + 1); Edge(c.X1, c.Y1, z + 1, c.X1, c.Y0, z + 1); Edge(c.X1, c.Y0, z + 1, c.X0, c.Y0, z + 1); Edge(c.X0, c.Y0, z + 1, c.X0, c.Y1, z + 1); }
        }
        _monument = edges.ToArray();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_monument.Length > 1) DrawMultiline(_monument, new Color("fff3d0", 0.7f), 3);
        if (_top.Length == 0 || _side[0] == _side[1]) return;
        Color fill = new("2fb5a8"), line = new("fff3d0");
        DrawColoredPolygon(_side, new Color(fill.Darkened(0.35f), 0.55f));
        DrawColoredPolygon(_top, new Color(fill, 0.5f));
        if (_steps.Length > 1) DrawMultiline(_steps, new Color(line, 0.45f), 2);
        DrawPolyline(_top.Append(_top[0]).ToArray(), line, 4, true);
        DrawPolyline(_side.Append(_side[0]).ToArray(), line, 4, true);
    }
}
