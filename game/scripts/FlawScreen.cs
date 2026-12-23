using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Troisième décision du bâtisseur : la malfaçon. Le scribe a trouvé un défaut dans l'assise qui vient de s'achever. L'écran
/// donne sa gravité, ce qui doit encore peser dessus et le prix de chaque ordre ; le contremaître tranche si l'on tarde.
/// </summary>
public partial class FlawScreen : CanvasLayer
{
    private const int Wide = 430;
    private static readonly string[] Gravities = { "léger", "net", "grave" };
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private Label _intro = null!, _gravity = null!, _above = null!, _limit = null!, _advice = null!;
    private readonly Label[] _prices = new Label[3];
    private Button _reminder = null!;
    private FlawMarks _marks = null!;
    private int _asked = -1;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    public override void _Ready()
    {
        Layer = 11;
        _marks = new FlawMarks { Name = "Malfaçons", ZIndex = 90 };
        _main.AddChild(_marks);
        var frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        frame.AddChild(Tutorial.Mark(_panel, "malfacon"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 9);
        _panel.AddChild(box);
        WoodStyle.Caption(box, "Une assise s'enfonce", 24);
        _intro = Text(box, TombUi.Soft);
        box.AddChild(new HSeparator());
        _gravity = Fact(box, "Défaut, d'après le scribe");
        _above = Fact(box, "Assises à poser au-dessus");
        _limit = Fact(box, "Le contremaître tranchera dans");
        box.AddChild(new HSeparator());

        Choice(box, FlawOrder.Rebuild, "Démonter et refaire", "Les maçons descellent les pierres du coin, reprennent le lit de pose et les reposent.");
        Choice(box, FlawOrder.Wedge, "Caler au mortier", "On glisse des cales et du mortier de gypse sous les pierres les plus basses. Le défaut reste.");
        Choice(box, FlawOrder.Silence, "Continuer sans rien dire", "Rien ne s'arrête. Le scribe, lui, a tout noté.");
        box.AddChild(new HSeparator());

        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        _advice = Text(said, TombUi.Ink, Wide - 80);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        box.AddChild(row);
        TombUi.Button(row, "Regarder le chantier", Close);

        _reminder = WoodStyle.Carve(new Button
        {
            Text = "Une assise attend ton ordre (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both, OffsetTop = TopBar.Height + 24,
        }, true);
        _reminder.Pressed += Open;
        frame.AddChild(_reminder);
    }

    private static Label Text(Control parent, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, 17, "", true, color);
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

    /// <summary>Un ordre et son prix immédiat. Ce qu'il coûtera plus tard, le joueur l'évalue.</summary>
    private void Choice(Control parent, FlawOrder order, string name, string tip)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);
        var b = TombUi.Button(row, name, () => { if (_main.Sim.OrderFlaw(order)) Close(); });
        (b.CustomMinimumSize, b.TooltipText) = (new Vector2(230, 0), tip);
        _prices[(int)order] = TombUi.Label(row, 16, color: TombUi.Soft);
        _prices[(int)order].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _prices[(int)order].HorizontalAlignment = HorizontalAlignment.Right;
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        var sim = _main.Sim;
        if (sim.FlawedCourse is not (>= 0 and var c)) return;
        _panel.Visible = true;
        MiniMap.Of(_main).Visible = false;
        var zone = sim.FlawZone(c, FlawOrder.Rebuild);
        _marks.Point(sim, zone);
        float zoom = _main.Camera.TargetZoom = _main.Camera.Fitted(0.75f);
        var window = GetViewport().GetVisibleRect().Size;
        float k = HudFrame.Factor(window);
        var free = HudFrame.Free(window);
        free.Size = new Vector2(window.X - free.Position.X - (Wide + 60) * k, free.Size.Y);
        var middle = zone.Aggregate(Vector2.Zero, (sum, b) => sum + FlawMarks.At(sim.Blocks.BX[b] + 0.5f, sim.Blocks.BY[b] + 0.5f, sim.Blocks.Layer[b] + 1)) / zone.Count;
        _main.Look(middle - (free.GetCenter() - window / 2f) / zoom);
        Update();
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = false;
        _marks.Point(_main.Sim, null);
        MiniMap.Of(_main).Visible = true;
    }

    private void Update()
    {
        var sim = _main.Sim;
        int c = sim.FlawedCourse, gravity = sim.FlawGravity(c), above = sim.CoursesAbove(c);
        _intro.Text = $"Le scribe a contrôlé l'assise {sim.Plan.Courses[c].Layer + 1} de {sim.Plan.StageName(sim.Plan.Courses[c].Stage)} : un coin s'enfonce. Aucune pierre ne monte avant ton ordre.";
        _gravity.Text = Gravities[gravity];
        _above.Text = above.ToString();
        _limit.Text = Span(sim.ForemanDecidesIn / 60);
        foreach (var order in new[] { FlawOrder.Rebuild, FlawOrder.Wedge })
            _prices[(int)order].Text = $"{sim.FlawZone(c, order).Count} blocs, environ {Span(sim.FlawMinutes(c, order))}";
        _prices[(int)FlawOrder.Silence].Text = "aucun retard";
        _advice.Text = "« " + Advice(gravity, above) + " »";
    }

    private static string Span(double minutes) => minutes >= 90 ? $"{minutes / 60:0.#} h" : $"{Math.Ceiling(minutes):0} min";

    /// <summary>Le contremaître décrit le défaut et la charge ; il ne dit pas quel ordre donner.</summary>
    private static string Advice(int gravity, int above)
    {
        string seen = gravity switch
        {
            0 => "À l'œil, on ne voit rien. Au cordeau, si.",
            1 => "On passe un doigt sous la règle. Ce n'est pas rien.",
            _ => "Le lit de pose a cédé. J'ai vu des murs se fendre pour moins que ça.",
        };
        string load = above > 12 ? " Et il reste une montagne à poser dessus." : above > 6 ? " Il reste encore du poids à venir." : " Mais nous approchons du sommet, la charge sera courte.";
        return seen + load;
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = -1; Close(); }
        int c = sim.FlawedCourse;
        if (c >= 0 && _asked != c)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = c; Sounds.Announce("decision"); Open(); }
        }
        if (c < 0) Close();
        _marks.Refresh(sim, _main.Cutaway is null or { View: SiteView.Outside } && !_main.Opened);
        _reminder.Visible = c >= 0 && !Shown && _main.HudShown;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        Update();
    }
}

