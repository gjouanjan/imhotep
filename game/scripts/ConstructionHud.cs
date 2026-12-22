using System.Text;
using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Game;

/// <summary>
/// Panneau du chantier (§12) : phase en cours, avancement par assise, rampe, stocks, transport,
/// « pourquoi ça bloque » (§8.5) et répartition des ouvriers par métier (le joueur organise son chantier).
/// En bas à gauche, la fiche du bloc sélectionné (clic gauche sur un bloc).
/// Interface provisoire, en attendant la couche UI/HUD de la bible graphique.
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
    private float _doneAt;

    private static readonly Color Parchment = new("e6d5b8", 0.94f);
    private static readonly Color InkColor = new("2b1f16");
    private static readonly Color Alert = new("8a2e12");

    private static readonly Role[] Assignable = { Role.Quarryman, Role.Hauler, Role.Mason, Role.RampBuilder, Role.Digger };

    public void Init(Main main) => _main = main;

    public override void _Ready()
    {
        var panel = Panel(Vector2.Zero);
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetLeft = panel.OffsetRight = -8;
        panel.OffsetTop = 8;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);
        AddChild(panel);

        _title = AddLabel(box, 17, wrap: true);
        _place = AddLabel(box, 12, wrap: true);
        _phase = AddLabel(box, 15, wrap: true);
        _phaseDesc = AddLabel(box, 12, wrap: true);
        _progress = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = true, CustomMinimumSize = new Vector2(0, 18) };
        box.AddChild(_progress);
        _course = AddLabel(box, 13, wrap: true);
        _details = AddLabel(box, 13, wrap: true);
        var whyTitle = AddLabel(box, 13);
        whyTitle.Text = "Pourquoi ça ralentit ?";
        _why = AddLabel(box, 12, wrap: true);
        _why.AddThemeColorOverride("font_color", Alert);

        box.AddChild(new HSeparator());
        var orgTitle = AddLabel(box, 14);
        orgTitle.Text = "Organisation du chantier";
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 8);
        box.AddChild(grid);
        AddRoleRow(grid, Role.Reserve, false);
        foreach (var r in Assignable) AddRoleRow(grid, r, true);
        var hint = AddLabel(box, 11, wrap: true);
        hint.Text = "− / + : renvoyer un ouvrier en réserve ou en recruter un. Clic gauche sur un bloc : sa fiche.";

        _speed = new Label { Position = new Vector2(0, 8), HorizontalAlignment = HorizontalAlignment.Center };
        _speed.AnchorLeft = 0.5f; _speed.AnchorRight = 0.5f;
        _speed.OffsetLeft = -120; _speed.OffsetRight = 120;
        _speed.AddThemeFontSizeOverride("font_size", 18);
        _speed.AddThemeColorOverride("font_color", new Color("fff3d6"));
        _speed.AddThemeColorOverride("font_outline_color", InkColor);
        _speed.AddThemeConstantOverride("outline_size", 6);
        AddChild(_speed);

        _inspector = Panel(Vector2.Zero);
        _inspector.AnchorTop = _inspector.AnchorBottom = 1;
        _inspector.GrowVertical = Control.GrowDirection.Begin;
        _inspector.OffsetTop = _inspector.OffsetBottom = -8; _inspector.OffsetLeft = 8;
        _inspector.CustomMinimumSize = new Vector2(360, 0);
        _inspectorText = AddLabel(_inspector, 13);
        _inspector.Visible = false;
        AddChild(_inspector);

        _banner = Panel(Vector2.Zero);
        _banner.AnchorLeft = _banner.AnchorRight = 0.5f;
        _banner.OffsetTop = _banner.OffsetBottom = 48;
        _banner.GrowHorizontal = Control.GrowDirection.Both;
        var bannerText = AddLabel(_banner, 22);
        bannerText.HorizontalAlignment = HorizontalAlignment.Center;
        bannerText.CustomMinimumSize = new Vector2(460, 0);
        bannerText.Name = "Texte";
        _banner.Visible = false;
        AddChild(_banner);
    }

    private static PanelContainer Panel(Vector2 pos)
    {
        var panel = new PanelContainer { Position = pos };
        var style = new StyleBoxFlat { BgColor = Parchment, BorderColor = new Color("4a3728") };
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(8);
        style.SetCornerRadiusAll(3);
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    private static Label AddLabel(Control parent, int size, bool wrap = false)
    {
        var l = new Label();
        l.AddThemeColorOverride("font_color", InkColor);
        l.AddThemeFontSizeOverride("font_size", size);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(360, 0); }
        parent.AddChild(l);
        return l;
    }

    private void AddRoleRow(GridContainer grid, Role role, bool buttons)
    {
        var name = AddLabel(grid, 13);
        name.Text = WorkerStore.RoleLabel(role);
        name.CustomMinimumSize = new Vector2(120, 0);
        var count = AddLabel(grid, 13);
        count.CustomMinimumSize = new Vector2(120, 0);
        _roleCounts[role] = count;
        if (!buttons)
        {
            grid.AddChild(new Control());
            grid.AddChild(new Control());
            return;
        }
        var minus = new Button { Text = " − ", FocusMode = Control.FocusModeEnum.None, TooltipText = "Renvoyer un ouvrier en réserve" };
        minus.Pressed += () => { _main.Sim.RequestRoleChange(role, Role.Reserve); _refresh = 0; };
        var plus = new Button { Text = " + ", FocusMode = Control.FocusModeEnum.None, TooltipText = "Affecter un ouvrier de la réserve" };
        plus.Pressed += () => { _main.Sim.RequestRoleChange(Role.Reserve, role); _refresh = 0; };
        grid.AddChild(minus);
        grid.AddChild(plus);
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        _speed.Text = sim.Speed == 0 ? "⏸ Pause" : $"Vitesse ×{sim.Speed}   ·   {(int)(sim.GameSeconds / 60)} min {(int)sim.GameSeconds % 60:00} s";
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
            ? $"Toutes les assises sont posées ({sim.Blocks.Count} blocs)."
            : $"Assise {k + 1}/{plan.Courses.Count} (gradin {plan.Courses[k].Step + 1}) : {site.PlacedPerCourse[k]}/{plan.Courses[k].Count} blocs posés";

        int busySledges = 0, crewed = 0;
        for (int s = 0; s < sim.Sledges.Count; s++)
        {
            if (sim.Sledges.Job[s] != SledgeJob.None) busySledges++;
            if (sim.Sledges.CrewCount(s) == sim.Sledges.CrewSize) crewed++;
        }
        int Used(int[] a) => a.Count(v => v >= 0);
        string boat = site.Boat switch
        {
            BoatState.Away => site.BoatCargo.Count > 0 ? "en route" : $"prochain départ dans {Math.Max(0, site.BoatTimer):F0} s",
            BoatState.Arriving => $"arrive ({site.BoatCargo.Count} blocs à bord)",
            BoatState.Docked => $"à quai, déchargement ({site.BoatCargo.Count} à bord)",
            _ => "repart vers Tourah",
        };
        int served = site.RampServedCourse();
        string ramp = site.RampColumns == 0 ? "aucune (une seule assise)"
            : site.AllPlaced ? (site.RampHasFill() ? $"démontage en cours ({site.RampFillUnits()} unités de gravats restantes)" : "démontée")
            : $"dessert l'assise {served + 1}, objectif {site.RampTarget + 1}";
        _details.Text =
            $"Rampe : {ramp}\n" +
            $"Gravats au tas : {site.Rubble} paniers\n" +
            $"Carrière : {Used(site.QuarrySlotBlock)}/{site.QuarrySlots.Count} fronts occupés · Entrepôt : {Used(site.YardSlotBlock)}/{site.YardSlots.Count}\n" +
            $"Bateau de Tourah : {boat} · Quai : {Used(site.QuaySlotBlock)}/{site.QuaySlots.Count}\n" +
            $"Traîneaux : {busySledges} en mission, {crewed}/{sim.Sledges.Count} avec équipage\n" +
            $"Rythme : {sim.PlacementsLastMinute} blocs posés par minute de jeu";
        _why.Text = sim.Diagnostics.Count == 0 ? (sim.IsComplete ? "Chantier terminé." : "Rien à signaler : le chantier tourne.") : "• " + string.Join("\n• ", sim.Diagnostics);

        foreach (var (role, label) in _roleCounts)
        {
            int n = sim.CountRole(role), pending = sim.PendingFor(role);
            label.Text = pending > 0 ? $"{n} (−{pending} à la fin de leur tâche)" : n.ToString();
        }

        int sel = _main.Logistics.SelectedBlock;
        _inspector.Visible = sel >= 0;
        if (sel >= 0) _inspectorText.Text = sim.DescribeBlock(sel);

        bool complete = sim.IsComplete;
        bool alert = sim.Diagnostics.Count > 0;
        if (alert != _whyAlert) // changer un thème relance la mise en page : seulement si nécessaire
        {
            _whyAlert = alert;
            _why.AddThemeColorOverride("font_color", alert ? Alert : InkColor);
        }
        _banner.Visible = complete;
        if (complete && _doneSim != sim) { _doneSim = sim; _doneAt = sim.GameSeconds; } // le chronomètre s'arrête à l'achèvement
        if (complete)
            _banner.GetNode<Label>("Texte").Text = $"{def.Name} : chantier achevé !\n{sim.Blocks.Count} blocs posés en {(int)(_doneAt / 60)} min de jeu.";
    }
}
