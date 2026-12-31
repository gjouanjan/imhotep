using Godot;

namespace Imhotep.Game;

/// <summary>
/// Temple bas de Snéfrou à Dahchour et chaussée haute, en calcaire blanc (docs/conception/nil.md). Le temple s'élève en trois corps, du sud
/// au nord : la porterie, la cour, puis dix piliers rouges devant six chapelles. La chaussée part de son avant-cour et gagne la pyramide.
/// </summary>
public partial class ValleyTemple : Node2D
{
    // En mètres. Plan du temple, murs et passage de la chaussée : relevés. Hauteurs du temple, de l'avant-cour et des stèles : supposées.
    private const float Wide = 26.2f, Deep = 47.6f, Chapels = 14.8f, Court = 18f, Wall = 2.4f, High = 6f, CourtHigh = 5f;
    private const float WayHigh = 1.9f, WayFoot = 2.1f, WayTop = 1.1f, WayWide = 3.15f, ForeHigh = 1.9f, ForeThick = 1.6f, SteleHigh = 5f;
    private const float Cell = 10f;
    private static readonly Color Stone = new("f1e6c9"), Red = new("b5533a");
    private static float PxPerMeter => Iso.PxPerMeter ?? 7.84f;

    private readonly List<Part> _parts = new();
    private readonly List<(Part Part, float At)> _way = new();
    private float _temple = -1, _climb = -1;

    public static ValleyTemple? Add(Simulation.Simulation sim, Node2D entities)
    {
        var site = sim.Site;
        if (site.Forecourt is not { } f || site.UpperCauseway.Count == 0) return null;
        var t = new ValleyTemple { Name = "Temple bas", YSortEnabled = true, UseParentMaterial = true };
        entities.AddChild(t);
        t.Raise(new Vector2(f.X0, f.Y0), (f.Y1 - f.Y0) * Cell);
        t.Pave(site.UpperCauseway.Select(p => new Vector2(p.X, p.Y)).ToArray());
        return t;
    }

    /// <summary>Avancement du temple et de la chaussée, de 0 (rien) à 1 (achevé).</summary>
    public void Show(float temple, float climb)
    {
        temple = Mathf.Round(Mathf.Clamp(temple, 0, 1) * 40) / 40;
        climb = Mathf.Clamp(climb, 0, 1);
        if (temple != _temple)
        {
            _temple = temple;
            foreach (var p in _parts) { p.Built = temple; p.Visible = temple > 0; p.QueueRedraw(); }
        }
        if (climb == _climb) return;
        _climb = climb;
        foreach (var (p, at) in _way) p.Visible = at < climb;
    }

    /// <summary>Un morceau du dessin, trié en profondeur à son propre centre. Ses mesures partent d'un coin, en mètres.</summary>
    private partial class Part : Node2D
    {
        public Vector2 Corner;
        public float Built = 1;
        public Action<Part> Paint = null!;
        public override void _Draw() => Paint(this);

        public Vector2 P(float x, float y, float z) => Iso.ToScreen(Corner.X + x / Cell, Corner.Y + y / Cell) - new Vector2(0, z * PxPerMeter) - Position;

        private static Color Lit(Color c, float light) => new(Mathf.Min(1, c.R * light), Mathf.Min(1, c.G * light * Mathf.Lerp(0.95f, 1, light)), Mathf.Min(1, c.B * light * Mathf.Lerp(0.88f, 1, light)));

