using System.Text.Json;
using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// La falaise d'un temple rupestre, du premier coup de pic aux dernières couleurs, avec le Nil devant elle. Les images viennent d'un
/// modèle en volume (outils/abou_simbel) ; les ombreurs les assemblent d'après l'avancement de chaque colonne. Deux vues : dehors, et en coupe,
/// où la montagne est tranchée au ras du sol pour laisser voir les salles.
/// </summary>
public partial class FacadeView : Node2D
{
    private const string Dir = "res://assets/abou_simbel/";
    private const float SliceAt = 1.0f, Whole = 45f;
    private TombSimulation _sim = null!;
    private ShaderMaterial _near = null!, _front = null!, _far = null!, _land = null!;
    private Polygon2D _veil = null!;
    private ShaderMaterial[] Close => new[] { _near, _front };
    private Scaffolds _scaffolds = null!;
    private readonly Dictionary<int, Sprite2D> _chips = new();
    private float _slice, _time, _redraw, _flood;
    private static Dictionary<string, float[]>? _plan;

    /// <summary>Vue en coupe demandée.</summary>
    public bool Cut { get; set; }
    /// <summary>De 0 (dehors) à 1 (la coupe est faite).</summary>
    public float Slice => _slice;

    /// <summary>Place de chaque image, écrite par outils/abou_simbel/generer.py.</summary>
    public static float[] Place(string name) => (_plan ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(Dir + "plan.json"))!)[name];
    public static Texture2D Image(string name) => GD.Load<Texture2D>($"{Dir}{name}.webp");

    /// <summary>Un objet du temple, posé sur ce point du sol ; « lift » comme pour les personnages.</summary>
    public static void Show(Sprite2D s, string name, float lift = 0)
    {
        var p = Place(name);
        (s.Texture, s.RegionEnabled, s.RegionRect, s.Centered) = (Image("objets"), true, new Rect2(p[0], p[1], p[2], p[3]), false);
        s.Scale = Vector2.One * p[6];
        s.Offset = new Vector2(-p[4], -p[5] - lift / p[6]);
    }

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        Position = Iso.ToScreen(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        var rock = TombArt.Ground(3);
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 3, Seed = 7 } };
        _land = Shaded("rive");
        _land.SetShaderParameter("sable", TombArt.Ground(0));
        _land.SetShaderParameter("bruit", noise);
        _land.SetShaderParameter("pied", new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y));
        AddChild(new Polygon2D { Material = _land, ZIndex = -28, Position = -Position, Polygon = Corners(new Rect2(Position, Vector2.Zero).Grow(40000)) });

        _far = Shaded("falaise_loin");
        _near = Shaded("falaise");
        _front = Shaded("falaise"); // le premier plan, trié avec les hommes : seuls ceux de l'allée passent derrière
        foreach (var m in new[] { _far, _near, _front }) m.SetShaderParameter("roche", rock);
        _far.SetShaderParameter("brut", Image("loin"));
        foreach (string s in new[] { "brut", "degrossi", "sculpte", "peint", "sculpte_brise", "peint_brise" }) foreach (var m in Close) m.SetShaderParameter(s, Image(s));
        foreach (var m in Close) m.SetShaderParameter("colonnes", sim.Bands);
        _front.SetShaderParameter("devant", true);
        AddChild(new Polygon2D { Material = _far, ZIndex = -26, Polygon = Corners(Frame(_far, "cadre", "loin")) });
        AddChild(new Polygon2D { Material = _near, ZIndex = -25, Polygon = Corners(Frame(_near, "cadre", "brut")) });
        foreach (var m in Close) Frame(m, "cadre_brise", "sculpte_brise");
        Frame(_front, "cadre", "brut");
        var before = Iso.ToScreen(2.5f, 12f);
        var (low, high) = (Iso.ToScreen(20, 12.5f) - before, Iso.ToScreen(2.5f, 0) - before - new Vector2(0, 21 * TombRenderer.DepthPx));
        entities.AddChild(_veil = new Polygon2D { Material = _front, Position = Position + before, Polygon = Corners(new Rect2(-20, high.Y, low.X + 640, low.Y - high.Y)) });
        _front.SetShaderParameter("depart", before);
        AddChild(_scaffolds = new Scaffolds { Sim = sim, ZIndex = -12 });
        for (int b = 0; b < sim.Bands; b++)
        {
            int c = sim.ChipCell(b);
            var s = SpriteBank.NewSprite();
            s.Position = Iso.ToScreen(c % sim.Plan.Width + 0.5f, c / sim.Plan.Width + 0.35f);
            s.Visible = false;
            entities.AddChild(s);
            _chips[b] = s;
        }
        Lines();
    }

    private static ShaderMaterial Shaded(string shader) => new() { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
    private static Vector2[] Corners(Rect2 r) => new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };

    private static Rect2 Frame(ShaderMaterial m, string parameter, string image)
    {
        var p = Place(image);
        m.SetShaderParameter(parameter, new Vector4(p[0], p[1], p[2] * p[4], p[3] * p[4]));
        return new Rect2(p[0], p[1], p[2] * p[4], p[3] * p[4]);
    }

    /// <summary>Point de l'écran d'un endroit de la façade, en mètres depuis le pied du mur.</summary>
    public Vector2 At(float x, float y, float z) => Position + Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);

    private void Lines()
    {
        var lines = new Vector3[32];
        for (int b = 0; b < _sim.Bands; b++) lines[b] = new Vector3(_sim.LineAt(b, FaceWork.Cut), _sim.LineAt(b, FaceWork.Carve), _sim.LineAt(b, FaceWork.Paint));
        foreach (var m in Close) { m.SetShaderParameter("lignes", lines); m.SetShaderParameter("brise", _sim.ColossusBroken); }
        _veil.Visible = _sim.TempleOpen;
        foreach (var (b, s) in _chips)
        {
            int level = Math.Min(4, (_sim.ChipsAt(b) + 3) / 4);
            s.Visible = level > 0;
            if (level > 0) SpriteBank.Show(s, SpriteBank.Get($"stock_rubble_1x1_lvl{level}"));
        }
        _scaffolds.QueueRedraw();
    }

    public void Refresh(double delta)
    {
        _time += (float)delta;
        _land.SetShaderParameter("temps", _time);
        _flood = Mathf.MoveToward(_flood, _sim.Date is { Season: Simulation.Supply.Season.Akhet } ? 1 : 0, (float)delta * 0.25f);
        _land.SetShaderParameter("monte", _flood);
        if (_slice != (Cut ? 1 : 0))
        {
            _slice = Mathf.MoveToward(_slice, Cut ? 1 : 0, (float)delta / 1.1f);
            Slices();
        }
        if ((_redraw -= (float)delta) > 0 || !_sim.FacadeChanged) return;
        (_redraw, _sim.FacadeChanged) = (0.1f, false);
        Lines();
    }

    /// <summary>Passe d'une vue à l'autre sans attendre, à l'ouverture et pour les captures.</summary>
    public void Jump() { _slice = Cut ? 1 : 0; Slices(); }

    private void Slices()
    {
        float at = Mathf.Lerp(Whole, SliceAt, Mathf.SmoothStep(0, 1, _slice));
        foreach (var m in Close) m.SetShaderParameter("coupe", at);
        _far.SetShaderParameter("coupe", at);
        _scaffolds.Modulate = new Color(1, 1, 1, 1 - Mathf.Clamp(_slice * 3, 0, 1));
    }

    /// <summary>
    /// Échafaudages de bois au-dessus de la terrasse, là où l'on sculpte et où l'on peint, et l'échelle qui mène du sentier à la terrasse.
    /// Perches liées et planches : les scènes de sculpture des tombes thébaines en montrent (tombe de Rekhmirê).
    /// </summary>
    private partial class Scaffolds : Node2D
    {
        public TombSimulation Sim = null!;
        private static readonly Color Dark = new("3f2817"), Wood = new("8a5f38"), Light = new("bd9058"), Rope = new("d9c08a");

        private static Vector2 P(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);

        private void Pole(Vector2 a, Vector2 b, float w = 9)
        {
            DrawLine(a, b, Dark, w + 4);
            DrawLine(a, b, Wood, w);
            DrawLine(a - new Vector2(w * 0.25f, 0), b - new Vector2(w * 0.25f, 0), Light, w * 0.3f);
        }

        public override void _Draw()
        {
            int n = Sim.Bands;
            if (Sim.Front is not { } f || Sim.FacadeDone) return;
            for (int b = 0; b < n; b++)
            {
                float ground = Sim.LineAt(b, FaceWork.Cut), carve = Sim.LineAt(b, FaceWork.Carve), paint = Sim.LineAt(b, FaceWork.Paint), x = Sim.BandX(b);
                if (Sim.RowsDone(b, FaceWork.Cut) == 0) continue;
                float top = Sim.RowsDone(b, FaceWork.Carve) < f.Height ? carve : paint;
                if (Sim.RowsDone(b, FaceWork.Paint) > 0 && Sim.RowsDone(b, FaceWork.Paint) < f.Height) top = Math.Max(top, paint);
                if (Sim.RowsDone(b, FaceWork.Paint) >= f.Height) continue;
                top = Math.Min(top, f.Height) - 1.3f;
                if (top - ground < 0.8f) continue;
                // Le pied des perches passe devant ce qui dépasse le plus sous le plancher.
                float y = 0;
                for (float z = ground; z <= top + 0.1f; z += 1f) y = Math.Max(y, Sim.MassFront(x, z));
                y += 1.5f;
                float left = x - 1, right = x + 1;
                Pole(P(left, y, ground), P(left, y, top + 1.1f));
                if (b == n - 1 || Sim.RowsDone(b + 1, FaceWork.Paint) >= f.Height) Pole(P(right, y, ground), P(right, y, top + 1.1f));
                int decks = 0;
                for (float z = top; z > ground + 0.7f; z -= 2.6f, decks++)
                {
                    float back = Math.Max(Sim.MassFront(x, z), 0.5f) + 0.25f;
                    if (decks == 0 || z <= Math.Min(carve, paint) + 0.2f && z > Math.Min(carve, paint) - 2.7f)
                    {
                        var deck = new[] { P(left, back, z), P(right, back, z), P(right, y, z), P(left, y, z) };
                        DrawColoredPolygon(deck, new Color("a87a4a"));
                        for (float t = 0.2f; t < 1; t += 0.2f) DrawLine(P(left, Mathf.Lerp(back, y, t), z), P(right, Mathf.Lerp(back, y, t), z), new Color(Dark, 0.55f), 2);
                        DrawLine(deck[3], deck[2], Dark, 9);
                        DrawLine(deck[3], deck[2], Light, 5);
                    }
                    else Pole(P(left, y, z), P(right, y, z), 5);
                    DrawCircle(P(left, y, z), 7, Rope);
                }
                if ((b & 1) == 0 && top - ground > 3) Pole(P(left, y, ground), P(right, y, Math.Min(top, ground + 5.2f)), 4);
            }
            Ladder();
        }

        /// <summary>Du palier du sentier le plus proche jusqu'à la terrasse du nord.</summary>
        private void Ladder()
        {
            float z = Sim.LineAt(Sim.Bands - 1, FaceWork.Cut);
            if (Sim.RowsDone(Sim.Bands - 1, FaceWork.Cut) == 0) return;
            var ((ax, ay, az), (bx, by, bz)) = Sim.LadderFor(z);
            if (Mathf.Abs(bz - az) < 0.8f) return;
            Vector2 a = P(ax, ay, az), b = P(bx, by, bz), wide = new(17, 6);
            Pole(a - wide, b - wide, 6);
            Pole(a + wide, b + wide, 6);
            int steps = (int)(Mathf.Abs(bz - az) / 0.35f);
            for (int s = 1; s < steps; s++) { var m = a.Lerp(b, s / (float)steps); DrawLine(m - wide, m + wide, Light, 5); }
        }
    }
}
