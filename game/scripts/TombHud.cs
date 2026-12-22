using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Panneau du chantier souterrain : phase, fournitures, blocages expliqués, équipes et salles.</summary>
public partial class TombHud : CanvasLayer
{
    public const int PanelWidth = 400;

    private TombScene _scene = null!;
    private Label _phase = null!, _phaseDesc = null!, _bannerText = null!, _supplies = null!, _why = null!, _room = null!, _speed = null!, _message = null!;
    private ProgressBar _progress = null!;
    private readonly Dictionary<Role, (Label count, Label tasks)> _roles = new();
    private readonly List<Button> _rooms = new();
    private double _refresh;
    private PanelContainer _banner = null!;
    private float _doneAt = -1;
    private bool _sawWork;

    private TombSimulation Sim => _scene.Sim;

    public void Init(TombScene scene) => _scene = scene;

    public override void _Ready()
    {
        var def = Sim.Config.Tomb;
        var panel = TombUi.Scroll();
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.AnchorBottom = 1;
        panel.OffsetLeft = -PanelWidth - 8; panel.OffsetRight = -8; panel.OffsetTop = 8; panel.OffsetBottom = -8;
        AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        panel.AddChild(box);

        TombUi.Title(box, $"{def.Number}, {def.Name}");
        TombUi.Label(box, 18, $"{def.Location}\n{def.Period}", true, TombUi.Soft);
        _phase = TombUi.Label(box, 20);
        _phaseDesc = TombUi.Label(box, 17, "", true);
        _progress = TombUi.Progress(box);
        _supplies = TombUi.Label(box, 18, "", true);
        TombUi.Label(box, 18, "Pourquoi ça ralentit ?");
        _why = TombUi.Label(box, 17, "", true, TombUi.Alert);
        box.AddChild(new HSeparator());
        TombUi.Label(box, 19, "Organisation du chantier");

        var auto = new CheckBox { Text = "Le contremaître répartit les ouvriers", ButtonPressed = Sim.AutoAssign, FocusMode = Control.FocusModeEnum.None };
        foreach (var k in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" }) auto.AddThemeColorOverride(k, TombUi.Ink);
        auto.AddThemeFontSizeOverride("font_size", 19);
        auto.Toggled += on => Sim.AutoAssign = on;
        box.AddChild(auto);
        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 5);
        box.AddChild(grid);
        foreach (var r in TombSimulation.Crew)
        {
            TombUi.Face(grid, r);
            var texts = new VBoxContainer { CustomMinimumSize = new Vector2(182, 0), Alignment = BoxContainer.AlignmentMode.Center };
            texts.AddThemeConstantOverride("separation", -4);
            grid.AddChild(texts);
            TombUi.Label(texts, 19, WorkerStore.RoleLabel(r));
            var tasks = TombUi.Label(texts, 16, "", false, TombUi.Soft);
            TombUi.Button(grid, "−", () => Move(r, false), 18);
            var count = TombUi.Label(grid, 19, "0");
            count.CustomMinimumSize = new Vector2(26, 0);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            TombUi.Button(grid, "+", () => { auto.ButtonPressed = false; Move(r, true); }, 18);
            _roles[r] = (count, tasks);
        }
        box.AddChild(new HSeparator());

        TombUi.Label(box, 19, "Salles");
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(list);
        for (int i = 0; i < def.Rooms.Count; i++)
        {
            int room = i;
            var b = TombUi.Button(list, "", () => _scene.FocusRoom(room), 18);
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            _rooms.Add(b);
        }
        _room = TombUi.Label(box, 18, "", true);

        var row = new HBoxContainer();
        box.AddChild(row);
        TombUi.Button(row, "Vallée (V)", () => _scene.ToValley(), 18);
        TombUi.Button(row, "Sauver (F5)", () => _scene.Save(), 18);
        TombUi.Button(row, "Tout voir (C)", () => _scene.FrameTomb(), 18);
        _message = TombUi.Label(box, 17, "", true, TombUi.Soft);

        _speed = new Label { Theme = MapStyle.Theme, HorizontalAlignment = HorizontalAlignment.Center, AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetLeft = -160, OffsetRight = 160, OffsetTop = 8 };
        _speed.AddThemeFontSizeOverride("font_size", 24);
        _speed.AddThemeColorOverride("font_color", new Color("fff3d6"));
        _speed.AddThemeColorOverride("font_outline_color", TombUi.Ink);
        _speed.AddThemeConstantOverride("outline_size", 6);
        AddChild(_speed);
        _banner = TombUi.Panel();
        _banner.AnchorLeft = _banner.AnchorRight = 0.5f;
        _banner.OffsetTop = _banner.OffsetBottom = 48;
        _banner.GrowHorizontal = Control.GrowDirection.Both;
        _bannerText = TombUi.Label(_banner, 27);
        _bannerText.HorizontalAlignment = HorizontalAlignment.Center;
        _bannerText.CustomMinimumSize = new Vector2(460, 0);
        _banner.Visible = false;
        AddChild(_banner);
        Update();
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
        _phase.Text = Sim.IsComplete ? phase.Name : $"Phase {phase.Number}/{TombSimulation.PhaseCount} : {phase.Name}";
        _phaseDesc.Text = phase.Description;
        _progress.Value = Sim.Progress;
        _supplies.Text = $"Huile {Sim.Oil:F0} · Plâtre {Sim.Plaster:F0} · Pigments {Sim.Pigments:F0}\nProchaine livraison dans {Math.Max(0, Sim.DeliveryTimer):F0} s\n" +
                         $"Roche : {Sim.DugCells} m² sur {Sim.Stage.Length} · Déblais : {Sim.DumpedBaskets} paniers";
        var why = Sim.Blockers();
        _why.Text = why.Count > 0 ? "• " + string.Join("\n• ", why.Take(3)) : Sim.IsComplete ? "Chantier terminé." : "Rien à signaler : le chantier tourne.";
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
        _room.Visible = s >= 0;
        if (s >= 0)
        {
            var r = def.Rooms[s];
            string dims = string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), $"{r.Width:0.##} × {r.Length:0.##} m, hauteur {r.Height:0.##} m") + (r.Dimensions == "estime" ? " (estimé)" : " (relevé)");
            _room.Text = $"{r.Name}\n{dims}\n{(r.Decorated ? r.Decoration : "Salle sans décor : parois simplement dressées")}.";
        }
        _message.Visible = _scene.Message.Length > 0;
        _message.Text = _scene.Message;
        _speed.Text = Sim.Speed == 0 ? "⏸ Pause" : $"Vitesse ×{Sim.Speed} (touches 1 à {TombSimulation.SpeedLevels.Length})   ·   {(int)(Sim.GameSeconds / 60)} min {(int)Sim.GameSeconds % 60:00} s";
    }
}
