using System.Text;
using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Game;

/// <summary>
/// Interface du chantier (§12) : bandeau du haut (stocks, temps, vitesses) et panneau du bas (phase, équipes, logistique,
/// « pourquoi ça bloque », §8.5). À droite, la fiche du bloc sélectionné (clic gauche sur un bloc).
/// </summary>
public partial class ConstructionHud : CanvasLayer
{
    private Main _main = null!;
    private Label _phase = null!, _phaseDesc = null!, _course = null!, _details = null!, _why = null!, _bannerText = null!;
    private TopBar _top = null!;
    private HudFrame _frame = null!;
    private PanelContainer _dock = null!;
    private ProgressBar _progress = null!;
    private PanelContainer _inspector = null!;
    private Label _inspectorText = null!;
    private PanelContainer _banner = null!;
    private readonly Dictionary<Role, Label> _roleCounts = new();
    private double _refresh;
    private bool _whyAlert = true;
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

    public void ToggleDock() => _dock.Visible = !_dock.Visible;

    /// <summary>Montre ou cache toute l'interface du chantier : bandeau, onglets et panneaux.</summary>
    public void SetShown(bool on) => Visible = _top.Visible = SideTabs.Of(_main).Visible = on;

    public override void _Ready()
    {
        _top = new TopBar();
        AddChild(_top);
        int Used(int[] a) => a.Count(v => v >= 0);
        _top.AddStock("block_dressed_0", "Blocs à l'entrepôt", () => $"{Used(_main.Sim.Site.YardSlotBlock)}/{_main.Sim.Site.YardSlots.Count}");
        _top.AddStock("stock_rubble_1x1_lvl3", "Paniers de gravats pour la rampe", () => _main.Sim.Site.Rubble.ToString());
        _top.AddStock("sledge_block", "Traîneaux en mission", () => $"{Enumerable.Range(0, _main.Sim.Sledges.Count).Count(k => _main.Sim.Sledges.Job[k] != SledgeJob.None)}/{_main.Sim.Sledges.Count}");
        _top.AddStock("buste_ouvrier", "Personnes sur le chantier", () => _main.Sim.Workers.Count.ToString());
        _top.SetClock(() => TopBar.Duration(_main.Sim.GameSeconds), new[] { 1, 2, 3, 5 }, () => _main.Sim.Speed, v => _main.Sim.Speed = v);

        _frame = HudFrame.On(this);
        _dock = TombUi.Dock(_frame, out var columns);
        var work = TombUi.Column(columns, "", 300);
        _phase = work.GetChild<Label>(0);
        _phaseDesc = TombUi.Label(work, 16, wrap: true, color: TombUi.Soft);
        _phaseDesc.CustomMinimumSize = new Vector2(300, 0);
        _progress = TombUi.Progress(work);
        _course = TombUi.Label(work, 16, wrap: true);
        _course.CustomMinimumSize = new Vector2(300, 0);

        var teams = TombUi.Column(columns, "Équipes", 470);
        var grid = new GridContainer { Columns = 10 };
        grid.AddThemeConstantOverride("h_separation", 7);
        grid.AddThemeConstantOverride("v_separation", 5);
        teams.AddChild(grid);
        foreach (var r in Assignable) AddRoleRow(grid, r, true);
        AddRoleRow(grid, Role.Reserve, false);

        var logistics = TombUi.Column(columns, "Logistique", 270);
        _details = TombUi.Label(logistics, 15);
        _details.AddThemeConstantOverride("line_spacing", 1);

        var why = TombUi.Column(columns, "Pourquoi ça ralentit ?", 230);
        _why = TombUi.Label(why, 16, wrap: true, color: TombUi.Alert);
        _why.CustomMinimumSize = new Vector2(230, 130); // hauteur réservée : le panneau ne bouge pas quand les messages changent
        _why.MouseFilter = Control.MouseFilterEnum.Stop;

        _inspector = TombUi.Panel();
        _inspector.CustomMinimumSize = new Vector2(360, 0);
        _inspectorText = TombUi.Label(_inspector, 17);
        _inspector.Visible = false;
        _frame.AddChild(_inspector);
        _banner = TombUi.Banner(_frame, out _bannerText);
    }

