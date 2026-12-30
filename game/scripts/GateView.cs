using System.Text.Json;
using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Comment on regarde l'entrée de Louxor : la façade entière, ou le pylône coupé au ras du sol pour voir la cour.</summary>
public enum GateLook { Front, Court }

/// <summary>
/// L'entrée du temple de Louxor : le pylône qui monte avec sa rampe, la cour derrière lui, puis les colosses et les deux obélisques que cent
/// soixante hommes amènent et dressent. Pylône, colosses et colonnes sont des images calculées (outils/louxor) ; rampe, cour, obélisques et
/// machines de levage sont dessinés ici d'après l'avancement. Mesures en mètres depuis le milieu de la porte, comme dans GateShape.
/// </summary>
public partial class GateView : BuiltView
{
    private const string Dir = "res://assets/louxor/", Other = "res://assets/ramesseum/";
    /// <summary>Les mesures du plan joué : l'entrée de Louxor, ou le Ramesséum entier.</summary>
    internal static GateShape G { get; private set; } = GateShape.Louxor;
    /// <summary>Hauteur à laquelle la vue de la cour coupe ce qui est du côté du spectateur.</summary>
    private const float CutAt = 1.1f;

    private Backdrop _back = null!;
    private Mass _mass = null!;
    private ShaderMaterial _front = null!;
    private Polygon2D _pylon = null!;
    private Flags _flags = null!;
    private ThebanDecor? _around;
    private readonly List<Scaffold> _scaffolds = new();
    private readonly List<Block> _blocks = new();
    private readonly List<Giant> _giants = new();
    private readonly List<Hoist> _hoists = new();
    private float _redraw;
    private static Dictionary<string, float[]>? _plan;
    private static readonly Dictionary<string, Texture2D> _images = new();

    private GateLook _look;
    public GateLook Look { get => _look; set { if (_look == value) return; _look = value; Show(); } }
    public override bool Outside => _sim.IsDomain ? _sim.StonesLaid > 0 : Look == GateLook.Front;
    public override void NextLook() => Look = Look == GateLook.Front ? GateLook.Court : GateLook.Front;
    public override void OpenUp() => Look = GateLook.Court;
    /// <summary>On ne coupe le pylône qu'une fois monté : avant, on travaille dessus.</summary>
    internal bool Cut => Look == GateLook.Court && (_sim.Raised || _sim.StonesLaid == 0);