        /// <summary>Prisme sur un quadrilatère donné dans le sens horaire vu du ciel ; le sommet se retire de « lean » mètres.</summary>
        public void Solid(Vector2[] foot, Vector2[] head, float low, float high, Color stone, float course = 0.95f, float block = 2.2f, int seed = 0)
        {
            if (high - low < 0.05f) return;
            var edge = new Color(0.36f, 0.25f, 0.15f, 0.55f);
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = foot[k], b = foot[(k + 1) % 4], a2 = head[k], b2 = head[(k + 1) % 4], along = b - a;
                var normal = new Vector2(along.Y, -along.X).Normalized();
                if (normal.X + normal.Y <= 0.01f) continue;
                Color top = Lit(stone, Mathf.Lerp(0.66f, 0.97f, Mathf.Clamp(normal.Y - normal.X * 0.5f + 0.5f, 0, 1))), foot2 = top.Darkened(0.1f);
                DrawPolygon(new[] { P(a.X, a.Y, low), P(b.X, b.Y, low), P(b2.X, b2.Y, high), P(a2.X, a2.Y, high) }, new[] { foot2, foot2, top, top });
                var joints = new List<Vector2>();
                int rows = Math.Max(1, Mathf.RoundToInt((high - low) / course));
                float wide = along.Length();
                Vector2 At(float s, float r) { var p = a.Lerp(b, s).Lerp(a2.Lerp(b2, s), r / rows); return P(p.X, p.Y, Mathf.Lerp(low, high, r / rows)); }
                for (int r = 0; r < rows; r++)
                {
                    if (r > 0) { joints.Add(At(0, r)); joints.Add(At(1, r)); }
                    for (float d = block * (r % 2 == 0 ? 1 : 0.5f); d < wide - 0.4f; d += block) { joints.Add(At(d / wide, r)); joints.Add(At(d / wide, r + 1)); }
                }
                if (joints.Count > 0) DrawMultiline(joints.ToArray(), new Color(0.42f, 0.3f, 0.17f, 0.26f), 0.7f);
                DrawPolyline(new[] { P(a2.X, a2.Y, high), P(a.X, a.Y, low), P(b.X, b.Y, low), P(b2.X, b2.Y, high) }, edge, 1);
            }
            var roof = head.Select(p => P(p.X, p.Y, high)).ToArray();
            DrawColoredPolygon(roof, Lit(stone, 1.03f));
            DrawPolyline(roof.Append(roof[0]).ToArray(), edge, 1);
            // Dalles de couverture d'un corps de bâtiment ; un mur est trop étroit pour les montrer.
            if ((head[1] - head[0]).Length() < 10 || (head[2] - head[1]).Length() < 10) return;
            var slabs = new List<Vector2>();
            Vector2 On(float u, float v) { var p = head[0].Lerp(head[1], u).Lerp(head[3].Lerp(head[2], u), v); return P(p.X, p.Y, high); }
            for (int r = 1; r < 5; r++) { slabs.Add(On(0, r / 5f)); slabs.Add(On(1, r / 5f)); }
            for (int r = 0; r < 5; r++) for (int k = 1; k < 9; k++) { float u = (k + (r % 2) * 0.5f) / 9.5f; slabs.Add(On(u, r / 5f)); slabs.Add(On(u, (r + 1) / 5f)); }
            DrawMultiline(slabs.ToArray(), new Color(0.42f, 0.3f, 0.17f, 0.2f), 0.7f);
        }

        public void Box(float x, float y, float wide, float deep, float low, float high, Color stone, float lean = 0, float course = 0.95f)
        {
            Vector2[] Ring(float by) => new Vector2[] { new(x + by, y + by), new(x + wide - by, y + by), new(x + wide - by, y + deep - by), new(x + by, y + deep - by) };
            Solid(Ring(0), Ring(lean * Built), low, high, stone, course);
        }

        public void Floor(float x, float y, float wide, float deep, float z, Color c) => DrawColoredPolygon(new[] { P(x, y, z), P(x + wide, y, z), P(x + wide, y + deep, z), P(x, y + deep, z) }, c);

