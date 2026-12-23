using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.Monuments;

namespace Imhotep.Game;

/// <summary>
/// Le granit de Mykérinos : jusqu'où le monter, puis, des années plus tard, faut-il le polir ? Chaque réponse montre la pyramide qu'elle
/// donnerait, le nombre de pierres et le temps des maçons. Le travail continue pendant que le joueur réfléchit.
/// </summary>
public partial class GraniteScreen : CanvasLayer
{
    private const int Wide = 520;
    private Main _main = null!;
    private Simulation.Simulation? _sim;
    private PanelContainer _panel = null!;
    private VBoxContainer _box = null!;
    private Button _reminder = null!;
    private Label? _delay;
    private readonly List<Action> _live = new();
    private GraniteGhost _ghost = null!;
    /// <summary>Question déjà posée à l'écran, et question affichée : 1 la hauteur, 2 le poli.</summary>
    private int _asked, _built;
    private double _refresh;

    public void Init(Main main) => (_main, _sim) = (main, main.Sim);

    public bool Shown => _panel.Visible;

    private int Question => _main.Sim.GraniteHeightAwaitsOrders ? 1 : _main.Sim.GraniteFaceAwaitsOrders ? 2 : 0;

    public override void _Ready()
    {
        Layer = 11;
        _ghost = new GraniteGhost { Name = "Hauteurs du granit", ZIndex = 90, Visible = false };
        _main.AddChild(_ghost);
        var frame = HudFrame.On(this);
        _panel = new PanelContainer
        {
            Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin,
            OffsetLeft = -TombUi.Edge, OffsetRight = -TombUi.Edge, OffsetTop = TopBar.Height + 14, Visible = false,
        };
        _panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        frame.AddChild(Tutorial.Mark(_panel, "granit"));
        _box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        _box.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(_box);
        _reminder = WoodStyle.Carve(new Button
        {
            Text = "Le granit attend ton ordre (M)", Theme = WoodStyle.Theme, FocusMode = Control.FocusModeEnum.None, Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, GrowHorizontal = Control.GrowDirection.Both, OffsetTop = TopBar.Height + 24,
        }, true);
        _reminder.Pressed += Open;
        frame.AddChild(_reminder);
    }

