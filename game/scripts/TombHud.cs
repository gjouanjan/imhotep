using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Supply;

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
    private Button _sketch = null!;
    private PanelContainer _banner = null!;
    private ulong _bannerUntil = Time.GetTicksMsec() + 14000;
    private float _doneAt = -1;
    private bool _sawWork;

    private TombSimulation Sim => _scene.Sim;

    public void Init(TombScene scene) => _scene = scene;

    public void SetShown(bool on) => Visible = _top.Visible = MiniMap.Of(_scene).Visible = on;

    private Button? _front;
    private Label? _granary, _paid, _oil, _plaster, _pigments;
    private RationChoice? _rations;
    private CheckBox? _noRest;
    private Label? _tired;
    private Toasts? _toasts;

    public override void _Ready()
    {
        var def = Sim.Config.Tomb;
        _top = new TopBar { Timeline = _scene.OpenTimeline, Menu = SiteMenu.Of(_scene).Toggle };
        AddChild(_top);
        _top.SetReign(TopBar.Reign(def.Id));
        if (Sim.Supply != null)
        {
            const string per = "Chaque ouvrier reçoit dix pains et deux cruches de bière par jour.";
            _top.AddStock("grain", "Sacs de grain au grenier du village, d'environ 77 litres.\nC'est le salaire de l'équipe, versé le 28 du mois : il nourrit les familles et sert de monnaie.", () => TopBar.Count(Sim.Supply!.Grain));
            _top.AddStock("pain", $"Pains cuits au village. {per}", () => TopBar.Count(Sim.Supply!.Bread));
            _top.AddStock("tool_water_jar", $"Cruches de bière. {per}", () => TopBar.Count(Sim.Supply!.Beer));
        }
        if (!Sim.IsStatue && !Sim.IsBuilt) _top.AddStock("fx_lamp_niche_0", "Huile pour les lampes", () => $"{Sim.Oil:F0}");
        _top.AddStock("tool_mortar_trough", "Plâtre", () => $"{Sim.Plaster:F0}");
        _top.AddStock("tresor_vase", "Pigments", () => $"{Sim.Pigments:F0}");
        if (Sim.Supply == null) _top.AddStock("tool_basket", "Paniers de déblais sortis", () => Sim.DumpedBaskets.ToString());
        _top.AddStock("ouvriers", "Personnes sur le chantier", () => Sim.Workers.Count.ToString(), () => ForemanScreen.Tip(Sim.Foreman));
        _top.ClockTip = () => $"{(Sim.Date is { } d ? $"{d.SeasonName} : {d.SeasonText}. Jour {d.Day}.\nL'équipe travaillait huit jours, puis se reposait deux jours.\n" : "")}Durée du chantier : {TopBar.Duration(Sim.GameSeconds)}";
        _top.SetClock(() => Sim.Date?.MonthText ?? TopBar.Duration(Sim.GameSeconds), TombSimulation.SpeedLevels, () => Sim.Speed, v => Sim.Speed = v);

        _frame = HudFrame.On(this);
        _dock = new SiteDock();
        _frame.AddChild(_dock);
        _dock.SetPicture(def.Id);

        var build = _dock.Page("construction");
        var progress = SiteDock.Column(build, "Suivi des progrès", 200);
        bool temple = Sim.IsRockTemple, statue = Sim.IsStatue, hall = Sim.IsBuilt, gate = Sim.IsGate;
        _whole = SiteDock.Gauge(progress, "echafaudage", "or", statue || hall ? "Ensemble du chantier" : temple ? "Ensemble du temple" : "Ensemble de la tombe");
        _rock = SiteDock.Gauge(progress, "ciseau", "verte", Sim.IsDomain ? "Rampe retirée, pylônes sculptés et peints" : gate ? "Rampe retirée, façade sculptée et peinte" : hall ? "Terre retirée, colonnes sculptées et peintes" : statue ? "Butte abattue, sculptée et peinte" : temple ? "Façade abattue, sculptée et peinte" : "Roche creusée, en mètres carrés");
        _decor = SiteDock.Gauge(progress, "tresor_vase", "bleue", hall ? "Pierres posées, assise par assise" : statue ? "Pierres posées au temple" : "Salles achevées");
        var teams = SiteDock.Column(build, "Affectation des ouvriers", 214);
        foreach (var r in new[] { Role.Digger, Role.RubblePorter, Role.WallDresser }) AddCrew(teams, r, false);
        var work = SiteDock.Column(build, "Avancement", 208);
        _dug = SiteDock.Entry(work, "construction", hall ? "Sol ouvert" : statue ? "Temple creusé" : temple ? "Salles creusées" : "Roche ôtée", 70);
        _baskets = SiteDock.Entry(work, "tool_basket", hall ? "Paniers portés" : "Paniers sortis", 70);
        _delivery = SiteDock.Entry(work, "ane_pack_walk_e_0", "Livraison", 70);

        var places = _dock.Page("salles");
        var list = SiteDock.Column(places, Sim.IsDomain ? "Le temple, d'est en ouest" : gate ? "La porte, l'allée et le reposoir" : hall ? "La salle et ses accès" : statue ? "Le Sphinx et son temple" : "Salles", 680);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        list.AddChild(scroll);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 3);
        scroll.AddChild(grid);
        if (temple || statue || hall)
        {
            _front = TombUi.Button(grid, "", () => _scene.FocusRoom(-1), 15);
            (_front.Alignment, _front.ClipText, _front.SizeFlagsHorizontal, _front.CustomMinimumSize) = (HorizontalAlignment.Left, true, Control.SizeFlags.ExpandFill, new Vector2(0, 27));
        }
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

        if (Sim.Supply != null)
        {
            var stores = _dock.Page("vivres");
            var food = SiteDock.Column(stores, "Vivres du village", 330);
            _granary = SiteDock.Entry(food, "grain", "Grain au grenier", 118);
            _paid = SiteDock.Entry(food, "ane_pack_walk_e_0", "Dernier salaire", 118);
            _rations = new RationChoice(food, Sim.Supply, () => _refresh = 0);
            var depot = SiteDock.Column(stores, temple || statue || hall ? "Dépôt du chantier" : "Dépôt de la tombe", 330);
            if (!statue && !hall) _oil = SiteDock.Entry(depot, "fx_lamp_niche_0", "Huile des lampes", 118);
            _plaster = SiteDock.Entry(depot, "tool_mortar_trough", "Plâtre", 118);
            _pigments = SiteDock.Entry(depot, "tresor_vase", "Pigments", 118);
        }

        var people = _dock.Page("ouvriers");
        var left = SiteDock.Column(people, hall ? "Terre et pierre" : "Creusement", 325);
        foreach (var r in new[] { Role.Digger, Role.RubblePorter, Role.WallDresser }) AddCrew(left, r, true);
        var right = SiteDock.Column(people, "Décor", 325);
        foreach (var r in new[] { Role.Plasterer, Role.Painter }) AddCrew(right, r, true);
        var auto = new CheckBox { Text = "Le contremaître répartit les ouvriers", ButtonPressed = Sim.AutoAssign, FocusMode = Control.FocusModeEnum.None };
        auto.AddThemeFontSizeOverride("font_size", 16);
        auto.Toggled += on => Sim.AutoAssign = on;
        right.AddChild(auto);
        _auto.Add(auto);

        if (Sim.Supply != null)
        {
            _noRest = new CheckBox { Text = "Travailler aussi les jours de repos", FocusMode = Control.FocusModeEnum.None };
            _noRest.AddThemeFontSizeOverride("font_size", 16);
            _noRest.TooltipText = $"L'équipe se repose deux jours sur dix. Sans eux, l'ouvrage avance plus vite que le calendrier : jusqu'à un cinquième de temps gagné.\nMais la fatigue monte, le gain fond, et chaque {(hall ? "choix risqué" : "plafond")} devient plus dangereux. Rends-leur les jours de repos pour qu'ils se remettent.";
            _noRest.Toggled += on => { Sim.NoRest = on; _refresh = 0; };
            right.AddChild(_noRest);
            _tired = TombUi.Label(right, 15, "", color: TombUi.Soft);
        }

        SideTabs.Of(_scene).AddPages(_dock,
            (0, "construction", "Construction", "Avancement et équipes", "construction"),
            (1, "tresor_malle", statue || hall ? "Ouvrage" : "Salles", hall ? "Les colonnes, la nef et ses accès" : statue ? "Le Sphinx et toutes les parties de son temple" : temple ? "La façade et toutes les salles du temple" : "Toutes les salles de la tombe", "salles"),
            (2, "buste_ouvrier", "Ouvriers", "Répartir les ouvriers entre les métiers", "ouvriers"));
        if (Sim.Supply != null) SideTabs.Of(_scene).AddPages(_dock, (3, "grain", "Vivres", "Salaire de grain, rations et réserves", "vivres"));
        _toasts = Toasts.On(_frame);

        _roomCard = TombUi.Panel();
        var card = new VBoxContainer();
        card.AddThemeConstantOverride("separation", 8);
        _roomCard.AddChild(card);
        _room = Wrapped(card, 17, 360);
        _sketch = TombUi.Button(card, "", () => { if (Sim.Sketch(_scene.View.SelectedRoom, !Sim.LeftAsSketch(_scene.View.SelectedRoom))) _refresh = 0; }, 16);
        Tutorial.Mark(_sketch, "esquisse");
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

    private string RoleName(Role r) => r == Role.Plasterer && Sim.IsDomain ? "Maçons de brique" : r == Role.Painter ? "Peintres" : WorkerStore.RoleLabel(r);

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

    /// <summary>L'entrée de Louxor : le pylône d'abord, puis les monolithes et la façade ensemble.</summary>
    private string Front(float carved, float painted) => Sim.IsDomain ? Domain(carved, painted) :
        !Sim.Raised ? $"Pylône : {Sim.BuiltOf(GateShape.Rows - 1)} m sur {Sim.G.High}" :
        !Sim.MonolithsDone ? $"Colosses : {Math.Min(6, Sim.MonolithsSet)} sur 6, obélisques : {Math.Max(0, Sim.MonolithsSet - 6)} sur 2" :
        Sim.FacadeDone ? "Façade : achevée" : $"Façade : sculptée {Math.Floor(carved * 100):0} %, peinte {Math.Floor(painted * 100):0} %";

    /// <summary>Le Ramesséum : ce qui se bâtit d'un côté, les magasins de l'autre.</summary>
    private string Domain(float carved, float painted) =>
        (Sim.Convoying && Sim.MonolithsSet == 0 ? "Colosse : en route" : !Sim.Raised ? $"Pylône : {Sim.BuiltOf(GateShape.Rows - 1)} m sur {Sim.G.High}" :
        !Sim.MonolithsDone ? $"Statues : {Sim.MonolithsSet} sur {Sim.G.Monoliths.Length}" : Sim.FacadeDone ? "Pylônes : achevés" : $"Pylônes : sculptés {Math.Floor(carved * 100):0} %, peints {Math.Floor(painted * 100):0} %") +
        $" ; magasins : {Sim.MagazinesDone} sur {Sim.Magazines.Length}";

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
        _dock.SetTitle($"Chantier : {def.Number}, {def.Name} ({(Sim.IsComplete ? phase.Name : $"phase {phase.Number}/{Sim.PhaseCount} : {phase.Name}")})");
        int done = Enumerable.Range(0, def.Rooms.Count).Count(Sim.RoomDone);
        _whole.Bar.Value = Sim.Progress;
        _whole.Value.Text = $"{Math.Floor(Sim.Progress * 100):0} %";
        _rock.Bar.Value = (double)Sim.DugCells / Sim.Stage.Length;
        _rock.Value.Text = $"{Sim.DugCells} / {Sim.Stage.Length}";
        if (Sim.IsTemple)
        {
            float cut = Sim.FaceShare(FaceWork.Cut), carved = Sim.FaceShare(FaceWork.Carve), painted = Sim.FaceShare(FaceWork.Paint);
            _rock.Bar.Value = (cut + carved + painted) / 3;
            _rock.Value.Text = $"{Math.Floor(_rock.Bar.Value * 100):0} %";
            string what = Sim.IsStatue ? "Sphinx" : Sim.IsHall ? "Colonnes" : "Façade";
            _front!.Text = Sim.IsGate ? Front(carved, painted) : Sim.IsHall ? Sim.FacadeDone ? "Colonnes : achevées" : !Sim.Raised ? $"Terre : {Sim.FillZ:0} m, pierres : {Sim.BuiltOf(7)} m" : $"Colonnes : sculptées {Math.Floor(carved * 100):0} %, peintes {Math.Floor(painted * 100):0} %" : Sim.FacadeDone ? $"{what} : {(Sim.IsStatue ? "achevé" : "achevée")}" : $"{what} : sculpté{(Sim.IsStatue ? "" : "e")} {Math.Floor(carved * 100):0} %, peint{(Sim.IsStatue ? "" : "e")} {Math.Floor(painted * 100):0} %";
        }
        _decor.Bar.Value = (double)done / def.Rooms.Count;
        _decor.Value.Text = $"{done} / {def.Rooms.Count}";
        if (Sim.IsStatue) (_decor.Bar.Value, _decor.Value.Text) = ((double)Sim.StonesLaid / Sim.Stones.Count, $"{Sim.StonesLaid} / {Sim.Stones.Count}");
        if (Sim.IsBuilt) (_decor.Bar.Value, _decor.Value.Text) = ((double)Sim.StonesLaid / Sim.Courses.Count, $"{Math.Floor(100.0 * Sim.StonesLaid / Sim.Courses.Count):0} %");
        if (Sim.Supply is { } food && _granary != null)
        {
            var date = food.Date;
            _top.SetReign(TopBar.Reign(def.Id, date.Year, def.Reign), $"{def.Period}{TopBar.Promise(date.Year, def.Reign)}\nLes années se comptaient par règne : on repartait de l'an 1 à chaque nouveau roi.\nLa place du chantier dans le règne est une hypothèse.");
            _granary.Text = $"{food.MonthsLeft(Sim.Workers.Count):0.0} mois".Replace('.', ',');
            _granary.TooltipText = $"Le grenier contient au plus {SupplyState.GranaryMonths + food.ExtraMonths:0.#} mois de grain{(Sim.IsDomain ? ", davantage à chaque magasin fini" : "")}.\nAllure du travail : {(Sim.OnStrike ? 0 : food.Vigor * 100):0} %.";
            _paid!.Text = $"{food.LastDelivery / Sim.Workers.Count:0.0} sacs".Replace('.', ',');
            _paid.TooltipText = $"Par homme. Il en faut {food.Diet.SacksPerMonth:0.0} par mois, comme sur le papyrus de la grève (Turin 1880).".Replace("5.5", "5,5");
            _rations!.Mark(food.Ration);
            _noRest!.SetPressedNoSignal(Sim.NoRest);
            float f = Sim.Fatigue;
            _tired!.Text = f >= TombSimulation.Weary ? "Équipe épuisée" : f >= 0.35f ? "Équipe fatiguée" : f > 0.05f ? "Équipe un peu lasse" : "Équipe en forme";
            _tired.Text += Sim.NoRest ? $" ; {Math.Round((1 - Sim.DayCost) * 100):0} % de temps gagné" : f > 0.05f ? ", elle se remet" : "";
            _tired.AddThemeColorOverride("font_color", f >= TombSimulation.Weary ? TombUi.Alert : TombUi.Soft);
            if (_oil != null) _oil.Text = $"{Sim.Oil:F0}";
            (_plaster!.Text, _pigments!.Text) = ($"{Sim.Plaster:F0}", $"{Sim.Pigments:F0}");
            if (Visible) while (food.News.TryDequeue(out var word))
                {
                    _toasts!.Show(word);
                    if (word.Story != null) _scene.Tell(word.Story);
                }
        }
        _dug.Text = $"{Sim.DugCells} m²";
        _baskets.Text = (Sim.EarthBaskets + Sim.DumpedBaskets).ToString();
        _delivery.Text = $"{Math.Max(0, Sim.DeliveryTimer):F0} s";
        _dock.SetChallenge(Sim.Blockers(), phase.Name, _scene.Message.Length > 0 ? _scene.Message : phase.Description);
        // La durée n'est connue que si l'on a vu le chantier s'achever, pas si l'on revisite une tombe finie.
        if (!Sim.IsComplete) _sawWork = true;
        else if (_doneAt < 0) _doneAt = Sim.GameSeconds;
        bool over = Sim.IsComplete && !_scene.Judging && !_scene.JudgementShown;
        if (!over) _bannerUntil = Time.GetTicksMsec() + 14000; // puis la vue est rendue à l'ouvrage
        _banner.Visible = over && Time.GetTicksMsec() < _bannerUntil;
        if (Sim.IsComplete)
            _bannerText.Text = $"{def.Name} : chantier achevé !" + (_sawWork ? $"\n{(Sim.IsDomain ? $"Un roi de seize mètres, deux cours et {Sim.Magazines.Length} magasins" : Sim.IsGate ? "Un pylône, six colosses et deux obélisques" : Sim.IsHall ? "Cent trente-quatre colonnes" : Sim.IsStatue ? "Un lion de 72 mètres et son temple" : (Sim.IsRockTemple ? "Une falaise de 33 mètres sculptée et " : "") + $"{Sim.Stage.Length} m² creusés")} en {TopBar.Duration(_doneAt)}." : "") + (Sim.Supply != null ? "\nLe jugement du roi : touche J." : "");
        foreach (var (r, row) in _roles) row.Update(Sim.CountRole(r), TombSimulation.Crew.Sum(Sim.CountRole), Sim.OpenTasks(r) is var n and > 0 ? $"{RoleName(r)} : {n} tâches à faire" : RoleName(r));
        for (int i = 0; i < _rooms.Count; i++)
        {
            float p = Sim.RoomProgress(i);
            _rooms[i].Text = $"{def.Rooms[i].Name} : {Sim.RoomStatus(i)}{(p is > 0 and < 1 ? $" ({p:P0})" : "")}";
        }
        int s = _scene.View.SelectedRoom;
        _roomCard.Visible = s >= 0 && !_scene.RockShown;
        TombUi.AboveDock(_roomCard, _dock.Visible ? _dock.Position.Y : _frame.Size.Y);
        if (s >= 0)
        {
            var r = def.Rooms[s];
            string dims = string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), $"{r.Width:0.##} × {r.Length:0.##} m, hauteur {r.Height:0.##} m") + (r.Dimensions == "estime" ? " (estimé)" : " (relevé)");
            bool left = Sim.LeftAsSketch(s);
            _room.Text = $"{r.Name}\n{dims}\n{(r.Decorated ? r.Decoration : Sim.IsDomain && s >= 3 ? "Dallé de grès, à couvert" : Sim.IsGate ? "À ciel ouvert, dallé de grès" : Sim.IsHall ? "Dallé de grès, sous les plus hautes colonnes d'Égypte" : Sim.IsStatue ? "À ciel ouvert, creusé dans le roc" : "Salle sans décor : parois simplement dressées")}." + (left ? "\nLes peintres n'y toucheront pas : elle gardera son dessin rouge." : "");
            _sketch.Visible = Sim.CanSketch(s);
            _sketch.Text = left ? "Y mettre finalement les couleurs" : "Laisser le décor en dessin";
            _sketch.TooltipText = left ? "Les peintres reviendront dans cette salle." : "Les dessinateurs tracent les figures en rouge, puis l'équipe passe à la suite. Le roi le verra.";
        }
    }
}
