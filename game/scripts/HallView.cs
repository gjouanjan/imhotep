using System.Text.Json;
using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Comment on regarde la salle : ouverte par le toit, ouverte jusqu'à la nef, ou du dehors, entière.</summary>
public enum HallLook { Open, Nave, Outside }

/// <summary>
/// La grande salle hypostyle de Karnak : les colonnes qui montent avec la terre, la rampe, puis la terre qui redescend et les couleurs qui
/// viennent. Les colonnes et les pylônes sont des images calculées (outils/karnak) ; terre, murs, architraves et rampe sont dessinés ici
/// d'après l'avancement. Mesures en mètres depuis le milieu de la porte ouest, comme dans HallShape.
/// </summary>
public partial class HallView : Node2D
{
    private const string Dir = "res://assets/karnak/";
    /// <summary>Hauteur à laquelle la vue ouverte coupe les murs du côté du spectateur, une fois la salle vide.</summary>
    private const float CutAt = 1.1f;
    private const float PylonDeep = 14;

    private TombSimulation _sim = null!;
    private Vector2 _foot;
    private Backdrop _back = null!;
    private Mass _mass = null!;
    private KarnakDecor _around = null!;
    private readonly ShaderMaterial[] _rows = new ShaderMaterial[HallShape.Rows];
    private readonly List<Column> _columns = new();
    private readonly List<Beam> _beams = new();
    private readonly List<Scaffold> _scaffolds = new();
    private readonly List<Sledge> _sledges = new();
    private readonly List<Block> _blocks = new();
    private readonly float[] _fill = new float[HallShape.Rows], _shownFill = new float[HallShape.Rows];
    private float _redraw;
    private static Dictionary<string, float[]>? _plan;

    /// <summary>Épaule d'un haleur, à l'écran : là où passe la corde.</summary>
    public Func<int, Vector2>? Shoulder;
    private HallLook _look;
    public HallLook Look { get => _look; set { if (_look == value) return; _look = value; Show(); } }

