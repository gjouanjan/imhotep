using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Game;

/// <summary>
/// La décision de la pyramide rhomboïdale : le sol donne des signes de faiblesse, faut-il adoucir la pente ? Le panneau donne
/// le prix de chaque ordre et ce que l'on sait du vrai changement de pente ; les deux profils possibles se dessinent sur le chantier.
/// </summary>
public partial class SlopeScreen : CanvasLayer
{
    private const int Wide = 470;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private Label _title = null!, _intro = null!, _height = null!, _done = null!, _risk = null!, _advice = null!;
    private readonly Label[] _prices = new Label[3];
    private readonly Button[] _orders = new Button[3];
    private Button _reminder = null!;
    private SlopeGhost _ghost = null!;
    private int _asked = -1;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    public override void _Ready()
    {
        Layer = 11;
        _ghost = new SlopeGhost { Name = "Pentes possibles", ZIndex = 90, Visible = false };
        _main.AddChild(_ghost);
        var frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        frame.AddChild(Tutorial.Mark(_panel, "pente"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(box);
        _title = WoodStyle.Caption(box, "Les chambres craquent", 24);
        _intro = Text(box, 17, TombUi.Soft);
        box.AddChild(new HSeparator());
        _done = Fact(box, "Hauteur atteinte");
        _height = Fact(box, "Hauteur prévue par l'architecte");
        _risk = Fact(box, "Tassements depuis la première alerte");
        box.AddChild(new HSeparator());
        Choice(box, SlopeOrder.Soften, "Adoucir la pente", "Les faces se couchent à 43 degrés à partir d'ici. La pyramide sera plus basse et plus légère. C'est définitif.");
        Choice(box, SlopeOrder.Keep, "Garder la pente", "On continue à 54 degrés. Le sol peut céder sous chaque nouvelle assise.");
        Choice(box, SlopeOrder.Shore, "Étayer, puis garder", "Poutres de cèdre dans les chambres, plâtre dans les fissures, et l'assise du sommet reprise. Le sol cédera moins souvent.");
        box.AddChild(new HSeparator());

        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        _advice = Text(said, 17, TombUi.Ink, Wide - 80);
        box.AddChild(new HSeparator());
        foreach (var k in _main.Sim.Config.Monument.Faces!.Known)
            Text(box, 15, TombUi.Soft).Text = $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {k.Text}";
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        box.AddChild(row);
        TombUi.Button(row, "Regarder le chantier", Close);

        _reminder = WoodStyle.Carve(new Button
        {
            Text = "La pente attend ton ordre (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both, OffsetTop = TopBar.Height + 24,
        }, true);
        _reminder.Pressed += Open;
        frame.AddChild(_reminder);
    }

    private static Label Text(Control parent, int size, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, size, "", true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    private static Label Fact(Control parent, string name)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        TombUi.Label(row, 17, name, color: TombUi.Soft).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return TombUi.Label(row, 17);
    }

    private void Choice(Control parent, SlopeOrder order, string name, string tip)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);
        var b = _orders[(int)order] = TombUi.Button(row, name, () => { if (_main.Sim.OrderSlope(order)) Close(); });
        (b.CustomMinimumSize, b.TooltipText) = (new Vector2(200, 0), tip);
        _prices[(int)order] = TombUi.Label(row, 16, color: TombUi.Soft);
        _prices[(int)order].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _prices[(int)order].HorizontalAlignment = HorizontalAlignment.Right;
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        var sim = _main.Sim;
        if (!sim.SlopeAwaitsOrders) return;
        _panel.Visible = _ghost.Visible = true;
        MiniMap.Of(_main).Visible = false;
        _ghost.Show(sim);
        // Le monument et ses deux sommets possibles, dans ce que le panneau laisse libre.
        var window = GetViewport().GetVisibleRect().Size;
        float k = HudFrame.Factor(window);
        var free = HudFrame.Free(window);
        free.Size = new Vector2(window.X - free.Position.X - (Wide + 60) * k, free.Size.Y);
        var area = _ghost.Area.Grow(80);
        float zoom = _main.Camera.TargetZoom = Math.Clamp(Math.Min(free.Size.X / area.Size.X, free.Size.Y / area.Size.Y), _main.Camera.Farthest, 1f);
        _main.Look(area.GetCenter() - (free.GetCenter() - window / 2f) / zoom);
        Update();
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = _ghost.Visible = false;
        MiniMap.Of(_main).Visible = true;
    }

    internal static float Meters(MonumentDefinition def, float courses) => courses * (def.Profile?.CourseMeters ?? 3.187f);

