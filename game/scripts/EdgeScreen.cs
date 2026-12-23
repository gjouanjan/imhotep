using Godot;
using Imhotep.Simulation;

namespace Imhotep.Game;

/// <summary>
/// La visée des arêtes : à certaines hauteurs, le scribe regarde si les quatre angles visent encore la même pointe. Le panneau montre
/// l'écart, grossi, et le prix de chaque ordre ; les arêtes se prolongent sur le chantier jusqu'à l'endroit où elles se manquent.
/// </summary>
public partial class EdgeScreen : CanvasLayer
{
    private const int Wide = 490;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private Label _intro = null!, _miss = null!, _left = null!, _advice = null!, _delay = null!;
    private readonly Label[] _prices = new Label[3];
    private readonly Button[] _orders = new Button[3];
    private Button _reminder = null!;
    private EdgeDrawing _drawing = null!;
    private EdgeGhost _ghost = null!;
    private int _asked;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    public override void _Ready()
    {
        Layer = 11;
        _ghost = new EdgeGhost { Name = "Arêtes prolongées", ZIndex = 90, Visible = false };
        _main.AddChild(_ghost);
        var frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        frame.AddChild(Tutorial.Mark(_panel, "aretes"));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(box);
        WoodStyle.Caption(box, "Les arêtes se manquent", 24);
        _intro = Text(box, 17, TombUi.Soft);

        var sight = new HBoxContainer();
        sight.AddThemeConstantOverride("separation", 14);
        box.AddChild(sight);
        _drawing = new EdgeDrawing { CustomMinimumSize = new Vector2(196, 196) };
        sight.AddChild(_drawing);
        var facts = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        sight.AddChild(facts);
        TombUi.Label(facts, 16, "Écart au bout des faces", color: TombUi.Soft);
        _miss = TombUi.Label(facts, 26);
        _left = Text(facts, 16, TombUi.Soft, Wide - 212);

        box.AddChild(new HSeparator());
        Choice(box, EdgeOrder.Redo, "Reprendre l'assise", "On dépose les pierres des quatre angles et on les repose au cordeau. Une seule assise ne rattrape que quelques centimètres : au-delà, la marche se verrait.");
        Choice(box, EdgeOrder.Turn, "Tourner en montant", "Chaque assise tourne d'un rien, dans l'autre sens. Il faut des assises devant soi, et chaque pierre du bord demande plus de soin.");
        Choice(box, EdgeOrder.Leave, "Laisser faire", "Personne ne s'arrête. L'écart continue de grandir jusqu'à la prochaine visée.");
        box.AddChild(new HSeparator());

        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        _advice = Text(said, 17, TombUi.Ink, Wide - 80);
        box.AddChild(new HSeparator());
        foreach (var k in _main.Sim.Config.Monument.Edges!.Known)
            Text(box, 15, TombUi.Soft).Text = $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {k.Text}";
        var row = new HBoxContainer();
        box.AddChild(row);
        _delay = TombUi.Label(row, 16, "", true, TombUi.Soft);
        _delay.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        TombUi.Button(row, "Regarder le chantier", Close);

        _reminder = WoodStyle.Carve(new Button
        {
            Text = "Les arêtes attendent ton ordre (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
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

    private void Choice(Control parent, EdgeOrder order, string name, string tip)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);
        var b = _orders[(int)order] = TombUi.Button(row, name, () => { if (_main.Sim.OrderEdges(order)) Close(); });
        (b.CustomMinimumSize, b.TooltipText) = (new Vector2(196, 0), tip);
        _prices[(int)order] = Text(row, 16, TombUi.Soft, 0);
        _prices[(int)order].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _prices[(int)order].HorizontalAlignment = HorizontalAlignment.Right;
    }

    public void Toggle() { if (Shown) Close(); else Open(); }

    public void Open()
    {
        var sim = _main.Sim;
        if (!sim.EdgesAwaitOrders) return;
        _panel.Visible = _ghost.Visible = true;
        MiniMap.Of(_main).Visible = false;
        _ghost.Show(sim);
        // Le monument et la pointe visée, dans ce que le panneau laisse libre.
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

    private static string Span(double minutes) => minutes >= 90 ? Comma($"{minutes / 60:0.#} h") : $"{Math.Ceiling(minutes):0} min";

    /// <summary>Un demi-centimètre près : le cordeau ne donne pas mieux.</summary>
    private static string Centimetres(float cm) => cm < 0.25f ? "plus rien" : Comma($"{Math.Round(cm * 2) / 2:0.#} cm");

    private static string Comma(string number) => number.Replace('.', ',');

    private void Update()
    {
        var sim = _main.Sim;
        if (!sim.EdgesAwaitOrders) return;
        var (def, layer) = (sim.Config.Monument.Edges!, sim.EdgeCheck);
        int left = sim.Plan.Layers - layer, next = sim.CoursesToNextSight;
        bool last = next == left;
        _intro.Text = $"À {SlopeScreen.Meters(sim.Config.Monument, layer):0} m, le scribe a visé les quatre angles. Ils ne regardent plus la même pointe. Aucune pierre ne monte avant ton ordre.";
        _miss.Text = Centimetres(sim.EdgeMiss);
        _left.Text = $"{left} assises jusqu'à la pointe. " + (last ? "C'est la dernière visée." : $"Prochaine visée dans {next} assises.");
        _drawing.Miss = sim.EdgeMiss * sim.EdgeSide;
        _drawing.Reach = layer / (float)sim.Plan.Layers;
        _drawing.QueueRedraw();
        _prices[0].Text = $"reste {Centimetres(sim.EdgeMissAfter(EdgeOrder.Redo))}\n{sim.EdgeBlocks} blocs à reposer, environ {Span(sim.EdgeMinutes)}";
        _prices[1].Text = Comma($"rattrape {def.TurnPerCourse:0.#} cm par assise, sur {Math.Min(def.TurnCourses, left)}\nbord posé {def.TurnSlowness:0.#} fois plus lentement");
        _prices[2].Text = "aucun retard\nl'écart grandira encore";
        _advice.Text = "« " + (sim.EdgeMiss switch
        {
            < 3 => "Presque rien. Mais chaque assise y ajoute un peu, et toujours du même côté.",
            < 7 => "Une largeur de main. D'en bas, personne ne le voit. À la pointe, il ne reste qu'une pierre pour le cacher.",
            _ => "Deux arêtes regardent à côté. Plus on monte, moins il reste de place pour les ramener.",
        }) + " »";
        _delay.Text = $"Sans ordre d'ici {Span(sim.EdgeForemanDecidesIn / 60)}, le contremaître fera tourner les faces.";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = 0; Close(); }
        bool waits = sim.EdgesAwaitOrders && sim.PlayerDecides;
        if (waits && _asked != sim.EdgeCheck)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = sim.EdgeCheck; Sounds.Announce("decision"); Open(); }
        }
        if (!waits) Close();
        _reminder.Visible = waits && !Shown && _main.HudShown && !_main.Occupied && sim.FlawedCourse < 0;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.25;
        Update();
    }
}

