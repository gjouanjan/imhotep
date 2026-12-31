using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Le Ramesséum derrière son premier pylône : deux cours, la salle aux quarante-huit colonnes, le sanctuaire, le palais de brique, les magasins
/// voûtés et l'enceinte. Chaque morceau est un nœud qui ne se redessine que si son avancement change ; ils sont ajoutés du plus lointain au
/// plus proche. Plan d'après C. Leblanc et G. Lecuyot ; hauteurs, palais, chapelles et enceinte simplifiés (docs/conception/ramesseum.md).
/// </summary>
public partial class GateView
{
    private const float Roof1 = 8.2f, Ends = -169, HallHalf = 19.8f, HallFrom = -103, HallTo = -133, Fence = 77, FenceEnd = -206, FenceHigh = 6.5f;
    private static readonly Color Clay = new("c98d63"), ClayDark = new("8a573a"), Lime = new("ecd9ae"), Plaster = new(1.07f, 1.03f, 0.95f), Seam = new("5f3d26", 0.34f), Sky = new("2b4a78");
    private readonly List<Part> _parts = new();
    private ShaderMaterial _inner = null!;
    private Polygon2D _innerFace = null!;

    /// <summary>Un morceau du temple : son état tient en une valeur, et il ne se redessine que lorsqu'elle change.</summary>
    private partial class Part : Node2D
    {
        public Func<object> State = null!;
        public Action<Part> Paint = null!;
        private object? _was;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;
        public void Check() { var now = State(); if (now.Equals(_was)) return; _was = now; QueueRedraw(); }
        public override void _Draw() => Paint(this);
    }