    private void Update()
    {
        var sim = _main.Sim;
        var (def, f) = (sim.Config.Monument, sim.Config.Monument.Faces!);
        int width = def.Base.Width, layer = f.Bend, k = f.Checks.IndexOf(layer);
        var soft = sim.SlopeForecast(layer);
        var kept = sim.SlopeForecast(0);
        _title.Text = k == 0 ? "Les chambres craquent" : "La pente, encore";
        _intro.Text = (k == 0
            ? "Des fissures courent dans les chambres et un coin de la base s'enfonce. Le sol n'est que gravier et argile."
            : "Nouveau contrôle : le scribe a mesuré les coins et relu ses témoins de plâtre.") + " Aucune pierre ne monte avant ton ordre.";
        _done.Text = $"{Meters(def, layer):0} m";
        _height.Text = $"{Meters(def, f.HeightFor(width, 0)):0} m";
        _risk.Text = sim.Settlings == 0 ? "aucun" : sim.Settlings.ToString();
        _prices[0].Text = $"{Meters(def, f.HeightFor(width, layer)):0} m de haut, {soft.Blocks} blocs à poser";
        _prices[1].Text = $"{Meters(def, f.HeightFor(width, 0)):0} m de haut, {kept.Blocks} blocs à poser";
        _prices[2].Text = f.Shored ? "déjà fait" : $"et {sim.ShoringBlocks} blocs à reprendre d'abord";
        _orders[2].Disabled = f.Shored;
        _advice.Text = "« " + (k == 0
            ? "J'ai mis du plâtre dans les fissures ; il s'est fendu dans la nuit. Est-ce que ça s'arrêtera seul ? Je ne sais pas."
            : sim.Settlings == 0 ? "Rien n'a bougé depuis la dernière fois. C'est peut-être fini. Peut-être pas."
            : sim.Settlings == 1 ? "Le sol a cédé une fois, et nous avons redressé. Il reste du poids à venir."
            : $"Le sol a cédé {sim.Settlings} fois. À chaque fois, il faut redresser le sommet avant de poser la suite.") + " »";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = -1; Close(); }
        bool waits = sim.SlopeAwaitsOrders && sim.PlayerDecides;
        int layer = sim.Config.Monument.Faces?.Bend ?? 0;
        if (waits && _asked != layer)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = layer; Sounds.Announce("decision"); Open(); }
        }
        if (!waits) Close();
        _reminder.Visible = waits && !Shown && _main.HudShown && sim.FlawedCourse < 0;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        Update();
    }
}

/// <summary>Les deux pyramides possibles, en traits sur le ciel du chantier : adoucie ici, ou montée d'une seule pente.</summary>
public partial class SlopeGhost : Node2D
{
    private static readonly Color SoftInk = new("9fe0ff"), KeepInk = new("ffb45a");
    private readonly List<(Vector2[] Line, Color Ink)> _lines = new();
    private readonly List<(Vector2 At, string Text, Color Ink)> _names = new();
    /// <summary>Partie du monde occupée par le monument et ses deux sommets.</summary>
    public Rect2 Area { get; private set; }

    public void Show(Simulation.Simulation sim)
    {
        var (plan, def) = (sim.Plan, sim.Plan.Definition);
        var f = def.Faces!;
        float half = def.Base.Width / 2f, cx = plan.OriginBX + half, cy = plan.OriginBY + half, from = f.Bend;
        Vector2 At(float dx, float dy, float layer) => FlawMarks.At(cx + dx, cy + dy, layer);
        _lines.Clear();
        _names.Clear();
        float w = half - f.RecessAt((int)from, f.Bend) / (float)FacesDef.Unit;
        Area = new Rect2(At(-half, -half, 0), Vector2.Zero).Expand(At(half, -half, 0)).Expand(At(half, half, 0)).Expand(At(-half, half, 0));
        foreach (var (bend, ink) in new[] { (0, KeepInk), (f.Bend, SoftInk) })
        {
            float top = f.HeightFor(def.Base.Width, bend);
            var peak = At(0, 0, top);
            Area = Area.Expand(peak - new Vector2(0, 60));
            foreach (var (x, y) in new[] { (-1, 1), (1, 1), (1, -1) }) _lines.Add((new[] { At(x * w, y * w, from), peak }, ink));
            _names.Add((peak, $"{SlopeScreen.Meters(def, top):0} m", ink));
        }
        QueueRedraw();
    }

    public override void _Process(double delta) { if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        float px = 1 / GetViewport().GetCamera2D().Zoom.X; // traits et chiffres gardent leur taille à l'écran
        foreach (var (line, ink) in _lines)
        {
            DrawPolyline(line, new Color("2a1408", 0.55f), 6 * px, true);
            DrawPolyline(line, ink, 2.6f * px, true);
        }
        var font = KnowledgeTheme.TitleFont;
        foreach (var (at, text, ink) in _names)
        {
            DrawSetTransform(at + new Vector2(10, 4) * px, 0, new Vector2(px, px));
            DrawStringOutline(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, 24, 8, new Color("2a1408", 0.85f));
            DrawString(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, 24, ink);
        }
        DrawSetTransform(Vector2.Zero);
    }
}
