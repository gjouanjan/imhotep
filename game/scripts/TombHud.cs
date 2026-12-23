using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Interface du chantier souterrain : la même que celle des pyramides, avec les fournitures, les salles et les équipes de la Tombe.</summary>
public partial class TombHud : CanvasLayer
{
    private TombScene _scene = null!;
    private Label _bannerText = null!, _room = null!, _dug = null!, _baskets = null!, _delivery = null!;
    private TopBar _top = null!;
    private HudFrame _frame = null!;
    private SiteDock _dock = null!;
    private PanelContainer _roomCard = null!;
    private (ProgressBar Bar, Label Value) _whole, _rock, _decor;
    private readonly List<(Role Role, SiteDock.Crew Row)> _roles = new();
    private readonly List<CheckBox> _auto = new();
    private readonly List<Button> _rooms = new();
    private double _refresh;
    private PanelContainer _banner = null!;
    private float _doneAt = -1;
    private bool _sawWork;

    private TombSimulation Sim => _scene.Sim;

    public void Init(TombScene scene) => _scene = scene;

    public void SetShown(bool on) => Visible = _top.Visible = MiniMap.Of(_scene).Visible = on;

    public override void _Ready()
    {
        var def = Sim.Config.Tomb;
        _top = new TopBar { Timeline = _scene.OpenTimeline, Menu = SiteMenu.Of(_scene).Toggle };
        AddChild(_top);
        _top.SetReign(TopBar.Reign(def.Id));
        _top.AddStock("fx_lamp_niche_0", "Huile pour les lampes", () => $"{Sim.Oil:F0}");
        _top.AddStock("tool_mortar_trough", "Plâtre", () => $"{Sim.Plaster:F0}");
        _top.AddStock("tresor_vase", "Pigments", () => $"{Sim.Pigments:F0}");
        _top.AddStock("tool_basket", "Paniers de déblais sortis", () => Sim.DumpedBaskets.ToString());
        _top.AddStock("ouvriers", "Personnes sur le chantier", () => Sim.Workers.Count.ToString());
        _top.SetClock(() => TopBar.Duration(Sim.GameSeconds), TombSimulation.SpeedLevels, () => Sim.Speed, v => Sim.Speed = v);

        _frame = HudFrame.On(this);
        _dock = new SiteDock();
        _frame.AddChild(_dock);
        _dock.SetPicture(def.Id);

        var build = _dock.Page("construction");
        var progress = SiteDock.Column(build, "Suivi des progrès", 200);
        _whole = SiteDock.Gauge(progress, "echafaudage", "or", "Ensemble de la tombe");
        _rock = SiteDock.Gauge(progress, "ciseau", "verte", "Roche creusée, en mètres carrés");
        _decor = SiteDock.Gauge(progress, "tresor_vase", "bleue", "Salles achevées");
        var teams = SiteDock.Column(build, "Affectation des ouvriers", 214);
        foreach (var r in new[] { Role.Digger, Role.RubblePorter, Role.WallDresser }) AddCrew(teams, r, false);
        var work = SiteDock.Column(build, "Avancement", 208);
        _dug = SiteDock.Entry(work, "construction", "Roche ôtée", 70);
        _baskets = SiteDock.Entry(work, "tool_basket", "Paniers sortis", 70);
        _delivery = SiteDock.Entry(work, "ane_pack_walk_e_0", "Livraison", 70);

        var places = _dock.Page("salles");
        var list = SiteDock.Column(places, "Salles", 680);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        list.AddChild(scroll);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 3);
        scroll.AddChild(grid);
        for (int i = 0; i < def.Rooms.Count; i++)
        {
            int room = i;
            var b = TombUi.Button(grid, "", () => _scene.FocusRoom(room), 15);
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.CustomMinimumSize = new Vector2(0, 27);
            _rooms.Add(b);
        }

        var people = _dock.Page("ouvriers");
        var left = SiteDock.Column(people, "Creusement", 325);
        foreach (var r in new[] { Role.Digger, Role.RubblePorter, Role.WallDresser }) AddCrew(left, r, true);
        var right = SiteDock.Column(people, "Décor", 325);
        foreach (var r in new[] { Role.Plasterer, Role.Painter }) AddCrew(right, r, true);
        var auto = new CheckBox { Text = "Le contremaître répartit les ouvriers", ButtonPressed = Sim.AutoAssign, FocusMode = Control.FocusModeEnum.None };
        auto.AddThemeFontSizeOverride("font_size", 16);
        auto.Toggled += on => Sim.AutoAssign = on;
        right.AddChild(auto);
        _auto.Add(auto);

        SideTabs.Of(_scene).AddPages(_dock,
            (0, "construction", "Construction", "Avancement et équipes", "construction"),
            (1, "tresor_malle", "Salles", "Toutes les salles de la tombe", "salles"),
            (2, "buste_ouvrier", "Ouvriers", "Répartir les ouvriers entre les métiers", "ouvriers"));