    /// <summary>Rend les images de Louxor quand on quitte le chantier.</summary>
    internal static void Release() { _images.Clear(); _plan = null; _own.Clear(); }
    internal static Texture2D Image(string name) { Frames(); return _images.TryGetValue(name, out var t) && IsInstanceValid(t) ? t : _images[name] = GD.Load<Texture2D>($"{(_own.Contains(name) ? Other : Dir)}{name}.webp"); }
    /// <summary>Les images propres au Ramesséum ; les autres lui viennent de Louxor.</summary>
    private static readonly HashSet<string> _own = new();
    private static Dictionary<string, float[]> Frames()
    {
        if (_plan != null) return _plan;
        Dictionary<string, float[]> Read(string dir) => JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(dir + "plan.json"))!;
        _plan = Read(Dir);
        if (G.IsDomain) foreach (var (name, frame) in Read(Other)) { _plan[name] = frame; _own.Add(name); }
        return _plan;
    }
    /// <summary>Le rectangle d'une image autour de son pied, en pixels du monde.</summary>
    internal static Rect2 Frame(string name)
    {
        var p = Frames()[name];
        return new Rect2(p[0], p[1], p[2] * p[4], p[3] * p[4]);
    }
    internal static void Picture(CanvasItem on, string name, Vector2 foot, float scale = 1, Color? tint = null)
    {
        var f = Frame(name);
        on.DrawTextureRect(Image(name), new Rect2(foot + f.Position * scale, f.Size * scale), false, tint ?? Colors.White);
    }

    public void Init(TombSimulation sim, Node2D entities)
    {
        _sim = sim;
        if (G != sim.G) { Release(); G = sim.G; }
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        Position = Iso.ToScreen(_foot.X, _foot.Y);
        if (sim.Today) { if (sim.IsDomain) BuildRuins(); }
        else if (sim.IsDomain) { var west = new RamesseumDecor { Name = "Abords" }; AddChild(_around = west); west.Init(sim, entities, Position); BuildDomain(); }
        else { var east = new LouxorDecor { Name = "Abords" }; AddChild(_around = east); east.Init(sim, entities, Position); }
        AddChild(_back = new Backdrop { View = this, ZIndex = -20, Visible = !sim.IsDomain, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        AddChild(_mass = new Mass { View = this, ZIndex = -18, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        (_pylon, _front) = Facing("pylone", "qadech", G.Half, G.Tower / 8, GateShape.Rows, sim.Today);
        _pylon.ZIndex = -17;
        AddChild(_pylon);
        AddChild(_flags = new Flags { View = this, ZIndex = -16, Visible = false });
        for (int b = 0; b < G.Bands; b++)
        {
            var s = new Scaffold { View = this, Band = b, Visible = false };
            entities.AddChild(s);
            _scaffolds.Add(s);
        }
        for (int k = 0; k < sim.BlockCount; k++)
        {
            var (x, y) = sim.BlockAt(k);
            var block = new Block { View = this, Spot = k, Position = Iso.ToScreen(_foot.X + x, _foot.Y + y) };
            entities.AddChild(block);
            _blocks.Add(block);
        }
        AddSledges(entities);
        if (sim.Today) foreach (Node2D n in new Node2D[] { _back, _mass }) n.Material = HallView.Old();
        for (int m = 0; m < G.Monoliths.Length; m++)
        {
            var g = new Giant { View = this, Index = m, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
            entities.AddChild(g);
            _giants.Add(g);
        }
        for (int k = 0; k < Hoist.Count; k++)
        {
            var h = new Hoist { View = this, Slice = k, Visible = false };
            entities.AddChild(h);
            _hoists.Add(h);
        }
        Show();
    }

    /// <summary>Un pylône en images : la pierre brute, taillée, peinte, que le shader découpe selon l'avancement.</summary>
    private static (Polygon2D, ShaderMaterial) Facing(string name, string subject, float half, float slice, int slices, bool old = false)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pylone.gdshader") };
        Rect2 raw = Frame(name + "_brut"), done = Frame($"{name}_peint_{subject}"), all = raw.Merge(done).Grow(4);
        m.SetShaderParameter("brut", Image(name + "_brut"));
        m.SetShaderParameter("cadre_brut", new Vector4(raw.Position.X, raw.Position.Y, raw.Size.X, raw.Size.Y));
        m.SetShaderParameter("cadre", new Vector4(done.Position.X, done.Position.Y, done.Size.X, done.Size.Y));
        m.SetShaderParameter("demi", half);
        m.SetShaderParameter("pas", slice);
        m.SetShaderParameter("tranches", slices);
        m.SetShaderParameter("vieux", old ? 1f : 0f);
        return (new Polygon2D { Name = name, Material = m, Polygon = new[] { all.Position, new Vector2(all.End.X, all.Position.Y), all.End, new Vector2(all.Position.X, all.End.Y) } }, m);
    }

    public override Rect2 Site() => _sim.IsDomain ? DomainSite() : Around((-52, 0, 0), (-33, -5, 26), (33, -10, 24), (36, 4, 0), (64, 18, 0), (-20, 44, 0), (10, 46, 0), (27, -62, 11), (-13.5f, 14, 24));
    public override Rect2 Close() => _sim.IsDomain ? DomainClose() : Look == GateLook.Court ? Around((-27, -66, 12), (27, -66, 12), (27, 0, 0), (-27, 0, 0)) : Around((-33, 0, 0), (-33, -5, 26), (33, -10, 24), (36, 4, 0), (0, 22, 0), (-13.5f, 14, 24));
    /// <summary>La cour seule, vue d'en haut.</summary>
    public Rect2 Court() => _sim.IsDomain ? DomainCourt() : Around((-27, -66, 12), (27, -66, 12), (27, -8, 0), (-27, -8, 0));
    /// <summary>Les colosses et les obélisques, de près.</summary>
    public Rect2 Giants() => _sim.IsDomain ? DomainGiants() : Around((-28, 4, 9), (28, 4, 9), (-13.5f, 14, 24), (13.5f, 14, 0), (0, 24, 0));

    /// <summary>Quelqu'un derrière le pylône, le mur de la cour ou la rampe.</summary>
    public override bool Hides(float x, float y, float z)
    {
        (x, y) = (x - _foot.X, y - _foot.Y);
        if (_sim.IsDomain && DomainHides(x, y, z)) return true;
        if (Cut && y is > -3 and < 2.3f && MathF.Abs(x) < G.Half + 1 && z > 0.8f) return true;                    // perché sur un échafaudage que l'on ne voit plus
        if (Cut && !_sim.IsDomain && x is > 27 and < 29.5f && y < -GateShape.Deep && z > 0.8f) return true;
        if (y >= 0 || x > G.Half + 1) return false;
        float up = z + 0.8f;                                                                                               // le regard monte de 0,82 m par mètre de recul
        foreach (float plane in new[] { -1f, -5f, -9f })
        {
            float d = plane - y, a = x + d;
            if (d < 0.4f) continue;
            if (MathF.Abs(a) < G.Half - 1)
            {
                float top = Cut ? CutAt : Built(a);
                bool door = _sim.HallEmptied && MathF.Abs(a) < GateShape.GateHalf - 0.6f;
                if (!door && up + 0.816f * d < top) return true;
            }
            else if (a <= -G.Half && _sim.HallGround(a, plane) > up + 0.816f * d) return true;
        }
        float w = G.CourtHalf + 0.7f - x, by = y + w;
        return w > 0.4f && by < -GateShape.Deep && by > G.CourtEnd && up + 0.816f * w < (Cut ? CutAt : _sim.CourtBuilt);
    }

    private float Built(float x) => _sim.BuiltOf(x < 0 ? Math.Clamp((int)((x + G.Half) / (G.Tower / 8)), 0, 7) : Math.Clamp(8 + (int)((x - GateShape.GateHalf) / (G.Tower / 8)), 8, 15));

    // ------------------------------------------------------------------ mise à jour

    public override string? CartoucheAt(Vector2 world)
    {
        if (!_sim.Raised || _giants.Any(g => !_sim.IsDomain && g.Covers(world))) return null;
        var (x, z) = OnFace(world - Position);
        if (z < 0 || MathF.Abs(x) > G.Half || z > (Cut ? CutAt : G.High)) return FlankAt(world - Position) ?? (_sim.IsDomain ? InnerAt(world) : null);
        if (MathF.Abs(x) < GateShape.GateHalf) return null;
        int band = x < 0 ? Math.Clamp((int)((x + G.Half) / (G.Tower / 8)), 0, 7) : Math.Clamp(8 + (int)((x - GateShape.GateHalf) / (G.Tower / 8)), 8, 15);
        if (_sim.RowsDone(band, FaceWork.Carve) == 0 || z < _sim.LineAt(band, FaceWork.Carve) || !_sim.HallEmptied && z < _sim.HallGround(x, 0.5f)) return null;
        return Cartouches.On((_sim.IsDomain ? "ramesseum_" : "louxor_") + _subject, x, z, 0.12f);
    }

    /// <summary>Une façade penche de 7,5 cm par mètre : on retrouve la hauteur, puis la place le long du mur.</summary>
    private static (float X, float Z) OnFace(Vector2 p)
    {
        float z = (p.X / 2 - p.Y) / (TombRenderer.DepthPx + 64 * 0.075f);
        return (p.X / 64 - 0.075f * z, z);
    }

    /// <summary>Le long mur du côté du spectateur, dont l'image se répète : 52 m de planche sur 16,6 m, serrés sur 11 m de haut.</summary>
    private string? FlankAt(Vector2 p)
    {
        float x = G.WallOut, y = x - p.X / 64, z = ((x + y) * 32 - p.Y) / TombRenderer.DepthPx, along = -GateShape.Deep - y;
        float half = (-GateShape.Deep - G.CourtEnd) / 2, end = _sim.IsDomain ? G.WallEnd : G.CourtEnd;
        // Les flancs des pylônes, à chaque bout, sont dans leur propre image.
        if (along < 3 || y < end || _sim.IsDomain && y < G.CourtEnd + 0.5f && y > G.CourtEnd - G.InnerDeep - 0.5f || z < 0 || z > (Cut ? CutAt : G.WallHigh)) return null;
        int k = Math.Min((int)(along / (_sim.IsDomain ? G.WallLong : half)), G.WallBands - 1);
        if (z < _sim.LineAt(GateShape.Rows + k, FaceWork.Carve)) return null;
        float u = _sim.IsDomain ? (along - k * G.WallLong) / 28.5f * 0.826f + k * 0.594f : along / half * 0.826f;
        return Cartouches.On("mur_sud", Mathf.PosMod(u, 1) * 52, z / 11 * 16.6f, 0.15f);
    }

    private string _subject = "";

    private void Show()
    {
        string subject = _sim.Looks("massacre") ? "massacre" : _sim.Looks("offrande") ? "offrande" : "qadech";
        if (subject != _subject)
        {
            _subject = subject;
            _front.SetShaderParameter("taille", Image("pylone_taille_" + subject));
            _front.SetShaderParameter("peint", Image("pylone_peint_" + subject));
        }
        float[] top = new float[GateShape.Rows], carve = new float[GateShape.Rows], paint = new float[GateShape.Rows];
        for (int b = 0; b < GateShape.Rows; b++)
        {
            top[b] = _sim.BuiltOf(b);
            carve[b] = _sim.Raised ? _sim.LineAt(b, FaceWork.Carve) + (_sim.RowsDone(b, FaceWork.Carve) == 0 ? 9 : 0) : 99;
            paint[b] = _sim.Raised ? _sim.LineAt(b, FaceWork.Paint) + (_sim.RowsDone(b, FaceWork.Paint) == 0 ? 9 : 0) : 99;
        }
        _front.SetShaderParameter("sommet", top);
        _front.SetShaderParameter("ligne_taille", carve);
        _front.SetShaderParameter("ligne_peinture", paint);
        _front.SetShaderParameter("porte", !_sim.Raised ? 99f : _sim.HallEmptied ? 0f : _sim.RampAt(-G.Half));
        _front.SetShaderParameter("coupe", Cut ? CutAt : 99f);
        _pylon.Visible = _sim.StonesLaid > 0;
        _flags.Visible = _sim.FacadeDone && !Cut && !_sim.Today;
        foreach (var s in _scaffolds) s.Set();
        foreach (var b in _blocks) b.QueueRedraw();
        foreach (var g in _giants) g.Set();
        if (_sim.IsDomain) ShowDomain(); else _back.QueueRedraw();
        _mass.QueueRedraw();
        _around?.EarthLeft(_sim.EarthBaskets == 0 || _sim.HallEmptied ? 0 : Math.Max(0, _sim.HallGround(-G.Half - 1, -3)) * 0.75f);
    }

    public override void Refresh(double delta)
    {
        _around?.Refresh((float)delta);
        MoveSledges();
        int now = _sim.MonolithsSet;
        if (now < _giants.Count && _sim.Convoy.Phase != HaulPhase.Waiting) _giants[now].Set();
        foreach (var h in _hoists) h.Set();
        if ((_redraw -= (float)delta) > 0 || !_sim.FacadeChanged) return;
        (_redraw, _sim.FacadeChanged) = (0.15f, false);
        Show();
    }

    protected override void Load(Sledge s) => s.Body(0, 0, 3.1f, 1.45f, 0.4f, 1.5f, HallView.Fresh);

    private static readonly Color Ink = new("6b4a2c", 0.6f), Dark = new("3f2817"), Wood = new("8a5f38"), Light = new("bd9058"), Rope = new("d9c08a"), Bricks = new("bd9468");

    private static void Pole(CanvasItem on, Vector2 a, Vector2 b, float w = 9)
    {
        on.DrawLine(a, b, Dark, w + 4);
        on.DrawLine(a, b, Wood, w);
        on.DrawLine(a - new Vector2(w * 0.25f, 0), b - new Vector2(w * 0.25f, 0), Light, w * 0.3f);
    }

    // ------------------------------------------------------------------ la cour, derrière le pylône

    private partial class Backdrop : Node2D
    {
        public GateView View = null!;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        /// <summary>Hauteur d'une colonne de la cour sous son architrave.</summary>
        private const float Shaft = 8.7f;
        private const float Scale = Shaft / HallShape.SmallColumn;

        private void Column(float x, float y, float low, float high)
        {
            high = Math.Min(high, Shaft);
            if (high - low < 0.05f) return;
            bool raw = !View._sim.Raised || View._sim.CourtFill > 0.05f;
            string name = raw ? "colonne_brute" : "colonne_peinte";
            var f = Frame(name);
            var at = P(x, y, 0);
            // On ne garde de l'image que ce qui est entre la terre et la dernière assise.
            float top = high >= Shaft ? f.Position.Y * Scale : -high * TombRenderer.DepthPx, end = low <= 0.02f ? f.End.Y * Scale : -low * TombRenderer.DepthPx + 30;
            float k = Image(name).GetHeight() / (f.Size.Y * Scale);
            DrawTextureRectRegion(Image(name), new Rect2(at.X + f.Position.X * Scale, at.Y + top, f.Size.X * Scale, end - top),
                new Rect2(0, (top - f.Position.Y * Scale) * k, Image(name).GetWidth(), (end - top) * k), raw ? new Color(1, 0.97f, 0.93f) : new Color(0.98f, 0.96f, 0.93f));
        }

        /// <summary>Un portique : la terre du chantier, ses colonnes, puis son toit de dalles.</summary>
        private void Portico(float x, float y, float wide, float deep, (float X, float Y)[] columns, bool roof)
        {
            var sim = View._sim;
            float built = sim.CourtBuilt, fill = sim.CourtFill;
            if (fill > 0.05f)
            {
                // La terre tassée entre les colonnes, tenue par un parement de briques crues dont on voit les lits.
                Masonry.Prism(this, Masonry.Box(x, y, wide, deep), 0, fill, Bricks, TombArt.Ground(0, 0.8f), 3);
                for (float z = 0.45f; z < fill; z += 0.45f) DrawPolyline(new[] { P(x, y + deep, z), P(x + wide, y + deep, z), P(x + wide, y, z) }, new Color("5f4026", 0.45f), 3);
                for (float a = 2.6f; a < wide; a += 2.6f) DrawLine(P(x + a, y + deep, 0), P(x + a, y + deep, fill), new Color("5f4026", 0.3f), 4);
                for (float a = 2.6f; a < deep; a += 2.6f) DrawLine(P(x + wide, y + a, 0), P(x + wide, y + a, fill), new Color("5f4026", 0.3f), 4);
            }
            else BuiltView.Quad(this, P(x, y, 0), P(x + wide, y, 0), P(x + wide, y + deep, 0), P(x, y + deep, 0), new Color(HallView.Shade, built > 9 ? 0.26f : 0.08f), null);
            foreach (var (cx, cy) in columns.OrderBy(c => c.X + c.Y)) Column(cx, cy, fill, built);
            if (sim.Today) { Lintels(x, y, wide, deep); return; }
            if (!roof || built < Shaft + 0.3f) return;
            float top = Math.Min(built, G.WallHigh);
            var foot = Masonry.Box(x, y, wide, deep);
            Masonry.Prism(this, foot, Shaft, top, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
            // L'architrave et ses cartouches, puis les joints des dalles.
            for (float a = x + 0.8f; a < x + wide - 0.8f; a += 1.6f) DrawColoredPolygon(new[] { P(a, y + deep, 9.1f), P(a + 0.9f, y + deep, 9.1f), P(a + 0.9f, y + deep, 9.9f), P(a, y + deep, 9.9f) }, (int)(a * 5) % 2 == 0 ? new Color("2f6f95", 0.7f) : new Color("c9962f", 0.7f));
            for (float a = y + 0.8f; a < y + deep - 0.8f; a += 1.6f) DrawColoredPolygon(new[] { P(x + wide, a, 9.1f), P(x + wide, a + 0.9f, 9.1f), P(x + wide, a + 0.9f, 9.9f), P(x + wide, a, 9.9f) }, (int)(a * 5) % 2 == 0 ? new Color("28607f", 0.7f) : new Color("a97e28", 0.7f));
            if (deep > wide) for (float a = y + 2.4f; a < y + deep; a += 2.4f) DrawLine(P(x, a, top), P(x + wide, a, top), new Color("8a6b42", 0.45f), 4);
            else for (float a = x + 2.4f; a < x + wide; a += 2.4f) DrawLine(P(a, y, top), P(a, y + deep, top), new Color("8a6b42", 0.45f), 4);
        }

        /// <summary>Les dalles du toit sont tombées ; les architraves tiennent encore, avec des manques.</summary>
        private void Lintels(float x, float y, float wide, float deep)
        {
            bool along = deep > wide;
            foreach (float side in new[] { 0.28f, 0.72f })
                for (float a = 0; a < (along ? deep : wide) - 1; a += 4.4f)
                {
                    float long_ = Math.Min(4.4f, (along ? deep : wide) - a);
                    if (((uint)((int)(a * 10 + x * 7 + y * 13 + side * 100)) * 2654435761u >> 8) % 100 < 24) continue;
                    var box = along ? Masonry.Box(x + wide * side - 0.7f, y + a, 1.4f, long_) : Masonry.Box(x + a, y + deep * side - 0.7f, long_, 1.4f);
                    Masonry.Prism(this, box, Shaft, Shaft + 1.3f, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
                }
        }

        public override void _Draw()
        {
            var sim = View._sim;
            float h = G.CourtHalf, end = G.CourtEnd; const float near = -GateShape.Deep;
            bool paved = sim.HallEmptied;
            var c = paved ? new Color("e6cf9f") : new Color("d9bf98");
            var ground = new[] { P(-h, end, 0), P(h, end, 0), P(h, near, 0), P(-h, near, 0) };
            if (sim.StonesLaid > 0)
                DrawPolygon(ground, new[] { c.Darkened(0.10f), c.Darkened(0.05f), c, c.Darkened(0.04f) }, ground.Select(p => p / new Vector2(512, 256)).ToArray(), TombArt.Ground(paved ? 3 : 0, 0.45f));
            if (paved)
            {
                for (float x = -h; x <= h; x += 2) DrawLine(P(x, near, 0), P(x, end, 0), new Color("8a6b42", 0.32f), 3);
                for (float y = near; y >= end; y -= 1.5f) DrawLine(P(-h, y, 0), P(h, y, 0), new Color("8a6b42", 0.26f), 3);
            }
            float built = sim.CourtBuilt;
            if (built > 0)
            {
                var side = Enumerable.Range(0, 12).Select(k => -13.4f - k * 4.4f).ToArray();
                float[] south = { -13.8f, -9.4f, 9.4f, 13.8f };
                bool giants = sim.MonolithsDone && sim.CourtFill <= 0;
                Masonry.Prism(this, Masonry.Box(-G.WallOut, end, 1.5f, -end + near), 0, built, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
                if (paved) DrawColoredPolygon(new[] { P(-h, -56, 1), P(-h, near, 1), P(-h, near, 1.2f), P(-h, -56, 1.2f) }, new Color("b5381f", 0.7f));
                Portico(-h, end, 20.5f, 8.6f, south.Where(x => x < 0).Concat(new[] { -22.8f, -18.6f }).SelectMany(x => new[] { (x, end + 2.6f), (x, end + 6.6f) }).ToArray(), true);
                Portico(5, end, 20.5f, 8.6f, south.Where(x => x > 0).Concat(new[] { 22.8f, 18.6f }).SelectMany(x => new[] { (x, end + 2.6f), (x, end + 6.6f) }).ToArray(), true);
                Portico(-h, end + 8.6f, 8.9f, near - end - 8.6f, side.Take(10).SelectMany(y => new[] { (-22.8f, y), (-18.6f, y) }).ToArray(), true);
                if (giants) foreach (float y in side.Skip(5).Take(5)) Picture(this, "debout_90", P(-17.4f, y + 2.2f, 0), 0.62f);
                Portico(-16.6f, near - 8.6f, 11, 8.6f, new[] { -14.2f, -10f, -5.8f }.SelectMany(x => new[] { (x, near - 2.6f), (x, near - 6.6f) }).ToArray(), false);
                if (giants) foreach (float y in side.Skip(5).Take(5)) Picture(this, "debout_90", P(17.4f, y + 2.2f, 0), 0.62f);
                // Le portique de l'ouest perd son toit quand on ouvre la vue.
                Portico(16.6f, end + 8.6f, 8.9f, near - end - 8.6f, side.Take(10).SelectMany(y => new[] { (22.8f, y), (18.6f, y) }).ToArray(), !View.Cut);
                Shrine();
                RiverWall(View.Cut ? Math.Min(built, CutAt) : built);
            }
            else Shrine();
        }

        /// <summary>Les trois chambres des barques : visibles seulement quand le pylône est coupé.</summary>
        private void Shrine()
        {
            var sim = View._sim;
            bool old = sim.StonesLaid == 0 || sim.Looks("debout"), done = sim.Raised && sim.HallEmptied;
            if (sim.StonesLaid == 0 && sim.Looks("neuf") || !old && !done || !View.Cut && sim.StonesLaid > 200) return;
            int room = sim.Config.Tomb.Rooms.Count - 1;
            var cells = sim.Plan.RoomCells[room].Select(k => sim.Plan.Cells[k]).ToList();
            float x0 = cells.Min(c => c.X) - View._foot.X, x1 = cells.Max(c => c.X) + 1 - View._foot.X, y0 = cells.Min(c => c.Y) - View._foot.Y, y1 = cells.Max(c => c.Y) + 1 - View._foot.Y;
            var stone = sim.Looks("neuf") ? HallView.Stone : new Color("cf9d78");
            float high = View.Cut ? CutAt : 5;
            // Murs du fond d'abord, puis les refends et les murs de devant.
            foreach (var (x, y, w, d) in new[] { (x0 - 0.8f, y0 - 0.8f, x1 - x0 + 1.6f, 0.8f), (x0 - 0.8f, y0, 0.8f, y1 - y0) }.Concat(Enumerable.Range(1, 2).Select(k => (x0 + (x1 - x0) * k / 3 - 0.3f, y0, 0.6f, (y1 - y0) * 0.7f))).Append((x1, y0, 0.8f, y1 - y0)))
                Masonry.Prism(this, Masonry.Box(x, y, w, d), 0, high, stone, null, 3);
        }

        /// <summary>Le mur de la cour qui regarde le Nil : pierre brute, puis la bataille gravée du haut vers le bas.</summary>
        private void RiverWall(float top)
        {
            var sim = View._sim;
            const float near = -GateShape.Deep; float x = G.WallOut, half = (G.CourtEnd + GateShape.Deep) / 2, high = G.WallHigh;
            var tint = new Color(0.90f, 0.84f, 0.81f);
            BuiltView.Quad(this, P(x, near, 0), P(x, G.CourtEnd, 0), P(x + 3, G.CourtEnd - 2, 0), P(x + 3, near, 0), new Color(HallView.Shade, 0.2f), null);
            for (int k = 1; k >= 0; k--)
            {
                float from = near + half * k, to = from + half, u0 = k * 0.826f, u1 = u0 + 0.826f;
                int band = GateShape.Rows + k;
                float carve = sim.Raised ? sim.LineAt(band, FaceWork.Carve) : 99, paint = sim.Raised ? sim.LineAt(band, FaceWork.Paint) : 99;
                void Strip(string state, float a, float b)
                {
                    (a, b) = (Math.Max(a, 0), Math.Min(b, top));
                    if (b - a < 0.02f) return;
                    DrawPolygon(new[] { P(x, from, b), P(x, to, b), P(x, to, a), P(x, from, a) }, new[] { tint, tint, tint, tint }, new[] { new Vector2(u0, 1 - b / high), new Vector2(u1, 1 - b / high), new Vector2(u1, 1 - a / high), new Vector2(u0, 1 - a / high) }, HallView.Image("mur_sud_" + state));
                }
                Strip("brut", 0, carve); Strip("taille", carve, paint); Strip("peint", Math.Max(paint, carve), 99);
            }
            BuiltView.Quad(this, P(x - 1.5f, near, top), P(x, near, top), P(x, G.CourtEnd, top), P(x - 1.5f, G.CourtEnd, top), View.Cut ? HallView.Section : HallView.Stone.Lightened(0.14f), null);
            DrawPolyline(new[] { P(x, near, 0), P(x, near, top), P(x, G.CourtEnd, top), P(x, G.CourtEnd, 0) }, Ink, 5);
        }
    }

    // ------------------------------------------------------------------ la rampe et le dessus du pylône

    private partial class Mass : Node2D
    {
        public GateView View = null!;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tone, Texture2D? grain = null) => BuiltView.Quad(this, a, b, c, d, tone, grain);

        public override void _Draw()
        {
            var sim = View._sim;
            if (sim.StonesLaid == 0) { Trace(); return; }
            float high = View.Cut ? CutAt : sim.BuiltOf(GateShape.Rows - 1);
            // L'ombre de la tour de l'ouest, vers la cour.
            Quad(P(G.Half, 0, 0), P(G.Half + 0.5f * high, -0.45f * high, 0), P(G.Half + 0.5f * high, -GateShape.Deep - 0.45f * high, 0), P(G.Half, -GateShape.Deep, 0), new Color(HallView.Shade, 0.24f));
            Ramp();
            Top();
        }

        /// <summary>Le tracé au sol, avant la première pierre.</summary>
        private void Trace()
        {
            var line = new Color("d9694a", 0.7f);
            foreach (int s in new[] { -1, 1 })
                DrawPolyline(new[] { P(s * GateShape.GateHalf, 0, 0), P(s * G.Half, 0, 0), P(s * G.Half, -GateShape.Deep, 0), P(s * GateShape.GateHalf, -GateShape.Deep, 0), P(s * GateShape.GateHalf, 0, 0) }, line, 5);
            float w = G.WallOut;
            DrawPolyline(new[] { P(-w, -GateShape.Deep, 0), P(-w, G.CourtEnd, 0), P(w, G.CourtEnd, 0), P(w, -GateShape.Deep, 0) }, line, 5);
        }

        /// <summary>La dernière assise posée, qui sert de route.</summary>
        private void Top()
        {
            var sim = View._sim;
            for (int b = 0; b < GateShape.Rows; b++)
            {
                float top = View.Cut ? Math.Min(CutAt, sim.BuiltOf(b)) : sim.BuiltOf(b);
                if (top <= 0 || top >= G.High) continue;
                float i = GateShape.Lean * top, x0 = b == 0 ? -G.Half + i : b == 8 ? 0 : G.BandX(b) - G.Tower / 16, x1 = b == 15 ? G.Half - i : b == 7 ? 0 : G.BandX(b) + G.Tower / 16;
                if (sim.HallEmptied && b == 7) x1 = -2.6f;
                if (sim.HallEmptied && b == 8) x0 = 2.6f;
                float near = -i, far = -GateShape.Deep + i;
                Quad(P(x0, far, top), P(x1, far, top), P(x1, near, top), P(x0, near, top), View.Cut ? HallView.Section.Lightened(0.12f) : HallView.Fresh.Lightened(0.06f + 0.03f * (b % 3)));
                for (float x = x0 + 1.9f; x < x1; x += 1.9f) DrawLine(P(x, near, top), P(x, far, top), new Color("8a5f36", 0.45f), 4);
                for (float y = near - 2; y > far; y -= 2) DrawLine(P(x0, y, top), P(x1, y, top), new Color("8a5f36", 0.45f), 4);
                DrawLine(P(x0, near, top), P(x1, near, top), Ink, 4);
                if (sim.Today)
                {
                    // La tranche d'à côté est plus basse : on voit le cœur de l'ouvrage.
                    float next = View.Cut || b == 7 ? top : b == 15 ? 0 : Math.Min(top, sim.BuiltOf(b + 1));
                    for (float z = next; z < top && b < 15; z += 1) Quad(P(x1, near, z + 1), P(x1, far, z + 1), P(x1, far, z), P(x1, near, z), HallView.Stone.Darkened(0.30f + 0.05f * ((int)z % 3)));
                    continue;
                }
                if (!View.Cut)
                {
                    // Les billes sur la voie des traîneaux.
                    for (float x = x0 + 0.6f; x < x1; x += 1.8f) DrawLine(P(x, GateShape.LaneY + 1.4f, top + 0.05f), P(x, GateShape.LaneY - 1.4f, top + 0.05f), new Color("6e4a2a", 0.75f), 7);
                }
            }
        }

        private void Ramp()
        {
            var sim = View._sim;
            if (sim.EarthBaskets == 0 || sim.HallEmptied) return;
            float start = -G.Half, end = G.RampFoot, far = -GateShape.Deep;
            float Z(float x) => Math.Max(0, sim.RampAt(x));
            float high = Z(start);
            if (high < 0.05f) return;
            var grain = TombArt.Ground(0, 0.8f);
            const float near = -0.3f, foot = 0.9f;
            const int parts = 34;
            // Du pied vers le pylône : plus haut et plus près du spectateur en dernier.
            for (int k = parts - 1; k >= 0; k--)
            {
                float x0 = Mathf.Lerp(start, end, (k + 1) / (float)parts), x1 = Mathf.Lerp(start, end, k / (float)parts), z0 = Z(x0), z1 = Z(x1);
                if (Math.Max(z0, z1) < 0.03f) continue;
                float tone = 1 - ((uint)(k * 2654435761L) % 89) / 89f * 0.06f;
                Quad(P(x0, near, z0), P(x1, near, z1), P(x1, far, z1), P(x0, far, z0), HallView.Earth.Lightened(0.14f) * new Color(tone, tone, tone), grain);
                BuiltView.Quad(this, P(x0, near, z0), P(x1, near, z1), P(x1, foot, 0), P(x0, foot, 0), new[] { Bricks, Bricks, Bricks.Darkened(0.18f), Bricks.Darkened(0.18f) }, grain);
                // Le parement de briques crues : ses lits, et les murs de refend qui affleurent.
                for (float z = 0.45f; z < Math.Max(z0, z1); z += 0.45f)
                {
                    if (z > z0 && z0 >= z1 || z > z1 && z1 >= z0) continue;
                    float a = z <= z0 ? x0 : Mathf.Lerp(x0, x1, (z - z0) / Math.Max(z1 - z0, 0.01f)), b = z <= z1 ? x1 : Mathf.Lerp(x1, x0, (z - z1) / Math.Max(z0 - z1, 0.01f));
                    DrawLine(P(a, Mathf.Lerp(foot, near, z / Math.Max(z0, z)), z), P(b, Mathf.Lerp(foot, near, z / Math.Max(z1, z)), z), new Color("6f4c2c", 0.30f), 3);
                }
                if (k % 3 == 0 && z1 > 0.3f) { DrawLine(P(x1, near, z1), P(x1, far, z1), new Color("7d5834", 0.8f), 12); DrawLine(P(x1, near, z1), P(x1, foot, 0), new Color("6f4c2c", 0.55f), 6); }
            }
            for (float x = end + 1; x < start - 0.5f; x += 1.8f) if (Z(x) > 0.05f) DrawLine(P(x, GateShape.LaneY + 1.4f, Z(x)), P(x, GateShape.LaneY - 1.4f, Z(x)), new Color("6e4a2a", 0.75f), 7);
            if (sim.Looks("leviers") && !sim.Raised && high > 17)
                for (int s = 0; s < 3; s++)                     // piles de bois où l'on hisse les dernières pierres
                    for (int l = 0; l < 6; l++) { float x = start - 3 - s * 4, z = Z(x) + l * 0.3f; if (l % 2 == 0) { Pole(this, P(x - 1, -7, z), P(x + 1, -7, z), 7); Pole(this, P(x - 1, -5.4f, z), P(x + 1, -5.4f, z), 7); } else { Pole(this, P(x - 0.8f, -7.2f, z), P(x - 0.8f, -5.2f, z), 7); Pole(this, P(x + 0.8f, -7.2f, z), P(x + 0.8f, -5.2f, z), 7); } }
            if (!sim.RampSlid) return;
            // Le flanc qui a glissé, repris en briques fraîches, et la coulée à son pied.
            float p0 = -64, p1 = -52;
            Quad(P(p0, near, Z(p0)), P(p1, near, Z(p1)), P(p1 + 1.5f, foot + 0.02f, 0), P(p0 - 1.5f, foot + 0.02f, 0), new Color("d3a673"));
            for (float z = 0.5f; z < Z(p0); z += 0.5f) DrawLine(P(p0 - 1, foot - 0.3f, z), P(p1 + 1, foot - 0.3f, z), new Color("7d5834", 0.7f), 3);
            foreach (var (x, y, r) in new[] { (-62f, 1.8f, 1.5f), (-58f, 2.2f, 2f), (-54f, 1.9f, 1.6f) }) DrawColoredPolygon(Enumerable.Range(0, 16).Select(k => P(x, y, 0.2f) + new Vector2(Mathf.Cos(k * Mathf.Tau / 16) * 90, Mathf.Sin(k * Mathf.Tau / 16) * 45) * r).ToArray(), new Color("b08a5e"));
        }
    }

    /// <summary>Quatre mâts de cèdre et leurs banderoles, dans les rainures du pylône.</summary>
    private partial class Flags : Node2D
    {
        public GateView View = null!;
        public override void _Draw()
        {
            foreach (float x in G.IsDomain ? new[] { -26f, -11f, 11f, 26f } : new[] { -25f, -11f, 11f, 25f })
            {
                Vector2 a = P(x, -0.55f, 0), b = P(x, -0.55f, G.High + 7);
                DrawLine(a, b, Dark, 26);
                DrawLine(a, b, new Color("9b6a3c"), 18);
                DrawLine(a - new Vector2(4, 0), b - new Vector2(4, 0), new Color("c99a60"), 5);
                DrawLine(b, b - new Vector2(0, 40), new Color("e8b93e"), 14);
                Color[] cloth = { new("b5381f"), new("f3ead2"), new("2f7f8f"), new("f3ead2") };
                for (int f = 0; f < 3; f++)
                {
                    // Le vent du nord les pousse vers la cour.
                    Vector2 at = b + new Vector2(0, 26 + f * 92), way = new(250 - f * 24, -46 + f * 10);
                    var top = new List<Vector2>(); var low = new List<Vector2>();
                    for (int k = 0; k <= 8; k++) { float t = k / 8f; var p = at + way * t + new Vector2(0, 16 * Mathf.Sin(t * 7 + x + f)); top.Add(p); low.Insert(0, p + new Vector2(0, 58 * (1 - t * 0.55f))); }
                    var flag = top.Concat(low).ToArray();
                    DrawColoredPolygon(flag, cloth[f]);
                    DrawPolyline(flag.Append(flag[0]).ToArray(), new Color("4a2a18", 0.5f), 3);
                }
            }
        }
    }

    // ------------------------------------------------------------------ échafaudages et pierres

    private partial class Scaffold : Node2D
    {
        public GateView View = null!;
        public int Band;
        private float _is = -1;

        public void Set()
        {
            var sim = View._sim;
            float top = 0;
            int none = G.High - G.TopOf(Band);
            if (sim.Raised && !View.Cut)
                foreach (var kind in new[] { FaceWork.Carve, FaceWork.Paint })
                    if (sim.RowsDone(Band, kind) is var done && done > none && done < G.High) top = Math.Max(top, sim.LineAt(Band, kind) - 1.3f);
            Visible = top > 0.9f;
            if (!Visible || _is == top) return;
            _is = top;
            Position = G.Inner(Band) ? Iso.ToScreen(View._foot.X + G.BandX(Band), View._foot.Y + G.CourtEnd + 0.4f) : G.Wall(Band) ? Iso.ToScreen(View._foot.X + G.WallOut + 0.4f, View._foot.Y + G.WallY(Band)) : Iso.ToScreen(View._foot.X + G.BandX(Band), View._foot.Y + 0.4f);
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawSetTransform(Iso.ToScreen(View._foot.X, View._foot.Y) - Position);
            // Un pas d'échafaudage : (u, v) le long du mur et devant lui.
            if (G.Wall(Band)) for (int k = -3; k <= 3; k++) Bay((u, v, z) => P(G.WallOut + v, G.WallY(Band) - u, z), k * 4f, 2f, 0, k == 3);
            else if (G.Inner(Band)) for (int k = -1; k <= 1; k++) Bay((u, v, z) => P(G.BandX(Band) + u, G.CourtEnd + v, z), k * 2.4f, 1.2f, GateShape.Lean, k == 1);
            else Bay((u, v, z) => P(G.BandX(Band) + u, v, z), 0, 1.875f, GateShape.Lean, false);
        }

        private void Bay(Func<float, float, float, Vector2> at, float mid, float half, float lean, bool last)
        {
            const float front = 2.3f;
            float top = _is, l = mid - half, r = mid + half;
            Pole(this, at(l, front, 0), at(l, front, top + 1.1f), 8);
            if (last) Pole(this, at(r, front, 0), at(r, front, top + 1.1f), 8);
            int deck = 0;
            for (float z = top; z > 0.7f; z -= 2.6f, deck++)
            {
                float back = 0.25f - lean * z;
                if (deck < 2)
                {
                    var plank = new[] { at(l, back, z), at(r, back, z), at(r, front, z), at(l, front, z) };
                    DrawColoredPolygon(plank, new Color("a87a4a"));
                    for (float t = 0.2f; t < 1; t += 0.2f) DrawLine(plank[0].Lerp(plank[3], t), plank[1].Lerp(plank[2], t), new Color(Dark, 0.5f), 2);
                }
                else DrawLine(at(l, back, z), at(l, front, z), Wood, 5);
                Pole(this, at(l, front, z), at(r, front, z), 5);
                DrawCircle(at(l, front, z), 7, Rope);
                if ((deck + Band) % 3 == 0 && z > 2.8f) Pole(this, at(l, front, z - 2.6f), at(r, front, z), 4);
            }
            if (Band % 4 != 1 && !(last && Band >= GateShape.Rows)) return;
            Vector2 a = at(mid, front + 1.3f, 0), b = at(mid, front, top), wide = new(15, 6);
            Pole(this, a - wide, b - wide, 5); Pole(this, a + wide, b + wide, 5);
            int steps = (int)(top / 0.4f);
            for (int s = 1; s < steps; s++) { var m = a.Lerp(b, s / (float)steps); DrawLine(m - wide, m + wide, Light, 4); }
        }
    }

    private partial class Block : Node2D
    {
        public GateView View = null!;
        public int Spot;
        public override void _Draw()
        {
            if (View._sim.Raised) return;
            bool ready = Spot < View._sim.BlocksReady * 2;
            DrawColoredPolygon(new[] { P(-1.5f, -1, 0), P(3, -2.2f, 0), P(3, -0.2f, 0), P(1.7f, 1, 0) }, new Color(HallView.Shade, 0.22f));
            // Équarri : deux blocs empilés. Sinon la masse de carrière, plus grosse et sans arêtes nettes.
            if (ready) { Masonry.Prism(this, Masonry.Box(-1.7f, -0.8f, 3.4f, 1.6f), 0, 1, HallView.Stone, null, 4); Masonry.Prism(this, Masonry.Box(-1.5f, -0.75f, 2.1f, 1.5f), 1, 1.95f, HallView.Stone.Darkened(0.04f), null, 4); }
            else Masonry.Prism(this, Masonry.Box(-1.8f, -1f, 3.6f, 2f), 0, 1.3f, HallView.Fresh.Darkened(0.04f), TombArt.Ground(3, 0.5f), 4, 0.18f);
        }
    }

    // ------------------------------------------------------------------ colosses et obélisques

    /// <summary>Un monolithe : en attente, en route sur son traîneau, qui se redresse, puis debout pour toujours.</summary>
    private partial class Giant : Node2D
    {
        public GateView View = null!;
        public int Index;
        private int _drawn = -1;
        private static readonly int[] Angles = { 0, 12, 25, 40, 55, 72, 90 };
        private Monolith Stone => G.Monoliths[Index];

        public void Set()
        {
            var sim = View._sim;
            bool here = sim.MonolithsSet == Index && sim.Convoy.Phase != HaulPhase.Waiting, set = sim.MonolithsSet > Index;
            Visible = here || set && !G.IsDomain || Stone.Kind == MonolithKind.Obelisk;
            if (sim.Today && (G.IsDomain || Stone.Kind == MonolithKind.Obelisk && Stone.X > 0)) Visible = false; // à Paris ; et le géant du Ramesséum gît dans ses ruines. Au Ramesséum, un roi en place est dessiné avec sa cour
            if (!Visible) return;
            // Un état fixe ne se redessine qu'une fois ; l'obélisque peut se fendre après coup.
            int state = here ? -2 : set ? sim.ObeliskCracked ? 2 : 1 : 0;
            if (state == _drawn && !here) return;
            _drawn = state;
            float x = here ? sim.Convoy.X : set ? Stone.X : GateShape.StockX, y = here ? sim.Convoy.Y : set ? Stone.Y : GateShape.StockY(Index);
            // Un obélisque en route passe devant la rampe qui le porte, jusque sous sa pointe.
            _ahead = here && Stone.Kind == MonolithKind.Obelisk ? 26 * Iso.TileH / 2f : 0;
            Position = Iso.ToScreen(View._foot.X + x, View._foot.Y + y) + new Vector2(0, _ahead);
            if (sim.Today) Material ??= HallView.Old(Stone.Kind == MonolithKind.Obelisk ? 0.5f : 0.35f); // la dorure et les couleurs sont parties
            QueueRedraw();
        }

        /// <summary>Le colosse ou l'obélisque en place cache la façade à cet endroit.</summary>
        public bool Covers(Vector2 world)
        {
            if (!Visible && !G.IsDomain || View._sim.MonolithsSet <= Index) return false;
            var (half, high) = G.IsDomain ? Index == 0 ? (4f, 20f) : (2.7f, 12f) : Stone.Kind switch { MonolithKind.Obelisk => (1.2f, 23f), MonolithKind.Seated => (2.4f, 15.6f), _ => (1.2f, 8.8f) };
            var p = world - View.At(Stone.X, Stone.Y, 0);
            return Math.Abs(p.X) < half * 90 && p.Y < 40 && p.Y > -high * TombRenderer.DepthPx;
        }

        private float _ahead;

        public override void _Draw()
        {
            var sim = View._sim;
            var c = sim.Convoy;
            bool here = sim.MonolithsSet == Index && c.Phase != HaulPhase.Waiting, set = sim.MonolithsSet > Index;
            float share = set ? 1 : here && c.Phase == HaulPhase.Setting ? c.Share : 0;
            if (Stone.Kind == MonolithKind.Obelisk) { DrawSetTransform(new Vector2(0, -_ahead)); Needle(here, share); return; }
            if (G.IsDomain) { Hauled(share, here && c.Phase == HaulPhase.Loaded); return; }
            float high = Stone.Kind == MonolithKind.Seated ? 9 : 6;
            // L'ombre part vers la cour et s'arrête au pied du mur.
            float w = Stone.Kind == MonolithKind.Seated ? 2.5f : 1.2f, run = set ? Math.Min(high * 0.6f, Stone.Y - 0.6f) : 2;
            Shadow(w, run, 0.24f);
            float up = share < 1 ? 0.45f * (1 - Mathf.Clamp((share - 0.85f) / 0.15f, 0, 1)) : 0;
            if (Stone.Kind == MonolithKind.Seated)
            {
                if (up > 0) Runners(-3.6f, 3.6f, 4.4f);
                Picture(this, "assis", P(0, 0, up));
            }
            else
            {
                float a = 90 * Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.55f) / 0.42f, 0, 1));
                int at = Angles.MinBy(k => Math.Abs(k - a));
                if (up > 0) Runners(-0.2f, 10.8f, 2.6f);
                if (at is > 0 and < 90) Prop(at, 1.25f, 9, 1.5f);
                Picture(this, $"debout_{at}", P(0, 0, up));
                if (up > 0) Tied(at, up);
            }
            if (here && c.Phase == HaulPhase.Loaded) Ropes(P(Stone.Kind == MonolithKind.Seated ? -3.6f : -0.3f, 0, 0.6f));
        }

        /// <summary>L'ombre d'un bloc dressé : son pied, étiré vers le sud-ouest et plus étroit au bout.</summary>
        private void Shadow(float half, float run, float dark)
        {
            float end = half * 0.55f;
            DrawColoredPolygon(new[] { P(-half, half, 0), P(-half, -half, 0), P(run - end, -run - end, 0), P(run + end, -run - end, 0), P(run + end, -run + end, 0), P(half, half, 0) }, new Color(HallView.Shade, dark));
        }

        /// <summary>Le traîneau d'un monolithe : deux longs patins et leurs traverses.</summary>
        private void Runners(float from, float to, float wide)
        {
            foreach (float y in new[] { -wide / 2, wide / 2 - 0.35f }) Masonry.Prism(this, Masonry.Box(from, y, to - from, 0.35f), 0, 0.32f, Masonry.Wood, null, 3);
            for (float x = from + 0.5f; x < to; x += 1.8f) Masonry.Prism(this, Masonry.Box(x, -wide / 2, 0.3f, wide), 0.32f, 0.46f, Masonry.Wood.Lightened(0.08f), null, 2);
        }

        /// <summary>Les cordes qui ficellent le colosse couché : elles font le tour du corps, sur une natte, aux jambes, à la taille et aux épaules.</summary>
        private void Tied(float degrees, float up)
        {
            float a = Mathf.DegToRad(degrees), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            // s depuis le dessous du socle, u en travers, y vers le spectateur ; la statue bascule sur l'arête de son socle.
            Vector2 At(float s, float u, float y) => P(1.25f + s * ca - (1.25f - u) * sa, y, up + s * sa + (1.25f - u) * ca);
            foreach (var (s, half, front) in new[] { (2.5f, 0.72f, 0.42f), (4.55f, 0.95f, 0.30f), (6.0f, 1.2f, 0.28f) })
                for (int k = 0; k < 3; k++)
                {
                    float t = s + 0.17f * k;
                    var turn = new[] { At(t, half, front), At(t, -half, front), At(t, -half, -0.75f) };
                    DrawPolyline(turn, new Color("4a331c"), 11, true);
                    DrawPolyline(turn, new Color("d8bd86"), 7, true);
                }
        }

        /// <summary>La pile de bois ou de terre qui soutient ce qui se redresse.</summary>
        private void Prop(float degrees, float pivot, float length, float half)
        {
            float a = Mathf.DegToRad(degrees), reach = length * 0.6f * Mathf.Cos(a), rise = length * 0.6f * Mathf.Sin(a);
            for (float z = 0; z < rise; z += 0.32f)
            {
                float x = pivot + (z + 0.3f) / Mathf.Tan(a);
                if (x > pivot + reach) break;
                Pole(this, P(x, half, z), P(pivot + reach + 0.6f, half, z), 9);
            }
        }

        /// <summary>Quatre cordes, une par file d'hommes, d'épaule en épaule.</summary>
        private void Ropes(Vector2 hook) => Ropes(Enumerable.Repeat(new[] { hook }, 4).ToArray(), Array.Empty<Vector2[]>());

        /// <summary>Une corde par file. Chacune part de son amarre et passe par ses renvois ; les derniers hommes tiennent les cordes de retenue.</summary>
        private void Ropes(Vector2[][] pull, Vector2[][] hold)
        {
            if (View.Shoulder is not { } shoulder) return;
            var sim = View._sim;
            var origin = Position - new Vector2(0, _ahead);
            var men = Enumerable.Range(0, sim.SledgeCount).SelectMany(sim.MenOf).Where(i => sim.Workers.State[i] == WorkerState.InTeam).Select(i => shoulder(i) - origin).ToList();
            int front = hold.Length > 0 ? men.Count - TombSimulation.Holders : men.Count;
            void Line(Vector2 a, Vector2 b, float w) { DrawLine(a, b, new Color("5b4226"), w + 4, true); DrawLine(a, b, new Color("e2ca96"), w, true); }
            void File(Vector2[] path, IEnumerable<Vector2> file)
            {
                for (int k = 1; k < path.Length; k++) Line(path[k - 1], path[k], 8);
                var last = path[^1];
                bool first = true;
                foreach (var to in file)
                {
                    // Un homme encore loin de sa place ne tient rien.
                    if (first || to.DistanceTo(last) < 420) Line(last, to, first ? 8 : 5);
                    (last, first) = (to, false);
                }
            }
            for (int k = 0; k < pull.Length; k++) File(pull[k], men.Take(front).Where((_, i) => i % pull.Length == k));
            for (int k = 0; k < hold.Length; k++) File(hold[k], men.Skip(front).Where((_, i) => i % hold.Length == k));
        }

        // -------------------------------------------------------------- un obélisque

        private const float Wide = 1.25f, Narrow = 0.8f, Body = 20.8f, Tip = GateShape.ObeliskHigh;

        /// <summary>
        /// Le grand prisme de granit, dessiné face par face à l'angle voulu. Couché, sa pointe regarde le Nil. Avec une rampe, il monte le pied
        /// devant, dépasse l'arête, puis bascule autour d'elle ; sans rampe, il pivote sur l'arête de son pied.
        /// </summary>
        private void Needle(bool here, float share)
        {
            var sim = View._sim;
            bool set = sim.MonolithsSet > Index, raising = here && share > 0, climbs = here && sim.ObeliskClimbs;
            var (fx, fz, a) = set ? (Wide, GateShape.ObeliskBase, Mathf.Pi / 2) : climbs ? Hoist.Pose(sim, share) : Flat(share);
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            // s le long de l'aiguille, v depuis la face du dessous, y en travers.
            Vector2 At(float s, float v, float y) => P(fx + s * ca - v * sa, y, fz + s * sa + v * ca);
            float Half(float s) => s <= Body ? Mathf.Lerp(Wide, Narrow, s / Body) : Mathf.Lerp(Narrow, 0.02f, (s - Body) / (Tip - Body));
            if (set) Shadow(1.5f, 11, 0.2f);
            else if (!climbs) BuiltView.Quad(this, P(-1.2f, -1.2f, 0), P(1.3f + Tip * ca, -1.6f, 0), P(1.3f + Tip * ca, 0.9f, 0), P(-1.2f, 1.2f, 0), new Color(HallView.Shade, 0.22f), null);
            if (set || raising && !climbs) Base(set);
            // Le traîneau reste sous l'aiguille tant qu'elle n'a pas basculé.
            if (!set && (climbs ? a < 0.05f : !raising)) Sledge(At);
            if (raising && !climbs) for (float z = 0, top = fz + Tip * 0.35f * sa; z < top; z += 0.34f) Pole(this, P(Mathf.Lerp(Wide, Wide + Tip * 0.35f * ca, Mathf.Clamp((z - fz) / Math.Max(0.1f, top - fz), 0, 1)) + 0.2f, 1.5f, z), P(Wide + Tip * 0.35f * ca + 0.8f, 1.5f, z), 9);
            var image = Image("obelisque");
            const int parts = 8;
            void Side(Func<float, float, Vector2> at, float light)
            {
                // Le fût, par tronçons : l'image ne se tord pas en suivant l'amincissement.
                for (int k = 0; k < parts; k++)
                {
                    float s0 = Body * k / parts, s1 = Body * (k + 1) / parts, u0 = 0.5f * Half(s0) / Wide, u1 = 0.5f * Half(s1) / Wide;
                    var tone = new Color(light, light * 0.98f, light * 0.97f);
                    DrawPolygon(new[] { at(s0, -1), at(s0, 1), at(s1, 1), at(s1, -1) }, new[] { tone, tone, tone, tone }, new[] { new Vector2(0.5f - u0, 1 - s0 / Body), new Vector2(0.5f + u0, 1 - s0 / Body), new Vector2(0.5f + u1, 1 - s1 / Body), new Vector2(0.5f - u1, 1 - s1 / Body) }, image);
                }
                DrawColoredPolygon(new[] { at(Body, -1), at(Body, 1), at(Tip, 0) }, new Color(0.95f * light, 0.77f * light, 0.32f * light));
                DrawPolyline(new[] { at(0, -1), at(Body, -1), at(Tip, 0), at(Body, 1), at(0, 1), at(0, -1) }, new Color("5a2f22", 0.65f), 4);
            }
            // La face tournée vers le Nil et celle du dessus se remplacent quand l'aiguille passe 39 degrés.
            bool nile = sa * 0.6125f > ca * 0.5f;
            if (nile) Side((s, e) => At(s, Wide - Half(s), -e * Half(s)), 0.78f);
            else Side((s, e) => At(s, Wide + Half(s), -e * Half(s)), 1.06f);
            Side((s, e) => At(s, Wide - e * Half(s), Half(s)), 0.97f);
            if (Index == G.Monoliths.Length - 1) Crack(At, Half, sim.ObeliskCracked && (set || share > 0.5f));
            if (!here) return;
            if (climbs) Hoist.Front(this, sim, share, fz);
            if (share >= 0.97f) return;

            // Les cordes font plusieurs tours du fût, sur des nattes qui protègent la gravure, à deux hauteurs près de la pointe et une près du pied.
            void Lash(float s)
            {
                Vector2 Edge(float t, float e, float g) => At(t, nile ? Wide - Half(t) - g : Wide + Half(t) + g, e * Half(t));
                Vector2 Low(float t) => At(t, nile ? Wide + Half(t) : Wide - Half(t), Half(t));
                DrawColoredPolygon(new[] { Low(s - 0.75f), Edge(s - 0.75f, 1, 0.05f), Edge(s + 0.75f, 1, 0.05f), Low(s + 0.75f) }, new Color("b99a62"));
                DrawColoredPolygon(new[] { Edge(s - 0.75f, 1, 0.05f), Edge(s - 0.75f, -1, 0.05f), Edge(s + 0.75f, -1, 0.05f), Edge(s + 0.75f, 1, 0.05f) }, nile ? new Color("8f7344") : new Color("cdb079"));
                for (int k = 0; k < 4; k++)
                {
                    float t = s - 0.48f + 0.32f * k;
                    var turn = new[] { Low(t), Edge(t, 1, 0.12f), Edge(t, -1, 0.12f) };
                    DrawPolyline(turn, new Color("4a331c"), 15); DrawPolyline(turn, new Color("d8bd86"), 10);
                }
            }
            const float high = 17.2f, low = 12.4f, foot = 3.2f;
            Lash(foot); Lash(low); Lash(high);
            // Le départ des cordes : sur la face tournée vers ceux qui tirent.
            Vector2 Grip(float s, float y) => At(s, Wide + Half(s), Mathf.Clamp(y, -Half(s), Half(s)));
            bool tipping = share > 0.14f;
            var pull = new Vector2[TombSimulation.ObeliskRopes][];
            for (int k = 0; k < pull.Length; k++)
            {
                float y = (k % 2 == 0 ? -1 : 1) * (0.35f + 0.42f * (k / 2));
                var grip = tipping ? Grip(k / 2 % 2 == 0 ? high : low, y) : Grip(foot, y);
                pull[k] = climbs ? new[] { grip, Hoist.Roller(sim, share, y) } : raising ? new[] { grip, P(-6, y * 0.3f, 15) } : new[] { grip };
            }
            if (raising && !climbs)
            {
                Vector2 apex = P(-6, 0, 15);
                Pole(this, P(-6, -4.6f, 0), apex, 15); Pole(this, P(-6, 4.6f, 0), apex, 15);
                Pole(this, P(-6, -2.2f, 7.8f), P(-6, 2.2f, 7.8f), 8);
            }
            // Avec les contrepoids, la moitié des cordes portent les filets de pierres.
            var hold = Enumerable.Range(0, TombSimulation.HoldingRopes).Select(k => new[] { At(tipping ? k % 2 == 0 ? high : low : high, nile ? Wide - Half(low) : Wide + Half(low), (k - 1.5f) * 0.45f) }).ToArray();
            Ropes(pull, hold);
        }

        private (float X, float Z, float Angle) Flat(float share) => (Wide, Mathf.Lerp(0.46f, GateShape.ObeliskBase, Mathf.Clamp(share / 0.12f, 0, 1)), Mathf.Pi / 2 * Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.06f) / 0.9f, 0, 1)));

        /// <summary>Le traîneau d'un obélisque : deux longs patins, leurs traverses, et les rondins dessous.</summary>
        private void Sledge(Func<float, float, float, Vector2> at)
        {
            for (float s = -0.6f; s < Tip - 1; s += 1.5f) Pole(this, at(s, -0.42f, -1.9f), at(s, -0.42f, 1.9f), 11);
            foreach (float y in new[] { -1.15f, 1.15f })
            {
                DrawColoredPolygon(new[] { at(-1.4f, -0.3f, y), at(Tip - 1.2f, -0.3f, y), at(Tip - 1.2f, 0, y), at(-1.8f, 0.12f, y) }, Wood);
                DrawPolyline(new[] { at(-1.4f, -0.3f, y), at(Tip - 1.2f, -0.3f, y), at(Tip - 1.2f, 0, y), at(-1.8f, 0.12f, y), at(-1.4f, -0.3f, y) }, Dark, 3);
            }
            for (float s = -0.8f; s < Tip - 1; s += 2.6f) Pole(this, at(s, -0.02f, -1.4f), at(s, -0.02f, 1.4f), 8);
        }

        /// <summary>Le socle : en place dès qu'on approche l'obélisque, caché en partie par ce qui sert à le lever.</summary>
        private void Base(bool set)
        {
            Masonry.Prism(this, Masonry.Box(-1.95f, -1.95f, 3.9f, 3.9f), 0, GateShape.ObeliskBase, new Color("d6a088"), TombArt.Ground(3, 0.5f), 4);
            if (!set) return;
            // Les babouins qui saluent le soleil, sculptés sur les vrais socles.
            for (int k = 0; k < 4; k++)
            {
                float y = 1.96f, x = -1.45f + k * 0.97f;
                DrawColoredPolygon(new[] { P(x - 0.26f, y, 0.15f), P(x + 0.26f, y, 0.15f), P(x + 0.2f, y, 0.85f), P(x, y, 1.18f), P(x - 0.2f, y, 0.85f) }, new Color("a86d57"));
                DrawLine(P(x - 0.18f, y, 0.8f), P(x - 0.3f, y, 1.2f), new Color("a86d57"), 7); DrawLine(P(x + 0.18f, y, 0.8f), P(x + 0.3f, y, 1.2f), new Color("a86d57"), 7);
            }
        }

        /// <summary>La vieille fente de l'obélisque de l'ouest ; ouverte par une secousse, elle est bridée par deux queues-d'aronde.</summary>
        private void Crack(Func<float, float, float, Vector2> at, Func<float, float> half, bool open)
        {
            var line = Enumerable.Range(0, open ? 9 : 5).Select(k => at(k * 0.8f, Wide + 0.25f * Mathf.Sin(k * 2.1f) + 0.1f, half(k * 0.8f))).ToArray();
            DrawPolyline(line, new Color("3a1a12", open ? 0.95f : 0.55f), open ? 8 : 4);
            if (!open || View._sim.MonolithsSet <= Index) return;
            foreach (float s in new[] { 1.6f, 4.2f })
            {
                Vector2 Q(float ds, float dv) => at(s + ds, Wide + dv, half(s));
                DrawColoredPolygon(new[] { Q(-0.3f, -0.6f), Q(-0.1f, 0.05f), Q(0.1f, 0.05f), Q(0.3f, -0.6f) }, Wood);
                DrawColoredPolygon(new[] { Q(-0.1f, 0.05f), Q(-0.3f, 0.7f), Q(0.3f, 0.7f), Q(0.1f, 0.05f) }, Wood);
            }
        }
    }

    // ------------------------------------------------------------------ les rampes d'un obélisque

    /// <summary>
    /// Ce que l'on bâtit pour lever un obélisque, par tranches rangées avec les hommes : la montée côté Nil, la fosse ou le vide au-dessus du
    /// socle, puis, en face, la seconde rampe ou le portique des contrepoids. La fosse est ouverte du côté du spectateur, pour y suivre le sable.
    /// Le tout monte avant l'arrivée de l'obélisque et redescend quand il est debout.
    /// </summary>
    private partial class Hoist : Node2D
    {
        public GateView View = null!;
        public int Slice;
        private const int Behind = 6, Climb = 14;
        public const int Count = Behind + 1 + Climb;
        private const float Half = 2.4f, Top = GateShape.HoistHigh, Crest = GateShape.HoistCrest, Far = GateShape.HoistPit;
        private static readonly Color Brick = new("b98c5f"), Earth = new("cfa873"), Sand = new(1.24f, 1.14f, 0.98f);
        private float _drawn = -1;

        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        /// <summary>Part bâtie : elle monte pendant que l'obélisque quitte le quai, et descend quand il tient debout.</summary>
        private static float Built(TombSimulation sim, float share)
        {
            if (share > 0) return 1 - Mathf.Clamp((share - 0.9f) / 0.09f, 0, 1);
            float x = G.Monoliths[sim.Convoy.Index].X, room = GateShape.StockX - x - GateShape.HoistFoot;
            return Mathf.SmoothStep(0, 1, Mathf.Clamp((GateShape.StockX - sim.Convoy.X) / (room * 0.7f), 0, 1));
        }

        private static float Slope => Mathf.Atan(Top / (GateShape.HoistFoot - Crest));
        private static float Ground(float x) => x >= GateShape.HoistFoot ? 0 : Top * (GateShape.HoistFoot - x) / (GateShape.HoistFoot - Crest);

        /// <summary>Le pied et l'inclinaison de l'obélisque, comptés depuis lui en chemin, depuis son socle ensuite.</summary>
        public static (float X, float Z, float Angle) Pose(TombSimulation sim, float share)
        {
            const float wide = 1.25f, sledge = 0.55f;
            if (share <= 0)
            {
                float at = sim.Convoy.X - G.Monoliths[sim.Convoy.Index].X + Crest, tip = at + GateShape.ObeliskHigh * Mathf.Cos(Slope);
                float z0 = Ground(at), z1 = Ground(tip);
                return (Crest, z0 + sledge, Mathf.Atan2(z1 - z0, tip - at));
            }
            // Il glisse jusqu'à son point d'équilibre, bascule à mesure que le sable ou les contrepoids descendent, puis on l'achève aux cordes.
            float slide = Mathf.SmoothStep(0, 1, Mathf.Clamp(share / 0.18f, 0, 1)), sink = Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.18f) / 0.52f, 0, 1)), last = Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.72f) / 0.14f, 0, 1));
            float a = Mathf.Lerp(Mathf.Lerp(-Slope, Mathf.DegToRad(74), sink), Mathf.Pi / 2, last);
            float gone = GateShape.ObeliskBalance * slide, rest = Mathf.Lerp(gone, (Top - GateShape.ObeliskBase) / Mathf.Sin(Mathf.DegToRad(74)), sink);
            rest = Mathf.Lerp(rest, Top - GateShape.ObeliskBase, last);
            float lift = sledge * (1 - sink);
            return (Mathf.Lerp(Crest, wide, last) - rest * Mathf.Cos(a), Top + lift - rest * Mathf.Sin(a), a);
        }

        /// <summary>Le rouleau par-dessus lequel passent les cordes, de l'autre côté de la fosse.</summary>
        public static Vector2 Roller(TombSimulation sim, float share, float y)
        {
            float back = share > 0 ? 0 : G.Monoliths[sim.Convoy.Index].X - sim.Convoy.X, high = (!sim.Looks("sable") ? Top + 3.6f : Top + 0.55f) * Built(sim, share);
            return P(back + (!sim.Looks("sable") ? -12.2f : Far - 0.5f), y, high + 0.2f);
        }

        /// <summary>Le bord de la fosse, qui suit l'arc décrit par le pied.</summary>
        private static float Bowl(float z) => z < GateShape.ObeliskBase ? -3 : Crest - 0.3f - Mathf.Sqrt(Math.Max(0, 10.6f * 10.6f - (Top - z) * (Top - z)));
        private static float SandAt(float share, float foot) => Math.Min(Top - 0.4f, foot + 0.8f) * (1 - Mathf.Clamp((share - 0.62f) / 0.16f, 0, 1));

        public void Set()
        {
            var sim = View._sim;
            var c = sim.Convoy;
            bool here = sim.ObeliskClimbs && !sim.MonolithsDone && c.Phase != HaulPhase.Waiting && G.Monoliths[c.Index].Kind == MonolithKind.Obelisk;
            Visible = here;
            if (!here) { _drawn = -1; return; }
            float built = Built(sim, c.Share), now = Slice == Behind ? c.Share + c.X : built;
            var stone = G.Monoliths[c.Index];
            // Une tranche se range à son bord caché : les hommes de devant passent devant elle, ceux de derrière sont cachés.
            Position = Iso.ToScreen(View._foot.X + stone.X, View._foot.Y + stone.Y) + new Vector2(0, Ahead);
            if (Mathf.Abs(now - _drawn) < 0.002f) return;
            _drawn = now;
            QueueRedraw();
        }

        private float From => Slice < Behind ? GateShape.HoistEnd + (Far - GateShape.HoistEnd) / Behind * Slice : Slice == Behind ? Far : Crest + (GateShape.HoistFoot - Crest) / Climb * (Slice - Behind - 1);
        private float To => Slice < Behind ? GateShape.HoistEnd + (Far - GateShape.HoistEnd) / Behind * (Slice + 1) : Slice == Behind ? Crest : Crest + (GateShape.HoistFoot - Crest) / Climb * (Slice - Behind);
        private float Ahead => (From + Half) * Iso.TileH / 2;

        public override void _Draw()
        {
            DrawSetTransform(new Vector2(0, -Ahead));
            var sim = View._sim;
            float share = sim.Convoy.Share, built = Built(sim, share);
            if (built < 0.01f) return;
            bool pivot = !sim.Looks("sable");
            if (Slice == Behind) { Pit(sim, share, built, pivot); return; }
            if (Slice < Behind) { if (pivot) { if (Slice == Behind - 1) Portico(share, built); } else Bank(this, From, To, built * Top * (From - GateShape.HoistEnd) / (Far - GateShape.HoistEnd), built * Top * (To - GateShape.HoistEnd) / (Far - GateShape.HoistEnd), built * Top, false); return; }
            Bank(this, From, To, built * Ground(From), built * Ground(To), built * Top, true);
            if (Slice != Behind + 1) return;
            // L'arête : une pierre dure, arrondie et graissée.
            float z = built * Top;
            for (int k = 0; k < 5; k++)
            {
                float a0 = k * 0.3f, a1 = a0 + 0.3f;
                DrawColoredPolygon(new[] { P(Crest + 0.75f * (1 - Mathf.Cos(a0)) * 2, -1.7f, z + 0.5f * Mathf.Sin(a0)), P(Crest + 0.75f * (1 - Mathf.Cos(a1)) * 2, -1.7f, z + 0.5f * Mathf.Sin(a1)), P(Crest + 0.75f * (1 - Mathf.Cos(a1)) * 2, 1.7f, z + 0.5f * Mathf.Sin(a1)), P(Crest + 0.75f * (1 - Mathf.Cos(a0)) * 2, 1.7f, z + 0.5f * Mathf.Sin(a0)) }, new Color("a48f7e").Lightened(0.05f * k));
            }
        }

        /// <summary>Une tranche de rampe : le flanc de briques crues, ses lits, ses chaînages de bois, puis le chemin de terre et de rondins.</summary>
        private static void Bank(CanvasItem on, float x0, float x1, float z0, float z1, float all, bool road)
        {
            BuiltView.Quad(on, P(x0, -Half, z0), P(x1, -Half, z1), P(x1, Half, z1), P(x0, Half, z0), Earth, TombArt.Ground(0, 0.8f));
            BuiltView.Quad(on, P(x0, Half, z0), P(x1, Half, z1), P(x1, Half, 0), P(x0, Half, 0), Brick, TombArt.Ground(0, 0.6f));
            Courses(on, x0, x1, x => Mathf.Lerp(z0, z1, (x - x0) / (x1 - x0)));
            // Un petit parapet de briques de chaque côté du chemin.
            foreach (float y in new[] { -Half, Half - 0.35f })
            {
                BuiltView.Quad(on, P(x0, y, z0 + 0.3f), P(x1, y, z1 + 0.3f), P(x1, y + 0.35f, z1 + 0.3f), P(x0, y + 0.35f, z0 + 0.3f), Brick.Lightened(0.16f), null);
                BuiltView.Quad(on, P(x0, y + 0.35f, z0 + 0.3f), P(x1, y + 0.35f, z1 + 0.3f), P(x1, y + 0.35f, z1), P(x0, y + 0.35f, z0), Brick.Darkened(0.05f), null);
            }
            if (!road) return;
            for (float x = x0 + 0.4f; x < x1; x += 1.2f)
            {
                float z = Mathf.Lerp(z0, z1, (x - x0) / (x1 - x0)) + 0.04f;
                if (z > 0.1f) Pole(on, P(x, -1.9f, z), P(x, 1.9f, z), 7);
            }
        }

        /// <summary>Les lits de briques du flanc tourné vers le spectateur, joints décalés, et un lit de roseaux tous les deux mètres.</summary>
        private static void Courses(CanvasItem on, float x0, float x1, Func<float, float> top)
        {
            const float lit = 0.4f, brick = 0.9f;
            var joint = new Color("6f4c2c", 0.38f);
            float most = Math.Max(top(x0), top(x1));
            for (int k = 1; k * lit < most; k++)
            {
                float z = k * lit, a = x0, b = x1;
                // Où ce lit coupe le chemin en pente.
                while (a < b && (z > top(a))) a += 0.1f;
                while (b > a && (z > top(b))) b -= 0.1f;
                if (b - a < 0.1f) continue;
                on.DrawLine(P(a, Half, z), P(b, Half, z), k % 5 == 0 ? new Color("4f3319", 0.7f) : joint, k % 5 == 0 ? 6 : 3);
                for (float x = Mathf.Ceil(x0 / brick) * brick + (k % 2) * brick / 2; x < b; x += brick)
                    if (x > a) on.DrawLine(P(x, Half, z - lit), P(x, Half, z), joint, 2.5f);
            }
        }

        /// <summary>Le socle qui attend, et l'intérieur de la fosse derrière lui.</summary>
        private void Pit(TombSimulation sim, float share, float built, bool pivot)
        {
            float level = pivot ? 0 : SandAt(share, share > 0 ? Pose(sim, share).Z : Top) * built, high = Top * built;
            if (!pivot)
            {
                var wall = new List<Vector2> { P(Crest, -Half, high) };
                wall.AddRange(Enumerable.Range(0, 13).Select(k => high * (1 - k / 12f)).Select(z => P(Bowl(z), -Half, z)));
                wall.Add(P(Crest, -Half, 0));
                DrawColoredPolygon(wall.ToArray(), Brick.Darkened(0.32f));
                for (int k = 0; k < 12; k++)
                {
                    float z0 = high * (1 - k / 12f), z1 = high * (1 - (k + 1) / 12f);
                    BuiltView.Quad(this, P(Bowl(z0), -Half, z0), P(Bowl(z0), Half, z0), P(Bowl(z1), Half, z1), P(Bowl(z1), -Half, z1), Brick.Darkened(0.12f + 0.012f * k), null);
                }
                BuiltView.Quad(this, P(Far, -Half, high), P(Far, Half, high), P(Bowl(high), Half, high), P(Bowl(high), -Half, high), Earth, null);
            }
            else BuiltView.Quad(this, P(-4, -3, 0), P(Crest, -3, 0), P(Crest, 2, 0), P(-4, 2, 0), new Color(HallView.Shade, 0.3f), null);
            Masonry.Prism(this, Masonry.Box(-1.95f, -1.95f, 3.9f, 3.9f), 0, GateShape.ObeliskBase, new Color("d6a088"), TombArt.Ground(3, 0.5f), 4);
            // La rainure où l'arête du pied vient se caler.
            if (level < GateShape.ObeliskBase) DrawLine(P(1.05f, -1.25f, GateShape.ObeliskBase), P(1.05f, 1.25f, GateShape.ObeliskBase), new Color("5a2f22"), 8);
            if (level > 0.05f) BuiltView.Quad(this, P(Bowl(level), -Half, level), P(Crest, -Half, level), P(Crest, Half, level), P(Bowl(level), Half, level), Sand, TombArt.Ground(0, 0.5f));
            if (!pivot && share <= 0) Cut(this, high, level);
            if (!pivot) Pole(this, P(Far - 0.5f, -Half, high + 0.3f), P(Far - 0.5f, Half, high + 0.3f), 24);
        }

        /// <summary>Devant l'obélisque : la fosse en coupe, son sable et l'orifice par où il s'écoule.</summary>
        public static void Front(CanvasItem on, TombSimulation sim, float share, float foot)
        {
            if (!sim.Looks("sable") || share <= 0) return;
            float built = Built(sim, share), high = Top * built, level = SandAt(share, foot) * built;
            if (built < 0.01f) return;
            Cut(on, high, level);
            // Le sable vidé s'entasse devant, puis on l'emporte.
            float heap = Mathf.Clamp((share - 0.2f) / 0.4f, 0, 1) * built;
            if (heap < 0.05f) return;
            Vector2 At(float t, float r) => P(-1.2f + r * 1.5f * Mathf.Cos(t), Half + 2.4f + r * Mathf.Sin(t), 0);
            var peak = P(-1.2f, Half + 2.4f, 1.7f * heap);
            const int sides = 24;
            for (int k = 0; k < sides; k++)
            {
                float t0 = k * Mathf.Tau / sides, t1 = t0 + Mathf.Tau / sides, light = 0.92f - 0.12f * Mathf.Cos(t0) + 0.05f * Mathf.Sin(t0);
                if (Mathf.Sin(t0) + Mathf.Cos(t0) > -0.9f) on.DrawColoredPolygon(new[] { peak, At(t0, 2.7f * heap), At(t1, 2.7f * heap) }, new Color(0.93f * light, 0.82f * light, 0.60f * light));
            }
        }

        private static void Cut(CanvasItem on, float high, float level)
        {
            const int n = 14;
            for (int k = 0; k < n; k++)
            {
                float z0 = high * k / n, z1 = high * (k + 1) / n;
                BuiltView.Quad(on, P(Far, Half, z1), P(Bowl(z1), Half, z1), P(Bowl(z0), Half, z0), P(Far, Half, z0), Brick, TombArt.Ground(0, 0.6f));
                if (z0 < level && Math.Min(z1, level) is var t) BuiltView.Quad(on, P(Bowl(t), Half, t), P(Crest, Half, t), P(Crest, Half, z0), P(Bowl(z0), Half, z0), Sand.Darkened(0.06f + 0.012f * (n - k)), TombArt.Ground(0, 0.5f));
            }
            for (float z = 0.4f; z < high; z += 0.4f) on.DrawLine(P(Far, Half, z), P(Bowl(z), Half, z), new Color("6f4c2c", 0.4f), 3);
            on.DrawPolyline(Enumerable.Range(0, n + 1).Select(k => high * k / n).Select(z => P(Bowl(z), Half, z)).ToArray(), Dark, 5);
        }

        /// <summary>Le portique de la rampe simple : quatre mâts étrésillonnés, un rouleau graissé, et trois filets de pierres qui descendent.</summary>
        private void Portico(float share, float built)
        {
            const float x0 = -14, x1 = -10.6f, y = 2.7f;
            float high = (Top + 3.6f) * built;
            Pole(this, P(x0, -y, 0), P(x0, -y, high), 20); Pole(this, P(x1, -y, 0), P(x1, -y, high), 20);
            Pole(this, P(x0, -y, 0), P(x1, -y, high * 0.5f), 9); Pole(this, P(x0, -y, high * 0.5f), P(x1, -y, high), 9);
            if (built > 0.99f)
            {
                float drop = Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.18f) / 0.6f, 0, 1));
                foreach (float at in new[] { -1.6f, 0, 1.6f }) Net(-12.3f, at, Mathf.Lerp(high - 3.4f, 1.1f, drop), high);
            }
            Pole(this, P(x0, y, 0), P(x0, y, high), 20); Pole(this, P(x1, y, 0), P(x1, y, high), 20);
            Pole(this, P(x0, y, 0), P(x1, y, high * 0.5f), 9); Pole(this, P(x1, y, 0), P(x0, y, high * 0.5f), 9);
            Pole(this, P(x0, y, high * 0.5f), P(x1, y, high), 9); Pole(this, P(x1, y, high * 0.5f), P(x0, y, high), 9);
            foreach (float z in new[] { high * 0.5f, high }) { Pole(this, P(x0, -y, z), P(x0, y, z), 13); Pole(this, P(x0, y, z), P(x1, y, z), 13); Pole(this, P(x1, -y, z), P(x1, y, z), 13); }
            Pole(this, P(-12.2f, -y - 0.4f, high + 0.15f), P(-12.2f, y + 0.4f, high + 0.15f), 26);
        }

        /// <summary>Un filet plein de pierres, pendu à deux cordes.</summary>
        private void Net(float x, float y, float z, float high)
        {
            Vector2 at = P(x, y, z), up = P(x, y, high);
            foreach (float o in new[] { -14f, 14f }) { DrawLine(at + new Vector2(o * 2, -40), up + new Vector2(o * 0.4f, 0), new Color("5b4226"), 9); DrawLine(at + new Vector2(o * 2, -40), up + new Vector2(o * 0.4f, 0), new Color("d8bd86"), 6); }
            DrawColoredPolygon(Enumerable.Range(0, 18).Select(k => k * Mathf.Tau / 18).Select(t => at + new Vector2(50 * Mathf.Cos(t), 62 * Mathf.Sin(t))).ToArray(), new Color("6e5b45"));
            for (int k = 0; k < 9; k++)
            {
                var c = at + new Vector2((k % 3 - 1) * 28 + (k / 3 % 2) * 7 - 3, (k / 3 - 1) * 34);
                DrawColoredPolygon(Enumerable.Range(0, 7).Select(i => i * Mathf.Tau / 7 + k).Select(t => c + new Vector2(16 * Mathf.Cos(t), 14 * Mathf.Sin(t))).ToArray(), new Color("a89272").Lightened(0.04f * (k % 4)));
            }
            for (int k = -2; k <= 2; k++) { DrawLine(at + new Vector2(k * 22 - 26, -52 + Math.Abs(k) * 10), at + new Vector2(k * 22 + 26, 52 - Math.Abs(k) * 10), new Color("d8bd86"), 3); DrawLine(at + new Vector2(k * 22 + 26, -52 + Math.Abs(k) * 10), at + new Vector2(k * 22 - 26, 52 - Math.Abs(k) * 10), new Color("d8bd86"), 3); }
        }
    }
}
