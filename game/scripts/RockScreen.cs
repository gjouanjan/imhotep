using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Supply;

namespace Imhotep.Game;

/// <summary>
/// Décisions propres aux tombes : la roche qui trahit, et le décor qui pose une question. L'écran dit ce que les hommes ont vu, le prix et le danger de chaque
/// ordre ; le contremaître tranche si l'on tarde. Les autres salles continuent pendant ce temps.
/// </summary>
public partial class RockScreen : CanvasLayer
{
    private const int Wide = 450;
    private TombScene _scene = null!;
    private TombSimulation? _sim;
    private PanelContainer _panel = null!;
    private VBoxContainer _box = null!;
    private Label? _limit;
    private readonly List<(Button Button, TombDefinition.RockOrderDef Order)> _orders = new();
    private Button _reminder = null!;
    private int _asked = -1;
    private double _refresh;

    public void Init(TombScene scene) => (_scene, _sim) = (scene, scene.Sim);

    public bool Shown => _panel.Visible;
    /// <summary>La question affichée porte sur le décor, non sur la roche.</summary>
    public bool AboutDecor => Shown && _decor;

    /// <summary>La question affichée porte sur l'axe du temple.</summary>
    public bool AboutAxis => Shown && _aim;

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
        frame.AddChild(Tutorial.Mark(_panel, "roche"));
        _reminder = WoodStyle.Carve(new Button
        {
            Text = "Le chantier attend ton ordre (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both, OffsetTop = TopBar.Height + 24,
        }, true);
        _reminder.Pressed += Open;
        frame.AddChild(_reminder);
    }

    private bool _decor;

    private void Fill(int incident)
    {
        _box?.QueueFree();
        _orders.Clear();
        _box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        _box.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(_box);
        var def = _scene.Sim.Config.Tomb.Incidents![incident];
        WoodStyle.Caption(_box, def.Title, 24);
        TombUi.Label(_box, 17, _scene.Sim.PlaceOf(incident));
        _decor = def.Decor;
        _aim = def.Aim;
        _risky = def.Orders.Any(o => o.Risk > 0);
        Text(_box, def.Text + (def.OnFacade ? (_aim ? "" : " On ne taille plus de ce côté avant ton ordre.") : _decor ? " On ne peint plus dans cette salle avant ton ordre." : " On ne creuse plus dans cette salle avant ton ordre."), TombUi.Soft);
        var row = new HBoxContainer();
        _box.AddChild(row);
        TombUi.Label(row, 17, "Le contremaître tranchera dans", color: TombUi.Soft).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _limit = TombUi.Label(row, 17);
        for (int k = 0; k < def.Orders.Count; k++) Choice(def.Orders[k], k);
        _box.AddChild(new HSeparator());
        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        _box.AddChild(said);
        TombUi.Face(said, _decor ? Role.Painter : def.OnFacade ? Role.WallDresser : Role.Digger, 60, 48);
        Text(said, "« " + def.Advice + " »", TombUi.Ink, Wide - 80);
        foreach (var k in def.Known) Text(_box, $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {(k.Text.StartsWith("Supposé : ") ? char.ToUpper(k.Text[10]) + k.Text[11..] : k.Text)}", TombUi.Soft, size: 14);
        var end = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        _box.AddChild(end);
        TombUi.Button(end, "Regarder le chantier", Close);
    }

    /// <summary>Un ordre, son prix et le danger qui reste. Rien ne dit lequel est le bon.</summary>
    private void Choice(TombDefinition.RockOrderDef order, int index)
    {
        _box.AddChild(new HSeparator());
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _box.AddChild(row);
        var b = TombUi.Button(row, order.Name, () => { if (_scene.Sim.OrderRock(index)) Close(); });
        b.CustomMinimumSize = new Vector2(250, 0);
        _orders.Add((b, order));
        var right = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 0);
        row.AddChild(right);
        void Line(string text, Color color) => TombUi.Label(right, 16, text, color: color).HorizontalAlignment = HorizontalAlignment.Right;
        var price = new List<string>();
        if (order.HaltSeconds > 0) price.Add($"arrêt de {Span(_scene.Sim.HaltOf(order))}");
        float slow = _scene.Sim.SlownessOf(order);
        if (slow > 1.12f) price.Add((_decor ? "peinture " : _scene.Sim.IsStatue || _scene.Sim.IsBuilt ? "travail " : "creusement ") + (slow >= 1.7f ? "bien plus long" : slow >= 1.25f ? "plus long" : "un peu plus long") + (_decor ? "ue" : ""));
        if (_scene.Sim.IsGate && order.Look is ("debout" or "leviers")) price.Add("pose plus lente"); // voir TombSimulation.SettingSlowness
        if (order.Plaster > 0) price.Add($"{_scene.Sim.PlasterOf(order)} de plâtre");
        foreach (string p in price.DefaultIfEmpty("aucun retard")) Line(p, TombUi.Soft);
        if (_decor) Line(order.Fault != null ? "le roi le verra" : "rien ne se verra", order.Fault != null ? TombUi.Alert : TombUi.Soft);
        else if (_aim)
        {
            if (order.Drift > 0) { var (gap, wide) = Gap(order.Drift); Line(gap, wide ? TombUi.Alert : TombUi.Soft); }
        }
        else if ((_scene.Sim.IsStatue || _scene.Sim.IsBuilt) && !_risky)
        {
            if (order.Fault != null) Line("le roi le verra", TombUi.Alert); // un choix d'aspect, sans danger
        }
        else
        {
            var (danger, bad) = Danger(_scene.Sim.RiskOf(order));
            Line(danger, bad ? TombUi.Alert : TombUi.Soft);
        }
        Text(_box, order.Text, TombUi.Soft, size: 15);
        // Un geste appris ailleurs est déjà compté dans le prix ; un geste nouveau servira aux tombes suivantes.
        if (order.Teaches != null) Text(_box, _scene.Sim.Knows(order) ? "Geste déjà appris ailleurs : le prix en tient compte." : "Geste nouveau : il servira dans les tombes de la Vallée.", new Color("8fd0c4"), size: 15);
    }

    /// <summary>Ce que l'axe du temple risque de perdre avec cette visée.</summary>
    private static (string, bool) Gap(float drift) => drift switch { < 0.2f => ("axe presque sans écart", false), < 0.6f => ("petit écart possible", false), _ => ("grand écart possible", true) };
    private bool _aim, _risky;

    private static (string, bool) Danger(float risk) => risk switch { < 0.1f => ("presque sans danger", false), < 0.25f => ("un peu de danger", false), < 0.5f => ("danger sérieux", true), _ => ("grand danger", true) };

    private static Label Text(Control parent, string text, Color color, int width = Wide, int size = 17)
    {
        var l = TombUi.Label(parent, size, text, true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>Une durée dans le calendrier du règne, celui où se compte l'échéance ; à défaut, en secondes de chantier.</summary>
    private string Span(double seconds)
    {
        if (_scene.Sim.Supply is not { } s) return $"{Math.Ceiling(seconds):0} s";
        double days = seconds * s.DaysPerSecond;
        return days < 45 ? $"{Math.Ceiling(days):0} jours" : $"{Math.Round(days / 30):0} mois";
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        if (_scene.Sim.RockWaiting is not (>= 0 and var i)) return;
        Fill(i);
        _panel.Visible = true;
        MiniMap.Of(_scene).Visible = false;
        _scene.FocusRoom(_scene.Sim.IncidentRoom(i), (Wide + 60) * HudFrame.Factor(_scene.GetViewportRect().Size));
        Update();
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = false;
        _scene.View.Select(-1);
        MiniMap.Of(_scene).Visible = true;
    }

    private void Update()
    {
        if (_limit != null) _limit.Text = $"{Math.Ceiling(_scene.Sim.ForemanDecidesIn):0} s";
        foreach (var (button, order) in _orders)
        {
            button.Disabled = !_scene.Sim.CanAfford(order);
            button.TooltipText = button.Disabled ? $"Le dépôt n'a que {_scene.Sim.Plaster:F0} de plâtre. La caravane arrive dans {_scene.Sim.DeliveryTimer:F0} s." : "";
        }
    }

    public override void _Process(double delta)
    {
        var sim = _scene.Sim;
        if (_sim != sim) { _sim = sim; _asked = -1; Close(); }
        int i = sim.RockWaiting;
        if (i >= 0 && _asked != i)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_scene.Occupied) { _asked = i; Sounds.Announce("decision"); Open(); }
        }
        if (i < 0) Close();
        _reminder.Visible = i >= 0 && !Shown && !_scene.Occupied;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        Update();
    }
}