    internal static float[] Place(string name) => (_plan ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(Dir + "plan.json"))!)[name];
    private static readonly Dictionary<string, Texture2D> _images = new();
    /// <summary>Les images restent en mémoire : un dessin ne retient pas la sienne, et elle deviendrait blanche une fois libérée.</summary>
    /// <summary>Rend les images de Karnak quand on quitte le chantier.</summary>
    internal static void Release() { _images.Clear(); Beam.Release(); }
    internal static Texture2D Image(string name) => _images.TryGetValue(name, out var t) && IsInstanceValid(t) ? t : _images[name] = GD.Load<Texture2D>($"{Dir}{name}.webp");
    /// <summary>Le rectangle d'une image autour de son pied, en pixels du monde.</summary>
    internal static Rect2 Frame(string name) { var p = Place(name); return new Rect2(p[0], p[1], p[2] * p[4], p[3] * p[4]); }

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        Position = Iso.ToScreen(_foot.X, _foot.Y);
        AddChild(_around = new KarnakDecor { Name = "Abords" });
        _around.Init(sim, entities, Position);
        AddChild(_back = new Backdrop { View = this, ZIndex = -20, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        AddChild(_mass = new Mass { View = this, ZIndex = -18, TextureFilter = TextureFilterEnum.LinearWithMipmaps });

        for (int b = 0; b < HallShape.Rows; b++)
        {
            bool great = HallShape.Nave(b);
            var m = _rows[b] = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/karnak.gdshader") };
            m.SetShaderParameter("brut", Image(great ? "grande_brute" : "petite_brute"));
            m.SetShaderParameter("cadre_brut", Vector(Frame(great ? "grande_brute" : "petite_brute")));
            m.SetShaderParameter("cadre", Vector(Frame(great ? "grande_peinte_leve" : "petite_peinte_leve")));
            int k = 0;
            var spots = HallShape.ColumnsY(b).ToArray();
            foreach (float y in spots)
            {
                var c = new Column { View = this, Row = b, Rank = k, At = new Vector2(HallShape.RowX[b], y), Name = $"Colonne{b}_{k}" };
                entities.AddChild(c);
                _columns.Add(c);
                var s = new Scaffold { View = this, Row = b, At = c.At, Visible = false };
                entities.AddChild(s);
                _scaffolds.Add(s);
                // La poutre va d'un axe à l'autre ; la dernière rejoint le mur ou le porche.
                float to = k + 1 < spots.Length ? spots[k + 1] : b is >= 6 and <= 9 ? HallShape.PorchFrom : -HallShape.Deep;
                AddBeam(entities, new Beam { View = this, Row = b, From = k == 0 ? -0.05f : y, To = to });
                k++;
            }
        }
        // Les fenêtres hautes, sur les deux rangées qui bordent la nef.
        foreach (int b in new[] { 6, 9 })
            for (int k = 0; k < 8; k++) AddBeam(entities, new Beam { View = this, Row = b, From = -5.6f * k, To = -5.6f * (k + 1), Window = true });
        for (int k = 0; k < sim.BlockCount; k++)
        {
            var (x, y) = sim.BlockAt(k);
            var block = new Block { View = this, Spot = k, Position = Iso.ToScreen(_foot.X + x, _foot.Y + y) };
            entities.AddChild(block);
            _blocks.Add(block);
        }
        for (int k = 0; k < sim.SledgeCount; k++)
        {
            var s = new Sledge { View = this, Team = k };
            entities.AddChild(s);
            _sledges.Add(s);
        }
        Choices();
        Show();
    }

    private void AddBeam(Node2D entities, Beam b)
    {
        b.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        b.TextureRepeat = TextureRepeatEnum.Enabled;
        entities.AddChild(b);
        _beams.Add(b);
    }

    private static Vector4 Vector(Rect2 r) => new(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y);

    /// <summary>Point de l'écran d'un endroit du chantier, en mètres depuis la porte ouest.</summary>
    public Vector2 At(float x, float y, float z) => Position + P(x, y, z);
    internal static Vector2 P(float x, float y, float z) => Iso.ToScreen(x, y) - new Vector2(0, z * TombRenderer.DepthPx);

    /// <summary>La salle et sa rampe.</summary>
    public Rect2 Site() => Around((-54, 14, 0), (-54, -52, 17), (-27, -60, 28), (27, -60, 30), (118, -14, 0), (54, 30, 0), (40, 46, 0), (0, -52, 26));
    /// <summary>La salle seule.</summary>
    public Rect2 Hall() => Around((-27, -60, 28), (27, -60, 30), (-54, 14, 0), (-54, -52, 17), (55, -52, 8), (55, 14, 0), (0, -52, 26));
    /// <summary>La nef, vue de près.</summary>
    public Rect2 Nave() => Around((-14, 4, 0), (-8, -48, 24), (22, 2, 0), (22, -46, 0));
    private Rect2 Around(params (float X, float Y, float Z)[] points)
    {
        var r = new Rect2(At(points[0].X, points[0].Y, points[0].Z), Vector2.Zero);
        foreach (var (x, y, z) in points) r = r.Expand(At(x, y, z));
        return r;
    }

    /// <summary>Quelqu'un dedans, ou derrière la rampe, que l'on ne peut pas voir de ce côté.</summary>
    public bool Hides(float x, float y, float z)
    {
        (x, y) = (x - _foot.X, y - _foot.Y);
        if (Look == HallLook.Outside)
        {
            if (x is > -HallShape.WallOut and < HallShape.HalfWidth && y is > -HallShape.Deep and < PylonDeep - 0.3f) return true;
        }
        if (y > HallShape.RampFar || x > HallShape.RampFoot) return false;
        // Derrière la rampe : le regard qui descend vers l'homme monte de 0,82 m par mètre de recul ; rencontre-t-il la terre ?
        foreach (float strip in new[] { HallShape.RampFar, HallShape.RampNear })
        {
            float d = strip - y;
            if (x + d > HallShape.WallOut && _sim.HallGround(Math.Min(x + d, HallShape.RampFoot), HallShape.CrossLane) > z + 0.8f + 0.816f * d) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ mise à jour

    /// <summary>Ce que les réponses du joueur changent à l'image.</summary>
    private void Choices()
    {
        string south = _sim.Looks("cartouches") ? "cartouches" : _sim.Looks("leve") ? "leve" : "creux";
        for (int b = 0; b < HallShape.Rows; b++)
        {
            string kind = HallShape.Nave(b) ? "grande" : "petite", relief = b > 8 ? south : "leve";
            _rows[b].SetShaderParameter("taille", Image($"{kind}_taillee_{relief}"));
            _rows[b].SetShaderParameter("peint", Image($"{kind}_peinte_{relief}"));
            _rows[b].SetShaderParameter("ternie", _sim.Looks("ensemble") ? 1f : 0f);
        }
    }

    /// <summary>Hauteur où la vue s'arrête pour une rangée : tout, une souche, ou rien quand on regarde du dehors.</summary>
    internal float SeenTop(int row) => Look == HallLook.Outside ? 0 : Look == HallLook.Nave && row >= 8 ? Math.Max(CutAt, _fill[row] + 0.5f) : 99;
    /// <summary>Un mur du côté du spectateur ne dépasse la terre que d'un pas.</summary>
    internal float NearTop(float built, float fill) => Look == HallLook.Outside ? built : Math.Min(built, Math.Max(CutAt, fill + 0.35f));

    private void Show()
    {
        for (int b = 0; b < HallShape.Rows; b++)
        {
            _fill[b] = _sim.HallGround(HallShape.RowX[b], -8);
            if (_fill[b] < 0) _fill[b] = 0;
            var m = _rows[b];
            m.SetShaderParameter("terre", _fill[b]);
            m.SetShaderParameter("sommet", Math.Min(_sim.BuiltOf(b), SeenTop(b)) + 0.04f);
            m.SetShaderParameter("ligne_taille", _sim.Raised ? _sim.LineAt(b, FaceWork.Carve) : 99f);
            m.SetShaderParameter("ligne_peinture", _sim.Raised ? _sim.LineAt(b, FaceWork.Paint) : 99f);
        }
        foreach (var c in _columns) c.Set();
        foreach (var b in _beams) b.Set();
        foreach (var s in _scaffolds) s.Set();
        foreach (var b in _blocks) b.QueueRedraw();
        _back.QueueRedraw();
        _mass.QueueRedraw();
        _around.Outside = Look == HallLook.Outside;
        _around.EarthLeft(_fill.Average());
    }

    private int _given = -1;

    public void Refresh(double delta)
    {
        _around.Refresh((float)delta);
        foreach (var s in _sledges) s.Move();
        if ((_redraw -= (float)delta) > 0 || !_sim.FacadeChanged) return;
        (_redraw, _sim.FacadeChanged) = (0.15f, false);
        int given = (_sim.Looks("creux") ? 1 : 0) + (_sim.Looks("leve") ? 2 : 0) + (_sim.Looks("cartouches") ? 4 : 0) + (_sim.Looks("ensemble") ? 8 : 0);
        if (given != _given) { _given = given; Choices(); }
        Show();
    }

    /// <summary>Hauteur du sol sous un homme perché : il se range devant son échafaudage, pas plus près.</summary>
    public float GroundUnder(int i) => Math.Max(0, _sim.HallGround(_sim.Workers.X[i] - _foot.X, _sim.Workers.Y[i] - _foot.Y));

    // ------------------------------------------------------------------ dessin commun

    internal static readonly Color Stone = new("ecd4a6"), Fresh = new("e2c08c"), Section = new("d8ab72"), Wall0 = new("e6bd80"), Earth = new("c9b09c"), Brick = new("c6a48c"), Shade = new(0.22f, 0.12f, 0.14f);

    /// <summary>Profil d'une colonne, le même que dans outils/karnak/formes.py.</summary>
    private static float Radius(bool great, float z)
    {
        ReadOnlySpan<float> h = great ? stackalloc[] { 0f, .5f, .52f, 1.2f, 2.4f, 8f, 15f, 16f, 16.8f, 17.8f, 18.7f, 19.2f, 19.45f, 21f } : stackalloc[] { 0f, .4f, .42f, 1f, 1.9f, 6f, 10.9f, 11.7f, 12.3f, 12.9f, 13.5f, 15f };
        ReadOnlySpan<float> r = great ? stackalloc[] { 2.35f, 2.25f, 1.55f, 1.68f, 1.75f, 1.68f, 1.48f, 1.5f, 1.62f, 1.86f, 2.25f, 2.58f, 2.7f, 2.7f } : stackalloc[] { 1.85f, 1.76f, 1.16f, 1.28f, 1.35f, 1.3f, 1.14f, 1.2f, 1.36f, 1.34f, 1.18f, 1.1f };
        for (int k = 0; k + 1 < h.Length; k++) if (z < h[k + 1]) return Mathf.Lerp(r[k], r[k + 1], (z - h[k]) / (h[k + 1] - h[k]));
        return r[^1];
    }

    private static Vector2[] Ellipse(Vector2 at, float radius, int points = 28) =>
        Enumerable.Range(0, points).Select(k => at + new Vector2(Mathf.Cos(k * Mathf.Tau / points) * 90.5f, Mathf.Sin(k * Mathf.Tau / points) * 45.25f) * radius).ToArray();

    /// <summary>Un tambour couché sur son lit, avec ses traits de pose.</summary>
    private static void Drum(CanvasItem on, Vector2 at, float radius, float high, Color stone)
    {
        var up = new Vector2(0, -high * TombRenderer.DepthPx);
        float w = 90.5f * radius;
        var side = new List<Vector2>();
        for (int k = 0; k <= 14; k++) side.Add(at + new Vector2(Mathf.Cos(k * Mathf.Pi / 14) * w, Mathf.Sin(k * Mathf.Pi / 14) * w / 2));
        var tones = new List<Color>();
        for (int k = 0; k <= 14; k++) { float t = Mathf.Lerp(0.58f, 0.98f, Mathf.SmoothStep(0, 1, k / 14f)); tones.Add(new Color(stone.R * t, stone.G * t * 0.97f, stone.B * t * 0.94f)); }
        for (int k = 14; k >= 0; k--) { side.Add(at + up + new Vector2(Mathf.Cos(k * Mathf.Pi / 14) * w, Mathf.Sin(k * Mathf.Pi / 14) * w / 2)); tones.Add(tones[k].Lightened(0.05f)); }
        on.DrawPolygon(side.ToArray(), tones.ToArray());
        var top = Ellipse(at + up, radius);
        on.DrawColoredPolygon(top, stone.Lightened(0.12f));
        on.DrawPolyline(top.Append(top[0]).ToArray(), new Color("6b4a2c", 0.7f), 4);
        on.DrawPolyline(side.Take(15).ToArray(), new Color("6b4a2c", 0.7f), 4);
    }

    // ------------------------------------------------------------------ colonnes

    private partial class Column : Node2D
    {
        public HallView View = null!;
        public int Row, Rank;
        public Vector2 At;
        private float _top = -1, _lift = -1;
        private bool _ring;
        private Collar? _collar;

        public override void _Ready()
        {
            var f = Frame(HallShape.Nave(Row) ? "grande_brute" : "petite_brute").Grow(4);
            AddChild(new Polygon2D { Material = View._rows[Row], Polygon = new[] { f.Position, new Vector2(f.End.X, f.Position.Y), f.End, new Vector2(f.Position.X, f.End.Y) } });
        }

        public void Set()
        {
            float fill = View._fill[Row], built = View._sim.BuiltOf(Row), top = Math.Min(built, View.SeenTop(Row));
            Visible = top > fill + 0.05f;
            if (!Visible) return;
            // Rangée avec les hommes qui marchent sur la terre, à la même hauteur qu'eux.
            float shift = fill * WorkerRenderer.SortPerLayer;
            Position = Iso.ToScreen(View._foot.X + At.X, View._foot.Y + At.Y) + new Vector2(0, shift);
            GetChild<Node2D>(0).Position = new Vector2(0, -shift);
            if (_collar == null && View._sim.ColumnFell && Row == TombSimulation.WeakRow && Rank == TombSimulation.WeakColumn) AddChild(_collar = new Collar());
            if (_collar != null) { _collar.Position = new Vector2(0, -shift); _collar.Set(fill, Math.Min(top, 6.2f)); }
            if (top == _top && shift == _lift) return;
            (_top, _lift) = (top, shift);
            QueueRedraw();
        }

        public override void _Draw()
        {
            bool great = HallShape.Nave(Row);
            if (_top >= (great ? HallShape.GreatColumn : HallShape.SmallColumn)) return;
            // Dessus du dernier tambour, ou coupe de la vue : dessiné d'abord, le fût passe devant.
            var at = new Vector2(0, -_lift - _top * TombRenderer.DepthPx);
            bool raw = View._sim.BuiltOf(Row) <= _top;
            float r = Radius(great, _top - 0.02f) + (raw ? 0.13f : 0);
            DrawColoredPolygon(Ellipse(at, r), raw ? Fresh.Lightened(0.15f) : Section.Lightened(0.12f));
            var rim = Ellipse(at, r);
            DrawPolyline(rim.Append(rim[0]).ToArray(), new Color("6b4a2c", 0.6f), 4);
        }
    }

    /// <summary>La bague de maçonnerie d'une colonne qui a penché : on la voit encore quand tout est peint.</summary>
    private partial class Collar : Node2D
    {
        private float _low = -1, _high = -1;
        public void Set(float low, float high) { if (low == _low && high == _high) return; (_low, _high) = (low, high); QueueRedraw(); }
        public override void _Draw()
        {
            for (float z = MathF.Floor(_low / 0.55f) * 0.55f; z < _high; z += 0.55f)
            {
                float a = Math.Max(z, _low), h = Math.Min(z + 0.55f, _high) - a;
                if (h <= 0.02f) continue;
                Drum(this, new Vector2(0, -a * TombRenderer.DepthPx), 1.72f, h, new Color("cfa777").Darkened(0.04f + 0.05f * ((int)(z / 0.55f) % 2)));
                for (int k = 1; k < 6; k++)
                {
                    float t = (k + ((int)(z / 0.55f) % 2) * 0.5f) * Mathf.Pi / 6.5f;
                    var p = new Vector2(Mathf.Cos(t) * 155, Mathf.Sin(t) * 77.5f - a * TombRenderer.DepthPx);
                    DrawLine(p, p - new Vector2(0, h * TombRenderer.DepthPx), new Color("6b4a2c", 0.55f), 3);
                }
            }
        }
    }

    // ------------------------------------------------------------------ architraves et fenêtres hautes

    private partial class Beam : Node2D
    {
        public HallView View = null!;
        public int Row;
        public float From, To;
        public bool Window;
        private (float Low, float High, int State) _is = (-1, -1, -1);
        private static Texture2D? _beam, _grille;
        internal static void Release() => (_beam, _grille) = (null, null);

        public void Set()
        {
            var sim = View._sim;
            bool great = HallShape.Nave(Row);
            float low = Window ? HallShape.WingTop : great ? HallShape.GreatColumn : HallShape.SmallColumn;
            float high = Window ? Math.Min(sim.BuiltOf(7), HallShape.NaveTop - 1) : Math.Min(sim.BuiltOf(Row), low + 1.5f);
            float ground = Window ? sim.HallGround(HallShape.RowX[Row] + (Row == 6 ? 1.5f : -1.5f), -8) : View._fill[Row];
            if (View.Look != HallLook.Open && (View.Look == HallLook.Outside || Row >= 8)) high = 0;
            // La claustra du sud est devant la nef : la vue ouverte la coupe au ras de la terre.
            if (Window && Row == 9) high = Math.Min(high, sim.Raised ? 0 : ground + 0.35f);
            low = Math.Max(low, Math.Min(ground, 99));
            Visible = high > low + 0.05f;
            if (!Visible) return;
            float line = sim.LineAt(Window ? 7 : Row, FaceWork.Paint), carve = sim.LineAt(Window ? 7 : Row, FaceWork.Carve);
            int state = !sim.Raised ? 0 : line <= low + 0.6f ? 2 : carve <= low + 0.6f ? 1 : 0;
            if (_is == (low, high, state)) return;
            _is = (low, high, state);
            float near = Math.Max(From, To);
            Position = Iso.ToScreen(View._foot.X + HallShape.RowX[Row], View._foot.Y + near) + new Vector2(0, View._fill[Row] * WorkerRenderer.SortPerLayer + 6);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var (low, high, state) = _is;
            float half = Window ? 0.75f : HallShape.Nave(Row) ? 1.15f : 0.95f, near = Math.Max(From, To), far = Math.Min(From, To);
            DrawSetTransform(Iso.ToScreen(View._foot.X, View._foot.Y) - Position);
            float x = HallShape.RowX[Row];
            var stone = state == 0 ? Fresh : Stone;
            var texture = Window ? _grille ??= Image("claustra") : _beam ??= Image("architrave");
            Vector2[] face = { P(x + half, near, high), P(x + half, far, high), P(x + half, far, low), P(x + half, near, low) };
            var tint = new Color(0.86f, 0.82f, 0.80f);
            float floor = Window ? HallShape.WingTop : HallShape.Nave(Row) ? HallShape.GreatColumn : HallShape.SmallColumn, tall = Window ? 6 : 1.5f;
            float top = 1 - (high - floor) / tall, bottom = 1 - (low - floor) / tall;
            Vector2[] uv;
            if (Window)
            {
                float u = state == 2 ? 0.5f : 0;
                uv = new[] { new Vector2(u, top), new Vector2(u + 0.5f, top), new Vector2(u + 0.5f, bottom), new Vector2(u, bottom) };
            }
            else
            {
                float v = state / 3f, a = -near / 8f, b = -far / 8f;
                uv = new[] { new Vector2(a, v + top / 3), new Vector2(b, v + top / 3), new Vector2(b, v + bottom / 3), new Vector2(a, v + bottom / 3) };
            }
            DrawPolygon(face, new[] { tint, tint, tint, tint }, uv, texture);
            // Le bout tourné vers l'ouest, puis le dessus.
            DrawColoredPolygon(new[] { P(x - half, near, high), P(x + half, near, high), P(x + half, near, low), P(x - half, near, low) }, stone.Darkened(0.04f));
            DrawColoredPolygon(new[] { P(x - half, near, high), P(x - half, far, high), P(x + half, far, high), P(x + half, near, high) }, stone.Lightened(0.16f));
            var ink = new Color("6b4a2c", 0.55f);
            DrawPolyline(new[] { P(x - half, near, low), P(x - half, near, high), P(x + half, near, high), P(x + half, near, low) }, ink, 4);
            DrawLine(P(x + half, near, high), P(x + half, far, high), ink, 4);
            DrawLine(P(x + half, near, low), P(x + half, far, low), ink, 4);
            DrawLine(P(x - half, far, high), P(x + half, far, high), ink, 3);
        }
    }

    // ------------------------------------------------------------------ échafaudages

    private partial class Scaffold : Node2D
    {
        public HallView View = null!;
        public int Row;
        public Vector2 At;
        private (float Ground, float Top) _is = (-1, -1);
        private static readonly Color Dark = new("3f2817"), Wood = new("8a5f38"), Light = new("bd9058"), Rope = new("d9c08a");

        public void Set()
        {
            var sim = View._sim;
            float top = 0, ground = View._fill[Row];
            if (sim.Raised && View.SeenTop(Row) > 90)
                foreach (var kind in new[] { FaceWork.Carve, FaceWork.Paint })
                    if (sim.RowsDone(Row, kind) is var done && done > HallShape.NaveTop - HallShape.TopOf(Row) && done < HallShape.NaveTop) top = Math.Max(top, sim.LineAt(Row, kind) - 1.3f);
            Visible = top - ground > 0.9f;
            if (!Visible || _is == (ground, top)) return;
            _is = (ground, top);
            float shift = ground * WorkerRenderer.SortPerLayer;
            Position = Iso.ToScreen(View._foot.X + At.X, View._foot.Y + At.Y) + new Vector2(0, shift + (HallShape.RadiusOf(Row) + 0.1f) * 32 - 40);
            QueueRedraw();
        }

        private void Pole(Vector2 a, Vector2 b, float w = 9)
        {
            DrawLine(a, b, Dark, w + 4);
            DrawLine(a, b, Wood, w);
            DrawLine(a - new Vector2(w * 0.25f, 0), b - new Vector2(w * 0.25f, 0), Light, w * 0.3f);
        }

        public override void _Draw()
        {
            var (ground, top) = _is;
            DrawSetTransform(Iso.ToScreen(View._foot.X + At.X, View._foot.Y + At.Y) - Position);
            float r = HallShape.RadiusOf(Row), back = r + 0.15f, front = r + 1.45f, w = 1.25f;
            foreach (var (x, y) in new[] { (back, -w), (back, w), (front, -w) }) Pole(P(x, y, ground), P(x, y, top + 1), 7);
            for (float z = top; z > ground + 0.7f; z -= 2.6f)
            {
                var deck = new[] { P(back, -w, z), P(front, -w, z), P(front, w, z), P(back, w, z) };
                if (z == top || z > top - 2.7f)
                {
                    DrawColoredPolygon(deck, new Color("a87a4a"));
                    for (float t = 0.2f; t < 1; t += 0.2f) DrawLine(deck[0].Lerp(deck[3], t), deck[1].Lerp(deck[2], t), new Color(Dark, 0.5f), 2);
                }
                DrawLine(deck[3], deck[2], Dark, 9); DrawLine(deck[3], deck[2], Light, 5);
                DrawLine(deck[1], deck[2], Dark, 9); DrawLine(deck[1], deck[2], Wood, 5);
                DrawCircle(deck[2], 7, Rope);
                // Croix de contreventement, un étage sur deux.
                float low = Math.Max(ground, z - 2.6f);
                if ((int)MathF.Round((top - z) / 2.6f) % 2 == 0) { Pole(P(front, -w, low), P(front, w, z), 4); Pole(P(front, w, low), P(front, -w, z), 4); }
            }
            Pole(P(front, w, ground), P(front, w, top + 1));
            // L'échelle, du côté de l'ouest.
            Vector2 a = P(front + 0.1f, w + 0.5f, ground), b = P(back + 0.5f, w + 0.05f, top), wide = new(15, 6);
            Pole(a - wide, b - wide, 5); Pole(a + wide, b + wide, 5);
            int steps = (int)((top - ground) / 0.4f);
            for (int s = 1; s < steps; s++) { var m = a.Lerp(b, s / (float)steps); DrawLine(m - wide, m + wide, Light, 4); }
        }
    }

    // ------------------------------------------------------------------ pierres dans la cour, traîneaux

    private partial class Block : Node2D
    {
        public HallView View = null!;
        public int Spot;

        public override void _Draw()
        {
            var sim = View._sim;
            if (sim.Raised) return;
            // Les premières attendent leur traîneau ; les autres sortent encore du bloc de carrière.
            bool ready = Spot < sim.BlocksReady * 2;
            DrawColoredPolygon(Ellipse(new Vector2(26, 2), 1.9f), new Color(Shade, 0.22f));
            if (Spot % 4 == 3) { Masonry.Prism(this, Masonry.Box(-1.9f, -0.7f, 3.8f, 1.4f), 0, 1.2f, ready ? Stone : Fresh, null, 4); return; }
            if (!ready) { Masonry.Prism(this, Masonry.Box(-1.45f, -1.45f, 2.9f, 2.9f), 0, 0.5f, Fresh, null, 4); Drum(this, new Vector2(0, -0.5f * TombRenderer.DepthPx), 1.42f, 0.55f, Fresh); }
            else Drum(this, Vector2.Zero, 1.42f, 1f, Stone);
        }
    }

    private partial class Sledge : Node2D
    {
        public HallView View = null!;
        public int Team;
        private (float X, float Y, float Dx, float Dy, bool Loaded, bool Moving) _at;

        public void Move()
        {
            _at = View._sim.SledgeOf(Team);
            float z = Math.Max(0, View._sim.HallGround(_at.X, _at.Y));
            Position = Iso.ToScreen(View._foot.X + _at.X, View._foot.Y + _at.Y) + new Vector2(0, z * WorkerRenderer.SortPerLayer);
            Visible = !View._sim.Raised && !View.Hides(View._foot.X + _at.X, View._foot.Y + _at.Y, z);
            if (Visible) QueueRedraw();
        }

        public override void _Draw()
        {
            var foot = View._foot;
            Vector2 way = new(_at.Dx, _at.Dy), across = new(-way.Y, way.X), at = new(_at.X, _at.Y), zero = Iso.ToScreen(foot.X, foot.Y) - Position;
            // Le traîneau suit la pente : chaque point est posé sur la terre qui le porte.
            float before = Math.Max(0, View._sim.HallGround(at.X + way.X * 1.6f, at.Y + way.Y * 1.6f)), after = Math.Max(0, View._sim.HallGround(at.X - way.X * 1.6f, at.Y - way.Y * 1.6f));
            Vector2 Q(float along, float side, float z) => zero + P(at.X + way.X * along + across.X * side, at.Y + way.Y * along + across.Y * side, z + Mathf.Lerp(after, before, along / 3.2f + 0.5f));
            void Body(float mid, float off, float length, float wide, float low, float high, Color c)
            {
                (float A, float S)[] f = { (mid - length / 2, off - wide / 2), (mid + length / 2, off - wide / 2), (mid + length / 2, off + wide / 2), (mid - length / 2, off + wide / 2) };
                for (int k = 0; k < 4; k++)
                {
                    var (a, b) = (f[k], f[(k + 1) % 4]);
                    var n = way * ((k == 1 ? 1 : 0) - (k == 3 ? 1 : 0)) + across * ((k == 2 ? 1 : 0) - (k == 0 ? 1 : 0));
                    if (n.X + n.Y <= 0.01f) continue;
                    float light = Mathf.Lerp(0.6f, 0.92f, Mathf.Clamp(n.Y - n.X * 0.5f + 0.5f, 0, 1));
                    DrawColoredPolygon(new[] { Q(a.A, a.S, low), Q(b.A, b.S, low), Q(b.A, b.S, high), Q(a.A, a.S, high) }, new Color(c.R * light, c.G * light * 0.97f, c.B * light * 0.94f));
                }
                var top = f.Select(p => Q(p.A, p.S, high)).ToArray();
                DrawColoredPolygon(top, c.Lightened(0.1f));
                DrawPolyline(top.Append(top[0]).ToArray(), new Color("4d331d", 0.7f), 3);
            }
            bool left = across.X + across.Y > 0;
            Body(0, left ? -0.62f : 0.62f, 3.7f, 0.22f, 0, 0.26f, Masonry.Wood);
            Body(0, left ? 0.62f : -0.62f, 3.7f, 0.22f, 0, 0.26f, Masonry.Wood);
            foreach (float bar in new[] { -1.3f, 0f, 1.3f }) Body(bar, 0, 0.24f, 1.5f, 0.26f, 0.4f, Masonry.Wood);
            if (_at.Loaded)
            {
                // Des demi-tambours tant que les colonnes montent, puis des architraves et des dalles.
                int level = View._sim.Courses[Math.Min(View._sim.StonesLaid, View._sim.Courses.Count - 1)].Level;
                if (level is HallShape.SmallColumn or > HallShape.WingTop - 1) Body(0, 0, 3.4f, 1.3f, 0.4f, 1.4f, Fresh);
                else foreach (float a in way.X + way.Y > 0 ? new[] { -0.75f, 0.75f } : new[] { 0.75f, -0.75f }) Drum(this, Q(a, 0, 0.4f), 0.95f, 0.95f, Fresh);
            }
            if (View.Shoulder is not { } shoulder) return;
            var sim = View._sim;
            Vector2[] last = { Q(1.85f, 0.5f, 0.35f), Q(1.85f, -0.5f, 0.35f) };
            int n2 = 0;
            foreach (int i in sim.MenOf(Team))
            {
                if (sim.Workers.State[i] != Simulation.Agents.WorkerState.InTeam) continue;
                var to = shoulder(i) - Position;
                int side = n2++ % 2;
                if (to.DistanceTo(last[side]) < 420)
                {
                    DrawLine(last[side], to, new Color("5b4226"), 7);
                    DrawLine(last[side], to, new Color("d8bd86"), 4);
                }
                last[side] = to;
            }
        }
    }

    // ------------------------------------------------------------------ ce qui est derrière tout le monde

    /// <summary>Un mur debout, vu de face : ses trois états se partagent la hauteur.</summary>
    private static void Wall(CanvasItem on, string name, Func<float, float, Vector2> at, float low, float high, float carve, float paint, float full, Color tint)
    {
        void Band(string state, float a, float b)
        {
            (a, b) = (Math.Max(a, low), Math.Min(b, high));
            if (b - a < 0.02f) return;
            on.DrawPolygon(new[] { at(0, b), at(1, b), at(1, a), at(0, a) }, new[] { tint, tint, tint, tint }, new[] { new Vector2(0, 1 - b / full), new Vector2(1, 1 - b / full), new Vector2(1, 1 - a / full), new Vector2(0, 1 - a / full) }, Image($"{name}_{state}"));
        }
        Band("brut", 0, Math.Min(carve, 99));
        Band("taille", carve, paint);
        Band("peint", Math.Max(paint, carve), 99);
    }

    internal static void Picture(CanvasItem on, string name, Vector2 foot, float scale = 1, Color? tint = null)
    {
        var f = Frame(name);
        on.DrawTextureRect(Image(name), new Rect2(foot + f.Position * scale, f.Size * scale), false, tint ?? Colors.White);
    }

    /// <summary>Troisième pylône, sol de la salle, mur du nord et porche.</summary>
    private partial class Backdrop : Node2D
    {
        public HallView View = null!;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        public override void _Draw()
        {
            var sim = View._sim;
            Picture(this, "pylone", P(0, -HallShape.Deep - 0.5f, 0));
            float north = sim.BuiltOf(0);
            // Sol : la cour d'avant, puis le dallage.
            var ground = new[] { P(-HallShape.HalfWidth, -HallShape.Deep, 0), P(HallShape.HalfWidth, -HallShape.Deep, 0), P(HallShape.HalfWidth, 0, 0), P(-HallShape.HalfWidth, 0, 0) };
            bool paved = sim.HallEmptied;
            var c = paved ? new Color("e3cb9c") : new Color("d6bca4");
            DrawPolygon(ground, new[] { c.Darkened(0.12f), c.Darkened(0.06f), c, c.Darkened(0.05f) }, ground.Select(p => p / new Vector2(512, 256)).ToArray(), TombArt.Ground(paved ? 3 : 0, 0.45f));
            if (paved)
                for (float x = -HallShape.HalfWidth; x <= HallShape.HalfWidth; x += 2) DrawLine(P(x, 0, 0), P(x, -HallShape.Deep, 0), new Color("8a6b42", 0.35f), 3);
            if (paved)
                for (float y = 0; y >= -HallShape.Deep; y -= 1.5f) DrawLine(P(-HallShape.HalfWidth, y, 0), P(HallShape.HalfWidth, y, 0), new Color("8a6b42", 0.28f), 3);
            if (sim.EarthBaskets == 0) Footings();
            // Mur du nord, vu de l'intérieur, avec sa porte ; son épaisseur dépasse au-dessus.
            if (north > 0)
            {
                float a = -HallShape.HalfWidth, b = -HallShape.WallOut;
                Wall(this, "mur_nord", (t, z) => P(a, -HallShape.Deep * t, z), 0, north, sim.Raised ? sim.LineAt(0, FaceWork.Carve) : 99, sim.Raised ? sim.LineAt(0, FaceWork.Paint) : 99, HallShape.WingTop, Colors.White * new Color(0.86f, 0.83f, 0.82f));
                DrawColoredPolygon(new[] { P(b, 0, north), P(b, -HallShape.Deep, north), P(a, -HallShape.Deep, north), P(a, 0, north) }, Stone.Lightened(0.14f));
                DrawColoredPolygon(new[] { P(b, 0, north), P(a, 0, north), P(a, 0, 0), P(b, 0, 0) }, Stone.Darkened(0.05f));
                var ink = new Color("6b4a2c", 0.6f);
                DrawPolyline(new[] { P(a, 0, 0), P(a, 0, north), P(a, -HallShape.Deep, north) }, ink, 5);
                DrawPolyline(new[] { P(b, 0, 0), P(b, 0, north), P(b, -HallShape.Deep, north) }, ink, 5);
                float door = Math.Min(north, 9);
                DrawColoredPolygon(new[] { P(a, HallShape.CrossLane + 2.3f, 0), P(a, HallShape.CrossLane - 2.3f, 0), P(a, HallShape.CrossLane - 2.3f, door), P(a, HallShape.CrossLane + 2.3f, door) }, new Color("4a3325"));
            }
            Porch();
        }

        /// <summary>Semelles des colonnes, tant qu'aucune terre ne les couvre : petits blocs d'Akhénaton, ou grandes dalles.</summary>
        private void Footings()
        {
            var sim = View._sim;
            if (sim.FaceShare(FaceWork.Cut) == 0 && sim.StonesLaid == 0 && sim.Stage.All(s => s == CellStage.Rock)) return;
            bool slabs = sim.Looks("dalles"), sand = sim.Looks("sable");
            for (int b = 0; b < HallShape.Rows; b++)
                foreach (float y in HallShape.ColumnsY(b))
                {
                    float x = HallShape.RowX[b], h = HallShape.RadiusOf(b) + 0.9f;
                    DrawColoredPolygon(new[] { P(x - h, y - h, 0), P(x + h, y - h, 0), P(x + h, y + h, 0), P(x - h, y + h, 0) }, sand ? new Color("ecd6a4") : new Color("8d6740"));
                    int n = slabs ? 2 : 5;
                    float s = 2 * (h - 0.3f) / n;
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            float u = x - h + 0.3f + i * s, v = y - h + 0.3f + j * s, tone = 0.05f * ((i * 7 + j * 3 + b) % 4);
                            DrawColoredPolygon(new[] { P(u + 0.05f, v + 0.05f, 0), P(u + s - 0.05f, v + 0.05f, 0), P(u + s - 0.05f, v + s - 0.05f, 0), P(u + 0.05f, v + s - 0.05f, 0) }, new Color("e6c795").Darkened(tone));
                        }
                }
        }

        /// <summary>Le porche du troisième pylône s'avance dans la salle ; sa porte mène au sanctuaire.</summary>
        private void Porch()
        {
            float w = HallShape.PorchHalf, a = HallShape.PorchFrom, b = -HallShape.Deep - 0.4f, h = 17;
            var grain = TombArt.Ground(3, 0.45f);
            Masonry.Prism(this, Masonry.Box(-w, b, w * 2, a - b), 0, h, Wall0, grain, 5);
            for (int k = 0; k < 40; k++)
            {
                // Gorge égyptienne : palmettes bleues, blanches et rouges.
                var c = (k % 4) switch { 0 => new Color("2f7f8f"), 2 => new Color("b5452c"), _ => new Color("efe0bb") };
                float x = -w - 0.4f + k * (2 * w + 0.8f) / 40, x2 = x + (2 * w + 0.8f) / 40;
                DrawColoredPolygon(new[] { P(x * 0.97f, a + 0.05f, h - 0.2f), P(x2 * 0.97f, a + 0.05f, h - 0.2f), P(x2, a + 0.6f, h + 1.2f), P(x, a + 0.6f, h + 1.2f) }, c);
            }
            DrawColoredPolygon(new[] { P(-w - 0.4f, a + 0.6f, h + 1.2f), P(w + 0.4f, a + 0.6f, h + 1.2f), P(w + 0.4f, b, h + 1.2f), P(-w - 0.4f, b, h + 1.2f) }, Stone.Lightened(0.14f));
            DrawColoredPolygon(new[] { P(-2.6f, a, 0), P(2.6f, a, 0), P(2.6f, a, 12), P(-2.6f, a, 12) }, new Color("3a261b"));
            foreach (int s in new[] { -1, 1 })
            {
                DrawColoredPolygon(new[] { P(s * 2.6f, a + 0.02f, 0), P(s * 3.7f, a + 0.02f, 0), P(s * 3.7f, a + 0.02f, 13.2f), P(s * 2.6f, a + 0.02f, 13.2f) }, new Color("e9cf98"));
                for (int k = 0; k < 7; k++) DrawColoredPolygon(new[] { P(s * 2.85f, a + 0.03f, 1 + k * 1.7f), P(s * 3.45f, a + 0.03f, 1 + k * 1.7f), P(s * 3.45f, a + 0.03f, 2.1f + k * 1.7f), P(s * 2.85f, a + 0.03f, 2.1f + k * 1.7f) }, k % 2 == 0 ? new Color("2f6f95") : new Color("c9962f"));
            }
            DrawColoredPolygon(new[] { P(-3.7f, a + 0.03f, 12), P(3.7f, a + 0.03f, 12), P(3.7f, a + 0.03f, 13.4f), P(-3.7f, a + 0.03f, 13.4f) }, new Color("c9962f"));
            DrawCircle(P(0, a + 0.04f, 12.7f), 40, new Color("b5381f"));
        }
    }

    // ------------------------------------------------------------------ la terre et ce qui la retient

    private partial class Mass : Node2D
    {
        public HallView View = null!;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tone, Texture2D? grain) => Quad(a, b, c, d, new[] { tone, tone, tone, tone }, grain);
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color[] tones, Texture2D? grain)
        {
            var points = new[] { a, b, c, d };
            if (Math.Abs((b - a).Cross(c - a)) + Math.Abs((c - a).Cross(d - a)) < 40) return;
            // Une pente vue par la tranche croise ses propres bords : deux triangles, sinon Godot refuse le dessin.
            float turn = Mathf.Sign((b - a).Cross(c - b));
            if (turn != Mathf.Sign((c - b).Cross(d - c)) || turn != Mathf.Sign((d - c).Cross(a - d)) || turn != Mathf.Sign((a - d).Cross(b - a)))
            {
                foreach (var t in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } })
                    if (Math.Abs((points[t[1]] - points[t[0]]).Cross(points[t[2]] - points[t[0]])) > 30)
                        DrawPolygon(t.Select(k => points[k]).ToArray(), t.Select(k => tones[k]).ToArray(), grain == null ? null : t.Select(k => points[k] / new Vector2(512, 256)).ToArray(), grain);
                return;
            }
            if (grain == null) DrawPolygon(points, tones); else DrawPolygon(points, tones, points.Select(p => p / new Vector2(512, 256)).ToArray(), grain);
        }

        public override void _Draw()
        {
            var sim = View._sim;
            bool outside = View.Look == HallLook.Outside;
            if (!outside)
            {
                if (sim.EarthBaskets > 0 && !sim.HallEmptied) Fill();
                Slabs();
                Shadows();
            }
            float south = Math.Max(0, sim.HallGround(HallShape.HalfWidth - 0.5f, -5));
            if (outside && sim.StonesLaid > 0) Roof();
            SouthWall(View.NearTop(sim.BuiltOf(HallShape.Rows - 1), south), outside);
            Ramp();
            if (outside) { Picture(this, "pylone", P(0, PylonDeep, 0)); Flags(); }
            else LowPylon(Math.Max(CutAt, View._fill.Max() is var f && f > 0.2f ? Math.Min(f + 0.35f, 24) : CutAt));
        }

        /// <summary>La terre entre les colonnes, de rangée en rangée.</summary>
        private void Fill()
        {
            var sim = View._sim;
            const float e = 0.02f, w = HallShape.HalfWidth;
            var xs = new List<float> { -w + e };
            foreach (float a in HallShape.AisleX) xs.Add(a);
            for (int b = 0; b < HallShape.Rows - 1; b++) xs.Add((HallShape.AisleX[b] + HallShape.AisleX[b + 1]) / 2);
            xs.Add(w - e);
            xs = xs.Where(x => x >= -w && x <= w).Distinct().OrderBy(x => x).ToList();
            float near = HallShape.RampNear + 1, far = HallShape.RampFar - 1;
            float[] ys = { -HallShape.Deep + e, -42, far - e, far + e, near - e, near + e, -6, -e };
            var grain = TombArt.Ground(0, 0.8f);
            for (int j = 0; j + 1 < ys.Length; j++)
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], y0 = ys[j], y1 = ys[j + 1];
                    float a = sim.HallGround(x0, y0), b = sim.HallGround(x1, y0), c = sim.HallGround(x1, y1), d = sim.HallGround(x0, y1);
                    if (Math.Max(Math.Max(a, b), Math.Max(c, d)) < 0.03f) continue;
                    // Une pente tournée vers le sud prend moins de jour qu'un plat ; un talus vertical, moins encore.
                    float slope = (a - b + d - c) / 2 / (x1 - x0), light = Mathf.Clamp(1.02f - slope * 0.55f, 0.66f, 1.14f);
                    if (y1 - y0 < 0.1f) light = 0.86f;
                    float n = ((uint)((i * 31 + j * 17) * 2654435761L) % 97) / 97f * 0.05f;
                    Quad(P(x0, y0, a), P(x1, y0, b), P(x1, y1, c), P(x0, y1, d), Earth.Lightened(0.12f) * new Color(light - n, light - n, light - n), grain);
                }
        }

        /// <summary>Les dalles du toit déjà posées : la vue les retire dès que la terre s'en va dessous.</summary>
        private void Slabs()
        {
            var sim = View._sim;
            for (int b = 0; b < HallShape.Rows; b++)
            {
                int top = HallShape.TopOf(b);
                if (sim.BuiltOf(b) < top || View._fill[b] < top - 1.4f) continue;
                float x0 = b == 0 ? -HallShape.HalfWidth : HallShape.AisleX[b - 1], x1 = b == HallShape.Rows - 1 ? HallShape.HalfWidth : HallShape.AisleX[b];
                for (int k = 0; k < 20; k++)
                {
                    float y0 = -k * 2.6f, y1 = y0 - 2.6f;
                    if (b is >= 6 and <= 9 && y1 < HallShape.PorchFrom - 1) break;
                    if (!HallShape.Nave(b) && sim.HallGround((x0 + x1) / 2, (y0 + y1) / 2) > top + 0.1f) continue; // la rampe de la nef passe dessus
                    Quad(P(x0, y0, top), P(x1, y0, top), P(x1, y1, top), P(x0, y1, top), Stone.Lightened(0.06f + 0.05f * ((k * 5 + b * 3) % 4) / 3f), null);
                    DrawPolyline(new[] { P(x0, y0, top), P(x1, y0, top), P(x1, y1, top) }, new Color("8a6b42", 0.55f), 4);
                }
            }
        }

        /// <summary>Le soleil est au nord-ouest de l'image : les fûts couchent leur ombre vers l'est.</summary>
        private void Shadows()
        {
            var sim = View._sim;
            for (int b = 0; b < HallShape.Rows; b++)
            {
                float fill = View._fill[b], high = Math.Min(Math.Min(sim.BuiltOf(b), View.SeenTop(b)) - fill, 7);
                if (high < 0.2f || sim.BuiltOf(b) >= HallShape.TopOf(b) && fill > 14) continue;
                float r = HallShape.RadiusOf(b);
                foreach (float y in HallShape.ColumnsY(b))
                {
                    float x = HallShape.RowX[b], dx = 0.62f * high, dy = -0.55f * high;
                    if (y + dy < -HallShape.Deep) dy = -HallShape.Deep - y;
                    Quad(P(x - r * 0.6f, y - r * 0.75f, fill), P(x + r * 0.6f, y + r * 0.75f, fill), P(x + r * 0.6f + dx, y + r * 0.75f + dy, fill), P(x - r * 0.6f + dx, y - r * 0.75f + dy, fill), new Color(Shade, 0.24f), null);
                    DrawColoredPolygon(Ellipse(P(x, y, fill), r + 0.75f, 20), new Color(Shade, 0.16f));
                }
            }
        }

        private void SouthWall(float top, bool outside)
        {
            if (top <= 0) return;
            var sim = View._sim;
            float a = HallShape.HalfWidth, b = HallShape.WallOut;
            bool open = !sim.HallEmptied && sim.StonesLaid > 0;       // la brèche où passe la rampe
            bool cut = top < sim.BuiltOf(HallShape.Rows - 1);
            var parts = open ? new[] { (-HallShape.Deep, HallShape.RampFar), (HallShape.RampNear, 0f) } : new[] { (-HallShape.Deep, HallShape.CrossLane - 2.3f), (HallShape.CrossLane + 2.3f, 0f) };
            float carve = sim.Raised ? sim.LineAt(HallShape.Rows - 1, FaceWork.Carve) : 99, paint = sim.Raised ? sim.LineAt(HallShape.Rows - 1, FaceWork.Paint) : 99;
            foreach (var (far, near) in parts)
            {
                float from = -near / HallShape.Deep, to = -far / HallShape.Deep;
                var tint = new Color(0.86f, 0.80f, 0.78f);
                void Band(string state, float low, float high)
                {
                    (low, high) = (Math.Max(low, 0), Math.Min(high, top));
                    if (high - low < 0.02f) return;
                    DrawPolygon(new[] { P(b, near, high), P(b, far, high), P(b, far, low), P(b, near, low) }, new[] { tint, tint, tint, tint },
                        new[] { new Vector2(from, 1 - high / HallShape.WingTop), new Vector2(to, 1 - high / HallShape.WingTop), new Vector2(to, 1 - low / HallShape.WingTop), new Vector2(from, 1 - low / HallShape.WingTop) }, Image("mur_sud_" + state));
                }
                Band("brut", 0, carve); Band("taille", carve, paint); Band("peint", Math.Max(paint, carve), 99);
                Quad(P(a, near, top), P(b, near, top), P(b, far, top), P(a, far, top), cut ? Section : Stone.Lightened(0.14f), null);
                if (near < 0) DrawColoredPolygon(new[] { P(a, near, top), P(b, near, top), P(b, near, 0), P(a, near, 0) }, Stone.Darkened(0.05f));
                DrawPolyline(new[] { P(b, near, 0), P(b, near, top), P(b, far, top), P(b, far, 0) }, new Color("6b4a2c", 0.6f), 5);
                DrawPolyline(new[] { P(b, near, top), P(a, near, top), P(a, far, top) }, new Color("6b4a2c", 0.6f), 4);
            }
            if (outside && !open && top > 8)
            {
                // La porte du sud, sous son linteau.
                float n = HallShape.CrossLane + 2.3f, f = HallShape.CrossLane - 2.3f;
                DrawColoredPolygon(new[] { P(b, n, 0), P(b, f, 0), P(b, f, 9), P(b, n, 9) }, new Color("33211a"));
                DrawColoredPolygon(new[] { P(b, n, 9), P(b, f, 9), P(b, f, top), P(b, n, top) }, Stone.Darkened(0.12f));
                Quad(P(a, n, top), P(b, n, top), P(b, f, top), P(a, f, top), Stone.Lightened(0.14f), null);
            }
        }

        private void Ramp()
        {
            var sim = View._sim;
            if (sim.EarthBaskets == 0 || sim.HallEmptied) return;
            float start = HallShape.WallOut, end = HallShape.RampFoot, near = HallShape.RampNear, far = HallShape.RampFar;
            float Z(float x) => Math.Max(0, sim.HallGround(Math.Min(x, end - 0.01f), HallShape.CrossLane));
            float high = Z(start);
            if (high < 0.05f) return;
            bool brick = sim.Looks("caissons");
            var grain = TombArt.Ground(0, 0.8f);
            // Le flanc du côté de la cour, élargi au pied ; son ombre d'abord.
            Quad(P(start, far, 0), P(end, far, 0), P(end, far - 0.6f, 0), P(start, far - high * 0.75f, 0), new Color(Shade, 0.2f), null);
            const int parts = 26;
            for (int k = parts - 1; k >= 0; k--)
            {
                float x0 = Mathf.Lerp(start, end, k / (float)parts), x1 = Mathf.Lerp(start, end, (k + 1) / (float)parts), z0 = Z(x0), z1 = Z(x1);
                float Out(float z) => near + 0.25f + z * 0.12f;
                var c = (brick ? Brick : Earth) * new Color(0.94f, 0.92f, 0.9f);
                Quad(P(x0, near, z0), P(x1, near, z1), P(x1, Out(z1), 0), P(x0, Out(z0), 0), new[] { c, c, c.Darkened(0.16f), c.Darkened(0.16f) }, grain);
                float tone = 1 - ((uint)(k * 2654435761L) % 89) / 89f * 0.06f;
                Quad(P(x0, near, z0), P(x1, near, z1), P(x1, far, z1), P(x0, far, z0), Earth.Lightened(0.14f) * new Color(tone, tone, tone), grain);
                if (brick)
                {
                    // Lits de briques sur le flanc, murs des caissons à fleur de chaussée.
                    for (float z = 0.5f; z < z0; z += 0.5f) DrawLine(P(x0, Mathf.Lerp(Out(z0), near, z / z0), z), P(x1, Mathf.Lerp(Out(z1), near, Math.Min(1, z / Math.Max(z1, 0.01f))), Math.Min(z, z1)), new Color("6f4c2c", 0.4f), 3);
                    if (k % 2 == 0) { DrawLine(P(x0, near, z0), P(x0, far, z0), new Color("7d5834"), 16); DrawLine(P(x0, near, z0), P(x0, Out(z0), 0), new Color("6f4c2c", 0.7f), 7); }
                }
            }
            if (brick) DrawLine(P(start, HallShape.CrossLane + 3.4f, Z(start)), P(end, HallShape.CrossLane + 3.4f, 0), new Color("7d5834"), 12);
            // Billes de bois en travers, là où passent les patins.
            for (float x = start + 1.5f; x < end - 1; x += 1.8f) DrawLine(P(x, HallShape.CrossLane + 1.5f, Z(x)), P(x, HallShape.CrossLane - 1.5f, Z(x)), new Color("6e4a2a", 0.75f), 8);
            DrawLine(P(start, near, high), P(end, near, 0), new Color("6b4a2c", 0.6f), 5);
            if (sim.RampSlid)
            {
                // Le flanc qui a glissé, repris en briques fraîches, et la coulée à son pied.
                float x0 = 74, x1 = 86;
                Quad(P(x0, near + 0.02f, Z(x0)), P(x1, near + 0.02f, Z(x1)), P(x1 + 1.5f, near + 0.5f + Z(x1) * 0.12f, 0), P(x0 - 1.5f, near + 0.5f + Z(x0) * 0.12f, 0), new Color("c39561"), null);
                for (float z = 0.5f; z < Z(x1); z += 0.5f) DrawLine(P(x0 - 1, near + 0.4f, z), P(x1 + 1, near + 0.4f, z), new Color("7d5834", 0.7f), 3);
                foreach (var (x, y, r) in new[] { (76f, -10.6f, 1.5f), (80f, -9.6f, 2f), (84f, -10.4f, 1.6f) }) DrawColoredPolygon(Ellipse(P(x, y, 0.2f), r, 16), new Color("b08a5e"));
            }
        }

        /// <summary>Le deuxième pylône est entre le spectateur et la salle : la vue ouverte le coupe au ras du chantier.</summary>
        private void LowPylon(float top)
        {
            var grain = TombArt.Ground(3, 0.45f);
            foreach (float x in new[] { -50f, 3.2f })
            {
                const float wide = 46.8f;
                Masonry.Prism(this, Masonry.Box(x, 0.02f, wide, PylonDeep), 0, top, Wall0, grain, 5, 0.085f * top);
                float i = 0.085f * top;
                var roof = Masonry.Box(x + i, 0.02f + i, wide - 2 * i, PylonDeep - 2 * i).Select(p => P(p.X, p.Y, top)).ToArray();
                Quad(roof[0], roof[1], roof[2], roof[3], Section.Lightened(0.12f), null);
                // Le cœur de l'ouvrage : ses blocs, coupés au même niveau. On ne doit pas prendre cette tranche pour un toit.
                var ink = new Color("8a5f36", 0.55f);
                for (int r = 0; r < 5; r++)
                {
                    float y0 = i + r * (PylonDeep - 2 * i) / 5, y1 = y0 + (PylonDeep - 2 * i) / 5;
                    if (r > 0) DrawLine(P(x + i, y0, top), P(x + wide - i, y0, top), ink, 5);
                    for (float u = i + (r % 2 == 0 ? 3.4f : 1.7f); u < wide - i; u += 3.4f) DrawLine(P(x + u, y0, top), P(x + u, y1, top), ink, 5);
                }
                DrawPolyline(roof.Append(roof[0]).ToArray(), new Color("6b4a2c", 0.8f), 5);
            }
        }

        private void Roof()
        {
            var sim = View._sim;
            float w = HallShape.HalfWidth, wings = Math.Min(sim.BuiltOf(HallShape.Rows - 1), HallShape.WingTop), nave = sim.BuiltOf(8), ground = Math.Max(0, View._fill[12]);
            // Bas-côtés : dalles si le toit est posé, terre du chantier sinon.
            var top = wings >= HallShape.WingTop ? Stone.Lightened(0.1f) : Earth.Lightened(0.12f);
            float level = wings >= HallShape.WingTop ? wings : ground;
            Quad(P(-w, -HallShape.Deep, level), P(w, -HallShape.Deep, level), P(w, 0, level), P(-w, 0, level), top, wings >= HallShape.WingTop ? null : TombArt.Ground(0, 0.8f));
            if (wings >= HallShape.WingTop)
            {
                for (int b = 1; b < HallShape.Rows; b++) DrawLine(P(HallShape.AisleX[b - 1], 0, level), P(HallShape.AisleX[b - 1], -HallShape.Deep, level), new Color("8a6b42", 0.45f), 5);
                for (float y = -2.6f; y > -HallShape.Deep; y -= 2.6f) DrawLine(P(-w, y, level), P(w, y, level), new Color("8a6b42", 0.28f), 4);
            }
            if (nave <= HallShape.WingTop) return;
            const float h = 13.2f;
            // L'ombre de la nef sur le toit du sud.
            float cast = (nave - HallShape.WingTop) * 0.85f;
            Quad(P(h, 0, level), P(h + cast, -cast * 0.8f, level), P(h + cast, -HallShape.Deep, level), P(h, -HallShape.Deep, level), new Color(Shade, 0.3f), null);
            var grille = Image("claustra");
            float high = Math.Min(nave, HallShape.NaveTop - 1), share = (high - HallShape.WingTop) / 6f, u = sim.Raised && sim.LineAt(8, FaceWork.Paint) < 18 ? 0.5f : 0;
            for (int k = 0; k < 8; k++)
            {
                float y0 = -6.4f * k, y1 = y0 - 6.4f;
                var tint = new Color(0.86f, 0.81f, 0.79f);
                DrawPolygon(new[] { P(h, y0, high), P(h, y1, high), P(h, y1, HallShape.WingTop), P(h, y0, HallShape.WingTop) }, new[] { tint, tint, tint, tint }, new[] { new Vector2(u, 1 - share), new Vector2(u + 0.5f, 1 - share), new Vector2(u + 0.5f, 1), new Vector2(u, 1) }, grille);
            }
            bool closed = nave >= HallShape.NaveTop;
            float roof = closed ? HallShape.NaveTop : high;
            if (closed) Quad(P(h + 0.5f, 0, high), P(h + 0.5f, -HallShape.Deep, high), P(h + 0.5f, -HallShape.Deep, roof), P(h + 0.5f, 0, roof), Stone.Darkened(0.16f), null);
            Quad(P(-h, 0, roof), P(-h, -HallShape.Deep, roof), P(h + 0.5f, -HallShape.Deep, roof), P(h + 0.5f, 0, roof), closed ? Stone.Lightened(0.14f) : Earth.Lightened(0.12f), closed ? null : TombArt.Ground(0, 0.8f));
            if (closed) for (float y = -2.6f; y > -HallShape.Deep; y -= 2.6f) DrawLine(P(-h, y, roof), P(h + 0.5f, y, roof), new Color("8a6b42", 0.4f), 5);
            DrawPolyline(new[] { P(h + 0.5f, 0, roof), P(h + 0.5f, -HallShape.Deep, roof) }, new Color("6b4a2c", 0.6f), 5);
        }

        /// <summary>Huit mâts de cèdre et leurs banderoles, dans les rainures du pylône.</summary>
        private void Flags()
        {
            for (int k = 0; k < 4; k++)
            {
                float x = new[] { -32f, -16f, 16f, 32f }[k], y = PylonDeep - 0.6f;
                Vector2 a = P(x, y, 0), b = P(x, y, 36);
                DrawLine(a, b, new Color("3f2817"), 26);
                DrawLine(a, b, new Color("9b6a3c"), 18);
                DrawLine(a - new Vector2(4, 0), b - new Vector2(4, 0), new Color("c99a60"), 5);
                DrawLine(b, b - new Vector2(0, 40), new Color("e8b93e"), 14);
                Color[] cloth = { new("b5381f"), new("f3ead2"), new("2f7f8f"), new("f3ead2") };
                for (int f = 0; f < 2; f++)
                {
                    var o = b + new Vector2(8, 30 + f * 90);
                    DrawColoredPolygon(new[] { o, o + new Vector2(150, 24), o + new Vector2(330, 4), o + new Vector2(300, 50), o + new Vector2(150, 78), o + new Vector2(0, 60) }, cloth[(k + f) % 4]);
                    DrawPolyline(new[] { o, o + new Vector2(150, 24), o + new Vector2(330, 4), o + new Vector2(300, 50), o + new Vector2(150, 78), o + new Vector2(0, 60) }, new Color("4d331d", 0.6f), 4);
                }
            }
        }
    }
}