/// <summary>La pyramide vue du ciel : la base, l'assise du sommet qui a tourné, et les arêtes qui passent à côté du centre.</summary>
public partial class EdgeDrawing : Control
{
    /// <summary>Degrés dessinés pour un centimètre d'écart.</summary>
    internal const float DegreesPerCm = 2.2f, Most = 32f;
    /// <summary>Écart en centimètres, positif dans le sens du soleil, et hauteur atteinte, de 0 à 1.</summary>
    public float Miss { get; set; }
    public float Reach { get; set; }

    /// <summary>Combien de fois le dessin grossit l'écart, arrondi : l'angle réel vaut cet écart sur la moitié d'une face, 107 m.</summary>
    private static int Magnified(float cm, float degrees) => cm < 0.1f ? 0 : (int)Math.Round(Mathf.DegToRad(degrees) / (cm / 10700f) / 100) * 100;

    public override void _Draw()
    {
        var c = new Vector2(Size.X / 2, Size.Y / 2 - 10);
        float half = Math.Min(Size.X, Size.Y) / 2 - 24, turn = Math.Clamp(Math.Abs(Miss) * DegreesPerCm, 0, Most);
        Color line = new("5a3417"), good = new("1f7f9c"), bad = new("cf4f12");
        Vector2 Corner(int k, float r, float degrees) => c + new Vector2(r * Mathf.Sqrt2, 0).Rotated(Mathf.DegToRad(45 + 90 * k + degrees));
        Vector2[] Square(float r, float degrees) => Enumerable.Range(0, 5).Select(k => Corner(k % 4, r, degrees)).ToArray();
        DrawRect(new Rect2(c - Vector2.One * (half + 10), Vector2.One * (half + 10) * 2), new Color("f1e4c3"));
        var ground = Square(half, 0);
        DrawColoredPolygon(ground[..4], new Color("d9bd88"));
        DrawPolyline(ground, line, 2, true);
        float inner = half * (1 - Reach), at = turn * Math.Sign(Miss);
        var top = Square(inner, at);
        DrawColoredPolygon(top[..4], new Color("fbf5e6"));
        DrawPolyline(top, line, 1.6f, true);
        for (int k = 0; k < 4; k++)
        {
            DrawDashedLine(Corner(k, half, 0), c, good, 1.6f, 5, true, true);
            // Prolongée, l'arête passe à côté de la pointe.
            Vector2 from = Corner(k, half, 0), to = Corner(k, inner, at), way = (to - from).Normalized();
            DrawLine(from, from + way * (c - from).Dot(way), bad, 2.4f, true);
        }
        DrawCircle(c, 4, good, true, -1, true);
        DrawString(WoodStyle.Theme.DefaultFont, new Vector2(0, Size.Y - 2), $"vu du ciel, écart grossi {Magnified(Math.Abs(Miss), turn)} fois", HorizontalAlignment.Center, Size.X, 13, TombUi.Soft);
    }
}

