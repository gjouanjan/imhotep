using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Interface du chantier (§12), d'après le rendu de Guillaume : stocks et temps en haut, onglets à gauche, panneau du bas
/// à trois pages (construction, logistique, ouvriers) et « pourquoi ça bloque » (§8.5). La fiche du bloc choisi se pose à droite.
/// </summary>
public partial class ConstructionHud : CanvasLayer
{
    private Main _main = null!;
    private Label _bannerText = null!;
    private TopBar _top = null!;
    private HudFrame _frame = null!;
    private SiteDock _dock = null!;
    private (ProgressBar Bar, Label Value) _whole, _courseGauge, _rampGauge;
    private readonly List<Label> _stones = new();
    private Label _ramp = null!, _quarry = null!, _boat = null!, _quay = null!, _crews = null!, _reserve = null!;
    private readonly List<Label> _paces = new();
    private PanelContainer _inspector = null!;
    private Label _inspectorText = null!;
    private PanelContainer _banner = null!;
    private readonly List<(Role Role, SiteDock.Crew Row)> _roles = new();
    private int[] _materialTotal = Array.Empty<int>();
    private MonumentPlan? _counted;
    private double _refresh;
    private Simulation.Simulation? _doneSim;
    private const double AnnounceSeconds = 14;
    private Simulation.Simulation? _stageSim;
    private int _stage;
    private double _announce;
    private float _doneAt;

    private static readonly Role[] Assignable = { Role.Quarryman, Role.Hauler, Role.Mason, Role.RampBuilder, Role.Digger };

    public void Init(Main main) => _main = main;

    /// <summary>Haut du panneau du bas, dans le cadre de l'interface : les fiches se posent au-dessus.</summary>
    public float DockTop => _dock.Visible ? _dock.Position.Y : _frame.Size.Y;

    /// <summary>Montre ou cache toute l'interface du chantier : bandeau, onglets, mini-carte et panneaux.</summary>
    public void SetShown(bool on) => Visible = _top.Visible = SideTabs.Of(_main).Visible = MiniMap.Of(_main).Visible = on;

    public void ShowPage(string name) => _dock.Show(name);
    public void ToggleDock() => _dock.ToggleLast();

    private static int Used(int[] slots) => slots.Count(v => v >= 0);

    private static string StoneIcon(string key) => key.Contains("granit") ? "granit" : key.Contains("tourah") ? "calcaire_fin" : "calcaire";

    /// <summary>Nom court d'une pierre, d'après sa carrière : Saqqara, Gizeh, Tourah ; le granit garde le sien.</summary>
    private static string StoneName(string name) => name.Contains("ranit") ? "Granit" : name[(name.LastIndexOf(' ') + 1)..];

    /// <summary>Blocs d'un matériau qui attendent à la carrière, au quai ou à l'entrepôt.</summary>
    private int InStock(int material)
    {
        var site = _main.Sim.Site;
        int n = 0;
        foreach (var slots in new[] { site.QuarrySlotBlock, site.QuaySlotBlock, site.YardSlotBlock })
            foreach (int b in slots) if (b >= 0 && _main.Sim.Blocks.Material[b] == material) n++;
        return n;
    }