        /// <summary>Ouverture sombre dans une face sud, entre deux jambages.</summary>
        public void Door(float x, float y, float wide, float high, Color inside)
        {
            DrawColoredPolygon(new[] { P(x - 0.4f, y, 0), P(x + wide + 0.4f, y, 0), P(x + wide + 0.4f, y, high + 0.5f), P(x - 0.4f, y, high + 0.5f) }, new Color("fbf3dc"));
            DrawColoredPolygon(new[] { P(x, y, 0), P(x + wide, y, 0), P(x + wide, y, high), P(x, y, high) }, inside);
        }
    }

    private Part Piece(Vector2 corner, Vector2 centre, Action<Part> paint)
    {
        var p = new Part { Corner = corner, Position = Iso.ToScreen(centre.X, centre.Y), Paint = paint, UseParentMaterial = true };
        AddChild(p);
        return p;
    }

    /// <summary>Le temple, au nord de son avant-cour.</summary>
    private void Raise(Vector2 fore, float foreDeep)
    {
        var nw = fore - new Vector2(0, Deep / Cell);
        void Body(float from, float to, Action<Part> paint) => _parts.Add(Piece(nw, nw + new Vector2(Wide / 2, (from + to) / 2) / Cell, paint));

        var ground = Piece(nw, nw, p =>
        {
            p.Floor(0, 0, Wide + 1.6f, Deep, 0, new Color(0.24f, 0.13f, 0.16f, 0.3f)); // ombre au pied du mur est
            p.Floor(0, 0, Wide, Deep + foreDeep, 0, new Color("e3d2a8"));
        });
        ground.ZIndex = -6;
        _parts.Add(ground);

        // Les six chapelles, puis le portique : deux rangs de cinq piliers rouges sous un toit de dalles.
        Body(0, Chapels, p =>
        {
            float h = High * p.Built, porch = Chapels + 6.4f;
            p.Box(0, 0, Wide, Chapels, 0, h, Stone, 0.35f);
            float pitch = (Wide - 2 * Wall) / 6;
            for (int k = 0; k < 6 && p.Built > 0.7f; k++) p.Door(Wall + pitch * (k + 0.5f) - 0.8f, Chapels, 1.6f, 3f, new Color("4a2c1b"));
            p.Box(0, Chapels, Wall, Court, 0, CourtHigh * p.Built, Stone, 0.1f); // mur ouest de la cour
            p.Floor(Wall, Chapels, Wide - 2 * Wall, 6.4f, 0.02f, new Color(0.3f, 0.18f, 0.1f, 0.28f));
            float step = (Wide - 2 * Wall) / 6;
            for (int row = 0; row < 2; row++)
                for (int k = 1; k <= 5; k++) p.Box(Wall + k * step - 0.6f, Chapels + 2.1f + row * 3.1f, 1.2f, 1.2f, 0, 4.2f * p.Built, Red, 0, 9);
            if (p.Built < 1) return;
            p.Box(Wall, Chapels + 5f, Wide - 2 * Wall, 1.5f, 4.2f, 5f, Stone, 0, 9); // architrave
            p.Floor(Wall - 0.2f, Chapels - 0.3f, Wide - 2 * Wall + 0.4f, porch - Chapels + 0.3f, 5f, new Color("f6ecd2"));
        });
        // Mur est de la cour : il cache une partie de la cour, comme en vrai.
        Body(Chapels + 2, Chapels + Court + 4, p => p.Box(Wide - Wall, Chapels, Wall, Court, 0, CourtHigh * p.Built, Stone, 0.1f));
        // La porterie, tournée vers le sud.
        Body(Chapels + Court, Deep, p =>
        {
            float y = Chapels + Court, h = High * p.Built;
            p.Box(0, y, Wide, Deep - y, 0, h, Stone, 0.35f);
            if (p.Built <= 0.7f) return;
            p.Door(Wide / 2 - 1.3f, Deep - 0.2f, 2.6f, 3.6f, new Color("3f2618"));
            // Le nom d'Horus du roi, en frise au-dessus de la porte.
            for (int k = 0; k < 5; k++)
            {
                float x = Wide / 2 - 2.5f + k;
                p.DrawColoredPolygon(new[] { p.P(x + 0.12f, Deep - 0.25f, 4.3f), p.P(x + 0.88f, Deep - 0.25f, 4.3f), p.P(x + 0.88f, Deep - 0.25f, 4.9f), p.P(x + 0.12f, Deep - 0.25f, 4.9f) }, k % 2 == 0 ? new Color("4f7f86") : new Color("b5533a"));
            }
        });

        // L'avant-cour : un muret, deux stèles au nom du roi, et le passage d'une chaussée à l'autre.
        float half = WayWide / 2, axis = 7f; // la chaussée basse arrive à sept mètres du temple
        void Low(float x, float y, float wide, float deep) => _parts.Add(Piece(fore, fore + new Vector2(x + wide / 2, y + deep / 2) / Cell, p => p.Box(x, y, wide, deep, 0, ForeHigh * p.Built, Stone, 0.2f)));
        Low(0, 0, ForeThick, axis - half); Low(0, axis + half, ForeThick, foreDeep - axis - half);
        Low(Wide - ForeThick, 0, ForeThick, axis - half); Low(Wide - ForeThick, axis + half, ForeThick, foreDeep - axis - half);
        Low(0, foreDeep - ForeThick, Wide / 2, ForeThick); Low(Wide / 2, foreDeep - ForeThick, Wide / 2, ForeThick);
        foreach (float x in new[] { Wide / 2 - 5.2f, Wide / 2 + 3.6f })
            _parts.Add(Piece(fore, fore + new Vector2(x + 0.8f, 2.4f) / Cell, p =>
            {
                p.Box(x, 2f, 1.6f, 0.8f, 0, SteleHigh * p.Built, new Color("f8efd6"), 0, 9);
                if (p.Built < 1) return;
                // Sommet arrondi et cadre gravé au nom d'Horus.
                var arc = Enumerable.Range(0, 9).Select(k => { float a = Mathf.Pi * k / 8; return p.P(x + 0.8f - 0.8f * Mathf.Cos(a), 2.8f, SteleHigh + 0.6f * Mathf.Sin(a)); }).ToArray();
                p.DrawColoredPolygon(arc, new Color("efe2c0"));
                var frame = new[] { p.P(x + 0.35f, 2.8f, 1.6f), p.P(x + 1.25f, 2.8f, 1.6f), p.P(x + 1.25f, 2.8f, 4.6f), p.P(x + 0.35f, 2.8f, 4.6f), p.P(x + 0.35f, 2.8f, 1.6f) };
                p.DrawPolyline(frame, new Color("8a5a35", 0.8f), 0.8f);
            }));
    }

    /// <summary>La chaussée haute : deux murs au fruit marqué, un dallage entre eux, en tronçons d'une dizaine de mètres.</summary>
    private void Pave(Vector2[] line)
    {
        float total = 0, done = 0;
        for (int k = 1; k < line.Length; k++) total += line[k].DistanceTo(line[k - 1]);
        // De part et d'autre de l'axe, à chaque point : la bissectrice garde les murs d'un seul tenant dans les tournants.
        Vector2 Side(int k)
        {
            Vector2 a = k > 0 ? (line[k] - line[k - 1]).Normalized() : (line[1] - line[0]).Normalized(), b = k < line.Length - 1 ? (line[k + 1] - line[k]).Normalized() : a;
            var n = new Vector2(-(a + b).Y, (a + b).X).Normalized();
            return n / Mathf.Max(0.5f, n.Dot(new Vector2(-a.Y, a.X)));
        }
        for (int k = 1; k < line.Length; k++)
        {
            Vector2 a = line[k - 1], b = line[k], na = Side(k - 1), nb = Side(k);
            float length = a.DistanceTo(b);
            int parts = Math.Max(1, Mathf.RoundToInt(length));
            for (int i = 0; i < parts; i++)
            {
                float s = i / (float)parts, u = Mathf.Min(1, (i + 1.01f) / parts), at = (done + length * s) / total;
                Vector2 p0 = a.Lerp(b, s), p1 = a.Lerp(b, u), n0 = na.Lerp(nb, s), n1 = na.Lerp(nb, u);
                Vector2[] Strip(float from, float to)
                {
                    var q = new[] { p0 + n0 * from / Cell, p1 + n1 * from / Cell, p1 + n1 * to / Cell, p0 + n0 * to / Cell }.Select(v => (v - p0) * Cell).ToArray();
                    // Toujours dans le sens horaire vu du ciel : les faces visibles en dépendent.
                    float area = 0; for (int j = 0; j < 4; j++) area += q[j].Cross(q[(j + 1) % 4]);
                    if (area < 0) (q[1], q[3]) = (q[3], q[1]);
                    return q;
                }
                var floor = Strip(-WayWide / 2, WayWide / 2);
                var paving = Piece(p0, p0, p => p.DrawColoredPolygon(floor.Select(v => p.P(v.X, v.Y, 0)).ToArray(), new Color("dcc99b")));
                paving.ZIndex = -6;
                _way.Add((paving, at));
                foreach (int side in new[] { -1, 1 })
                {
                    float inner = WayWide / 2, mid = inner + WayFoot / 2;
                    Vector2[] foot = Ordered(side, inner, inner + WayFoot), head = Ordered(side, mid - WayTop / 2, mid + WayTop / 2);
                    Vector2[] Ordered(int s2, float from, float to) => s2 > 0 ? Strip(from, to) : Strip(-to, -from);
                    int seed = i;
                    _way.Add((Piece(p0, p0 + ((foot[0] + foot[2]) / 2) / Cell, p => p.Solid(foot, head, 0, WayHigh, Stone, 0.95f, 2.4f, seed)), at));
                }
            }
            done += length;
        }
    }
}