    private void Piece(Func<object> state, Action<Part> paint, int layer = -20)
    {
        var p = new Part { State = state, Paint = paint, ZIndex = layer, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        AddChild(p);
        _parts.Add(p);
    }

    private static float Step(float v) => MathF.Round(v * 4) / 4;
    private float Rear => _sim.StonesLaid == 0 ? 0 : _sim.RearShare;
    private bool Paved => _sim.HallEmptied;
    private bool Painted => _sim.Raised && _sim.MonolithsDone;
    /// <summary>Hauteur d'un mur proche du spectateur : la vue de la cour l'abaisse.</summary>
    private float Near(float high) => Cut ? Math.Min(high, CutAt) : high;

    private void BuildDomain()
    {
        // Le fond, l'enceinte et les magasins du sud, puis le palais.
        Piece(() => (Step(Wall0High), _sim.StonesLaid > 0), p => Rampart(p, true));
        var stores = _sim.Magazines;
        for (int k = stores.Length - 1; k >= stores.Length / 2; k--) Store(k, -20);
        Piece(() => (Step(Rear * 8), Paved), Palace);
        Piece(() => (Step(Rear * 40), Paved, Painted), Sanctuary);
        Piece(() => (Step(Rear * 40), Paved, Painted, Cut), Hall);
        Piece(() => (Step(Rear * 40), Step(_sim.CourtBuilt), Paved, _sim.StonesLaid > 0), Floors);
        Piece(() => (_sim.MonolithsSet, _sim.Convoying, _sim.Looks("argile") || _sim.Looks("rondins") || _sim.Looks("traverses")), Track);
        Piece(() => (Step(Rear * 40), Paved, Painted, _sim.MonolithsSet, Cut), SecondCourt);
        (_innerFace, _inner) = Facing("second", "offrande", G.WallOut, (G.WallOut - GateShape.GateHalf) / (G.InnerBands / 2f), G.InnerBands);
        _inner.SetShaderParameter("taille", Image("second_taille_offrande"));
        _inner.SetShaderParameter("peint", Image("second_peint_offrande"));
        _inner.SetShaderParameter("porte", 0f);
        (_innerFace.ZIndex, _innerFace.Position) = (-20, P(0, G.CourtEnd, 0));
        Piece(() => Step(Rear * 40), InnerTop);
        AddChild(_innerFace);
        Piece(() => (Step(_sim.CourtBuilt), Step(_sim.CourtFill), _sim.MonolithsSet, _sim.GiantCracked, Paved, Painted, Cut), FirstCourt);
        Piece(() => (Step(_sim.CourtBuilt), Step(Rear * 40), _sim.GapOpen, _sim.RearGapOpen, Cut, Lines()), NorthWall);
        Piece(() => (Step(Queens * 24), QueensPainted, Cut), QueensTemple);
        // Au nord, tout est plus près du spectateur que le pylône.
        for (int k = stores.Length / 2 - 1; k >= 0; k--) Store(k, -15);
        Piece(() => (Step(Wall0High), Paved && _sim.StoresDone), p => Rampart(p, false), -15);
    }

    /// <summary>Le second pylône, au fond de la première cour.</summary>
    private string? InnerAt(Vector2 world)
    {
        var (x, z) = OnFace(world - At(0, G.CourtEnd, 0));
        if (z < 0 || z > G.InnerHigh || MathF.Abs(x) > G.WallOut || MathF.Abs(x) < GateShape.GateHalf || _giants.Any(g => g.Covers(world))) return null;
        int half = G.InnerBands / 2, band = Math.Clamp((int)((MathF.Abs(x) - GateShape.GateHalf) / ((G.WallOut - GateShape.GateHalf) / half)), 0, half - 1);
        band = GateShape.Rows + G.WallBands + (x < 0 ? half - 1 - band : half + band);
        return z < _sim.LineAt(band, FaceWork.Carve) ? null : Cartouches.On("ramesseum_offrande", x, z, 0.12f);
    }

    private float Wall0High => FenceHigh * Math.Clamp(_sim.StoreShare * 1.35f - 0.1f, 0, 1);
    private int Lines()
    {
        int sum = 0;
        for (int b = GateShape.Rows; b < GateShape.Rows + G.WallBands; b++) sum += _sim.RowsDone(b, FaceWork.Carve) * 100 + _sim.RowsDone(b, FaceWork.Paint);
        return sum + (_sim.Raised ? 1 : 0);
    }

    private void ShowDomain()
    {
        foreach (var p in _parts) p.Check();
        if (_sim.Today) return;
        Solids();
        float high = Math.Min(G.InnerHigh, MathF.Floor(Rear * (G.InnerHigh + 1)));
        float[] top = new float[GateShape.Rows], carve = new float[GateShape.Rows], paint = new float[GateShape.Rows];
        for (int k = 0; k < G.InnerBands; k++)
        {
            int b = GateShape.Rows + G.WallBands + k;
            top[k] = high;
            carve[k] = _sim.Raised ? _sim.LineAt(b, FaceWork.Carve) + (_sim.RowsDone(b, FaceWork.Carve) <= G.High - G.InnerHigh ? 9 : 0) : 99;
            paint[k] = _sim.Raised ? _sim.LineAt(b, FaceWork.Paint) + (_sim.RowsDone(b, FaceWork.Paint) <= G.High - G.InnerHigh ? 9 : 0) : 99;
        }
        _inner.SetShaderParameter("sommet", top);
        _inner.SetShaderParameter("ligne_taille", carve);
        _inner.SetShaderParameter("ligne_peinture", paint);
        _innerFace.Visible = high > 0;
    }

    private Rect2 DomainSite() => Around((-96, 0, 0), (-Fence, FenceEnd, 8), (Fence, FenceEnd, 8), (92, 30, 0), (20, 104, 0), (-34, -5, 26));
    private Rect2 DomainClose() => Cut ? Around((-30, Ends, 10), (30, Ends, 10), (30, 0, 0), (-30, 0, 0)) : Around((-35, 0, 0), (-35, -5, 27), (-44, -178, 8), (69, -178, 6), (69, -56, 0), (36, 4, 0), (0, 20, 0));
    private Rect2 DomainCourt() => Around((-30, -103, 14), (30, -103, 12), (30, -10, 0), (-30, -10, 0));
    private Rect2 DomainGiants() => Around((-20, -46, 17), (17, -46, 9), (20, -20, 0), (-22, -28, 0));

    /// <summary>Tout ce qui est plein et peut cacher quelqu'un : coin, dimensions, hauteur.</summary>
    private readonly List<(float X0, float Y0, float X1, float Y1, float High)> _solids = new();

    private void Solids()
    {
        _solids.Clear();
        void Add(float x, float y, float wide, float deep, float high) { if (high > 1) _solids.Add((x, y, x + wide, y + deep, high)); }
        float court = _sim.StonesLaid == 0 ? 0 : _sim.CourtBuilt, r = Rear, rear = r * G.WallHigh, x = G.WallOut - 2.5f, roof = Roof1 + 1.4f;
        void East(float from, float to, float high) => Add(x, from, 2.5f, to - from, Near(high));
        if (_sim.GapOpen) { East(G.CourtEnd, -51.5f, court); East(-35.5f, -GateShape.Deep, court); } else { East(G.CourtEnd, -39.2f, court); East(-35.8f, -GateShape.Deep, court); }
        if (_sim.RearGapOpen) { East(G.WallEnd, -93, rear); East(-77, G.CourtEnd - 5, rear); } else { East(G.WallEnd, -81.7f, rear); East(-78.3f, G.CourtEnd - 5, rear); }
        Add(-G.WallOut, HallFrom, 2.5f, -HallFrom + G.CourtEnd, rear); Add(-G.WallOut, G.CourtEnd, 2.5f, -G.CourtEnd - GateShape.Deep, court);
        float inner = Math.Min(G.InnerHigh, r * (G.InnerHigh + 1));
        Add(-G.WallOut, G.CourtEnd - 5, G.WallOut - 3, 5, inner); Add(3, G.CourtEnd - 5, G.WallOut - 3, 5, inner);
        if (Queens > 0)
        {
            float q = Queens * QueensHigh;
            Add(QueensX, HallTo, QueensWide, QueensDoors - HallTo, Near(q));
            if (!Cut) Add(QueensX, QueensDoors, QueensWide, 4.6f, Queens < 1 ? 0 : 5.2f);
            Add(QueensX + QueensWide - 1, QueensDoors, 1, QueensFront - QueensDoors, Near(Math.Min(q, QueensWall + 0.2f)));
            // Un peu plus épais que le mur : sinon un homme arrêté juste derrière se verrait au travers.
            Add(QueensX, QueensFront - 1.6f, 4, 2, Near(Math.Min(q, QueensWall + 0.2f))); Add(QueensX + 7, QueensFront - 1.6f, 4, 2, Near(Math.Min(q, QueensWall + 0.2f)));
        }
        // Les portiques, terre ou toit.
        float bank = Math.Max(_sim.CourtFill, court > roof ? roof : 0);
        Add(-26.5f, G.CourtEnd, 9, 43, bank);
        if (!Cut) { if (_sim.GapOpen) { Add(21.6f, G.CourtEnd, 4.9f, 1.5f, bank); Add(21.6f, -35.5f, 4.9f, 25.5f, bank); } else Add(21.6f, G.CourtEnd, 4.9f, 43, bank); }
        if (r > 0.95f)
        {
            Add(-26.5f, HallFrom + 1.2f, 53, 9, roof); Add(-26.5f, -92.4f, 8.9f, 29, roof); if (!Cut) Add(17.6f, -92.4f, 8.9f, 29, roof);
            Add(-26.5f, -64.6f, 23.5f, 6.6f, roof); Add(3, -64.6f, 23.5f, 6.6f, roof);
        }
        // La grande salle : ses murs, puis son toit.
        if (r >= 0.98f && !Cut) Add(-HallHalf, HallTo, 2 * HallHalf, 30, 9.4f);
        else { Add(-HallHalf, HallTo - 1, 2 * HallHalf, 1.2f, Math.Min(9, r * 12)); Add(2.4f, HallFrom, HallHalf + 4.6f, 1.2f, Near(Math.Min(9, r * 12))); Add(-HallHalf - 7, HallFrom, HallHalf + 4.6f, 1.2f, Near(Math.Min(9, r * 12))); }
        Add(-G.WallOut, HallTo, G.WallOut - HallHalf, 30, Math.Min(7.5f, r * 10)); Add(HallHalf, HallTo, 6.7f, 30, Near(Math.Min(7.5f, r * 10)));
        Add(-27.5f, -166, 55, 33, Math.Min(7, r * 9)); Add(-15, Ends, 30, 36, Math.Min(8, r * 11));
        if (r > 0.2f) Add(-58, -51, 29, 36, 6 * Math.Min(1, (r - 0.2f) / 0.75f));
        for (int k = 0; k < _sim.Magazines.Length; k++)
        {
            var m = _sim.Magazines[k];
            float share = _sim.MagazineShare(k);
            Add(m.X, m.Y, m.Long, m.Wide, share < TombSimulation.WallsShare ? GateShape.MagazineWall * share / TombSimulation.WallsShare : 3.9f);
        }
        float wall = Wall0High;
        Add(Fence - 1.3f, FenceEnd, 2.6f, 200, wall); Add(-Fence - 1.3f, FenceEnd, 2.6f, 191, wall); Add(-Fence, FenceEnd - 1.3f, 2 * Fence, 2.6f, wall);
        if (Paved && _sim.StoresDone) { Add(G.Half, -7, 5.5f, 2.6f, wall); Add(43.8f, -7, Fence - 46, 2.6f, wall); }
    }

    /// <summary>Quelqu'un derrière un volume : l'œil recule en diagonale et monte de 0,816 m par mètre.</summary>
    private bool DomainHides(float x, float y, float z)
    {
        float up = z + 0.8f;
        foreach (var s in _solids)
        {
            float from = Math.Max(s.X0 - x, s.Y0 - y), to = Math.Min(s.X1 - x, s.Y1 - y);
            if (to < 0.3f || from > to) continue;
            if (from < 0.3f) { if (z < s.High - 1.2f && from < 0) return z < 0.5f && s.High > 3.5f; continue; }     // dedans : sous un toit, ou sur ses murs
            if (up + 0.816f * from < s.High) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ volumes communs

    /// <summary>Un mur de grès : ses assises paraissent une à une.</summary>
    private static void Stoned(CanvasItem on, float x, float y, float wide, float deep, float low, float high, Color? stone = null, bool stones = true, float slope = 0)
    {
        if (high - low < 0.05f) return;
        var foot = Masonry.Box(x, y, wide, deep);
        Masonry.Prism(on, foot, low, high, stone ?? HallView.Stone, TombArt.Ground(3, 0.45f), 4, slope);
        if (stones && high - low > 0.9f) Masonry.Stones(on, foot, low, high, 1.1f, 2.6f, slope, 2.5f, 0.06f);
    }

    /// <summary>La corniche peinte au-dessus d'une face tournée vers +y, puis vers +x.</summary>
    private static void Cornice(CanvasItem on, float x, float y, float wide, float deep, float high, bool painted)
    {
        Color Tone(int k) => !painted ? HallView.Stone.Lightened(0.05f * (k % 2)) : (k % 4) switch { 0 => new Color("2f7f8f"), 2 => new Color("b5452c"), _ => new Color("efe0bb") };
        int n = Math.Max(1, (int)(wide / 0.9f)), m = Math.Max(1, (int)(deep / 0.9f));
        float far = y + deep, side = x + wide;
        for (int k = 0; k < n; k++) on.DrawColoredPolygon(new[] { P(x + wide * k / n, far, high - 1), P(x + wide * (k + 1) / n, far, high - 1), P(x + wide * (k + 1) / n, far + 0.4f, high), P(x + wide * k / n, far + 0.4f, high) }, Tone(k));
        for (int k = 0; k < m; k++) on.DrawColoredPolygon(new[] { P(side, y + deep * k / m, high - 1), P(side, y + deep * (k + 1) / m, high - 1), P(side + 0.4f, y + deep * (k + 1) / m, high), P(side + 0.4f, y + deep * k / m, high) }, Tone(k).Darkened(0.2f));
        on.DrawPolyline(new[] { P(x, far + 0.4f, high), P(side + 0.4f, far + 0.4f, high), P(side + 0.4f, y, high) }, new Color("7a5a34", 0.7f), 4);
    }

    private static void Slabs(CanvasItem on, float x, float y, float wide, float deep, float low, float high, bool painted)
    {
        Masonry.Prism(on, Masonry.Box(x, y, wide, deep), low, high, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
        if (deep > wide) for (float a = y + 2.4f; a < y + deep; a += 2.4f) on.DrawLine(P(x, a, high), P(x + wide, a, high), new Color("8a6b42", 0.4f), 4);
        else for (float a = x + 2.4f; a < x + wide; a += 2.4f) on.DrawLine(P(a, y, high), P(a, y + deep, high), new Color("8a6b42", 0.4f), 4);
        if (!painted) return;
        // Cartouches bleus et jaunes sur l'architrave.
        float l = low + 0.2f, h = low + 0.95f;
        for (float a = x + 0.7f; a < x + wide - 1; a += 1.6f) on.DrawColoredPolygon(new[] { P(a, y + deep, l), P(a + 0.9f, y + deep, l), P(a + 0.9f, y + deep, h), P(a, y + deep, h) }, (int)MathF.Floor(a * 5) % 2 == 0 ? new Color("2f6f95", 0.7f) : new Color("c9962f", 0.7f));
        for (float a = y + 0.7f; a < y + deep - 1; a += 1.6f) on.DrawColoredPolygon(new[] { P(x + wide, a, l), P(x + wide, a + 0.9f, l), P(x + wide, a + 0.9f, h), P(x + wide, a, h) }, (int)MathF.Floor(a * 5) % 2 == 0 ? new Color("28607f", 0.7f) : new Color("a97e28", 0.7f));
    }

    /// <summary>Une colonne : on n'en montre que ce qui sort de la terre et ce qui est déjà posé.</summary>
    private static void Shaft(CanvasItem on, float x, float y, float low, float built, float full, bool raw, bool open = false)
    {
        built = Math.Min(built, full);
        if (built - low < 0.05f) return;
        string name = open ? "grande" : raw ? "colonne_brute" : "colonne_peinte";
        float scale = full / (open ? HallShape.GreatColumn : HallShape.SmallColumn);
        var f = Frame(name);
        var at = P(x, y, 0);
        float top = built >= full ? f.Position.Y * scale : -built * TombRenderer.DepthPx, end = low <= 0.02f ? f.End.Y * scale : -low * TombRenderer.DepthPx + 30;
        float k = Image(name).GetHeight() / (f.Size.Y * scale);
        on.DrawTextureRectRegion(Image(name), new Rect2(at.X + f.Position.X * scale, at.Y + top, f.Size.X * scale, end - top), new Rect2(0, (top - f.Position.Y * scale) * k, Image(name).GetWidth(), (end - top) * k), raw ? new Color(1, 0.96f, 0.90f) : new Color(0.98f, 0.96f, 0.93f));
    }

    /// <summary>Un pilier osiriaque : le roi en Osiris si on le voit de face, son pilier nu si on le voit de dos.</summary>
    private static void Osiris(CanvasItem on, float x, float y, float low, float built, float full, bool face)
    {
        built = Math.Min(built, full);
        if (built - low < 0.05f) return;
        if (!face || built < full)
        {
            Stoned(on, x - 0.95f, y - 0.95f, 1.9f, 1.9f, low, built, HallView.Stone.Darkened(0.02f), false);
            for (float z = MathF.Ceiling(low + 0.3f); z < built; z += 1.1f) on.DrawPolyline(new[] { P(x - 0.95f, y + 0.95f, z), P(x + 0.95f, y + 0.95f, z), P(x + 0.95f, y - 0.95f, z) }, Seam, 3);
            return;
        }
        Picture(on, "osiride", P(x, y + 1.2f, 0), full / 8.2f);
    }

    private static void Paving(CanvasItem on, float x0, float y0, float x1, float y1, bool paved)
    {
        var c = paved ? new Color(1.14f, 1.08f, 0.96f) : new Color(1.04f, 0.98f, 0.92f);
        var ground = new[] { P(x0, y0, 0), P(x1, y0, 0), P(x1, y1, 0), P(x0, y1, 0) };
        on.DrawPolygon(ground, new[] { c.Darkened(0.08f), c.Darkened(0.04f), c, c.Darkened(0.04f) }, ground.Select(p => p / new Vector2(512, 256)).ToArray(), TombArt.Ground(paved ? 3 : 0, 0.45f));
        if (!paved) return;
        for (float x = x0; x <= x1; x += 2) on.DrawLine(P(x, y0, 0), P(x, y1, 0), new Color("8a6b42", 0.30f), 3);
        for (float y = y0; y <= y1; y += 1.5f) on.DrawLine(P(x0, y, 0), P(x1, y, 0), new Color("8a6b42", 0.24f), 3);
    }

    private static void Shadow(CanvasItem on, float x, float y, float wide, float deep, float dark = 0.26f) => Quad(on, P(x, y, 0), P(x + wide, y, 0), P(x + wide, y + deep, 0), P(x, y + deep, 0), new Color(HallView.Shade, dark), null);

    // ------------------------------------------------------------------ le temple, du fond vers le pylône

    private void Sanctuary(Part on)
    {
        float r = Rear;
        if (r <= 0) return;
        bool painted = Painted;
        // Chapelles latérales, puis les deux petites salles à huit colonnes et celle des barques, de plus en plus basses vers le fond.
        float side = Math.Min(7, r * 9);
        void Joints() { if (r > 0.95f) foreach (float x in new[] { -27.5f, 14.5f }) for (float a = -163; a < -133; a += 3) on.DrawLine(P(x, a, side), P(x + 13, a, side), new Color("8a6b42", 0.35f), 4); }
        Stoned(on, -27.5f, -166, 13, 33, 0, side); Stoned(on, 14.5f, -166, 13, 33, 0, side); Joints();
        foreach (var (y, deep, high) in new[] { (-169f, 14f, 8f), (-155f, 11f, 9f), (-144f, 11f, 10f) })
        {
            Stoned(on, -15, y, 30, deep, 0, Math.Min(high, r * 11));
            if (r <= 0.95f) continue;
            for (float a = y + 2.2f; a < y + deep; a += 2.2f) on.DrawLine(P(-15, a, high), P(15, a, high), new Color("8a6b42", 0.35f), 4);
            foreach (float x in new[] { -5f, 5f }) on.DrawLine(P(x, y, high), P(x, y + deep, high), new Color("8a6b42", 0.3f), 4);
            Cornice(on, -15, y, 30, deep, high + 0.6f, painted);
        }
        if (r < 0.9f) return;
        for (int k = 0; k < 3; k++) Masonry.Pit(on, -9 + k * 7, -141, 2.4f, 3.6f, 10, 7.4f, HallView.Stone, new Color("7d5f3c"));
        Masonry.Pit(on, -2, -163, 4, 5, 8, 5, HallView.Stone, new Color("7d5f3c"));
    }

    private void Hall(Part on)
    {
        float r = Rear, wall = Math.Min(9, r * 12);
        if (r <= 0) return;
        bool painted = Painted, raw = !painted, roofed = r >= 0.98f && !Cut;
        Paving(on, -HallHalf, HallTo, HallHalf, HallFrom, Paved);
        Stoned(on, -G.WallOut, HallTo, G.WallOut - HallHalf, HallFrom - HallTo, 0, Math.Min(7.5f, r * 10));
        Stoned(on, -HallHalf, HallTo - 1, 2 * HallHalf, 1.2f, 0, wall);
        if (!roofed)
        {
            Shadow(on, -HallHalf, HallTo, 2 * HallHalf, HallFrom - HallTo, 0.16f);
            // Quarante-huit colonnes : douze ouvertes, plus hautes, autour de l'axe, et trente-six en bouton.
            for (int row = 5; row >= 0; row--)
                foreach (float x in new[] { -17.2f, -13f, -8.8f, -4.3f, 4.3f, 8.8f, 13f, 17.2f })
                {
                    bool great = MathF.Abs(x) < 5;
                    Shaft(on, x, -105.6f - row * 5, 0, r * 13, great ? 10 : 7.6f, great ? r < 0.8f : raw, great && r >= 0.77f);
                }
            // Les architraves en attente du toit : c'est la salle du chantier.
            if (r > 0.8f && !Cut) foreach (float x in new[] { -17.2f, -13f, -8.8f, -4.3f, 4.3f, 8.8f, 13f, 17.2f })
            {
                bool great = MathF.Abs(x) < 5;
                float z = great ? 10 : 7.6f, reach = 28 * Mathf.Clamp((r - 0.8f) / 0.17f, 0, 1);
                Masonry.Prism(on, Masonry.Box(x - 0.8f, HallTo + 0.8f, 1.6f, reach), z, z + 1.2f, HallView.Fresh, TombArt.Ground(3, 0.45f), 4);
            }
        }
        float near = Near(wall);
        if (roofed)
        {
            // Bas-côtés, puis la nef surélevée et ses fenêtres hautes.
            Slabs(on, -HallHalf, HallTo, HallHalf - 6.4f, 30, 7.6f, 9, false);
            Stoned(on, -6.4f, HallTo, 12.8f, 30, 7.6f, 12.4f, null, false);
            for (float y = HallTo + 1.6f; y < HallFrom - 2; y += 3.4f)
            {
                on.DrawColoredPolygon(new[] { P(6.4f, y, 9.7f), P(6.4f, y + 2.2f, 9.7f), P(6.4f, y + 2.2f, 11.4f), P(6.4f, y, 11.4f) }, new Color("4c3422"));
                for (float a = 0.4f; a < 2.2f; a += 0.45f) on.DrawLine(P(6.4f, y + a, 9.7f), P(6.4f, y + a, 11.4f), new Color("d8bb86"), 6);
            }
            for (float y = HallTo + 2.4f; y < HallFrom; y += 2.4f) on.DrawLine(P(-6.4f, y, 12.4f), P(6.4f, y, 12.4f), new Color("8a6b42", 0.4f), 4);
            Slabs(on, 6.4f, HallTo, HallHalf - 6.4f, 30, 7.6f, 9, false);
        }
        Stoned(on, HallHalf, HallTo, G.WallOut - 2.5f - HallHalf, HallFrom - HallTo, 0, Near(Math.Min(7.5f, r * 10)));
        // La façade de la salle, au fond du portique, et sa porte.
        Stoned(on, -HallHalf - 7, HallFrom, HallHalf + 4.6f, 1.2f, 0, near); Stoned(on, 2.4f, HallFrom, HallHalf + 4.6f, 1.2f, 0, near);
        if (roofed) { Stoned(on, -2.4f, HallFrom, 4.8f, 1.2f, 6.4f, 9, null, false); on.DrawColoredPolygon(new[] { P(-2.4f, HallFrom + 1.2f, 0), P(2.4f, HallFrom + 1.2f, 0), P(2.4f, HallFrom + 1.2f, 6.4f), P(-2.4f, HallFrom + 1.2f, 6.4f) }, new Color("3a2517")); }
        if (r is > 0.12f and < 0.95f) Works(on, r * 9);
    }

    /// <summary>Un échafaudage et des pierres contre la salle qui monte.</summary>
    private static void Works(CanvasItem on, float high)
    {
        for (int k = 0; k < 7; k++)
        {
            float x = -18 + k * 6;
            Pole(on, P(x, HallFrom + 2.6f, 0), P(x, HallFrom + 2.6f, high + 1.4f), 8);
            for (float z = high; z > 1; z -= 2.6f)
            {
                if (k == 6) break;
                on.DrawColoredPolygon(new[] { P(x, HallFrom + 1.4f, z), P(x + 6, HallFrom + 1.4f, z), P(x + 6, HallFrom + 2.6f, z), P(x, HallFrom + 2.6f, z) }, new Color("a87a4a"));
                Pole(on, P(x, HallFrom + 2.6f, z), P(x + 6, HallFrom + 2.6f, z), 5);
            }
        }
        Pole(on, P(-18, HallFrom + 2.6f, 0), P(-12, HallFrom + 2.6f, high), 5); Pole(on, P(12, HallFrom + 2.6f, high), P(18, HallFrom + 2.6f, 0), 5);
    }

    private void Floors(Part on)
    {
        if (_sim.StonesLaid == 0) return;
        Paving(on, -26.5f, HallFrom + 1.2f, 26.5f, G.CourtEnd - G.InnerDeep, Paved);
        Paving(on, -26.5f, G.CourtEnd, 26.5f, -GateShape.Deep, Paved);
        // Les murs du sud, dont on ne voit que la face intérieure.
        Stoned(on, -G.WallOut, HallFrom, 2.5f, -HallFrom + G.CourtEnd, 0, Rear * G.WallHigh);
        Stoned(on, -G.WallOut, G.CourtEnd, 2.5f, -G.CourtEnd - GateShape.Deep, 0, _sim.CourtBuilt);
    }

    private void SecondCourt(Part on)
    {
        float r = Rear, built = r * 12;
        if (r <= 0) return;
        bool painted = Painted, raw = !painted, roof = r > 0.95f;
        // Le portique du fond, sur sa terrasse : une rangée de colonnes, puis huit piliers osiriaques tournés vers le soleil levant.
        Stoned(on, -26.5f, HallFrom + 1.2f, 53, 9.4f, 0, 0.5f, null, false);
        float[] eight = { -24.2f, -18.6f, -13, -7.4f, 7.4f, 13, 18.6f, 24.2f };
        foreach (float x in eight) Shaft(on, x, -98.6f, 0.4f, built, Roof1, raw);
        foreach (float x in eight) Osiris(on, x, -94, 0.4f, built, Roof1, true);
        if (roof) Slabs(on, -26.5f, HallFrom + 1.2f, 53, 9, Roof1, Roof1 + 1.4f, painted);
        // L'escalier et les deux rois assis de granit sombre, dont l'un sera le « Jeune Memnon ».
        for (int k = 0; k < 3; k++) if (r > 0.6f) Stoned(on, -2.6f, -92.4f + k * 0.7f, 5.2f, 0.7f, 0, 0.45f - k * 0.15f, null, false);
        float[] rows = Enumerable.Range(0, 6).Select(k => -89.5f + k * 4.6f).ToArray();
        void Side(float a, float b, float from, bool top)
        {
            Shadow(on, from, -92.4f, 8.9f, 29, 0.2f);
            foreach (float y in rows) { Shaft(on, a, y, 0, built, Roof1, raw); Shaft(on, b, y, 0, built, Roof1, raw); }
            if (roof && top) Slabs(on, from, -92.4f, 8.9f, 29, Roof1, Roof1 + 1.4f, painted);
        }
        Side(-24, -19.6f, -26.5f, true);
        for (int m = 2; m < 4; m++) if (_sim.MonolithsSet > m) { var s = G.Monoliths[m]; Quad(on, P(s.X - 1.6f, s.Y + 1.4f, 0), P(s.X - 1.4f, s.Y - 1.6f, 0), P(s.X + 3.4f, s.Y - 4.6f, 0), P(s.X + 4, s.Y - 2, 0), new Color(HallView.Shade, 0.2f), null); Statue(on, m, P(s.X, s.Y, 0)); }
        Side(19.6f, 24, 17.6f, !Cut);
        // Contre le second pylône, huit piliers vus de dos.
        foreach (float x in eight) Osiris(on, x, -63.4f, 0, built, Roof1, false);
        if (roof) Slabs(on, -26.5f, -64.6f, 53, 6.6f, Roof1, Roof1 + 1.4f, painted);
    }

    /// <summary>La dernière assise posée du second pylône.</summary>
    private void InnerTop(Part on)
    {
        float high = Math.Min(G.InnerHigh, MathF.Floor(Rear * (G.InnerHigh + 1)));
        if (high <= 0 || high >= G.InnerHigh) return;
        float i = GateShape.Lean * high, y0 = G.CourtEnd - G.InnerDeep + i, y1 = G.CourtEnd - i;
        foreach (int s in new[] { -1, 1 })
        {
            float a = s < 0 ? -G.WallOut + i : 3, b = s < 0 ? -3 : G.WallOut - i;
            Quad(on, P(a, y0, high), P(b, y0, high), P(b, y1, high), P(a, y1, high), HallView.Fresh.Lightened(0.08f), TombArt.Ground(0, 0.8f));
            for (float x = a + 2; x < b; x += 2) on.DrawLine(P(x, y0, high), P(x, y1, high), new Color("8a5f36", 0.4f), 4);
        }
    }

    private void FirstCourt(Part on)
    {
        float built = _sim.CourtBuilt, fill = Math.Min(_sim.CourtFill, Roof1);
        bool painted = Painted, raw = !painted || fill > 0.05f;
        // Au sud, deux rangs de colonnes devant le palais ; au nord, onze piliers dont on voit le dos.
        if (built > 0)
        {
            Banked(on, -26.5f, G.CourtEnd, 9, 43, fill);
            foreach (float x in new[] { -24f, -19.6f }) for (int k = 9; k >= 0; k--) Shaft(on, x, -12.6f - k * 4.2f, fill, built, Roof1, raw);
            if (built > Roof1 + 0.4f) Slabs(on, -26.5f, G.CourtEnd, 9, 43, Roof1, Math.Min(built, Roof1 + 1.4f), painted);
        }
        if (_sim.MonolithsSet > 0)
        {
            var g = G.Monoliths[0];
            Quad(on, P(g.X - 4.2f, g.Y + 3.8f, 0), P(g.X - 4, g.Y - 4, 0), P(g.X + 6, g.Y - 9.4f, 0), P(g.X + 10, g.Y - 5, 0), new Color(HallView.Shade, 0.24f), null);
            Statue(on, 0, P(g.X, g.Y, 0));
            if (!_sim.Raised) Coffer(on, g.X, g.Y);
        }
        if (_sim.MonolithsSet > 1) { var t = G.Monoliths[1]; Quad(on, P(t.X - 2, t.Y + 2, 0), P(t.X - 2, t.Y - 2, 0), P(t.X + 4, t.Y - 6, 0), P(t.X + 5, t.Y - 3, 0), new Color(HallView.Shade, 0.2f), null); Statue(on, 1, P(t.X, t.Y, 0)); }
        if (built <= 0) return;
        void Row(float from, float to)
        {
            Banked(on, 21.6f, from, 4.9f, to - from, fill);
            for (int k = 10; k >= 0; k--) if (-12.4f - k * 3.85f is var y && y > from + 0.8f && y < to - 0.6f) Osiris(on, 22.8f, y, fill, built, Roof1, false);
            if (built > Roof1 + 0.4f && !Cut) Slabs(on, 21.6f, from, 4.9f, to - from, Roof1, Math.Min(built, Roof1 + 1.4f), painted);
        }
        if (_sim.GapOpen) { Row(G.CourtEnd, -51.5f); Row(-35.5f, -GateShape.Deep); } else Row(G.CourtEnd, -GateShape.Deep);
    }

    /// <summary>La terre tassée entre les colonnes, tenue par un parement de briques crues.</summary>
    private static void Banked(CanvasItem on, float x, float y, float wide, float deep, float fill)
    {
        if (fill <= 0.05f) { Shadow(on, x, y, wide, deep, 0.2f); return; }
        Masonry.Prism(on, Masonry.Box(x, y, wide, deep), 0, fill, Bricks, TombArt.Ground(0, 0.8f), 3);
        for (float z = 0.45f; z < fill; z += 0.45f) on.DrawPolyline(new[] { P(x, y + deep, z), P(x + wide, y + deep, z), P(x + wide, y, z) }, new Color("5f4026", 0.4f), 3);
    }

    /// <summary>Le géant passé avant les murs attend dans un coffre de poutres et de planches.</summary>
    private static void Coffer(CanvasItem on, float x, float y)
    {
        const float w = 4.9f, d = 5.2f;
        for (float z = 2.4f; z <= 14.4f; z += 3) { Pole(on, P(x + w, y - d, z), P(x + w, y + d, z), 12); Pole(on, P(x - w, y + d, z), P(x + w, y + d, z), 12); }
        foreach (float a in new[] { -w, -w / 3, w / 3, w }) Pole(on, P(x + a, y + d, 0), P(x + a, y + d, 15.4f), 13);
        foreach (float a in new[] { -d, -d / 3, d / 3 }) Pole(on, P(x + w, y + a, 0), P(x + w, y + a, 15.4f), 13);
        Pole(on, P(x - w - 4, y + d + 2, 0), P(x - w, y + d, 10), 11); Pole(on, P(x + w + 4, y + d + 1, 0), P(x + w, y + d, 10), 11);
        for (float z = 0.2f; z < 2.2f; z += 0.5f) { Quad(on, P(x - w, y + d, z), P(x + w, y + d, z), P(x + w, y + d, z + 0.42f), P(x - w, y + d, z + 0.42f), new Color("a87a4a"), null); Quad(on, P(x + w, y - d, z), P(x + w, y + d, z), P(x + w, y + d, z + 0.42f), P(x + w, y - d, z + 0.42f), new Color("85592f"), null); }
    }

    /// <summary>Un roi, une reine : l'image et l'échelle de chacun des quatre monolithes.</summary>
    private void Statue(CanvasItem on, int m, Vector2 foot)
    {
        if (m > 1) { Picture(on, "assis", foot, 0.52f); return; }
        if (m == 1) { Picture(on, "touy", foot); return; }
        Picture(on, "geant", foot);
        // Dans le dessin d'essai, un pixel vaut trois pixels du monde ; le pied est en (137, 474).
        Vector2 At(float x, float y) => foot + new Vector2(x - 137, y - 474) * 3;
        void Joint(params (float X, float Y)[] line) { var pts = line.Select(p => At(p.X, p.Y)).ToArray(); on.DrawPolyline(pts, new Color("4a1f16", 0.8f), 9); on.DrawPolyline(pts.Select(p => p + new Vector2(0, 5)).ToArray(), new Color("f0c4ac", 0.45f), 4); }
        if (_sim.GiantInBlocks)
        {
            Joint((99, 196), (120, 212), (150, 216), (205, 190), (222, 178), (258, 194));
            Joint((44, 330), (70, 322), (104, 300), (150, 318), (196, 300), (214, 316), (258, 292));
        }
        if (_sim.GiantCracked) Joint((213, 176), (203, 204), (211, 226), (196, 248), (203, 270), (188, 296));
    }

    // ------------------------------------------------------------------ le mur du nord et le chemin du géant

    private void NorthWall(Part on)
    {
        if (_sim.StonesLaid == 0) return;
        float x = G.WallOut, thick = 2.5f;
        var tint = new Color(0.90f, 0.84f, 0.81f);
        void Run(float far, float near, float high)
        {
            float top = Near(high);
            if (top <= 0.05f || near - far < 0.1f) return;
            Shadow(on, x, far, 2.6f, near - far, 0.18f);
            Quad(on, P(x - thick, near, 0), P(x, near, 0), P(x, near, top), P(x - thick, near, top), HallView.Stone, TombArt.Ground(3, 0.45f));
            for (int k = G.WallBands - 1; k >= 0; k--)
            {
                float a = -GateShape.Deep - G.WallLong * k, b = a - G.WallLong, from = Math.Min(a, near), to = Math.Max(b, far);
                if (from - to < 0.05f) continue;
                int band = GateShape.Rows + k;
                float U(float y) => (a - y) / 28.5f * 0.826f + k * 0.594f;
                float carve = _sim.Raised ? _sim.LineAt(band, FaceWork.Carve) : 99, paint = _sim.Raised ? _sim.LineAt(band, FaceWork.Paint) : 99;
                void Strip(string state, float low, float up)
                {
                    (low, up) = (Math.Max(low, 0), Math.Min(up, top));
                    if (up - low < 0.02f) return;
                    on.DrawPolygon(new[] { P(x, from, up), P(x, to, up), P(x, to, low), P(x, from, low) }, new[] { tint, tint, tint, tint }, new[] { new Vector2(U(from), 1 - up / 11), new Vector2(U(to), 1 - up / 11), new Vector2(U(to), 1 - low / 11), new Vector2(U(from), 1 - low / 11) }, HallView.Image("mur_sud_" + state));
                }
                Strip("brut", 0, carve); Strip("taille", carve, paint); Strip("peint", Math.Max(paint, carve), 99);
            }
            Quad(on, P(x - thick, near, top), P(x, near, top), P(x, far, top), P(x - thick, far, top), Cut ? HallView.Section : HallView.Stone.Lightened(0.14f), null);
            on.DrawPolyline(new[] { P(x - thick, near, top), P(x, near, top), P(x, far, top) }, Ink, 5);
        }
        void Door(float y, float high)
        {
            if (Near(high) < 5.4f && !Cut || high < 5.4f) return;
            float up = Cut ? CutAt : 4.4f;
            foreach (float s in new[] { -2.2f, 1.5f }) Quad(on, P(x + 0.05f, y + s, 0), P(x + 0.05f, y + s + 0.7f, 0), P(x + 0.05f, y + s + 0.7f, up + 0.3f), P(x + 0.05f, y + s, up + 0.3f), new Color("d9b781"), null);
            Quad(on, P(x + 0.05f, y - 1.5f, 0), P(x + 0.05f, y + 1.5f, 0), P(x + 0.05f, y + 1.5f, up), P(x + 0.05f, y - 1.5f, up), Cut ? new Color("d9bf98") : new Color("3a2517"), null);
            if (!Cut) Cornice(on, x - 0.4f, y - 2.4f, 0.5f, 4.8f, up + 1.4f, Painted);
        }
        float rear = Rear * G.WallHigh, court = _sim.CourtBuilt;
        if (_sim.RearGapOpen) { Run(G.WallEnd, -93, rear); Run(-77, G.CourtEnd - G.InnerDeep, rear); } else { Run(G.WallEnd, G.CourtEnd - G.InnerDeep, rear); Door(-80, rear); if (Queens > 0) Door(-96.6f, rear); }
        // Le flanc du second pylône est dans son image ; la cour reprend devant lui.
        if (_sim.GapOpen) { Run(G.CourtEnd, -51.5f, court); Run(-35.5f, -GateShape.Deep, court); } else { Run(G.CourtEnd, -GateShape.Deep, court); Door(-37.5f, court); }
    }

    /// <summary>La voie préparée pour les colosses : limon mouillé, rondins ou traverses, selon le choix du joueur.</summary>
    // ------------------------------------------------------------------ le petit temple de Touy et de Néfertari

    /// <summary>Accolé au nord de la grande salle, avec sa propre entrée et deux sanctuaires côte à côte. Ses mesures sont supposées : il n'en reste que les fondations.</summary>
    private const float QueensX = 29, QueensWide = 11, QueensFront = -100, QueensDoors = -117, QueensHigh = 5.4f, QueensWall = 3.4f;
    /// <summary>Il monte quand les charges ne passent plus par la rue du nord : une fois le grand temple élevé, au rythme du mur voisin.</summary>
    private float Queens => _sim.Raised && !_sim.RearGapOpen ? Math.Clamp(0.1f + Beside(FaceWork.Carve), 0, 1) : 0;
    private bool QueensPainted => Beside(FaceWork.Paint) >= 0.95f;
    /// <summary>Part gravée ou peinte des quatre pans du mur nord les plus proches du pylône, les derniers travaillés.</summary>
    private float Beside(FaceWork kind)
    {
        float sum = 0;
        for (int k = 0; k < 4; k++) sum += Math.Clamp((_sim.RowsDone(GateShape.Rows + k, kind) - (G.High - G.WallHigh)) / G.WallHigh, 0, 1);
        return sum / 4;
    }

    private void QueensTemple(Part on)
    {
        float share = Queens;
        if (share <= 0) return;
        const float x0 = QueensX, x1 = QueensX + QueensWide, mid = x0 + QueensWide / 2;
        bool done = share >= 1, colour = done && QueensPainted;
        float high = share * QueensHigh, wall = Math.Min(high, QueensWall), low = Near(wall);
        float[] axes = { x0 + 2.9f, x1 - 2.9f };
        string Look() => colour ? "reines_peint" : "reines_taille";
        // Une bande de la fresque, sur une face tournée vers le nord (x constant) ou vers l'est (y constant).
        void Fresco(float ax, float ay, float bx, float by, float up, Color tint)
        {
            if (!done) return;
            float u = MathF.Abs(ax - bx) + MathF.Abs(ay - by), from = MathF.Abs(ay - QueensFront) / 33;
            up = Math.Min(up, QueensWall);
            on.DrawPolygon(new[] { P(ax, ay, up), P(bx, by, up), P(bx, by, 0), P(ax, ay, 0) }, new[] { tint, tint, tint, tint },
                new[] { new Vector2(from, 1 - up / QueensWall), new Vector2(from + u / 33, 1 - up / QueensWall), new Vector2(from + u / 33, 1), new Vector2(from, 1) }, Image(Look()));
        }
        void Opening(float x, float y, float half, float up)
        {
            foreach (float s in new[] { -half - 0.45f, half }) Quad(on, P(x + s, y, 0), P(x + s + 0.45f, y, 0), P(x + s + 0.45f, y, up + 0.35f), P(x + s, y, up + 0.35f), new Color("e2c28c"), null);
            Quad(on, P(x - half, y, up), P(x + half, y, up), P(x + half, y, up + 0.35f), P(x - half, y, up + 0.35f), new Color("e2c28c"), null);
            Quad(on, P(x - half, y, 0), P(x + half, y, 0), P(x + half, y, up), P(x - half, y, up), new Color("3a2517"), null);
        }
        var north = new Color(0.90f, 0.84f, 0.81f);
        var east = new Color(1.03f, 1, 0.96f);
        Shadow(on, x1, HallTo, 1.8f, QueensFront - HallTo, 0.18f);
        Paving(on, x0, HallTo, x1, QueensFront, true);

        // Les deux sanctuaires : fermés sous leur toit, ou ouverts par la coupe.
        if (Cut)
        {
            Stoned(on, x0, HallTo, QueensWide, 1, 0, low);
            Stoned(on, x0, HallTo + 1, 0.8f, QueensDoors - HallTo - 2, 0, low);
            if (done) Picture(on, "reine_touy", P(axes[0], HallTo + 3, 0));
            Stoned(on, mid - 0.5f, HallTo + 1, 1, QueensDoors - HallTo - 2, 0, low);
            if (done) Picture(on, "reine_nefertari", P(axes[1], HallTo + 3, 0));
            foreach (var (a, b) in new[] { (x0, axes[0] - 0.8f), (axes[0] + 0.8f, axes[1] - 0.8f), (axes[1] + 0.8f, x1 - 1) }) Stoned(on, a, QueensDoors - 1, b - a, 1, 0, low);
            Stoned(on, x1 - 1, HallTo + 1, 1, QueensDoors - HallTo - 1, 0, low);
        }
        else
        {
            Stoned(on, x0, HallTo, QueensWide, QueensDoors - HallTo, 0, high);
            Fresco(x1, QueensDoors, x1, HallTo, high, north);
            if (done)
            {
                for (float a = HallTo + 2.2f; a < QueensDoors; a += 2.2f) on.DrawLine(P(x0, a, high), P(x1, a, high), new Color("8a6b42", 0.35f), 4);
                on.DrawLine(P(mid, HallTo, high), P(mid, QueensDoors, high), new Color("8a6b42", 0.35f), 4);
                Cornice(on, x0, HallTo, QueensWide, QueensDoors - HallTo, high + 0.6f, colour);
                foreach (float a in axes) Opening(a, QueensDoors, 0.8f, 2.6f);
            }
        }

        // Le portique : quatre colonnes à visage d'Hathor, un toit de dalles.
        const float line = QueensDoors + 3.8f, roof = 4.4f;
        float[] columns = { x0 + 1.2f, x0 + 4.4f, x1 - 4.4f, x1 - 1.9f };
        if (done)
        {
            if (!Cut) Quad(on, P(x0, QueensDoors, 0), P(x1 - 1, QueensDoors, 0), P(x1 - 1, line, 0), P(x0, line, 0), new Color(HallView.Shade, 0.4f), null);
            foreach (float x in columns) Picture(on, "hathor", P(x, line, 0), 1, colour ? null : new Color(1.05f, 0.98f, 0.88f));
            if (!Cut) Slabs(on, x0, QueensDoors, QueensWide, 4.6f, roof, 5.2f, colour);
        }
        else foreach (float x in columns) Stoned(on, x - 0.5f, line - 0.5f, 1, 1, 0, Math.Min(roof, high) * 0.7f, null, false);

        // La cour, son mur du nord et son entrée tournée vers le fleuve.
        Stoned(on, x1 - 1, QueensDoors, 1, QueensFront - QueensDoors - 1, 0, low);
        Fresco(x1, QueensFront, x1, QueensDoors, low, north);
        foreach (float x in new[] { x0, x0 + 7 })
        {
            Stoned(on, x, QueensFront - 1, 4, 1, 0, low);
            Fresco(x + 4, QueensFront, x, QueensFront, low, east);
            if (x > x0) Fresco(x1, QueensFront, x1, QueensFront - 1, low, north);
            if (x > x0 || Cut) continue;
            Stoned(on, x0 + 4, QueensFront - 1.1f, 3, 1.3f, 0, Math.Min(high, 4.2f), null, false);
            if (!done) continue;
            Opening(mid, QueensFront + 0.2f, 0.85f, 2.8f);
            Cornice(on, x0 + 4, QueensFront - 1.1f, 3, 1.3f, 4.8f, colour);
        }
        // Les deux reines accueillent de part et d'autre de l'entrée, loin du mur qui les cacherait.
        if (!done) return;
        foreach (var (name, x) in new[] { ("reine_touy", mid - 2.7f), ("reine_nefertari", mid + 2.7f) })
        {
            Shadow(on, x - 0.4f, QueensFront + 0.5f, 1.5f, 0.8f, 0.2f);
            Picture(on, name, P(x, QueensFront + 0.9f, 0));
        }
    }

    private void Track(Part on)
    {
        if (_sim.MonolithsDone || !(_sim.Looks("argile") || _sim.Looks("rondins") || _sim.Looks("traverses"))) return;
        var lane = G.HaulTo(_sim.MonolithsSet);
        bool wet = _sim.Looks("argile");
        float half = _sim.MonolithsSet == 0 ? 3.6f : 2.4f;
        var line = lane.Select(q => new Vector2(q.X, q.Y)).ToArray();
        Vector2 At(Vector2 p) => P(p.X, p.Y, 0);
        // Les bords de la voie, raccordés dans les virages.
        Vector2 Edge(int k, float off)
        {
            Vector2 a = k == 0 ? line[1] - line[0] : line[k] - line[k - 1], b = k == line.Length - 1 ? a : line[k + 1] - line[k];
            Vector2 na = new Vector2(-a.Y, a.X).Normalized(), nb = new Vector2(-b.Y, b.X).Normalized(), m = (na + nb).Normalized();
            return line[k] + m * off / m.Dot(na);
        }
        for (int k = 1; k < line.Length; k++)
        {
            if (wet)
            {
                Quad(on, At(Edge(k - 1, -half)), At(Edge(k, -half)), At(Edge(k, half)), At(Edge(k - 1, half)), new Color(0.62f, 0.55f, 0.50f), TombArt.Ground(0, 0.8f));
                foreach (float s in new[] { -0.55f, 0.35f }) Quad(on, At(Edge(k - 1, half * s)), At(Edge(k, half * s)), At(Edge(k, half * (s + 0.2f))), At(Edge(k - 1, half * (s + 0.2f))), new Color(0.80f, 0.75f, 0.70f), TombArt.Ground(0, 0.8f));
                continue;
            }
            float length = line[k - 1].DistanceTo(line[k]), pas = _sim.Looks("rondins") ? 1.1f : 2.2f;
            for (float t = 0; t < length; t += pas) Pole(on, At(Edge(k - 1, -half).Lerp(Edge(k, -half), t / length)), At(Edge(k - 1, half).Lerp(Edge(k, half), t / length)), _sim.Looks("rondins") ? 13 : 17);
        }
    }

    private partial class Giant
    {
        /// <summary>Un colosse du Ramesséum sur son traîneau, assis comme sur les peintures ; huit files le tirent, puis tous le poussent au levier.</summary>
        private void Hauled(float share, bool pulled)
        {
            bool giant = Stone.Kind == MonolithKind.Giant;
            float half = giant ? 4.2f : 2.3f, reach = giant ? 6 : 3.4f, up = 0.46f * (1 - Mathf.Clamp((share - 0.85f) / 0.15f, 0, 1));
            var (dx, dy) = View._sim.ConvoyHeading;
            bool along = MathF.Abs(dx) > MathF.Abs(dy);
            DrawColoredPolygon(new[] { P(-half, half, 0), P(-half, -half, 0), P(half, -half - 1, 0), P(half + 5, -half - 3, 0), P(half + 5, 0, 0), P(half, half, 0) }, new Color(HallView.Shade, 0.22f));
            if (up > 0.01f)
            {
                foreach (float s in new[] { -half + 0.3f, half - 1.1f })
                    if (along) Masonry.Prism(this, Masonry.Box(-reach, s, 2 * reach, 0.8f), 0, 0.42f, Masonry.Wood, null, 3); else Masonry.Prism(this, Masonry.Box(s, -reach, 0.8f, 2 * reach), 0, 0.42f, Masonry.Wood, null, 3);
                for (float a = -reach + 0.4f; a < reach; a += 1.7f) if (along) Masonry.Prism(this, Masonry.Box(a, -half, 0.45f, 2 * half), 0.42f, 0.6f, Masonry.Wood.Lightened(0.08f), null, 2); else Masonry.Prism(this, Masonry.Box(-half, a, 2 * half, 0.45f), 0.42f, 0.6f, Masonry.Wood.Lightened(0.08f), null, 2);
            }
            View.Statue(this, Index, P(0, 0, up));
            if (up > 0.01f) Bound(giant, half, up);
            if (!pulled) return;
            var way = new Vector2(dx, dy).Normalized();
            var side = new Vector2(-way.Y, way.X);
            Ropes(Enumerable.Range(0, 8).Select(k => way * reach + side * ((k - 3.5f) * 0.6f)).Select(p => new[] { P(p.X, p.Y, 0.5f) }).ToArray(), Array.Empty<Vector2[]>());
        }

        /// <summary>Les cordes qui tiennent le roi à son traîneau, sur des nattes, aux genoux et à la taille.</summary>
        private void Bound(bool giant, float half, float up)
        {
            float w = half * 0.86f;
            foreach (float z in giant ? new[] { 3.2f, 6.4f } : new[] { 1.8f, 3.6f })
                for (int k = 0; k < 3; k++)
                {
                    float t = up + z + 0.24f * k;
                    var turn = new[] { P(-w * 0.8f, w, t), P(w * 0.7f, w, t), P(w, -w * 0.8f, t) };
                    DrawPolyline(turn, new Color("4a331c"), giant ? 15 : 10, true);
                    DrawPolyline(turn, new Color("d8bd86"), giant ? 10 : 6, true);
                }
        }
    }

    // ------------------------------------------------------------------ brique : palais, magasins, enceinte

    private static void Mud(CanvasItem on, float x, float y, float wide, float deep, float low, float high, Color tone, bool courses = true)
    {
        if (high - low < 0.05f) return;
        Masonry.Prism(on, Masonry.Box(x, y, wide, deep), low, high, tone, TombArt.Ground(0, 0.8f), 3);
        if (courses) for (float z = low + 0.42f; z < high - 0.05f; z += 0.42f) on.DrawPolyline(new[] { P(x, y + deep, z), P(x + wide, y + deep, z), P(x + wide, y, z) }, Seam, 2.5f);
    }

    /// <summary>Le palais des jours de fête, contre la première cour : briques crues blanchies, salle à colonnes plus haute, petites fenêtres.</summary>
    private void Palace(Part on)
    {
        float r = Rear;
        if (r < 0.2f) return;
        float share = Mathf.Clamp((r - 0.2f) / 0.75f, 0, 1);
        bool done = share >= 1;
        var tone = done ? Lime : Clay;
        void Room(float x, float y, float wide, float deep, float high)
        {
            float top = high * share;
            Mud(on, x, y, wide, deep, 0, top, tone, !done);
            if (!done) { Quad(on, P(x + 0.8f, y + 0.8f, top), P(x + wide - 0.8f, y + 0.8f, top), P(x + wide - 0.8f, y + deep - 0.8f, top), P(x + 0.8f, y + deep - 0.8f, top), new Color("6b452c"), null); return; }
            Quad(on, P(x + 0.7f, y + 0.7f, top), P(x + wide - 0.7f, y + 0.7f, top), P(x + wide - 0.7f, y + deep - 0.7f, top), P(x + 0.7f, y + deep - 0.7f, top), new Color(1.02f, 0.98f, 0.90f), TombArt.Ground(3, 0.45f));
            for (float a = x + 1.6f; a < x + wide - 1; a += 3) on.DrawColoredPolygon(new[] { P(a, y + deep, top - 2), P(a + 0.9f, y + deep, top - 2), P(a + 0.9f, y + deep, top - 1), P(a, y + deep, top - 1) }, new Color("54382a"));
            for (float a = y + 1.6f; a < y + deep - 1; a += 3) on.DrawColoredPolygon(new[] { P(x + wide, a, top - 2), P(x + wide, a + 0.9f, top - 2), P(x + wide, a + 0.9f, top - 1), P(x + wide, a, top - 1) }, new Color("472f24"));
            on.DrawPolyline(new[] { P(x, y + deep, top - 0.4f), P(x + wide, y + deep, top - 0.4f), P(x + wide, y, top - 0.4f) }, new Color("b5452c", 0.8f), 8);
        }
        // Vestibule à seize colonnes et salle du trône au milieu, logements autour.
        Room(-58, -51, 26, 9, 4.2f); Room(-58, -42, 7, 18, 4.2f); Room(-38, -42, 9, 18, 5); Room(-51, -42, 13, 18, 6.8f); Room(-58, -24, 26, 9, 4.2f);
    }

    private void Store(int k, int layer) => Piece(() => ((int)(_sim.MagazineShare(k) * 60), _sim.VaultFell && _sim.MagazineShare(k) < 0.4f), p => Vault(p, k), layer);

    /// <summary>
    /// Un magasin : quatre murs, puis la voûte qui avance rang par rang depuis le mur du fond, puis l'enduit clair. Sur cintres, on voit les
    /// demi-cercles de bois devant le dernier rang ; sans bois, les rangs de briques sont couchés contre les précédents.
    /// </summary>
    private void Vault(Part on, int k, float? left = null)
    {
        var m = _sim.Magazines[k];
        float share = left ?? _sim.MagazineShare(k), x0 = m.X, x1 = m.X + m.Long, y0 = m.Y, y1 = m.Y + m.Wide;
        const float wall = GateShape.MagazineWall, thick = 0.65f;
        const int arc = 9;
        if (share <= 0)
        {
            if (_sim.StonesLaid > 0) on.DrawPolyline(new[] { P(x0, y0, 0), P(x1, y0, 0), P(x1, y1, 0), P(x0, y1, 0), P(x0, y0, 0) }, new Color("e9d9b4", 0.5f), 4);
            return;
        }
        float high = wall * Math.Min(1, share / TombSimulation.WallsShare), done = Mathf.Clamp((share - TombSimulation.WallsShare) / (TombSimulation.VaultShare - TombSimulation.WallsShare), 0, 1), white = Mathf.Clamp((share - TombSimulation.VaultShare) / (1 - TombSimulation.VaultShare), 0, 1);
        bool south = m.X < 0, bent = _sim.Today || !_sim.Looks("cintres");
        if (k % 4 == 0) Quad(on, P(x0, y1, 0), P(x1, y1, 0), P(x1 + 1.4f, y1 + 0.6f, 0), P(x0 + 1.4f, y1 + 0.6f, 0), new Color(HallView.Shade, 0.16f), null);
        // La cuve : on voit le sol tant que la voûte n'est pas passée.
        if (done < 1)
        {
            Quad(on, P(x0, y0, 0), P(x1, y0, 0), P(x1, y1, 0), P(x0, y1, 0), new Color("a37d56"), TombArt.Ground(0, 0.8f));
            Mud(on, x0, y0, m.Long, thick, 0, high, Clay); Mud(on, x0, y0 + thick, thick, m.Wide - 2 * thick, 0, high, Clay);
        }
        // Les murs de devant : le long mur du sud d'un groupe, et le pignon de l'ouest avec sa porte.
        Mud(on, x1 - thick, y0, thick, m.Wide, 0, high, Clay);
        Mud(on, x0, y1 - thick, m.Long, thick, 0, high, Clay);
        float yc = (y0 + y1) / 2, r = m.Wide / 2 - 0.1f, rise = GateShape.MagazineHigh - wall;
        if (done > 0)
        {
            // Du fond vers la rue : au sud, vers le spectateur ; au nord, en s'éloignant de lui.
            float a = south ? x0 : x1 - m.Long * done, b = south ? x0 + m.Long * done : x1;
            Vector2 Arc(float x, float t, float grow = 1) => P(x, yc + r * grow * Mathf.Cos(t), wall + rise * grow * Mathf.Sin(t));
            if (south && done < 1 && !bent) Centres(on, b, Math.Min(b + 3.4f, x1), Arc);
            if (!south && done < 1 && !bent) Centres(on, Math.Max(a - 3.4f, x0), a, Arc);
            float clear = south ? a + m.Long * white : b - m.Long * white;
            for (int j = arc; j > 0; j--)
            {
                // De l'est, cachée, vers la face tournée vers nous.
                float t1 = Mathf.Pi * j / arc, t0 = Mathf.Pi * (j - 1) / arc, mid = (t0 + t1) / 2, light = 0.60f + 0.44f * Mathf.Sin(mid) + 0.10f * Mathf.Cos(mid);
                Color Lit(Color c) => new(c.R * light, c.G * light, c.B * light);
                void Skin(float p, float q, Color c) { if (q - p > 0.05f) Quad(on, Arc(p, t1), Arc(q, t1), Arc(q, t0), Arc(p, t0), Lit(c), TombArt.Ground(0, 0.8f)); }
                if (white <= 0) Skin(a, b, Clay.Lightened(0.05f)); else if (south) { Skin(a, clear, Plaster); Skin(clear, b, Clay.Lightened(0.05f)); } else { Skin(a, clear, Clay.Lightened(0.05f)); Skin(clear, b, Plaster); }
            }
            // Les rangs de briques, inclinés ou droits, puis quelques reprises d'enduit.
            if (white < 1)
                for (float x = a + 0.5f; x < b; x += 0.5f)
                {
                    if (white > 0 && (south ? x < clear : x > clear)) continue;
                    float lean = bent ? south ? -0.5f : 0.5f : 0;
                    on.DrawPolyline(Enumerable.Range(0, 7).Select(j => Mathf.Pi * (0.02f + 0.86f * j / 6)).Select(t => Arc(Mathf.Clamp(x + lean * Mathf.Sin(t), a, b), t)).ToArray(), Seam, 2.5f);
                }
            else for (float x = a + 3.1f; x < b; x += 6.2f) on.DrawPolyline(Enumerable.Range(0, 7).Select(j => Mathf.Pi * 0.85f * j / 6).Select(t => Arc(x + 0.1f * Mathf.Sin(t * 5 + x), t)).ToArray(), new Color("9c7a4c", 0.28f), 3);
            // Le pignon que l'on voit, vers l'ouest : mur bâti au nord, arc encore ouvert au sud tant que la voûte avance.
            var gable = Enumerable.Range(0, arc + 1).Select(j => Arc(b, Mathf.Pi * j / arc)).ToArray();
            bool shut = !south || done >= 1;
            on.DrawColoredPolygon(gable, shut ? Clay.Darkened(0.14f) : new Color("2f1c12"));
            if (shut) for (float z = 0.42f; z < rise; z += 0.42f) { float w = r * Mathf.Sqrt(1 - z * z / (rise * rise)); on.DrawLine(P(b, yc - w, wall + z), P(b, yc + w, wall + z), Seam, 2.5f); }
            on.DrawPolyline(gable, new Color(ClayDark, 0.9f), shut ? 5 : 16);
            on.DrawLine(Arc(a, 0), Arc(b, 0), new Color(ClayDark, 0.6f), 4);
            on.DrawPolyline(new[] { Arc(a, Mathf.Pi * 0.75f), Arc(b, Mathf.Pi * 0.75f) }, new Color(ClayDark, 0.35f), 4);
            if (shut) on.DrawColoredPolygon(new[] { P(b + 0.02f, yc - 0.3f, 3.4f), P(b + 0.02f, yc + 0.3f, 3.4f), P(b + 0.02f, yc + 0.3f, 4.1f), P(b + 0.02f, yc - 0.3f, 4.1f) }, new Color("2f1c12"));
        }
        if (high < 2) return;
        float door = south ? 1.9f : 1.2f;
        on.DrawColoredPolygon(new[] { P(x1 + 0.02f, yc - 0.55f, south ? 0 : 0.5f), P(x1 + 0.02f, yc + 0.55f, south ? 0 : 0.5f), P(x1 + 0.02f, yc + 0.55f, door), P(x1 + 0.02f, yc - 0.55f, door) }, new Color("2f1c12"));
        on.DrawLine(P(x1 + 0.03f, yc - 0.85f, door + 0.1f), P(x1 + 0.03f, yc + 0.85f, door + 0.1f), new Color("d8bb86"), 9);
    }

    /// <summary>Les cintres : des demi-cercles de planches et leurs étrésillons, posés entre les murs.</summary>
    private static void Centres(CanvasItem on, float from, float to, Func<float, float, float, Vector2> arc)
    {
        for (float x = from + 0.2f; x < to; x += 1.5f)
        {
            on.DrawPolyline(Enumerable.Range(0, 11).Select(j => arc(x, Mathf.Pi * j / 10, 0.92f)).ToArray(), Dark, 14);
            on.DrawPolyline(Enumerable.Range(0, 11).Select(j => arc(x, Mathf.Pi * j / 10, 0.92f)).ToArray(), Wood, 9);
            var hub = arc(x, 0, 0.92f).Lerp(arc(x, Mathf.Pi, 0.92f), 0.5f);
            foreach (float t in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }) on.DrawLine(hub, arc(x, Mathf.Pi * t, 0.92f), Wood, 6);
        }
        foreach (float t in new[] { 0.2f, 0.5f, 0.8f }) on.DrawLine(arc(from, Mathf.Pi * t, 0.94f), arc(to, Mathf.Pi * t, 0.94f), Light, 7);
    }

    /// <summary>L'enceinte de brique crue, ses tours d'angle et ses portes. « far » : ce que le temple cache en partie ; sinon le devant.</summary>
    private void Rampart(Part on, bool far)
    {
        float high = MathF.Round(Wall0High / 0.42f) * 0.42f;
        if (high < 0.3f) return;
        const float w = 2.6f;
        void Wall(float x, float y, float wide, float deep)
        {
            Mud(on, x, y, wide, deep, 0, high, Clay.Darkened(0.04f));
            if (high < FenceHigh - 0.3f) return;
            // Un cordon d'enduit en tête, contre la pluie rare et le vent.
            Mud(on, x - 0.15f, y - 0.15f, wide + 0.3f, deep + 0.3f, high, high + 0.35f, Plaster.Darkened(0.1f), false);
        }
        void Tower(float x, float y) { Mud(on, x - 3, y - 3, 6, 6, 0, high * 1.3f, Clay); if (high > FenceHigh - 0.3f) Mud(on, x - 3.3f, y - 3.3f, 6.6f, 6.6f, high * 1.3f, high * 1.3f + 0.5f, Plaster.Darkened(0.06f), false); }
        void Gateway(float x, float y, bool facing)
        {
            float top = high * 1.25f;
            if (facing) { Mud(on, x - 5, y - 2, 10, 4, 0, top, Clay.Lightened(0.05f)); if (high > 5) { on.DrawColoredPolygon(new[] { P(x - 1.8f, y + 2, 0), P(x + 1.8f, y + 2, 0), P(x + 1.8f, y + 2, 4.6f), P(x - 1.8f, y + 2, 4.6f) }, new Color("2f1c12")); Cornice(on, x - 5, y - 2, 10, 4, top + 0.6f, false); } }
            else { Mud(on, x - 2, y - 5, 4, 10, 0, top, Clay.Lightened(0.05f)); if (high > 5) { on.DrawColoredPolygon(new[] { P(x + 2, y - 1.8f, 0), P(x + 2, y + 1.8f, 0), P(x + 2, y + 1.8f, 4.6f), P(x + 2, y - 1.8f, 4.6f) }, new Color("2f1c12")); Cornice(on, x - 2, y - 5, 4, 10, top + 0.6f, false); } }
        }
        if (far)
        {
            Tower(-Fence, FenceEnd); Wall(-Fence + 3, FenceEnd - w / 2, 2 * Fence - 6, w); Tower(Fence, FenceEnd);
            Wall(-Fence - w / 2, FenceEnd + 3, w, 86); Gateway(-Fence, -112, false); Wall(-Fence - w / 2, -107, w, 92); Tower(-Fence, -13);
            return;
        }
        Wall(Fence - w / 2, FenceEnd + 3, w, 86); Gateway(Fence, -112, false); Wall(Fence - w / 2, -107, w, 99);
        if (Paved && _sim.StoresDone) { Wall(G.Half - 0.5f, -7, 4, w); Wall(47, -7, Fence - 50, w); Gateway(42, -5.7f, true); }
        Tower(Fence, -5.5f);
    }
}