        _roomCard = TombUi.Panel();
        _room = Wrapped(_roomCard, 17, 360);
        _roomCard.Visible = false;
        _frame.AddChild(_roomCard);
        _banner = TombUi.Banner(_frame, out _bannerText);
        Update();
    }

    private static Label Wrapped(Control parent, int size, int width, Color? color = null)
    {
        var l = TombUi.Label(parent, size, "", true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    public void ShowPage(string name) => _dock.Show(name);

    /// <summary>Dock du chantier, pour le bouton de la mini-carte.</summary>
    public void ToggleDock() => _dock.ToggleLast();

    private static string RoleName(Role r) => r == Role.Painter ? "Peintres" : WorkerStore.RoleLabel(r);

    private void AddCrew(Control parent, Role role, bool named) =>
        _roles.Add((role, new SiteDock.Crew(parent, role, RoleName(role), named, wanted => Assign(role, wanted))));

    /// <summary>Un ouvrier de plus vient du métier le plus fourni ; un ouvrier de moins y retourne.</summary>
    private void Assign(Role role, int wanted)
    {
        wanted = Math.Max(0, wanted);
        if (wanted != Sim.CountRole(role)) foreach (var a in _auto) a.ButtonPressed = false; // le joueur prend la main sur le contremaître
        for (int now = Sim.CountRole(role); now != wanted; now += Math.Sign(wanted - now))
        {
            var other = TombSimulation.Crew.Where(o => o != role).OrderByDescending(o => Sim.CountRole(o)).First();
            if (!(now < wanted ? Sim.Reassign(other, role) : Sim.Reassign(role, other))) break;
        }
        Update();
    }

    public override void _Process(double delta)
    {
        if ((_refresh -= delta) > 0) return;
        _refresh = 0.25;
        Update();
    }

    private void Update()
    {
        var def = Sim.Config.Tomb;
        var phase = Sim.Phase;
        _dock.SetTitle($"Chantier : {def.Number}, {def.Name} ({(Sim.IsComplete ? phase.Name : $"phase {phase.Number}/{TombSimulation.PhaseCount} : {phase.Name}")})");
        int done = Enumerable.Range(0, def.Rooms.Count).Count(Sim.RoomDone);
        _whole.Bar.Value = Sim.Progress;
        _whole.Value.Text = $"{Math.Floor(Sim.Progress * 100):0} %";
        _rock.Bar.Value = (double)Sim.DugCells / Sim.Stage.Length;
        _rock.Value.Text = $"{Sim.DugCells} / {Sim.Stage.Length}";
        _decor.Bar.Value = (double)done / def.Rooms.Count;
        _decor.Value.Text = $"{done} / {def.Rooms.Count}";
        _dug.Text = $"{Sim.DugCells} m²";
        _baskets.Text = Sim.DumpedBaskets.ToString();
        _delivery.Text = $"{Math.Max(0, Sim.DeliveryTimer):F0} s";
        _dock.SetChallenge(Sim.Blockers(), phase.Name, _scene.Message.Length > 0 ? _scene.Message : phase.Description);
        // La durée n'est connue que si l'on a vu le chantier s'achever, pas si l'on revisite une tombe finie.
        if (!Sim.IsComplete) _sawWork = true;
        else if (_doneAt < 0) _doneAt = Sim.GameSeconds;
        _banner.Visible = Sim.IsComplete;
        if (Sim.IsComplete)
            _bannerText.Text = $"{def.Name} : chantier achevé !" + (_sawWork ? $"\n{Sim.Stage.Length} m² creusés en {TopBar.Duration(_doneAt)}." : "");
        foreach (var (r, row) in _roles) row.Update(Sim.CountRole(r), TombSimulation.Crew.Sum(Sim.CountRole), Sim.OpenTasks(r) is var n and > 0 ? $"{RoleName(r)} : {n} tâches à faire" : RoleName(r));
        for (int i = 0; i < _rooms.Count; i++)
        {
            float p = Sim.RoomProgress(i);
            _rooms[i].Text = $"{def.Rooms[i].Name} : {Sim.RoomStatus(i)}{(p is > 0 and < 1 ? $" ({p:P0})" : "")}";
        }
        int s = _scene.View.SelectedRoom;
        _roomCard.Visible = s >= 0;
        TombUi.AboveDock(_roomCard, _dock.Visible ? _dock.Position.Y : _frame.Size.Y);
        if (s >= 0)
        {
            var r = def.Rooms[s];
            string dims = string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), $"{r.Width:0.##} × {r.Length:0.##} m, hauteur {r.Height:0.##} m") + (r.Dimensions == "estime" ? " (estimé)" : " (relevé)");
            _room.Text = $"{r.Name}\n{dims}\n{(r.Decorated ? r.Decoration : "Salle sans décor : parois simplement dressées")}.";
        }
    }
}