    private static Label Text(Control parent, string text, int size, Color color, int width = Wide)
    {
        var l = TombUi.Label(parent, size, text, true, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>Durée du travail des maçons, arrondie comme un chef de chantier la dirait.</summary>
    private static string Time(double days) => days switch
    {
        < 45 => "un mois",
        < 330 => $"{Math.Round(days / 30):0} mois",
        _ => Math.Round(days / 182.5) is var halves && halves % 2 == 0 ? $"{halves / 2:0} an{(halves > 2 ? "s" : "")}" : $"{(int)(halves / 2)} an{(halves > 3 ? "s" : "")} et demi",
    };

    private void Choice(string name, string tip, int courses, GraniteFace face, Func<bool> order, Func<string> price)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _box.AddChild(row);
        row.AddChild(new GraniteDrawing { Courses = courses, Layers = _main.Sim.Plan.Layers, Face = face, CustomMinimumSize = new Vector2(132, 92) });
        var side = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        side.AddThemeConstantOverride("separation", 3);
        row.AddChild(side);
        TombUi.Button(side, name, () => { if (order()) Close(); });
        Text(side, tip, 16, TombUi.Ink, Wide - 146);
        var l = Text(side, "", 15, TombUi.Soft, Wide - 146);
        _live.Add(() => l.Text = price());
    }

    private void Fill(int question)
    {
        _built = question;
        _live.Clear();
        foreach (var c in _box.GetChildren()) { _box.RemoveChild(c); c.QueueFree(); }
        var sim = _main.Sim;
        var (m, g) = (sim.Config.Monument, sim.Config.Monument.Granite!);
        double Meters(int courses) => SlopeScreen.Meters(m, courses);
        string advice;
        if (question == 1)
        {
            WoodStyle.Caption(_box, "Jusqu'où monter le granit ?", 24);
            Text(_box, $"Les deux premières assises suffisent à poser le pied, {Meters(g.Check):0} m de haut. Le roi rêve d'une pyramide de granit. Tant que tu n'as rien dit, rien de plus ne quitte Assouan.", 17, TombUi.Soft);
            _box.AddChild(new HSeparator());
            foreach (int h in g.Heights)
            {
                int courses = h;
                string name = courses == g.Heights[0] ? $"Le quart de la pyramide, {Meters(courses):0} m" : courses == g.Check ? $"S'en tenir au pied, {Meters(courses):0} m" : $"À mi-chemin, {Meters(courses):0} m";
                string tip = courses == g.Heights[0] ? "Aucun roi n'en a porté autant." : courses == g.Check ? "Au-dessus, du calcaire blanc, comme les deux géantes." : "On le verra de loin, sans y passer tout le règne.";
                Choice(name, tip, courses, GraniteFace.None, () => sim.OrderGraniteHeight(courses), () =>
                {
                    var (stones, tons) = sim.GraniteLoad(courses);
                    return $"{stones} blocs, {$"{tons:0.#}".Replace('.', ',')} t en moyenne. Tout polir prendrait environ {Time(sim.GraniteDays(GraniteFace.Polished, courses))} aux maçons, à la fin.";
                });
            }
            advice = "Une pierre de granit, c'est trois fois plus de cordes. Et là-haut, il faudra un jour la tailler, quand nous serons tous plus vieux.";
        }
        else
        {
            WoodStyle.Caption(_box, "Faut-il polir le granit ?", 24);
            Text(_box, $"Les maçons redescendent : au-dessus, tout est blanc et lisse. Voici le granit, {Meters(sim.GraniteCourses):0} m de pierre encore couverte de bosses. Le cuivre n'y peut rien ; il faut la boule de dolérite et le sable.", 17, TombUi.Soft);
            _box.AddChild(new HSeparator());
            void Face(string name, string tip, GraniteFace face) => Choice(name, tip, sim.GraniteCourses, face, () => sim.OrderGraniteFace(face), () => $"{(sim.GraniteToPolish(face) is > 0 and var n ? $"{n} blocs à polir" : "Les joints seulement")}, environ {Time(sim.GraniteDays(face))} de travail pour les maçons.");
            Face("Tout polir", "Un pied de granit lisse sur les quatre faces.", GraniteFace.Polished);
            Face("Polir l'entrée et le temple", "Lisse au milieu des faces nord et est, brut ailleurs.", GraniteFace.Zones);
            Face("Le laisser brut", "Les blocs gardent leurs bosses.", GraniteFace.Rough);
            advice = $"Nous sommes en l'an {sim.Supply?.Date.Year}, et le roi attend pour l'an {m.Reign?.Judgement?.Expected}. La pierre, elle, peut attendre plus longtemps que lui.";
        }
        _box.AddChild(new HSeparator());
        var said = new HBoxContainer();
        said.AddThemeConstantOverride("separation", 12);
        _box.AddChild(said);
        TombUi.Face(said, Simulation.Agents.Role.Mason, 60, 48);
        Text(said, "« " + advice + " »", 17, TombUi.Ink, Wide - 80);
        _box.AddChild(new HSeparator());
        foreach (var k in question == 1 ? g.Known : g.KnownFace) Text(_box, $"{KnowledgeTheme.CertaintyLabel(k.Certainty)} : {k.Text}", 14, TombUi.Soft);
        var row = new HBoxContainer();
        _box.AddChild(row);
        _delay = TombUi.Label(row, 15, "", true, TombUi.Soft);
        _delay.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        TombUi.Button(row, "Regarder le chantier", Close);
    }

    public void Open()
    {
        int question = Question;
        if (question == 0) return;
        Fill(question);
        Update();
        _panel.Visible = true;
        _ghost.Visible = question == 1;
        MiniMap.Of(_main).Visible = false;
        var sim = _main.Sim;
        _ghost.Show(sim);
        // Le monument, dans ce que le panneau laisse libre.
        var window = GetViewport().GetVisibleRect().Size;
        float k = HudFrame.Factor(window);
        var free = HudFrame.Free(window);
        free.Size = new Vector2(window.X - free.Position.X - (Wide + 60) * k, free.Size.Y);
        var area = _ghost.Area.Grow(120);
        float zoom = _main.Camera.TargetZoom = Math.Clamp(Math.Min(free.Size.X / area.Size.X, free.Size.Y / area.Size.Y), _main.Camera.Farthest, 1f);
        _main.Look(area.GetCenter() - (free.GetCenter() - window / 2f) / zoom);
    }

    public void Close()
    {
        if (!Shown) return;
        _panel.Visible = _ghost.Visible = false;
        MiniMap.Of(_main).Visible = true;
    }

    private void Update()
    {
        foreach (var l in _live) l();
        double minutes = _main.Sim.GraniteForemanDecidesIn / 60;
        if (_delay != null) _delay.Text = $"Sans ordre d'ici {(minutes >= 90 ? $"{minutes / 60:0} h" : $"{Math.Ceiling(minutes):0} min")}, le contremaître {(_built == 1 ? "montera le granit au quart" : "fera polir l'entrée et le temple")}.";
    }

    public override void _Process(double delta)
    {
        var sim = _main.Sim;
        if (_sim != sim) { _sim = sim; _asked = 0; Close(); }
        int question = sim.PlayerDecides ? Question : 0;
        if (question > 0 && _asked != question)
        {
            if (sim.Speed > 1) sim.Speed = 1;
            if (!_main.Occupied && _main.HudShown) { _asked = question; Sounds.Announce("decision"); Open(); }
        }
        if (Shown && question != _built) Close();
        _reminder.Visible = question > 0 && !Shown && _main.HudShown && !_main.Occupied && sim.FlawedCourse < 0 && sim.PendingDemand < 0;
        _refresh -= delta;
        if (_refresh > 0 || !Shown) return;
        _refresh = 0.5;
        Update();
    }
}

/// <summary>La pyramide vue de l'est : le granit au pied, lisse, à bosses, ou lisse derrière le temple seulement.</summary>
public partial class GraniteDrawing : Control
{
    public int Courses { get; set; }
    public int Layers { get; set; } = 21;
    /// <summary>None : la question du poli ne se pose pas encore, le granit est dessiné d'une seule teinte.</summary>
    public GraniteFace Face { get; set; }

    public override void _Draw()
    {
        Color ink = new("5a3417"), white = new("fbf3df"), pink = new("d79a88"), shade = new("a9705f"), shine = new("f1c4b4");
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("f1e4c3"));
        float half = Size.X / 2 - 8, high = half * 1.245f, ground = Size.Y - 8;
        if (high > Size.Y - 16) (half, high) = (half * (Size.Y - 16) / high, Size.Y - 16);
        float cx = Size.X / 2, band = high * Courses / Layers;
        Vector2 At(float u, float up) => new(cx + u * half * (1 - up / high), ground - up);
        DrawColoredPolygon(new[] { At(-1, 0), At(1, 0), At(0, high) }, white);
        DrawColoredPolygon(new[] { At(-1, 0), At(1, 0), At(1, band), At(-1, band) }, pink);
        int rows = Math.Max(1, (int)(band / 5));
        for (int r = 0; r < rows && Face is GraniteFace.Zones or GraniteFace.Rough; r++)
        {
            float y0 = band * r / rows, y1 = band * (r + 1) / rows, wide = half * (1 - y0 / high);
            int n = (int)(wide * 2 / 7);
            for (int k = 0; k < n; k++)
            {
                float x = cx - wide + (k + 0.5f + (r % 2) * 0.4f) * wide * 2 / (n + 0.4f);
                if (Face == GraniteFace.Zones && Math.Abs(x - cx) < half * 0.26f) continue;
                DrawArc(new Vector2(x, ground - y0 - 1), (y1 - y0) * 0.55f, Mathf.Pi, Mathf.Tau, 6, shade, 1.2f, true);
            }
        }
        if (Face == GraniteFace.Zones) DrawColoredPolygon(new[] { new Vector2(cx - half * 0.26f, ground), new Vector2(cx + half * 0.26f, ground), new Vector2(cx + half * 0.26f, ground - band), new Vector2(cx - half * 0.26f, ground - band) }, shine);
        if (Face == GraniteFace.Polished) DrawColoredPolygon(new[] { At(-0.98f, 1), At(0.98f, 1), At(0.98f, band - 1), At(-0.98f, band - 1) }, shine);
        DrawLine(At(-1, band), At(1, band), new Color(ink, 0.6f), 1, true);
        DrawPolyline(new[] { At(-1, 0), At(1, 0), At(0, high), At(-1, 0) }, ink, 1.6f, true);
    }
}

/// <summary>Sur le chantier : le contour de la pyramide, et une ligne à chaque hauteur proposée.</summary>
public partial class GraniteGhost : Node2D
{
    private readonly List<(Vector2[] Line, string Label)> _levels = new();
    private Vector2[] _outline = Array.Empty<Vector2>();
    public Rect2 Area { get; private set; }