    public override void _Ready()
    {
        var plan = _main.Sim.Plan;
        _top = new TopBar { Timeline = () => _main.OpenTimeline(), Menu = SiteMenu.Of(_main).Toggle };
        AddChild(_top);
        _top.SetReign(TopBar.Reign(plan.Definition.Id));
        for (int m = 0; m < plan.MaterialKeys.Count; m++)
        {
            int material = m;
            _top.AddStock(StoneIcon(plan.MaterialKeys[m]), $"{plan.Material(m).Name} : blocs en attente à la carrière, au quai ou à l'entrepôt", () => InStock(material).ToString());
        }
        _top.AddStock("stock_rubble_1x1_lvl3", "Paniers de gravats pour la rampe", () => _main.Sim.Site.Rubble.ToString());
        _top.AddStock("sledge_empty", "Traîneaux en mission", () => $"{Enumerable.Range(0, _main.Sim.Sledges.Count).Count(k => _main.Sim.Sledges.Job[k] != SledgeJob.None)} / {_main.Sim.Sledges.Count}");
        _top.AddStock("ouvriers", "Ouvriers affectés à un métier, sur l'ensemble du chantier", () => $"{_main.Sim.Workers.Count - _main.Sim.CountRole(Role.Reserve)} / {_main.Sim.Workers.Count}");
        _top.SetClock(() => TopBar.Duration(_main.Sim.SiteSeconds), _main.Sim.SpeedLevels, () => _main.Sim.Speed, v => _main.Sim.Speed = v);

        _frame = HudFrame.On(this);
        _dock = new SiteDock();
        _frame.AddChild(_dock);
        _dock.SetPicture(plan.Definition.Id);

        var build = _dock.Page("construction");
        var progress = SiteDock.Column(build, "Suivi des progrès", 200);
        _whole = SiteDock.Gauge(progress, "echafaudage", "or", "Ensemble du monument");
        _courseGauge = SiteDock.Gauge(progress, "ciseau", "verte", "Assise en cours : blocs posés");
        _rampGauge = SiteDock.Gauge(progress, "stock_rubble_1x1_lvl3", "bleue", "Rampe : assise desservie, sur l'assise à atteindre");
        var teams = SiteDock.Column(build, "Affectation des ouvriers", 214);
        foreach (var r in new[] { Role.Quarryman, Role.Hauler, Role.Mason }) AddCrew(teams, r, false);
        var stones = SiteDock.Column(build, "Blocs posés", 208);
        for (int m = 0; m < Math.Min(3, plan.MaterialKeys.Count); m++)
            _stones.Add(SiteDock.Entry(stones, StoneIcon(plan.MaterialKeys[m]), StoneName(plan.Material(m).Name), plan.TotalBlocks > 9999 ? 112 : 84));
        if (plan.MaterialKeys.Count < 3) _paces.Add(SiteDock.Entry(stones, "construction", "Par minute", 84));

        var logistics = _dock.Page("logistique");
        var supply = SiteDock.Column(logistics, "Approvisionnement", 325);
        _quarry = SiteDock.Entry(supply, "logistique", "Fronts de carrière", 130);
        _boat = SiteDock.Entry(supply, "boat_cargo_sail_e", plan.Wrap != null ? "Bateau (Tourah, Assouan)" : "Bateau de Tourah", 130);
        _quay = SiteDock.Entry(supply, "calcaire", "Places au quai", 130);
        var haul = SiteDock.Column(logistics, "Transport", 325);
        _crews = SiteDock.Entry(haul, "corde", "Équipages complets", 130);
        _ramp = SiteDock.Entry(haul, "stock_rubble_1x1_lvl3", "Rampe", 130);
        _paces.Add(SiteDock.Entry(haul, "construction", "Pose par minute", 130));

        var people = _dock.Page("ouvriers");
        var left = SiteDock.Column(people, "Carrière et transport", 325);
        foreach (var r in new[] { Role.Quarryman, Role.Hauler, Role.RampBuilder }) AddCrew(left, r, true);
        var right = SiteDock.Column(people, "Pose et creusement", 325);
        foreach (var r in new[] { Role.Mason, Role.Digger }) AddCrew(right, r, true);
        _reserve = SiteDock.Entry(right, "ouvriers", "Réserve, au camp", 130);

        SideTabs.Of(_main).AddPages(_dock,
            (0, "construction", "Construction", "Avancement, équipes et blocs", "construction"),
            (1, "logistique", "Logistique", "Carrière, bateau, quai, traîneaux et rampe", "logistique"),
            (2, "buste_ouvrier", "Ouvriers", "Répartir les ouvriers entre les métiers", "ouvriers"));

        _inspector = TombUi.Panel();
        _inspector.CustomMinimumSize = new Vector2(360, 0);
        _inspectorText = TombUi.Label(_inspector, 17);
        _inspector.Visible = false;
        _frame.AddChild(_inspector);
        _banner = TombUi.Banner(_frame, out _bannerText);
    }

    private void AddCrew(Control parent, Role role, bool named) =>
        _roles.Add((role, new SiteDock.Crew(parent, role, WorkerStore.RoleLabel(role), named, wanted => Assign(role, wanted))));

