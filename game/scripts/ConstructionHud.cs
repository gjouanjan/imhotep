using System.Text;
using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Game;

/// <summary>
/// Panneau du chantier (§12) : phase en cours, avancement par assise, rampe, stocks, transport,
/// « pourquoi ça bloque » (§8.5) et répartition des ouvriers par métier (le joueur organise son chantier).
/// En bas à gauche, la fiche du bloc sélectionné (clic gauche sur un bloc).
/// </summary>
public partial class ConstructionHud : CanvasLayer
{
    private Main _main = null!;
    private Label _title = null!, _place = null!, _phase = null!, _phaseDesc = null!, _course = null!, _details = null!, _why = null!, _speed = null!;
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

    public override void _Ready()
    {
        var panel = TombUi.Scroll();
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetLeft = panel.OffsetRight = -8;
        panel.OffsetTop = 8;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        panel.AddChild(box);
        AddChild(panel);

        _title = TombUi.Title(box, "");
        _place = TombUi.Label(box, 17, wrap: true);
        _phase = TombUi.Label(box, 20, wrap: true);
        _phaseDesc = TombUi.Label(box, 17, wrap: true);
        _progress = TombUi.Progress(box);
        _course = TombUi.Label(box, 18, wrap: true);
        _details = TombUi.Label(box, 18, wrap: true);
        var whyTitle = TombUi.Label(box, 18);
        whyTitle.Text = "Pourquoi ça ralentit ?";
        _why = TombUi.Label(box, 17, wrap: true);
        _why.AddThemeColorOverride("font_color", TombUi.Alert);

        box.AddChild(new HSeparator());
        var orgTitle = TombUi.Label(box, 19);
        orgTitle.Text = "Organisation du chantier";
        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 8);
        box.AddChild(grid);
        AddRoleRow(grid, Role.Reserve, false);
        foreach (var r in Assignable) AddRoleRow(grid, r, true);
        var hint = TombUi.Label(box, 16, wrap: true);
        hint.Text = "− / + : renvoyer un ouvrier en réserve ou en recruter un. Clic gauche sur un bloc : sa fiche.";

        _speed = new Label { Theme = MapStyle.Theme, Position = new Vector2(0, 8), HorizontalAlignment = HorizontalAlignment.Center };
        _speed.AnchorLeft = 0.5f; _speed.AnchorRight = 0.5f;
        _speed.OffsetLeft = -120; _speed.OffsetRight = 120;
        _speed.AddThemeFontSizeOverride("font_size", 24);
        _speed.AddThemeColorOverride("font_color", new Color("fff3d6"));
        _speed.AddThemeColorOverride("font_outline_color", TombUi.Ink);
        _speed.AddThemeConstantOverride("outline_size", 6);
        AddChild(_speed);

        _inspector = TombUi.Panel();
        _inspector.AnchorTop = _inspector.AnchorBottom = 1;
        _inspector.GrowVertical = Control.GrowDirection.Begin;
        _inspector.OffsetTop = _inspector.OffsetBottom = -8; _inspector.OffsetLeft = 8;
        _inspector.CustomMinimumSize = new Vector2(360, 0);
        _inspectorText = TombUi.Label(_inspector, 18);
        _inspector.Visible = false;
        AddChild(_inspector);