    public void Show(Simulation.Simulation sim)
    {
        var (plan, def, f) = (sim.Plan, sim.Config.Monument, sim.Config.Monument.Faces!);
        float half = def.Base.Width / 2f, cx = plan.OriginBX + half, cy = plan.OriginBY + half, start = f.Start / (float)f.Grain, step = f.Steep / (float)f.Grain;
        Vector2 At(int dx, int dy, float layer) { float w = half - start - step * layer; return FlawMarks.At(cx + dx * w, cy + dy * w, layer); }
        float top = f.HeightFor(def.Base.Width, 0);
        _outline = new[] { At(-1, 1, 0), At(0, 0, top), At(1, -1, 0), At(1, 1, 0), At(-1, 1, 0) };
        _levels.Clear();
        foreach (int h in def.Granite!.Heights) _levels.Add((new[] { At(-1, 1, h), At(1, 1, h), At(1, -1, h) }, $"{SlopeScreen.Meters(def, h):0} m"));
        Area = new Rect2(_outline[0], Vector2.Zero).Expand(_outline[1]).Expand(_outline[2]).Expand(_outline[3]);
        QueueRedraw();
    }

    public override void _Process(double delta) { if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        if (_outline.Length == 0) return;
        float px = 1 / GetViewport().GetCamera2D().Zoom.X; // les traits gardent leur taille à l'écran
        DrawPolyline(_outline, new Color("9fe0ff", 0.55f), 1.6f * px, true);
        DrawLine(_outline[3], _outline[1], new Color("9fe0ff", 0.55f), 1.6f * px, true);
        foreach (var (line, label) in _levels)
        {
            DrawPolyline(line, new Color("2a1408", 0.45f), 5 * px, true);
            DrawPolyline(line, new Color("ffb7a0"), 2.4f * px, true);
            DrawSetTransform(line[0] + new Vector2(-8, 5) * px, 0, Vector2.One * px);
            DrawStringOutline(WoodStyle.Theme.DefaultFont, new Vector2(-70, 0), label, HorizontalAlignment.Right, 70, 18, 6, new Color("2a1408", 0.8f));
            DrawString(WoodStyle.Theme.DefaultFont, new Vector2(-70, 0), label, HorizontalAlignment.Right, 70, 18, new Color("ffe2d6"));
            DrawSetTransform(Vector2.Zero);
        }
    }
}
