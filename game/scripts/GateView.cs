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
    private const string Dir = "res://assets/louxor/";
    /// <summary>Hauteur à laquelle la vue de la cour coupe ce qui est du côté du spectateur.</summary>
    private const float CutAt = 1.1f;

    private Backdrop _back = null!;
    private Mass _mass = null!;
    private ShaderMaterial _front = null!;
    private Polygon2D _pylon = null!;
    private Flags _flags = null!;
    private LouxorDecor _around = null!;
    private readonly List<Scaffold> _scaffolds = new();
    private readonly List<Block> _blocks = new();
    private readonly List<Giant> _giants = new();
    private float _redraw;
    private static Dictionary<string, float[]>? _plan;
    private static readonly Dictionary<string, Texture2D> _images = new();

    private GateLook _look;
    public GateLook Look { get => _look; set { if (_look == value) return; _look = value; Show(); } }
    public override bool Outside => Look == GateLook.Front;
    public override void NextLook() => Look = Look == GateLook.Front ? GateLook.Court : GateLook.Front;
    public override void OpenUp() => Look = GateLook.Court;
    /// <summary>On ne coupe le pylône qu'une fois monté : avant, on travaille dessus.</summary>
    internal bool Cut => Look == GateLook.Court && (_sim.Raised || _sim.StonesLaid == 0);

    /// <summary>Rend les images de Louxor quand on quitte le chantier.</summary>
    internal static void Release() => _images.Clear();
    internal static Texture2D Image(string name) => _images.TryGetValue(name, out var t) && IsInstanceValid(t) ? t : _images[name] = GD.Load<Texture2D>($"{Dir}{name}.webp");
    /// <summary>Le rectangle d'une image autour de son pied, en pixels du monde.</summary>
    internal static Rect2 Frame(string name)
    {
        var p = (_plan ??= JsonSerializer.Deserialize<Dictionary<string, float[]>>(Godot.FileAccess.GetFileAsString(Dir + "plan.json"))!)[name];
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
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        Position = Iso.ToScreen(_foot.X, _foot.Y);
        AddChild(_around = new LouxorDecor { Name = "Abords" });
        _around.Init(sim, entities, Position);
        AddChild(_back = new Backdrop { View = this, ZIndex = -20, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        AddChild(_mass = new Mass { View = this, ZIndex = -18, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        _front = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pylone.gdshader") };
        Rect2 raw = Frame("pylone_brut"), done = Frame("pylone_peint_qadech"), all = raw.Merge(done).Grow(4);
        _front.SetShaderParameter("brut", Image("pylone_brut"));
        _front.SetShaderParameter("cadre_brut", new Vector4(raw.Position.X, raw.Position.Y, raw.Size.X, raw.Size.Y));
        _front.SetShaderParameter("cadre", new Vector4(done.Position.X, done.Position.Y, done.Size.X, done.Size.Y));
        AddChild(_pylon = new Polygon2D { Name = "Pylone", Material = _front, ZIndex = -17, Polygon = new[] { all.Position, new Vector2(all.End.X, all.Position.Y), all.End, new Vector2(all.Position.X, all.End.Y) } });
        AddChild(_flags = new Flags { View = this, ZIndex = -16, Visible = false });
        for (int b = 0; b < GateShape.Bands; b++)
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
        for (int m = 0; m < GateShape.Monoliths.Length; m++)
        {
            var g = new Giant { View = this, Index = m, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
            entities.AddChild(g);
            _giants.Add(g);
        }
        Show();
    }

    public override Rect2 Site() => Around((-52, 0, 0), (-33, -5, 26), (33, -10, 24), (36, 4, 0), (64, 18, 0), (-20, 44, 0), (10, 46, 0), (27, -62, 11), (-13.5f, 14, 24));
    public override Rect2 Close() => Look == GateLook.Court ? Around((-27, -66, 12), (27, -66, 12), (27, 0, 0), (-27, 0, 0)) : Around((-33, 0, 0), (-33, -5, 26), (33, -10, 24), (36, 4, 0), (0, 22, 0), (-13.5f, 14, 24));
    /// <summary>La cour seule, vue d'en haut.</summary>
    public Rect2 Court() => Around((-27, -66, 12), (27, -66, 12), (27, -8, 0), (-27, -8, 0));
    /// <summary>Les colosses et les obélisques, de près.</summary>
    public Rect2 Giants() => Around((-28, 4, 9), (28, 4, 9), (-13.5f, 14, 24), (13.5f, 14, 0), (0, 24, 0));

    /// <summary>Quelqu'un derrière le pylône, le mur de la cour ou la rampe.</summary>
    public override bool Hides(float x, float y, float z)
    {
        (x, y) = (x - _foot.X, y - _foot.Y);
        if (Cut && y is > -3 and < 2.3f && MathF.Abs(x) < GateShape.Half + 1 && z > 0.8f) return true;                    // perché sur un échafaudage que l'on ne voit plus
        if (Cut && x is > 27 and < 29.5f && y < -GateShape.Deep && z > 0.8f) return true;
        if (y >= 0 || x > GateShape.Half + 1) return false;
        float up = z + 0.8f;                                                                                               // le regard monte de 0,82 m par mètre de recul
        foreach (float plane in new[] { -1f, -5f, -9f })
        {
            float d = plane - y, a = x + d;
            if (d < 0.4f) continue;
            if (MathF.Abs(a) < GateShape.Half - 1)
            {
                float top = Cut ? CutAt : Built(a);
                bool door = _sim.HallEmptied && MathF.Abs(a) < GateShape.GateHalf - 0.6f;
                if (!door && up + 0.816f * d < top) return true;
            }
            else if (a <= -GateShape.Half && _sim.HallGround(a, plane) > up + 0.816f * d) return true;
        }
        float w = GateShape.CourtHalf + 0.7f - x, by = y + w;
        return w > 0.4f && by is < -GateShape.Deep and > GateShape.CourtEnd && up + 0.816f * w < (Cut ? CutAt : _sim.CourtBuilt);
    }

    private float Built(float x) => _sim.BuiltOf(x < 0 ? Math.Clamp((int)((x + GateShape.Half) / 3.75f), 0, 7) : Math.Clamp(8 + (int)((x - GateShape.GateHalf) / 3.75f), 8, 15));

    // ------------------------------------------------------------------ mise à jour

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
        _front.SetShaderParameter("porte", !_sim.Raised ? 99f : _sim.HallEmptied ? 0f : _sim.RampAt(-GateShape.Half));
        _front.SetShaderParameter("coupe", Cut ? CutAt : 99f);
        _pylon.Visible = _sim.StonesLaid > 0;
        _flags.Visible = _sim.FacadeDone && !Cut;
        foreach (var s in _scaffolds) s.Set();
        foreach (var b in _blocks) b.QueueRedraw();
        foreach (var g in _giants) g.Set();
        _back.QueueRedraw();
        _mass.QueueRedraw();
        _around.EarthLeft(_sim.EarthBaskets == 0 || _sim.HallEmptied ? 0 : Math.Max(0, _sim.HallGround(-GateShape.Half - 1, -3)) * 0.75f);
    }

    public override void Refresh(double delta)
    {
        _around.Refresh((float)delta);
        MoveSledges();
        int now = _sim.MonolithsSet;
        if (now < _giants.Count && _sim.Convoy.Phase != HaulPhase.Waiting) _giants[now].Set();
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
            if (!roof || built < Shaft + 0.3f) return;
            float top = Math.Min(built, GateShape.WallHigh);
            var foot = Masonry.Box(x, y, wide, deep);
            Masonry.Prism(this, foot, Shaft, top, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
            // L'architrave et ses cartouches, puis les joints des dalles.
            for (float a = x + 0.8f; a < x + wide - 0.8f; a += 1.6f) DrawColoredPolygon(new[] { P(a, y + deep, 9.1f), P(a + 0.9f, y + deep, 9.1f), P(a + 0.9f, y + deep, 9.9f), P(a, y + deep, 9.9f) }, (int)(a * 5) % 2 == 0 ? new Color("2f6f95", 0.7f) : new Color("c9962f", 0.7f));
            for (float a = y + 0.8f; a < y + deep - 0.8f; a += 1.6f) DrawColoredPolygon(new[] { P(x + wide, a, 9.1f), P(x + wide, a + 0.9f, 9.1f), P(x + wide, a + 0.9f, 9.9f), P(x + wide, a, 9.9f) }, (int)(a * 5) % 2 == 0 ? new Color("28607f", 0.7f) : new Color("a97e28", 0.7f));
            if (deep > wide) for (float a = y + 2.4f; a < y + deep; a += 2.4f) DrawLine(P(x, a, top), P(x + wide, a, top), new Color("8a6b42", 0.45f), 4);
            else for (float a = x + 2.4f; a < x + wide; a += 2.4f) DrawLine(P(a, y, top), P(a, y + deep, top), new Color("8a6b42", 0.45f), 4);
        }

        public override void _Draw()
        {
            var sim = View._sim;
            const float h = GateShape.CourtHalf, end = GateShape.CourtEnd, near = -GateShape.Deep;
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
                Masonry.Prism(this, Masonry.Box(-GateShape.WallOut, end, 1.5f, -end + near), 0, built, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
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
            const float x = GateShape.WallOut, near = -GateShape.Deep, half = (GateShape.CourtEnd + GateShape.Deep) / 2, high = GateShape.WallHigh;
            var tint = new Color(0.90f, 0.84f, 0.81f);
            BuiltView.Quad(this, P(x, near, 0), P(x, GateShape.CourtEnd, 0), P(x + 3, GateShape.CourtEnd - 2, 0), P(x + 3, near, 0), new Color(HallView.Shade, 0.2f), null);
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
            BuiltView.Quad(this, P(x - 1.5f, near, top), P(x, near, top), P(x, GateShape.CourtEnd, top), P(x - 1.5f, GateShape.CourtEnd, top), View.Cut ? HallView.Section : HallView.Stone.Lightened(0.14f), null);
            DrawPolyline(new[] { P(x, near, 0), P(x, near, top), P(x, GateShape.CourtEnd, top), P(x, GateShape.CourtEnd, 0) }, Ink, 5);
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
            Quad(P(GateShape.Half, 0, 0), P(GateShape.Half + 0.5f * high, -0.45f * high, 0), P(GateShape.Half + 0.5f * high, -GateShape.Deep - 0.45f * high, 0), P(GateShape.Half, -GateShape.Deep, 0), new Color(HallView.Shade, 0.24f));
            Ramp();
            Top();
        }

        /// <summary>Le tracé au sol, avant la première pierre.</summary>
        private void Trace()
        {
            var line = new Color("d9694a", 0.7f);
            foreach (int s in new[] { -1, 1 })
                DrawPolyline(new[] { P(s * GateShape.GateHalf, 0, 0), P(s * GateShape.Half, 0, 0), P(s * GateShape.Half, -GateShape.Deep, 0), P(s * GateShape.GateHalf, -GateShape.Deep, 0), P(s * GateShape.GateHalf, 0, 0) }, line, 5);
            const float w = GateShape.WallOut;
            DrawPolyline(new[] { P(-w, -GateShape.Deep, 0), P(-w, GateShape.CourtEnd, 0), P(w, GateShape.CourtEnd, 0), P(w, -GateShape.Deep, 0) }, line, 5);
        }

        /// <summary>La dernière assise posée, qui sert de route.</summary>
        private void Top()
        {
            var sim = View._sim;
            for (int b = 0; b < GateShape.Rows; b++)
            {
                float top = View.Cut ? Math.Min(CutAt, sim.BuiltOf(b)) : sim.BuiltOf(b);
                if (top <= 0 || top >= GateShape.High) continue;
                float i = GateShape.Lean * top, x0 = b == 0 ? -GateShape.Half + i : b == 8 ? 0 : GateShape.BandX(b) - 1.875f, x1 = b == 15 ? GateShape.Half - i : b == 7 ? 0 : GateShape.BandX(b) + 1.875f;
                if (sim.HallEmptied && b == 7) x1 = -2.6f;
                if (sim.HallEmptied && b == 8) x0 = 2.6f;
                float near = -i, far = -GateShape.Deep + i;
                Quad(P(x0, far, top), P(x1, far, top), P(x1, near, top), P(x0, near, top), View.Cut ? HallView.Section.Lightened(0.12f) : HallView.Fresh.Lightened(0.06f + 0.03f * (b % 3)));
                for (float x = x0 + 1.9f; x < x1; x += 1.9f) DrawLine(P(x, near, top), P(x, far, top), new Color("8a5f36", 0.45f), 4);
                for (float y = near - 2; y > far; y -= 2) DrawLine(P(x0, y, top), P(x1, y, top), new Color("8a5f36", 0.45f), 4);
                DrawLine(P(x0, near, top), P(x1, near, top), Ink, 4);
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
            float start = -GateShape.Half, end = GateShape.RampFoot, far = -GateShape.Deep;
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
            foreach (float x in new[] { -25f, -11f, 11f, 25f })
            {
                Vector2 a = P(x, -0.55f, 0), b = P(x, -0.55f, 31);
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
            int none = GateShape.High - GateShape.TopOf(Band);
            if (sim.Raised && !View.Cut)
                foreach (var kind in new[] { FaceWork.Carve, FaceWork.Paint })
                    if (sim.RowsDone(Band, kind) is var done && done > none && done < GateShape.High) top = Math.Max(top, sim.LineAt(Band, kind) - 1.3f);
            Visible = top > 0.9f;
            if (!Visible || _is == top) return;
            _is = top;
            Position = GateShape.Wall(Band) ? Iso.ToScreen(View._foot.X + GateShape.WallOut + 0.4f, View._foot.Y + GateShape.WallY(Band)) : Iso.ToScreen(View._foot.X + GateShape.BandX(Band), View._foot.Y + 0.4f);
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawSetTransform(Iso.ToScreen(View._foot.X, View._foot.Y) - Position);
            // Un pas d'échafaudage : (u, v) le long du mur et devant lui.
            if (GateShape.Wall(Band)) for (int k = -3; k <= 3; k++) Bay((u, v, z) => P(GateShape.WallOut + v, GateShape.WallY(Band) - u, z), k * 4f, 2f, 0, k == 3);
            else Bay((u, v, z) => P(GateShape.BandX(Band) + u, v, z), 0, 1.875f, GateShape.Lean, false);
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
        private Monolith Stone => GateShape.Monoliths[Index];

        public void Set()
        {
            var sim = View._sim;
            bool here = sim.MonolithsSet == Index && sim.Convoy.Phase != HaulPhase.Waiting, set = sim.MonolithsSet > Index;
            Visible = here || set || Stone.Kind == MonolithKind.Obelisk;
            if (!Visible) return;
            // Un état fixe ne se redessine qu'une fois ; l'obélisque peut se fendre après coup.
            int state = here ? -2 : set ? sim.ObeliskCracked ? 2 : 1 : 0;
            if (state == _drawn && !here) return;
            _drawn = state;
            float x = here ? sim.Convoy.X : set ? Stone.X : GateShape.StockX, y = here ? sim.Convoy.Y : set ? Stone.Y : GateShape.StockY(Index);
            Position = Iso.ToScreen(View._foot.X + x, View._foot.Y + y);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var sim = View._sim;
            var c = sim.Convoy;
            bool here = sim.MonolithsSet == Index && c.Phase != HaulPhase.Waiting, set = sim.MonolithsSet > Index;
            float share = set ? 1 : here && c.Phase == HaulPhase.Setting ? c.Share : 0;
            if (Stone.Kind == MonolithKind.Obelisk) { Needle(here, share); return; }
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
        private void Ropes(Vector2 hook)
        {
            if (View.Shoulder is not { } shoulder) return;
            var sim = View._sim;
            var last = new[] { hook, hook, hook, hook };
            int n = 0;
            for (int t = 0; t < sim.SledgeCount; t++)
                foreach (int i in sim.MenOf(t))
                {
                    if (sim.Workers.State[i] != WorkerState.InTeam) continue;
                    int file = n++ % 4;
                    var to = shoulder(i) - Position;
                    if (n > 4 && to.DistanceTo(last[file]) > 420) { last[file] = to; continue; }
                    DrawLine(last[file], to, new Color("5b4226"), 8);
                    DrawLine(last[file], to, new Color("d8bd86"), 5);
                    last[file] = to;
                }
        }

        // -------------------------------------------------------------- un obélisque

        private const float Wide = 1.25f, Narrow = 0.8f, Body = 20.8f, Tip = GateShape.ObeliskHigh;

        /// <summary>
        /// Le grand prisme de granit. Couché, sa pointe regarde le Nil ; il pivote sur l'arête de son pied. Dessiné face par face, à l'angle voulu.
        /// </summary>
        private void Needle(bool here, float share)
        {
            var sim = View._sim;
            bool set = sim.MonolithsSet > Index;
            float a = set ? Mathf.Pi / 2 : Mathf.Pi / 2 * Mathf.SmoothStep(0, 1, Mathf.Clamp((share - 0.06f) / 0.9f, 0, 1));
            float ground = Mathf.Lerp(0.46f, GateShape.ObeliskBase, set ? 1 : Mathf.Clamp(share / 0.12f, 0, 1));
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            // s le long de l'aiguille, v depuis la face du dessous, y en travers.
            Vector2 At(float s, float v, float y) => P(Wide + s * ca - v * sa, y, ground + s * sa + v * ca);
            float Half(float s) => s <= Body ? Mathf.Lerp(Wide, Narrow, s / Body) : Mathf.Lerp(Narrow, 0.02f, (s - Body) / (Tip - Body));
            if (!set) BuiltView.Quad(this, P(-1.2f, -1.2f, 0), P(1.3f + Tip * ca, -1.6f, 0), P(1.3f + Tip * ca, 0.9f, 0), P(-1.2f, 1.2f, 0), new Color(HallView.Shade, 0.22f), null);
            else Shadow(1.5f, 11, 0.2f);
            bool raising = here && share > 0;
            if (raising || set) Base(set);
            if (!set && !raising) Runners(1.3f, Tip + 1, 3f);
            if (raising) Machine(share, a, ground, At);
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
            if (sa * 0.6125f > ca * 0.5f) Side((s, e) => At(s, Wide - Half(s), -e * Half(s)), 0.78f);
            else Side((s, e) => At(s, Wide + Half(s), -e * Half(s)), 1.06f);
            Side((s, e) => At(s, Wide - e * Half(s), Half(s)), 0.97f);
            if (Index == GateShape.Monoliths.Length - 1) Crack(At, Half, sim.ObeliskCracked && (set || share > 0.5f));
            if (!here) return;
            bool frame = raising && sim.Looks("chevre");
            var hook = raising ? At(Body * 0.86f, Wide, 0) : P(1, 0, 0.8f);
            if (frame)
            {
                Vector2 apex = P(-6, 0, 15);
                Pole(this, P(-6, -4.6f, 0), apex, 15); Pole(this, P(-6, 4.6f, 0), apex, 15);
                Pole(this, P(-6, -2.2f, 7.8f), P(-6, 2.2f, 7.8f), 8);
                for (int k = 0; k < 4; k++) { var o = new Vector2(k * 5 - 8, 0); DrawLine(hook + o, apex + o, new Color("5b4226"), 7); DrawLine(hook + o, apex + o, new Color("d8bd86"), 4); }
                hook = apex;
            }
            if (share < 0.97f) Ropes(hook);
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

        /// <summary>Ce que le joueur a choisi pour lever : la rampe et sa fosse de sable, le remblai, ou les mâts.</summary>
        private void Machine(float share, float a, float ground, Func<float, float, float, Vector2> at)
        {
            var sim = View._sim;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a), reach = sim.Looks("chevre") ? 0.35f : 0.62f;
            float x0 = Wide, x1 = Wide + Tip * reach * ca, z1 = ground + Tip * reach * sa;
            if (sim.Looks("sable"))
            {
                // La rampe de terre, puis la fosse de brique dont le sable descend.
                float foot = x1 + 1.5f + 0.75f * z1;
                BuiltView.Quad(this, P(x1, 1.6f, z1), P(foot, 2.2f, 0), P(foot, -2.2f, 0), P(x1, -1.6f, z1), Bricks.Darkened(0.14f), TombArt.Ground(0, 0.8f));
                for (float t = 0.08f; t < 1; t += 0.45f / Math.Max(1, z1)) DrawLine(P(Mathf.Lerp(foot, x1, t), 2.1f, z1 * t), P(Mathf.Lerp(foot, x1, t), -2.1f, z1 * t), new Color("6f4c2c", 0.4f), 4);
                BuiltView.Quad(this, P(x0, 1.6f, ground), P(x1, 1.6f, z1), P(foot, 2.2f, 0), P(x0, 2.2f, 0), Bricks, TombArt.Ground(0, 0.8f));
                for (float z = 0.45f; z < z1; z += 0.45f) DrawLine(P(Mathf.Lerp(x0, x1, Mathf.Clamp((z - ground) / Math.Max(0.1f, z1 - ground), 0, 1)), 1.9f, z), P(Mathf.Lerp(foot, x1, z / z1), 1.9f, z), new Color("6f4c2c", 0.35f), 3);
                float sand = 3.2f * (1 - share);
                if (sand > 0.2f)
                {
                    Masonry.Prism(this, Masonry.Box(-3.2f, -2.6f, 0.5f, 5.2f), 0, 3.4f, Bricks, null, 3);
                    Masonry.Prism(this, Masonry.Box(-2.7f, -2.1f, 4, 4.2f), 0, sand, new Color("ecd6a4"), null, 0);
                    Masonry.Prism(this, Masonry.Box(-3.2f, 2.1f, 4.6f, 0.5f), 0, 2.2f, Bricks, null, 3);
                }
                return;
            }
            if (sim.Looks("cales"))
            {
                // Remblai et rondins, rang après rang, sous la pointe que l'on soulève.
                BuiltView.Quad(this, P(x0 + 1, 1.7f, ground), P(x1, 1.7f, z1), P(x1 + 2.6f, 2.1f, 0), P(x0 + 1, 2.1f, 0), Bricks.Darkened(0.05f), TombArt.Ground(0, 0.8f));
                BuiltView.Quad(this, P(x1, 1.7f, z1), P(x1 + 2.6f, 2.1f, 0), P(x1 + 2.6f, -2.1f, 0), P(x1, -1.7f, z1), Bricks.Darkened(0.2f), TombArt.Ground(0, 0.8f));
                for (float z = 0.5f; z < z1; z += 0.62f) Pole(this, P(Mathf.Lerp(x0 + 1, x1, Mathf.Clamp((z - ground) / Math.Max(0.1f, z1 - ground), 0, 1)), 1.95f, z), P(x1 + 2.4f * (1 - z / Math.Max(z1, 0.1f)), 1.95f, z), 8);
                for (int k = 0; k < 5; k++) { var tip = at(Tip * (0.45f + 0.11f * k), 0, 1.4f); Pole(this, tip - new Vector2(20, -8), tip + new Vector2(120, 104), 7); }
                return;
            }
            for (float z = 0; z < z1; z += 0.34f) Pole(this, P(Mathf.Lerp(x0, x1, Mathf.Clamp((z - ground) / Math.Max(0.1f, z1 - ground), 0, 1)) + 0.2f, 1.5f, z), P(x1 + 0.8f, 1.5f, z), 9);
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
}
