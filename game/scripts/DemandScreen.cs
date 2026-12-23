using Godot;
using Imhotep.Simulation;

namespace Imhotep.Game;

/// <summary>
/// Une demande du roi pendant le chantier : prêter des hommes à un autre ouvrage, ou bâtir le temple (« demandes » du monument).
/// Le panneau donne le prix de chaque réponse et dit ce qui est attesté. Le travail continue pendant que le joueur réfléchit.
/// </summary>
public partial class DemandScreen : CanvasLayer
{
    private const int Wide = 500;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private VBoxContainer _box = null!;
    private Button _reminder = null!;
    private Label? _delay;
    private int _asked = -1, _built = -1;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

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
        frame.AddChild(Tutorial.Mark(_panel, "demande"));
        _box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        _box.AddThemeConstantOverride("separation", 7);
        _panel.AddChild(_box);
        _reminder = WoodStyle.Carve(new Button
        {
            Text = "Le roi attend ta réponse (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both, OffsetTop = TopBar.Height + 24,
        }, true);
        _reminder.Pressed += Open;
        frame.AddChild(_reminder);
    }

    private static Label Text(Control parent, string text, int size, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, size, text, true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>« 20 maçons et 160 haleurs, 2 ans et demi ».</summary>
    private static string Price(Simulation.Monuments.RoyalDemandDef.OrderDef o)
    {
        var men = new List<string>();
        if (o.Masons > 0) men.Add($"{o.Masons} maçons");
        if (o.Haulers > 0) men.Add($"{o.Haulers} haleurs");
        return men.Count == 0 ? "personne ne part" : $"{string.Join(" et ", men)}, {Simulation.Simulation.Span(o.Years)}";
    }

    private void Fill(int demand)
    {
        _built = demand;
        foreach (var c in _box.GetChildren()) { _box.RemoveChild(c); c.QueueFree(); }
        var d = _main.Sim.Demands[demand];
        WoodStyle.Caption(_box, d.Title, 24);
        Text(_box, d.Text, 17, TombUi.Soft);
        _box.AddChild(new HSeparator());
        for (int k = 0; k < d.Orders.Count; k++)
        {
            int order = k;
            var o = d.Orders[k];
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            _box.AddChild(row);
            TombUi.Button(row, o.Name, () => { if (_main.Sim.AnswerDemand(demand, order)) Close(); }).CustomMinimumSize = new Vector2(228, 0);
            var price = Text(row, Price(o), 16, TombUi.Ink, 0);
            price.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            price.HorizontalAlignment = HorizontalAlignment.Right;
            string learnt = o.Teaches == null || _main.Sim.Skills is not { } skills ? "" : string.Concat(o.Teaches.Keys.Select(skills.Catalogue.IndexOf).Where(s => s >= 0 && !skills.Has(s)).Select(s => $" Ils y pratiqueront : {skills.Catalogue.Skills[s].Name.ToLower()}."));
            Text(_box, o.Tip + learnt, 15, TombUi.Soft);
        }
        _box.AddChild(new HSeparator());
        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        _box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        Text(said, $"« {d.Advice} »", 17, TombUi.Ink, Wide - 80);
        _box.AddChild(new HSeparator());
        foreach (var k in d.Known) Text(_box, $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {k.Text}", 15, TombUi.Soft);
        var end = new HBoxContainer();
        _box.AddChild(end);
        _delay = TombUi.Label(end, 16, "", true, TombUi.Soft);
        _delay.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        TombUi.Button(end, "Regarder le chantier", Close);
    }

    public void Open()
    {
        int demand = _main.Sim.PendingDemand;
        if (demand < 0) return;
        if (_built != demand) Fill(demand);
        _panel.Visible = true;
        MiniMap.Of(_main).Visible = false;
        Update(demand);
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = false;
        MiniMap.Of(_main).Visible = true;
    }

    private void Update(int demand)
    {
        int days = _main.Sim.DemandDaysLeft(demand);
        _delay!.Text = $"Le chantier continue. Sans réponse d'ici {days} jour{(days > 1 ? "s" : "")}, le contremaître répondra.";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = _built = -1; Close(); }
        int demand = sim.PlayerDecides ? sim.PendingDemand : -1;
        if (demand >= 0 && _asked != demand)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = demand; Sounds.Announce("decision"); Open(); }
        }
        if (demand < 0) Close();
        _reminder.Visible = demand >= 0 && !Shown && _main.HudShown && !_main.Occupied && sim.FlawedCourse < 0;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        Update(demand);
    }
}