    /// <summary>Prend ou rend des ouvriers à la réserve ; ceux qui sont occupés changent de poste dès qu'ils ont fini.</summary>
    private void Assign(Role role, int wanted)
    {
        var sim = _main.Sim;
        int now = sim.CountRole(role) - sim.PendingFor(role);
        for (; now < wanted && sim.RequestRoleChange(Role.Reserve, role); now++) { }
        for (; now > Math.Max(0, wanted) && sim.RequestRoleChange(role, Role.Reserve); now--) { }
        _refresh = 0;
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.25;

        var site = sim.Site;
        var plan = sim.Plan;
        var def = plan.Definition;
        var (pi, phase) = sim.CurrentPhase();
        int k = Math.Min(site.CurrentCourse, plan.Courses.Count - 1);
        _dock.SetTitle($"Chantier : {def.Name} (phase {pi + 1}/{def.Phases.Count} : {phase.Name})");
        _whole.Bar.Value = (double)sim.Blocks.PlacedCount / sim.Blocks.Count;
        _whole.Value.Text = $"{Math.Floor(_whole.Bar.Value * 100):0} %";
        _courseGauge.Bar.Value = site.AllPlaced ? 1 : (double)site.PlacedPerCourse[k] / plan.Courses[k].Count;
        _courseGauge.Value.Text = site.AllPlaced ? "Posé" : $"{site.PlacedPerCourse[k]} / {plan.Courses[k].Count}";
        _courseGauge.Value.TooltipText = _courseGauge.Bar.GetParent<Control>().TooltipText = site.AllPlaced
            ? sim.Polishing ? $"Parement taillé en biais : {plan.Layers - 1 - sim.PolishLayer}/{plan.Layers} assises, du sommet vers la base" : "Toutes les assises sont posées"
            : $"Assise {plan.Courses[k].Layer + 1} sur {plan.Stages[site.CurrentStage].Count}{(def.Smooth ? "" : $", gradin {plan.Courses[k].Step + 1}")} : blocs posés";

        if (_counted != plan)
        {
            _counted = plan;
            _materialTotal = new int[plan.MaterialKeys.Count];
            foreach (byte m in sim.Blocks.Material) _materialTotal[m]++;
        }
        var placed = new int[_materialTotal.Length];
        for (int b = 0; b < sim.Blocks.Count; b++) if (sim.Blocks.State[b] is BlockState.Placed or BlockState.Finished) placed[sim.Blocks.Material[b]]++;
        for (int m = 0; m < _stones.Count; m++) _stones[m].Text = $"{placed[m]:# ##0} / {_materialTotal[m]:# ##0}".Trim();

        int crewed = 0;
        for (int s = 0; s < sim.Sledges.Count; s++)
            if (sim.Sledges.CrewCount(s) == sim.Sledges.Size[s]) crewed++;
        string boat = site.Boat switch
        {
            BoatState.Away => site.BoatCargo.Count > 0 ? "en route" : $"départ dans {TopBar.Duration(Math.Max(0, site.BoatTimer) * sim.RealTimeRatio)}",
            BoatState.Arriving => $"arrive ({site.BoatCargo.Count} blocs)",
            BoatState.Docked => $"à quai ({site.BoatCargo.Count} à bord)",
            _ => "repart à vide",
        };
        int served = site.RampServedCourse();
        int goal = Math.Max(site.RampTarget, plan.Wrap != null ? plan.Courses[k].Layer + (site.CourseDelivered ? 1 : 0) : 0) + 1;
        bool noRamp = site.RampColumns == 0, removal = site.AllPlaced || site.RampRemoval;
        _ramp.Text = noRamp ? "aucune" : removal ? site.RampHasFill() ? $"démontage ({site.RampFillUnits()})" : "démontée" : $"assise {served + 1} sur {goal}";
        _rampGauge.Bar.Value = noRamp || removal ? 0 : Math.Min(1, (served + 1.0) / goal);
        _rampGauge.Value.Text = noRamp ? "Aucune" : removal ? site.RampHasFill() ? "Retrait" : "Retirée" : $"{served + 1} / {goal}";
        _quarry.Text = $"{Used(site.QuarrySlotBlock)} / {site.QuarrySlots.Count}";
        _boat.Text = boat;
        _quay.Text = $"{Used(site.QuaySlotBlock)} / {site.QuaySlots.Count}";
        _crews.Text = $"{crewed} / {sim.Sledges.Count}";
        foreach (var p in _paces) p.Text = sim.PlacementsLastMinute.ToString();
        _dock.SetChallenge(sim.Diagnostics, phase.Name, phase.Description);

        int reserve = sim.CountRole(Role.Reserve);
        _reserve.Text = reserve.ToString();
        foreach (var (role, row) in _roles)
        {
            int pending = sim.PendingFor(role), n = sim.CountRole(role) - pending;
            row.Update(n, sim.Workers.Count, pending > 0 ? $"{pending} en train de changer de poste" : WorkerStore.RoleLabel(role));
        }

        int sel = _main.Logistics.SelectedBlock;
        _inspector.Visible = sel >= 0;
        TombUi.AboveDock(_inspector, DockTop);
        if (sel >= 0) _inspectorText.Text = sim.DescribeBlock(sel);

        bool complete = sim.IsComplete;
        // Le roi voit plus grand : le nouveau projet est annoncé quelques secondes.
        if (_stageSim != sim) { _stageSim = sim; _stage = site.CurrentStage; _announce = 0; }
        else if (site.CurrentStage != _stage)
        {
            _stage = site.CurrentStage;
            _announce = AnnounceSeconds;
            _bannerText.Text = $"Nouveau projet : {plan.StageName(_stage)}\n{plan.StageAnnouncement(_stage)}";
        }
        _announce -= 0.25;
        _banner.Visible = (complete || _announce > 0) && _main.Cutaway is not { View: not SiteView.Outside };
        if (complete && _doneSim != sim) { _doneSim = sim; _doneAt = (float)sim.SiteSeconds; } // le chronomètre s'arrête à l'achèvement
        if (complete)
            _bannerText.Text = $"{def.Name} : chantier achevé !\n{sim.Blocks.Count} blocs posés en {TopBar.Duration(_doneAt)} de chantier.";
    }
}