/// <summary>Coin de l'assise qui s'enfonce, le temps d'en décider, puis fissures laissées sur le parement par les défauts qui ont cédé.</summary>
public partial class FlawMarks : Node2D
{
    private readonly List<Vector2> _outline = new();
    private readonly List<Vector2[]> _cracks = new();
    private int _drawnFor = -1;

    public static Vector2 At(float bx, float by, float layer) => Iso.ToScreen(bx / 2f, by / 2f) - new Vector2(0, layer * Iso.BlockLayerH);

    /// <summary>Entoure ces blocs ; null pour ne plus rien montrer.</summary>
    public void Point(Simulation.Simulation sim, List<int>? zone)
    {
        _outline.Clear();
        if (zone != null)
        {
            var cells = zone.Select(b => ((int)sim.Blocks.BX[b], (int)sim.Blocks.BY[b])).ToHashSet();
            float z = sim.Blocks.Layer[zone[0]] + 1;
            foreach (var (x, y) in cells)
            {
                void Edge(int dx, int dy, float ax, float ay, float bx, float by) { if (!cells.Contains((x + dx, y + dy))) { _outline.Add(At(ax, ay, z)); _outline.Add(At(bx, by, z)); } }
                Edge(-1, 0, x, y, x, y + 1); Edge(1, 0, x + 1, y, x + 1, y + 1); Edge(0, -1, x, y, x + 1, y); Edge(0, 1, x, y + 1, x + 1, y + 1);
            }
        }
        QueueRedraw();
    }

    public void Refresh(Simulation.Simulation sim, bool outside)
    {
        Visible = outside;
        // Les fissures ne changent que si un défaut cède ou si une pierre vient les recouvrir.
        int now = HashCode.Combine(sim, sim.Register.Count(e => e.Kind == SiteEventKind.FlawOpened), sim.Blocks.PlacedCount);
        if (now == _drawnFor) return;
        _drawnFor = now;
        _cracks.Clear();
        for (int c = 0; c < sim.Plan.Courses.Count; c++)
            if (sim.FlawOf(c) == FlawState.Opened) foreach (int b in sim.FlawZone(c, FlawOrder.Rebuild)) Crack(sim, b);
        QueueRedraw();
    }

    /// <summary>Une fissure en zigzag par face visible, toujours la même pour un même bloc.</summary>
    private void Crack(Simulation.Simulation sim, int b)
    {
        var blocks = sim.Blocks;
        if (!blocks.Casing[b] || !blocks.IsInMonument(b)) return;
        int x = blocks.BX[b], y = blocks.BY[b], z = blocks.Layer[b];
        bool Free(int bx, int by) => sim.Plan.BlockIdAt(bx, by, z) is var o && (o < 0 || !blocks.IsInMonument(o));
        foreach (bool south in new[] { true, false })
        {
            if (!Free(south ? x : x + 1, south ? y + 1 : y)) continue;
            uint r = (uint)(b * 2 + (south ? 1 : 0)) * 2654435761u;
            float Next() => ((r = r * 1664525u + 1013904223u) >> 16) / 65536f;
            float at = 0.25f + 0.5f * Next();
            var line = new Vector2[6];
            for (int k = 0; k < line.Length; k++)
            {
                at = Math.Clamp(at + (Next() - 0.5f) * 0.4f, 0.05f, 0.95f);
                float h = z + 1 - k / (line.Length - 1f);
                line[k] = south ? At(x + at, y + 1, h) : At(x + 1, y + at, h);
            }
            _cracks.Add(line);
        }
    }

    public override void _Draw()
    {
        foreach (var line in _cracks) DrawPolyline(line, new Color("3a2413", 0.85f), 2f, true);
        if (_outline.Count == 0) return;
        DrawMultiline(_outline.ToArray(), new Color("3a1206", 0.7f), 8);
        DrawMultiline(_outline.ToArray(), new Color("ff8a4a"), 4);
    }
}
