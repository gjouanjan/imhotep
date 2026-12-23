using Godot;
using Imhotep.Simulation;

namespace Imhotep.Game;

/// <summary>
/// Quatrième décision du bâtisseur : la crue. Combien de bateaux envoyer à Tourah, sachant que chacun emmène des haleurs
/// pour quatre mois. L'écran s'ouvre à la première crue de chaque projet ; ensuite l'ordre se répète et se change quand on veut (N).
/// </summary>
public partial class FloodScreen : CanvasLayer
{
    private const int Wide = 430;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private Label _title = null!, _intro = null!, _stock = null!, _used = null!, _left = null!, _brings = null!, _takes = null!, _advice = null!;
    private readonly List<Button> _boats = new();
    private Button _send = null!;
    private int _chosen, _asked = -1;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    /// <summary>On demande les bateaux une fois par projet. Un chantier d'un seul projet dure vingt ans : on y revient à chaque cinquième du monument.</summary>
    private static int Moment(Simulation.Simulation sim) => sim.Plan.Stages.Count > 1 ? sim.Site.CurrentStage : sim.Site.CurrentCourse * 5 / sim.Plan.Courses.Count;

    public override void _Ready()
    {
        Layer = 11;
        var frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        frame.AddChild(Tutorial.Mark(_panel, "crue"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 9);
        _panel.AddChild(box);
        _title = WoodStyle.Caption(box, "Prépare la crue", 24);
        _intro = Text(box, TombUi.Soft);
        box.AddChild(new HSeparator());
        _stock = Fact(box, "Calcaire de Tourah au quai");
        _used = Fact(box, "Employé depuis la dernière crue");
        _left = Fact(box, "Encore à livrer pour ce projet");
        box.AddChild(new HSeparator());

        TombUi.Label(box, 18, "Bateaux à envoyer");
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        box.AddChild(row);
        var group = new ButtonGroup();
        for (int n = 1; n <= _main.Sim.Config.Monument.Flood!.MostBoats; n++)
        {
            int boats = n;
            var b = TombUi.Button(row, n.ToString(), () => { _chosen = boats; Update(); });
            (b.ToggleMode, b.ButtonGroup, b.SizeFlagsHorizontal) = (true, group, Control.SizeFlags.ExpandFill);
            _boats.Add(b);
        }
        _brings = Fact(box, "Pierres par une crue ordinaire");
        _takes = Fact(box, "Haleurs partis pour quatre mois");
        box.AddChild(new HSeparator());

        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Hauler, 60, 48);
        _advice = Text(said, TombUi.Ink, Wide - 80);
        var end = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        end.AddThemeConstantOverride("separation", 10);
        box.AddChild(end);
        TombUi.Button(end, "Regarder le chantier", Close);
        _send = WoodStyle.Carve(new Button { FocusMode = Control.FocusModeEnum.None }, true);
        _send.Pressed += () => { if (_main.Sim.OrderFleet(_chosen)) Close(); };
        end.AddChild(_send);
    }

    private static Label Text(Control parent, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, 17, "", true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    private static Label Fact(Control parent, string name)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        TombUi.Label(row, 17, name, color: TombUi.Soft).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return TombUi.Label(row, 17);
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        if (!_main.Sim.HasFlood || _main.Sim.Site.AllPlaced) return;
        _chosen = _main.Sim.Fleet;
        _panel.Visible = true;
        MiniMap.Of(_main).Visible = false;
        Update();
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = false;
        MiniMap.Of(_main).Visible = true;
    }

    private void Update()
    {
        var sim = _main.Sim;
        bool now = sim.FleetAwaitsOrders;
        int stock = sim.StoneStock + sim.StoneExpected, left = sim.StoneToCome(), used = now ? sim.StoneUsedSince : sim.StoneUsedLastYear;
        _intro.Text = now
            ? "Le Nil monte. Pendant quatre mois, il portera les bateaux de Tourah jusqu'au chantier. Ensuite, presque plus rien n'arrivera avant l'an prochain."
            : sim.FleetOut > 0 ? "Les bateaux sont en route. Ton ordre vaudra pour la prochaine crue."
            : "Le Nil est bas : un bateau léger apporte quelques pierres par mois. Ton ordre vaudra pour la prochaine crue.";
        _stock.Text = sim.StoneExpected > 0 ? $"{sim.StoneStock}, et {sim.StoneExpected} attendus" : $"{sim.StoneStock} blocs";
        _used.Text = $"{(now ? sim.StoneUsedSince : used)} blocs";
        _used.GetParent<Control>().Visible = used > 0;
        _left.Text = $"{left} blocs";
        for (int k = 0; k < _boats.Count; k++) _boats[k].SetPressedNoSignal(k + 1 == _chosen);
        int brings = sim.FleetLoad(_chosen), takes = sim.FleetCrew(_chosen), haulers = sim.CountRole(Simulation.Agents.Role.Hauler) + sim.CountRole(Simulation.Agents.Role.Boatman);
        _brings.Text = $"{brings} blocs";
        _takes.Text = $"{takes} sur {haulers}";
        _advice.Text = "« " + Advice(takes / (float)Math.Max(1, haulers), stock, left) + " »";
        _send.Text = now ? _chosen == 1 ? "Envoyer ce bateau" : "Envoyer ces bateaux" : "Garder cet ordre";
    }

    /// <summary>Le chef des haleurs parle de ses hommes et du tas ; il ne donne pas de chiffre.</summary>
    private static string Advice(float share, int stock, int left)
    {
        string men = share > 0.45f ? "La moitié de mes hommes à la rame ! Qui tirera les pierres ?" : share > 0.25f ? "On se serrera sur les cordes tant qu'ils seront partis." : "Je garde presque tous mes bras sur la piste.";
        string pile = stock >= left ? " Et le tas suffit déjà pour ce projet." : stock == 0 ? " Mais le quai est vide, je te le rappelle." : "";
        return men + pile + " Le Nil décidera du reste : une crue basse porte moins.";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = -1; Close(); }
        if (sim.PlayerDecides && sim.FleetAwaitsOrders && _asked != Moment(sim) && !_main.Occupied && _main.HudShown)
        {
            _asked = Moment(sim);
            if (sim.Speed > 1) sim.Speed = 1;
            Sounds.Announce("decision");
            Open();
        }
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        if (sim.Site.AllPlaced) Close(); else Update();
    }
}