    private void AddRoleRow(GridContainer grid, Role role, bool buttons)
    {
        TombUi.Face(grid, role);
        var name = TombUi.Label(grid, 17);
        name.Text = WorkerStore.RoleLabel(role);
        name.CustomMinimumSize = new Vector2(82, 0);
        if (buttons) TombUi.Step(grid, "−", "Renvoyer un ouvrier en réserve", () => { _main.Sim.RequestRoleChange(role, Role.Reserve); _refresh = 0; });
        else grid.AddChild(new Control());
        var count = TombUi.Label(grid, 18);
        count.AddThemeFontOverride("font", WoodStyle.Heading);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        count.CustomMinimumSize = new Vector2(34, 0);
        count.MouseFilter = Control.MouseFilterEnum.Stop;
        _roleCounts[role] = count;
        if (buttons) TombUi.Step(grid, "+", "Affecter un ouvrier de la réserve", () => { _main.Sim.RequestRoleChange(Role.Reserve, role); _refresh = 0; });
        else grid.AddChild(new Control());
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
        _top.SetTitle(def.Name, $"{def.Location}, {def.Period}, architecte : {def.Architect}");
        var (pi, phase) = sim.CurrentPhase();
        _phase.Text = WoodStyle.Caps($"{pi + 1}/{def.Phases.Count} {phase.Name}");
        _phaseDesc.Text = phase.Description;
        _progress.Value = (double)sim.Blocks.PlacedCount / sim.Blocks.Count;
        int k = Math.Min(site.CurrentCourse, plan.Courses.Count - 1);
        _course.Text = site.AllPlaced
            ? sim.Polishing ? $"Parement taillé en biais : {plan.Layers - 1 - sim.PolishLayer}/{plan.Layers} assises, du sommet vers la base."
                : $"Toutes les assises sont posées ({sim.Blocks.Count} blocs)."
            : $"Assise {plan.Courses[k].Layer + 1}/{plan.Stages[site.CurrentStage].Count}{(def.Smooth ? "" : $" (gradin {plan.Courses[k].Step + 1})")} : {site.PlacedPerCourse[k]}/{plan.Courses[k].Count} blocs posés";

        int crewed = 0;
        for (int s = 0; s < sim.Sledges.Count; s++)
        {
            if (sim.Sledges.CrewCount(s) == sim.Sledges.CrewSize) crewed++;
        }
        int Used(int[] a) => a.Count(v => v >= 0);
        string boat = site.Boat switch
        {
            BoatState.Away => site.BoatCargo.Count > 0 ? "en route" : $"prochain départ dans {Math.Max(0, site.BoatTimer):F0} s",
            BoatState.Arriving => $"arrive ({site.BoatCargo.Count} blocs à bord)",
            BoatState.Docked => $"à quai, déchargement ({site.BoatCargo.Count} à bord)",
            _ => "repart à vide",
        };
        int served = site.RampServedCourse();
        string ramp = site.RampColumns == 0 ? "aucune (une seule assise)"
            : site.AllPlaced ? (site.RampHasFill() ? $"démontage en cours ({site.RampFillUnits()} unités de gravats restantes)" : "démontée")
            : site.RampRemoval ? $"démontage ({site.RampFillUnits()} unités restantes)"
            : $"dessert l'assise {served + 1}, objectif {Math.Max(site.RampTarget, plan.Wrap != null ? plan.Courses[k].Layer + (site.CourseDelivered ? 1 : 0) : 0) + 1}";
        _details.Text =
            $"Rampe : {ramp}\n" +
            $"Carrière : {Used(site.QuarrySlotBlock)}/{site.QuarrySlots.Count} fronts occupés\n" +
            $"{(plan.Wrap != null ? "Bateau de Tourah et d'Assouan" : "Bateau de Tourah")} : {boat}\n" +
            $"Quai : {Used(site.QuaySlotBlock)}/{site.QuaySlots.Count} places occupées\n" +
            $"Équipages complets : {crewed}/{sim.Sledges.Count} traîneaux\n" +
            $"Rythme : {sim.PlacementsLastMinute} blocs posés par minute";
        _why.Text = sim.Diagnostics.Count == 0 ? (sim.IsComplete ? "Chantier terminé." : "Rien à signaler : le chantier tourne.") : string.Join("\n", sim.Diagnostics.Take(2));
        _why.TooltipText = sim.Diagnostics.Count > 2 ? string.Join("\n", sim.Diagnostics) : "";

        foreach (var (role, label) in _roleCounts)
        {
            int n = sim.CountRole(role), pending = sim.PendingFor(role);
            label.Text = n.ToString();
            label.TooltipText = pending > 0 ? $"{pending} en train de changer de poste" : "";
        }

        int sel = _main.Logistics.SelectedBlock;
        _inspector.Visible = sel >= 0;
        TombUi.AboveDock(_inspector, DockTop);
        if (sel >= 0) _inspectorText.Text = sim.DescribeBlock(sel);

        bool complete = sim.IsComplete;
        bool alert = sim.Diagnostics.Count > 0;
        if (alert != _whyAlert) // changer un thème relance la mise en page : seulement si nécessaire
        {
            _whyAlert = alert;
            _why.AddThemeColorOverride("font_color", alert ? TombUi.Alert : TombUi.Ink);
        }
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
        if (complete && _doneSim != sim) { _doneSim = sim; _doneAt = sim.GameSeconds; } // le chronomètre s'arrête à l'achèvement
        if (complete)
            _bannerText.Text = $"{def.Name} : chantier achevé !\n{sim.Blocks.Count} blocs posés en {(int)(_doneAt / 60)} min de jeu.";
    }
}
