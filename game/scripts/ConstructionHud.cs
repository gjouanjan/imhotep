using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Supply;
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
    private Label _ramp = null!, _quarry = null!, _boat = null!, _quay = null!, _crews = null!, _reserve = null!, _granary = null!;
    private Label? _rubble;
    private RationChoice? _rations;
    private RestChoice? _rest;
    private Button? _floodOrder;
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
    private double _announce, _finished = AnnounceSeconds;
    private float _doneAt;

    private static readonly Role[] Assignable = { Role.Quarryman, Role.Hauler, Role.Mason, Role.RampBuilder, Role.Digger };

    public void Init(Main main) => _main = main;

    /// <summary>Haut du panneau du bas, dans le cadre de l'interface : les fiches se posent au-dessus.</summary>
    public float DockTop => _dock.Visible ? _dock.Position.Y : _frame.Size.Y;

    /// <summary>Montre ou cache toute l'interface du chantier : bandeau, onglets, mini-carte et panneaux.</summary>
    public void SetShown(bool on) => Visible = _top.Visible = SideTabs.Of(_main).Visible = MiniMap.Of(_main).Visible = on;

    public void ShowPage(string name) => _dock.Show(name);
    public string Page => _dock.Shown;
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
        if (_main.Sim.Supply != null)
        {
            string per = "Une ration ordinaire : dix pains et deux cruches de bière par jour.";
            _top.AddStock("grain", "Sacs de grain au grenier, d'environ 48 litres.\nIl en arrive au début de chaque mois, plus ou moins selon la dernière récolte.", () => TopBar.Count(_main.Sim.Supply!.Grain));
            _top.AddStock("pain", $"Pains cuits. {per}", () => TopBar.Count(_main.Sim.Supply!.Bread));
            _top.AddStock("tool_water_jar", $"Cruches de bière. {per}", () => TopBar.Count(_main.Sim.Supply!.Beer));
        }
        for (int m = 0; m < plan.MaterialKeys.Count; m++)
        {
            int material = m;
            _top.AddStock(StoneIcon(plan.MaterialKeys[m]), $"{plan.Material(m).Name} : blocs en attente à la carrière, au quai ou à l'entrepôt", () => InStock(material).ToString());
        }
        if (_main.Sim.Supply == null) _top.AddStock("stock_rubble_1x1_lvl3", "Paniers de gravats pour la rampe", () => _main.Sim.Site.Rubble.ToString());
        if (_main.Sim.Supply == null) _top.AddStock("sledge_empty", "Traîneaux en mission", () => $"{Enumerable.Range(0, _main.Sim.Sledges.Count).Count(k => _main.Sim.Sledges.Job[k] != SledgeJob.None)} / {_main.Sim.Sledges.Count}");
        _top.AddStock("ouvriers", "Ouvriers affectés à un métier, sur l'ensemble du chantier", () => $"{_main.Sim.Workers.Count - _main.Sim.CountRole(Role.Reserve)} / {_main.Sim.Workers.Count}", () => ForemanScreen.Tip(_main.Sim.Foreman));
        _top.SetClock(() => _main.Sim.Date?.MonthText ?? TopBar.Duration(_main.Sim.SiteSeconds), _main.Sim.SpeedLevels, () => _main.Sim.Speed, v => _main.Sim.Speed = v);

        _top.ClockTip = () => $"{(_main.Sim.Date is { } d ? $"{d.SeasonName} : {d.SeasonText}. Jour {d.Day}.\n" : "")}Durée du chantier : {TopBar.Duration(_main.Sim.SiteSeconds)}";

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
        var stones = SiteDock.Column(build, "Blocs posés", 222);
        for (int m = 0; m < Math.Min(3, plan.MaterialKeys.Count); m++)
            _stones.Add(SiteDock.Entry(stones, StoneIcon(plan.MaterialKeys[m]), StoneName(plan.Material(m).Name), plan.TotalBlocks > 9999 ? 112 : 84));
        if (plan.MaterialKeys.Count < 3) _paces.Add(SiteDock.Entry(stones, "construction", "Par minute", 84));

        var logistics = _dock.Page("logistique");
        bool fed = _main.Sim.Supply != null;
        int wide = fed ? 204 : 325, value = fed ? 104 : 130;
        var supply = SiteDock.Column(logistics, "Approvisionnement", wide);
        _quarry = SiteDock.Entry(supply, "logistique", fed ? "Carrière" : "Fronts de carrière", value);
        _boat = SiteDock.Entry(supply, "boat_cargo_sail_e", fed ? "Bateau" : plan.Definition.Materials.Keys.Any(k => k.StartsWith("granit")) ? "Bateau (Tourah, Assouan)" : "Bateau de Tourah", value);
        _quay = SiteDock.Entry(supply, "calcaire", fed ? "Quai" : "Places au quai", value);
        if (_main.Sim.HasFlood)
        {
            // La pierre de Tourah vient au tas du quai : c'est lui qui compte, et l'ordre à la flotte se change ici.
            _quay.GetParent().GetParent().GetParent<Control>().Visible = false;
            _floodOrder = TombUi.Button(supply, "", _main.PrepareFlood, 15);
            _floodOrder.CustomMinimumSize = new Vector2(0, 27);
            _floodOrder.TooltipText = "Calcaire de Tourah entassé au quai, et bateaux envoyés à chaque crue (N)";
        }
        var haul = SiteDock.Column(logistics, "Transport", wide);
        _crews = SiteDock.Entry(haul, "corde", fed ? "Attelages" : "Équipages complets", value);
        _ramp = SiteDock.Entry(haul, "stock_rubble_1x1_lvl3", "Rampe", value);
        if (fed) _rubble = SiteDock.Entry(haul, "tool_basket", "Gravats", value);
        else _paces.Add(SiteDock.Entry(haul, "construction", "Pose par minute", value));
        if (fed)
        {
            var food = SiteDock.Column(logistics, "Vivres", 236);
            AddCrew(food, Role.Baker, false);
            _granary = SiteDock.Entry(food, "grain", "Au grenier", 118);
            _rations = new RationChoice(food, _main.Sim.Supply!, () => _refresh = 0);
        }

        var people = _dock.Page("ouvriers");
        var left = SiteDock.Column(people, "Carrière et transport", _main.Sim.HasPhyles ? 290 : 325);
        foreach (var r in new[] { Role.Quarryman, Role.Hauler, Role.RampBuilder }) AddCrew(left, r, true);
        var right = SiteDock.Column(people, _main.Sim.HasShaft ? "Pose et creusement" : "Pose", _main.Sim.HasPhyles ? 290 : 325);
        foreach (var r in _main.Sim.HasShaft ? new[] { Role.Mason, Role.Digger } : new[] { Role.Mason }) AddCrew(right, r, true);
        _reserve = SiteDock.Entry(right, "ouvriers", "Réserve, au camp", 130);
        if (_main.Sim.HasPhyles) _rest = new RestChoice(SiteDock.Column(people, "Équipes au repos", 190), () => _main.Sim, () => _refresh = 0);

        SideTabs.Of(_main).AddPages(_dock,
            (0, "construction", "Construction", "Avancement, équipes et blocs", "construction"),
            (1, "logistique", "Logistique", "Carrière, bateau, quai, traîneaux et rampe", "logistique"),
            (2, "buste_ouvrier", "Ouvriers", "Répartir les ouvriers entre les métiers", "ouvriers"));

        _inspector = TombUi.Panel();
        _inspector.CustomMinimumSize = new Vector2(360, 0);
        _inspectorText = TombUi.Label(_inspector, 17, "", true);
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

        // Avant la première pierre d'un projet, la jauge suit le terrain, puis le puits.
        if (!site.AllPlaced && !sim.FoundationsReady)
        {
            int stage = site.CurrentStage;
            float ground = sim.GroundProgress(stage), shafts = sim.ShaftProgress(stage);
            (string what, float done, string tip) = ground < 1 ? ("Sol", ground, def.Groundwork?.Pavement != null ? "Roche nivelée, puis socle de calcaire fin posé, avant la première assise" : "Terrain dégagé et nivelé avant la première pierre")
                : shafts < 1 ? ("Puits", shafts, "Puits de l'est creusés avant d'être recouverts")
                : ("Puits", sim.PitProgress, "Grand puits creusé et caveau de granit bâti avant la première pierre");
            _courseGauge.Bar.Value = done;
            _courseGauge.Value.Text = $"{what} {Math.Floor(done * 100):0} %";
            _courseGauge.Value.TooltipText = _courseGauge.Bar.GetParent<Control>().TooltipText = tip;
        }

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
            BoatState.Away => site.BoatLoad > 0 ? "en route" : $"départ dans {TopBar.Duration(Math.Max(0, site.BoatTimer) * sim.RealTimeRatio)}",
            BoatState.Arriving => $"arrive ({site.BoatLoad} blocs)",
            BoatState.Docked => $"à quai ({site.BoatLoad} à bord)",
            _ => "repart à vide",
        };
        int served = site.RampServedCourse();
        int goal = Math.Max(site.RampTarget, plan.Wrap is { Columns.Count: > 0 } ? plan.Courses[k].Layer + (site.CourseDelivered ? 1 : 0) : 0) + 1;
        bool noRamp = site.RampColumns == 0, removal = site.AllPlaced || site.RampRemoval;
        _ramp.Text = noRamp ? "aucune" : removal ? site.RampHasFill() ? $"démontage ({site.RampFillUnits()})" : "démontée" : $"assise {Math.Min(served + 1, goal)} sur {goal}";
        _rampGauge.Bar.Value = noRamp || removal ? 0 : Math.Min(1, (served + 1.0) / goal);
        _rampGauge.Value.Text = noRamp ? "Aucune" : removal ? site.RampHasFill() ? "Retrait" : "Retirée" : $"{Math.Min(served + 1, goal)} / {goal}";
        if (sim.Supply is { } food)
        {
            var date = food.Date;
            _top.SetReign(TopBar.Reign(def.Id, date.Year, def.Reign), $"{def.Period}{TopBar.Promise(date.Year, def.Reign)}\nLes années se comptaient par règne. \nSous l'Ancien Empire, on les nommait souvent d'après le recensement du bétail,\ntenu tous les deux ans : {(date with { Year = def.Reign?.RulerIn(date.Year).Year ?? date.Year }).CountText}.\nLa place du chantier dans le règne est une hypothèse.");
            _granary.Text = $"{food.MonthsLeft(sim.Workers.Count):0.0} mois".Replace('.', ',');
            _granary.TooltipText = $"Dernière livraison : {food.LastDelivery:0} sacs. Le grenier contient au plus {SupplyState.GranaryMonths:0} mois de grain.\nAllure du travail : {food.Vigor * 100:0} %.";
            _rations?.Mark(food.Ration);
        }
        _quarry.Text = $"{Used(site.QuarrySlotBlock)} / {site.QuarrySlots.Count}";
        _boat.Text = sim.Supply == null ? boat : boat.Replace(" à bord", "").Replace(" blocs", "").Replace("départ dans", "dans");
        _boat.TooltipText = "Bateau : " + boat;
        _quay.Text = $"{Used(site.QuaySlotBlock)} / {site.QuaySlots.Count}";
        if (_floodOrder != null) _floodOrder.Text = $"Tourah : {sim.StoneStock} blocs, {sim.Fleet} bateau{(sim.Fleet > 1 ? "x" : "")}";
        _crews.Text = $"{crewed} / {sim.Sledges.Count}";
        if (_rubble != null) (_rubble.Text, _rubble.TooltipText) = ($"{site.Rubble} paniers", "Paniers de gravats au tas, pour élever la rampe et mener des essais");
        _whole.Value.TooltipText = $"{sim.PlacementsLastMinute} blocs posés dans la dernière minute";
        foreach (var p in _paces) p.Text = sim.PlacementsLastMinute.ToString();
        _dock.SetChallenge(sim.Diagnostics, phase.Name, phase.Description);

        int reserve = sim.CountRole(Role.Reserve);
        _reserve.Text = sim.Wounded > 0 ? $"{reserve} ({sim.Wounded} blessés)" : reserve.ToString();
        if (sim.MenAway is > 0 and var lent) _reserve.Text += $", {lent} prêtés au roi";
        foreach (var (role, row) in _roles)
        {
            int pending = sim.PendingFor(role), n = sim.CountRole(role) - pending;
            row.Update(n, role == Role.Baker ? Math.Max(n, sim.Workers.Count / 8) : sim.Workers.Count, role == Role.Baker && sim.Supply != null ? $"Boulangers et brasseurs : il en faut {sim.Supply.BakersNeeded(sim.Workers.Count)} pour ces rations" : pending > 0 ? $"{pending} en train de changer de poste" : WorkerStore.RoleLabel(role));
        }

        _rest?.Refresh();
        int sel = _main.Logistics.SelectedBlock;
        int man = _main.Workers.Selected;
        _inspector.Visible = sel >= 0 || man >= 0;
        TombUi.AboveDock(_inspector, DockTop);
        if (man >= 0) _inspectorText.Text = _main.DescribeWorker(man);
        else if (sel >= 0) _inspectorText.Text = sim.DescribeBlock(sel);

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
        if (!complete) _finished = AnnounceSeconds;
        bool over = complete && !_main.Judging && !_main.JudgementShown && (_finished -= 0.25) > 0; // puis la vue est rendue à l'ouvrage
        _banner.Visible = (over || _announce > 0) && _main.Cutaway is not { View: not SiteView.Outside };
        if (complete && _doneSim != sim) { _doneSim = sim; _doneAt = (float)sim.SiteSeconds; } // le chronomètre s'arrête à l'achèvement
        if (complete)
            _bannerText.Text = $"{def.Name} : chantier achevé !\n{sim.Blocks.Count} blocs posés en {TopBar.Duration(_doneAt)} de chantier." + (sim.Supply != null ? "\nLe jugement du roi : touche J." : "");
    }
}