        _banner = TombUi.Panel();
        _banner.AnchorLeft = _banner.AnchorRight = 0.5f;
        _banner.OffsetTop = _banner.OffsetBottom = 48;
        _banner.GrowHorizontal = Control.GrowDirection.Both;
        var bannerText = TombUi.Label(_banner, 27);
        bannerText.HorizontalAlignment = HorizontalAlignment.Center;
        bannerText.CustomMinimumSize = new Vector2(620, 0);
        bannerText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bannerText.Name = "Texte";
        _banner.Visible = false;
        AddChild(_banner);
    }

    private void AddRoleRow(GridContainer grid, Role role, bool buttons)
    {
        TombUi.Face(grid, role);
        var name = TombUi.Label(grid, 18);
        name.Text = WorkerStore.RoleLabel(role);
        name.CustomMinimumSize = new Vector2(100, 0);
        var count = TombUi.Label(grid, 18);
        count.CustomMinimumSize = new Vector2(66, 0);
        _roleCounts[role] = count;
        if (!buttons)
        {
            grid.AddChild(new Control());
            grid.AddChild(new Control());
            return;
        }
        TombUi.Button(grid, " − ", () => { _main.Sim.RequestRoleChange(role, Role.Reserve); _refresh = 0; }).TooltipText = "Renvoyer un ouvrier en réserve";
        TombUi.Button(grid, " + ", () => { _main.Sim.RequestRoleChange(Role.Reserve, role); _refresh = 0; }).TooltipText = "Affecter un ouvrier de la réserve";
    }

    /// <summary>Durée du chantier, comptée telle quelle : « 2 h 05 min », ou « 4 min 12 s » la première heure.</summary>
    public static string Duration(double seconds)
    {
        int t = (int)seconds;
        return t >= 3600 ? $"{t / 3600} h {t / 60 % 60:00} min" : $"{t / 60} min {t % 60:00} s";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        _speed.Text = sim.Speed == 0 ? "⏸ Pause" : $"Vitesse ×{sim.Speed} (touches 1 à {sim.SpeedLevels.Length})   ·   {Duration(sim.SiteSeconds)}";
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.25;

        var site = sim.Site;
        var plan = sim.Plan;
        var def = plan.Definition;
        _title.Text = def.Name;
        _place.Text = $"{def.Location} · {def.Period} · architecte : {def.Architect}";
        var (pi, phase) = sim.CurrentPhase();
        _phase.Text = $"Phase {pi + 1}/{def.Phases.Count} : {phase.Name}";
        _phaseDesc.Text = phase.Description;
        _progress.Value = (double)sim.Blocks.PlacedCount / sim.Blocks.Count;
        int k = Math.Min(site.CurrentCourse, plan.Courses.Count - 1);
        _course.Text = site.AllPlaced
            ? sim.Polishing ? $"Parement taillé en biais : {plan.Layers - 1 - sim.PolishLayer}/{plan.Layers} assises, du sommet vers la base."
                : $"Toutes les assises sont posées ({sim.Blocks.Count} blocs)."
            : $"Assise {plan.Courses[k].Layer + 1}/{plan.Stages[site.CurrentStage].Count}{(def.Smooth ? "" : $" (gradin {plan.Courses[k].Step + 1})")} : {site.PlacedPerCourse[k]}/{plan.Courses[k].Count} blocs posés";

        int busySledges = 0, crewed = 0;
        for (int s = 0; s < sim.Sledges.Count; s++)
        {
            if (sim.Sledges.Job[s] != SledgeJob.None) busySledges++;
            if (sim.Sledges.CrewCount(s) == sim.Sledges.Size[s]) crewed++;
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
            $"Gravats au tas : {site.Rubble} paniers\n" +
            $"Carrière : {Used(site.QuarrySlotBlock)}/{site.QuarrySlots.Count} fronts occupés · Entrepôt : {Used(site.YardSlotBlock)}/{site.YardSlots.Count}\n" +
            $"{(plan.Wrap != null ? "Bateau de Tourah et d'Assouan" : "Bateau de Tourah")} : {boat} · Quai : {Used(site.QuaySlotBlock)}/{site.QuaySlots.Count}\n" +
            $"Traîneaux : {busySledges} en mission, {crewed}/{sim.Sledges.Count} avec équipage\n" +
            $"Rythme : {sim.PlacementsLastMinute} blocs posés par minute de jeu";
        _why.Text = sim.Diagnostics.Count == 0 ? (sim.IsComplete ? "Chantier terminé." : "Rien à signaler : le chantier tourne.") : "• " + string.Join("\n• ", sim.Diagnostics);

        foreach (var (role, label) in _roleCounts)
        {
            int n = sim.CountRole(role), pending = sim.PendingFor(role);
            label.Text = pending > 0 ? $"{n} (−{pending})" : n.ToString();
        }

        int sel = _main.Logistics.SelectedBlock;
        _inspector.Visible = sel >= 0;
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
            _banner.GetNode<Label>("Texte").Text = $"Nouveau projet : {plan.StageName(_stage)}\n{plan.StageAnnouncement(_stage)}";
        }
        _announce -= 0.25;
        _banner.Visible = (complete || _announce > 0) && _main.Cutaway is not { View: not SiteView.Outside };
        if (complete && _doneSim != sim) { _doneSim = sim; _doneAt = (float)sim.SiteSeconds; } // le chronomètre s'arrête à l'achèvement
        if (complete)
            _banner.GetNode<Label>("Texte").Text = $"{def.Name} : chantier achevé !\n{sim.Blocks.Count} blocs posés en {Duration(_doneAt)} de chantier.";
    }
}