/// <summary>Sur le chantier, les arêtes prolongées : vers la pointe prévue, et vers l'endroit où elles vont vraiment (écart grossi).</summary>
public partial class EdgeGhost : Node2D
{
    private static readonly Color Good = new("9fe0ff"), Bad = new("ffb45a");
    private readonly List<(Vector2 From, Vector2 To, bool Aimed)> _lines = new();
    private Vector2 _peak;
    /// <summary>Partie du monde occupée par le monument et sa pointe.</summary>
    public Rect2 Area { get; private set; }

    public void Show(Simulation.Simulation sim)
    {
        var (plan, def, f) = (sim.Plan, sim.Plan.Definition, sim.Plan.Definition.Faces!);
        float half = def.Base.Width / 2f, cx = plan.OriginBX + half, cy = plan.OriginBY + half, top = f.HeightFor(def.Base.Width, 0);
        Vector2 At(float dx, float dy, float layer) => FlawMarks.At(cx + dx, cy + dy, layer);
        int layer = sim.EdgeCheck;
        float w = half - f.Recess(layer) / (float)f.Grain, away = Math.Clamp(sim.EdgeMiss * 0.35f, 0.8f, 5f) * sim.EdgeSide;
        _peak = At(0, 0, top);
        _lines.Clear();
        Area = new Rect2(At(-half, -half, 0), Vector2.Zero).Expand(At(half, -half, 0)).Expand(At(half, half, 0)).Expand(At(-half, half, 0)).Expand(_peak - new Vector2(0, 60));
        foreach (var (x, y) in new[] { (-1, 1), (1, 1), (1, -1) })
        {
            var from = At(x * w, y * w, layer);
            _lines.Add((from, _peak, true));
            _lines.Add((from, At(-y * away, x * away, top), false));
        }
        QueueRedraw();
    }

    public override void _Process(double delta) { if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        float px = 1 / GetViewport().GetCamera2D().Zoom.X; // les traits gardent leur taille à l'écran
        foreach (var (from, to, aimed) in _lines)
        {
            DrawLine(from, to, new Color("2a1408", 0.5f), (aimed ? 4 : 6) * px, true);
            if (aimed) DrawDashedLine(from, to, Good, 1.8f * px, 9 * px, true, true);
            else DrawLine(from, to, Bad, 2.6f * px, true);
        }
        DrawCircle(_peak, 5 * px, Good, true, -1, true);
    }
}
