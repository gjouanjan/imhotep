using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Interface du chantier souterrain : fournitures et temps en haut ; phase, équipes, salles et blocages en bas.</summary>
public partial class TombHud : CanvasLayer
{
    private TombScene _scene = null!;
    private Label _phase = null!, _phaseDesc = null!, _bannerText = null!, _supplies = null!, _why = null!, _room = null!, _message = null!;
    private TopBar _top = null!;
    private HudFrame _frame = null!;
    private PanelContainer _dock = null!, _roomCard = null!;
    private ProgressBar _progress = null!;
    private readonly Dictionary<Role, (Label count, Label tasks)> _roles = new();
    private readonly List<Button> _rooms = new();
    private double _refresh;
    private PanelContainer _banner = null!;
    private float _doneAt = -1;
    private bool _sawWork;

    private TombSimulation Sim => _scene.Sim;

    public void Init(TombScene scene) => _scene = scene;

    public void ToggleDock() => _dock.Visible = !_dock.Visible;
    public void SetShown(bool on) => Visible = _top.Visible = on;

    public override void _Ready()
    {
        var def = Sim.Config.Tomb;
        _top = new TopBar();
        AddChild(_top);
        _top.SetTitle($"{def.Number}, {def.Name}", $"{def.Location}, {def.Period}");
        _top.AddStock("fx_lamp_niche_0", "Huile pour les lampes", () => $"{Sim.Oil:F0}");
        _top.AddStock("tool_mortar_trough", "Plâtre", () => $"{Sim.Plaster:F0}");
        _top.AddStock("peintre_paint_s_0", "Pigments", () => $"{Sim.Pigments:F0}");
        _top.AddStock("buste_ouvrier", "Personnes sur le chantier", () => Sim.Workers.Count.ToString());
        _top.SetClock(() => TopBar.Duration(Sim.GameSeconds), new[] { 1, 2, 5, 10 }, () => Sim.Speed, v => Sim.Speed = v);

        _frame = HudFrame.On(this);
        _dock = TombUi.Dock(_frame, out var columns);
        var work = TombUi.Column(columns, "", 280);
        _phase = work.GetChild<Label>(0);
        _phaseDesc = Wrapped(work, 16, 280, TombUi.Soft);
        _progress = TombUi.Progress(work);
        _supplies = Wrapped(work, 16, 280);

        var teams = TombUi.Column(columns, "Équipes", 450);
        var auto = new CheckBox { Text = "Le contremaître répartit les ouvriers", ButtonPressed = Sim.AutoAssign, FocusMode = Control.FocusModeEnum.None };
        auto.AddThemeFontSizeOverride("font_size", 17);
        auto.Toggled += on => Sim.AutoAssign = on;
        teams.AddChild(auto);
        var grid = new GridContainer { Columns = 10 };
        grid.AddThemeConstantOverride("h_separation", 6);
        teams.AddChild(grid);
        foreach (var r in TombSimulation.Crew)
        {
            TombUi.Face(grid, r);
            var texts = new VBoxContainer { CustomMinimumSize = new Vector2(98, 0), Alignment = BoxContainer.AlignmentMode.Center };
            texts.AddThemeConstantOverride("separation", -5);
            grid.AddChild(texts);
            TombUi.Label(texts, 16, r == Role.Painter ? "Peintres" : WorkerStore.RoleLabel(r));
            var tasks = TombUi.Label(texts, 13, "", false, TombUi.Soft);
            TombUi.Step(grid, "−", "Renvoyer un ouvrier à un autre poste", () => Move(r, false));
            var count = TombUi.Label(grid, 18, "0");
            count.AddThemeFontOverride("font", WoodStyle.Heading);
            count.CustomMinimumSize = new Vector2(26, 0);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            TombUi.Step(grid, "+", "Affecter un ouvrier de plus", () => { auto.ButtonPressed = false; Move(r, true); });
            _roles[r] = (count, tasks);
        }

        var rooms = TombUi.Column(columns, "Salles", 270);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 142), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        rooms.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(list);
        for (int i = 0; i < def.Rooms.Count; i++)
        {
            int room = i;
            var b = TombUi.Button(list, "", () => _scene.FocusRoom(room), 16);
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            _rooms.Add(b);
        }

        var why = TombUi.Column(columns, "Pourquoi ça ralentit ?", 240);
        _why = Wrapped(why, 16, 240, TombUi.Alert);
        why.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        _message = Wrapped(why, 15, 240, TombUi.Soft);
        var row = new HBoxContainer();
        why.AddChild(row);
        TombUi.Button(row, "Sauver (F5)", () => _scene.Save(), 16);
        TombUi.Button(row, "Tout voir (C)", () => _scene.FrameTomb(), 16);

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

    /// <summary>Un ouvrier de plus ou de moins : il vient du métier le plus fourni, ou y retourne.</summary>
    private void Move(Role r, bool add)
    {
        var other = TombSimulation.Crew.Where(o => o != r).OrderByDescending(o => Sim.CountRole(o)).First();
        if (add) Sim.Reassign(other, r); else Sim.Reassign(r, other);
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
        _phase.Text = WoodStyle.Caps(Sim.IsComplete ? phase.Name : $"{phase.Number}/{TombSimulation.PhaseCount} {phase.Name}");
        _phaseDesc.Text = phase.Description;
        _progress.Value = Sim.Progress;
        _supplies.Text = $"Roche creusée : {Sim.DugCells} m² sur {Sim.Stage.Length}\nDéblais sortis : {Sim.DumpedBaskets} paniers\nProchaine livraison dans {Math.Max(0, Sim.DeliveryTimer):F0} s";
        var why = Sim.Blockers();
        _why.Text = why.Count > 0 ? string.Join("\n", why.Take(2)) : Sim.IsComplete ? "Chantier terminé." : "Rien à signaler : le chantier tourne.";
        _why.AddThemeColorOverride("font_color", why.Count > 0 ? TombUi.Alert : TombUi.Ink);
        // La durée n'est connue que si l'on a vu le chantier s'achever, pas si l'on revisite une tombe finie.
        if (!Sim.IsComplete) _sawWork = true;
        else if (_doneAt < 0) _doneAt = Sim.GameSeconds;
        _banner.Visible = Sim.IsComplete;
        if (Sim.IsComplete)
            _bannerText.Text = $"{def.Name} : chantier achevé !" + (_sawWork ? $"\n{Sim.Stage.Length} m² creusés en {(int)(_doneAt / 60)} min de jeu." : "");
        foreach (var (r, l) in _roles)
        {
            l.count.Text = Sim.CountRole(r).ToString();
            l.tasks.Visible = Sim.OpenTasks(r) > 0;
            l.tasks.Text = Sim.OpenTasks(r) is var n and > 0 ? $"{n} à faire" : "";
        }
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
        _message.Visible = _scene.Message.Length > 0;
        _message.Text = _scene.Message;
    }
}
