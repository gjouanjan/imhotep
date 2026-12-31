using Godot;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Coupe nord-sud d'une pyramide : la moitié est s'efface et les salles décrites par « profil » apparaissent dans la
/// tranche, à leur vraie taille et à leur vraie place, au fil des assises et du travail des terrassiers.
/// Sous le monument, la dalle montre la roche. En s'approchant, la tranche pivote pour se présenter de face : une vraie
/// élévation, comme sur un relevé d'architecte, où les pentes des couloirs sont exactes.
/// </summary>
public partial class ProfileView : SectionView
{
    private const float PersonMeters = 1.65f;

    private ProfileDef _def = null!;
    private Backdrop _backdrop = null!;
    private Layer _slab = null!, _wall = null!, _rooms = null!, _glow = null!, _labels = null!;
    private ShaderMaterial _cut = null!;
    private Texture2D _core = null!, _strata = null!, _halo = null!;
    private Texture2D _ashlar = null!, _granite = null!, _rough = null!;
    private Vector4 _area;
    /// <summary>Centre de la base à l'écran, et trajet d'un mètre vers le nord : oblique sur le chantier, horizontal vu de face.</summary>
    private Vector2 _origin, _alongY;
    private float _facing = -1, _wallBuilt = -1, _wallDug = -1;
    private int _outer, _wallOuter = -1; // assises de l'enveloppe finale
    private int _wallPlan = -1;
    private float _cx, _cy, _time, _built, _front, _half, _top;
    private int _selected = -1, _hover = -1;
    private Vector2[][] _shapes = Array.Empty<Vector2[]>();

    public override int SelectedRoom { get => _selected; set => _selected = value; }
    public override int FindRoom(string id) => _def.Rooms.FindIndex(r => r.Id == id);
    public override (string, string, string) Tips => ("La pyramide tranchée du nord au sud, avec ses couloirs et la roche en dessous", _def.Rooms.Any(r => r.Kind == "galerie") ? "S'approcher de la Grande Galerie et des chambres, à leur vraie échelle" : "S'approcher des chambres, à leur vraie échelle",
        "Retire la moitié est pour voir les salles bâties dans la maçonnerie");

    /// <summary>Dessin délégué : chaque plan a sa profondeur et son mélange de couleurs.</summary>
    private partial class Layer : Node2D
    {
        public Action<Layer> Paint = null!;
        public override void _Draw() => Paint(this);
    }

    private Layer Add(string name, int z, Action<Layer> paint)
    {
        var l = new Layer { Name = name, Paint = paint, ZIndex = z, ZAsRelative = false, TextureRepeat = TextureRepeatEnum.Enabled, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        AddChild(l);
        return l;
    }

    public override void Init(Main main)
    {
        base.Init(main);
        var plan = main.Sim.Plan;
        _def = plan.Definition.Profile!;
        (_cx, _cy) = (plan.TileX0 + plan.TileW / 2f, plan.TileY0 + plan.TileD / 2f);
        (_half, _top) = (plan.Definition.Base.Depth / 2f * _def.BlockMeters, plan.Layers * _def.CourseMeters);
        ZIndex = -40;
        _origin = Iso.ToScreen(_cx, _cy);
        Face(0);
        _backdrop = new Backdrop(this);
        _strata = TombArt.Ground(3);
        _core = CoreTexture();
        _halo = TombArt.Glow();
        ImageTexture Art(string n, float light = 1, float contrast = 1, float saturation = 1)
        {
            var img = GD.Load<Texture2D>($"res://assets/interieur/{n}.png").GetImage();
            if (light != 1) img.AdjustBcs(light, contrast, saturation);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }
        (_ashlar, _granite, _rough) = (Art("calcaire_0"), Art("granit", 2.1f, 0.62f, 0.62f), Art("roche_0"));
        _slab = Add("Dalle", -30, PaintSlab);
        _wall = Add("Elevation", 40, PaintWall);
        _rooms = Add("Salles", 41, PaintRooms);
        _glow = Add("Lueurs", 42, PaintGlow);
        _glow.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _labels = Add("Noms", 43, PaintLabels);
        _cut = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dalle.gdshader") };
        _shapes = _def.Rooms.Select(Shape).ToArray();
        Apply();
    }

    // ------------------------------------------------------------------ géométrie

    /// <summary>Point de la tranche, en mètres (y vers le sud, z vers le haut) → pixels du monde.</summary>
    private Vector2 P(float y, float z) => _origin - y * _alongY - new Vector2(0, z * Unit);
    /// <summary>Pixels par mètre à la verticale.</summary>
    private float Unit => Iso.BlockLayerH / _def.CourseMeters;
    private Vector2 P(Vector2 m) => P(m.X, m.Y);

    /// <summary>Inverse de <see cref="P(float,float)"/>.</summary>
    private Vector2 Meters(Vector2 world)
    {
        var d = _origin - world;
        float y = d.X / _alongY.X;
        return new Vector2(y, (d.Y - y * _alongY.Y) / Unit);
    }

    /// <summary>0 : la tranche suit la perspective du chantier ; 1 : elle se présente de face.</summary>
    private void Face(float t)
    {
        if (t == _facing) return;
        _facing = t;
        float step = Iso.TileW / 4f / _def.BlockMeters;
        _alongY = new Vector2(step, -step / 2).Lerp(new Vector2(Unit, 0), t);
    }

    /// <summary>Contour d'une salle en mètres, le sol d'abord.</summary>
    private static Vector2[] Shape(ProfileDef.RoomDef r)
    {
        Vector2 a = new(r.Y0, r.Z0), b = new(r.Y1, r.Z1), up = new(0, r.Height);
        switch (r.Kind)
        {
            case "chambre_chevrons": return new[] { a, b, b + up * 0.75f, (a + b) / 2 + up, a + up * 0.75f };
            case "decharge": return new[] { a, b, b + up * 0.86f, (a + b) / 2 + up, a + up * 0.86f };
            case "encorbellement" when r.Along: return new[] { a, b, b + up, a + up }; // on voit la salle dans sa longueur : ses murs de bout sont droits
            case "encorbellement":
                // Murs droits, puis rangs de pierre qui débordent l'un après l'autre jusqu'à fermer le plafond.
                const int rows = 9;
                float half = (r.Y1 - r.Y0) / 2, lip = (half - 0.25f) / rows, from = r.Height * 0.3f, bed = (r.Height - from) / rows;
                var left = new List<Vector2>();
                var right = new List<Vector2>();
                for (int k = 0; k <= rows; k++)
                {
                    float z = k == rows ? r.Height : from + bed * k;
                    if (k > 0) { left.Add(a + new Vector2(lip * k, from + bed * (k - 1))); right.Add(b + new Vector2(-lip * k, from + bed * (k - 1))); }
                    left.Add(a + new Vector2(lip * k, z)); right.Add(b + new Vector2(-lip * k, z));
                }
                left.Reverse();
                return new[] { a, b }.Concat(right).Concat(left).ToArray();
            case "puits": case "conduit":
                // Étroits et raides : l'épaisseur se mesure en travers.
                var n = (b - a).Normalized().Orthogonal() * r.Height / 2;
                return new[] { a - n, b - n, b + n, a + n };
            case "brute":
                // Taillée puis abandonnée : le sol et le plafond restent bosselés.
                float w = r.Y1 - r.Y0;
                return new[] { a + new Vector2(0, 0.6f), a + new Vector2(w * 0.16f, 0.1f), a + new Vector2(w * 0.3f, 0.7f), a + new Vector2(w * 0.42f, -0.5f), a + new Vector2(w * 0.58f, -0.3f), a + new Vector2(w * 0.7f, 0.4f), b,
                    b + up * 0.9f, a + new Vector2(w * 0.66f, r.Height), a + new Vector2(w * 0.35f, r.Height * 0.93f), a + up };
            default: return new[] { a, b, b + up, a + up };
        }
    }

    /// <summary>Parties visibles d'un contour : ce qui est bâti au-dessus du sol, ce qui est creusé dessous.</summary>
    private IEnumerable<Vector2[]> Existing(Vector2[] shape, bool below, bool late = false)
    {
        const float far = 400;
        IEnumerable<Vector2[]> Keep(float y0, float z0, float y1, float z1) => Geometry2D.IntersectPolygons(shape, new Vector2[] { new(y0, z0), new(y1, z0), new(y1, z1), new(y0, z1) });
        if (_built > 0) foreach (var p in Core() is { } core ? Geometry2D.IntersectPolygons(shape, core) : Keep(-far, 0, far, _built)) yield return p;
        if (below && _front > (late ? 500 : -far)) foreach (var p in Keep(-far, -far, _front, 0)) yield return p;
    }

    /// <summary>Contour en gradins de l'ancien projet, tant que l'enveloppe ne le dépasse pas : les couloirs s'arrêtent à sa face.</summary>
    private Vector2[]? Core()
    {
        var stages = Main.Sim.Plan.Stages;
        int high = Mathf.RoundToInt(_built / _def.CourseMeters);
        if (stages.Count < 2 || _outer >= Math.Min(high, stages[^2].Count)) return null;
        var side = new List<Vector2>();
        for (int c = 0; c < high; c++)
        {
            float half = stages[c < _outer ? ^1 : ^2][c].Depth / 2f * _def.BlockMeters;
            side.Add(new Vector2(half, c * _def.CourseMeters));
            side.Add(new Vector2(half, (c + 1) * _def.CourseMeters));
        }
        return side.Concat(side.AsEnumerable().Reverse().Select(p => new Vector2(-p.X, p.Y))).ToArray();
    }

    private float RoomProgress(ProfileDef.RoomDef r)
    {
        if (r.High <= 0 || r.Dug) return Mathf.Clamp((_front - r.Y0) / Math.Max(0.1f, r.Y1 - r.Y0), 0, 1);
        return Mathf.Clamp((_built - Math.Max(0, r.Low)) / (r.High - Math.Max(0, r.Low)), 0, 1);
    }

    public override Vector2 RoomCenter(int room)
    {
        var s = _shapes[room];
        return P(s.Aggregate(Vector2.Zero, (a, b) => a + b) / s.Length);
    }

    /// <summary>Un point d'une salle, décalé en mètres vers le sud et vers le haut.</summary>
    public Vector2 RoomPlace(string id, float south, float up)
    {
        var s = _shapes[FindRoom(id)];
        return P(s.Aggregate(Vector2.Zero, (a, b) => a + b) / s.Length + new Vector2(south, up));
    }

    /// <summary>Milieu de la coupe entière, de la pointe au fond de la dalle.</summary>
    public Vector2 Middle => P(0, (_top - _def.Below) / 2);

    public override int RoomUnder(Vector2 world)
    {
        var at = Meters(world);
        float reach = 9f / Main.Camera.Zoom.X / 4.5f; // quelques pixels de tolérance : les couloirs sont fins
        int best = -1;
        float bestD = reach;
        for (int k = 0; k < _shapes.Length; k++)
        {
            if (RoomProgress(_def.Rooms[k]) <= 0) continue;
            var s = _shapes[k];
            float d = float.MaxValue;
            for (int i = 0; i < s.Length; i++) d = Math.Min(d, at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, s[i], s[(i + 1) % s.Length])));
            if (Geometry2D.IsPointInPolygon(at, s)) d = -1 / (1 + Area(s)); // la plus petite salle l'emporte
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }

    private static float Area(Vector2[] s)
    {
        float a = 0;
        for (int i = 0; i < s.Length; i++) a += s[i].Cross(s[(i + 1) % s.Length]);
        return Mathf.Abs(a) / 2;
    }

    public override RoomCard Card(int room)
    {
        var r = _def.Rooms[room];
        float p = RoomProgress(r);
        string state = r.Dug
            ? p <= 0 ? "Les terrassiers n'y sont pas encore." : p < 1 ? $"Creusement : {p * 100:F0} %." : r.Kind == "encorbellement" ? "Bâtie au fond de la fosse." : "Creusée dans la roche."
            : p <= 0 ? "Les assises n'ont pas encore atteint ce niveau." : p < 1 ? $"Se bâtit avec les assises : {p * 100:F0} %." : "Bâtie.";
        return new RoomCard(r.Name, r.Text, p, state);
    }

    // ------------------------------------------------------------------ vues

    protected override (Vector2 pos, float zoom) Frame(SiteView view)
    {
        if (view == SiteView.Inside)
        {
            // La Grande Galerie et les chambres, ou ce qui en existe déjà.
            var built = _def.Rooms.Where(r => r.Kind is not ("conduit" or "puits") && RoomProgress(r) > 0).ToList();
            var high = built.Where(r => r.Low > 20).ToList();
            if (high.Count > 0) built = high;
            if (built.Count == 0 && _def.Rooms.Any(r => r.Kind == "encorbellement")) built = _def.Rooms.Where(r => r.Kind == "encorbellement").ToList();
            if (built.Any(r => r.Kind == "encorbellement")) built = built.Where(r => r.Kind == "encorbellement").ToList();
            if (built.Count == 0) built = _def.Rooms.Where(r => r.Low > 20 && r.Kind is not ("conduit" or "puits")).ToList();
            if (built.Count == 0) built = _def.Rooms; // rien n'est encore creusé, et tout est sous la pyramide
            // Le cadrage vise la vue de face, où la caméra arrive.
            float before = _facing;
            Face(1);
            var points = built.SelectMany(r => Shape(r)).Select(P).ToList();
            Face(before);
            var box = new Rect2(points[0], Vector2.Zero);
            foreach (var p in points) box = box.Expand(p);
            return Fit(box.Grow(26), 1f, 3f);
        }
        var plan = Main.Sim.Plan;
        var area = SlabArea();
        var r2 = new Rect2(P(0, _top), Vector2.Zero);
        r2 = r2.Expand(Iso.ToScreen(area.Z, area.W) + new Vector2(0, Depth)).Expand(Iso.ToScreen(plan.TileX0 - 2, area.W)).Expand(Iso.ToScreen(area.Z, area.Y) + new Vector2(250, 0));
        return Fit(r2.Grow(60), 0.3f, 1f);
    }

    private float Depth => _def.Below / _def.CourseMeters * Iso.BlockLayerH;

    /// <summary>La dalle s'arrête au plan de coupe ; elle garde la rampe tant qu'elle existe.</summary>
    private Vector4 SlabArea()
    {
        var plan = Main.Sim.Plan;
        var site = Main.Sim.Site;
        float x0 = plan.TileX0 - 3;
        for (int c = 0; c < site.RampColumns; c++)
            if (site.RampTop[c] > site.RampBase[c]) { x0 = Math.Min(x0, (site.RampMinX + c) / 2 - 2); break; }
        return new Vector4(x0, plan.TileY0 - 5, _cx, plan.TileY0 + plan.TileD + 2);
    }

    protected override void Apply()
    {
        var sim = Main.Sim;
        // Autour d'un projet déjà bâti, l'enveloppe monte de l'extérieur : le cœur, avec ses salles, reste à sa hauteur.
        var course = sim.Plan.Courses[Math.Min(sim.Site.CurrentCourse, sim.Plan.Courses.Count - 1)];
        bool wrapping = course.Stage == sim.Plan.Stages.Count - 1;
        _outer = sim.Site.AllPlaced ? sim.Plan.Layers : wrapping ? course.Layer : 0;
        _built = (sim.Site.AllPlaced ? sim.Plan.Layers : Math.Max(course.Layer, course.Stage > 0 ? sim.Plan.Stages[course.Stage - 1].Count : 0)) * _def.CourseMeters;
        // Le front de taille avance du pied de la descenderie jusqu'au bout de la chambre souterraine.
        float dug = sim.DigPlan.Count == 0 ? 1 : sim.DugCells / (float)sim.DigPlan.Count;
        var under = _def.Rooms.Where(r => r.Low < 0 && r.Kind != "puits").ToList();
        if (under.Count > 0)
        {
            float from = under.Min(r => r.Z0 > 0 && r.Z1 < 0 ? r.Y0 + (r.Y1 - r.Y0) * r.Z0 / (r.Z0 - r.Z1) : r.Y0);
            _front = dug <= 0 ? -1000 : dug >= 1 ? 1000 : Mathf.Lerp(from, under.Max(r => r.Y1), dug);
        }

        float cut = Ease(Mathf.Clamp(Mix * 1.4f, 0, 1)), dive = Mathf.Clamp(Mix - 1, 0, 1), open = Main.Opening * Main.Opening * Main.Opening;
        _area = SlabArea();
        // Le chantier s'efface pendant que la tranche pivote.
        float site = 1 - Ease(Mathf.Clamp(dive * 2.6f, 0, 1));
        Face(Ease(Mathf.Clamp(dive * 1.5f - 0.25f, 0, 1)));
        Main.Cut(Mix > 0 ? _cut : null, _area, cut, site, site <= 0);
        if (Main.Camera is { } cam) cam.Closest = Mix > 0 || Main.Opened ? 10f : IsoCamera.Nearest;
        _cut.SetShaderParameter("dalle", _area);
        _cut.SetShaderParameter("coupe", cut);
        _cut.SetShaderParameter("opacite", site);
        Visible = Mix > 0 || open > 0;
        _slab.Visible = Mix > 0 && site > 0;
        _slab.Modulate = new Color(1, 1, 1, cut * site);
        _wall.Visible = dive > 0;
        _wall.Modulate = new Color(1, 1, 1, Ease(Mathf.Clamp(dive * 2.6f, 0, 1)));
        if (_wall.Visible && (_wallBuilt != _built || _wallOuter != _outer || _wallDug != _facing || _wallPlan != sim.PlanVersion)) { (_wallBuilt, _wallOuter, _wallDug, _wallPlan) = (_built, _outer, _facing, sim.PlanVersion); _top = sim.Plan.Layers * _def.CourseMeters; _wall.QueueRedraw(); }
        _rooms.Modulate = _glow.Modulate = _labels.Modulate = new Color(1, 1, 1, Math.Max(open, _wall.Modulate.A * dive));
        if (Mix > 0) _backdrop.Cover(Main.Camera.VisibleWorldRect().Grow(300)); else _backdrop.Cover(new Rect2());
    }

    protected override void RefreshRooms(double delta, float alpha, int gameSpeed)
    {
        if (!Visible) return;
        _time += (float)delta * Math.Min(gameSpeed, 3);
        _hover = Main.Opening >= 1 ? RoomUnder(GetGlobalMousePosition()) : -1;
        foreach (var l in new[] { _slab, _rooms, _glow, _labels }) if (l.Visible) l.QueueRedraw();
    }

    // ------------------------------------------------------------------ dessin

    private void PaintSlab(Layer on)
    {
        Vector2 west = Iso.ToScreen(_area.X, _area.W), south = Iso.ToScreen(_area.Z, _area.W), east = Iso.ToScreen(_area.Z, _area.Y);
        DrawSlabFace(on, west, south, 0.80f, Depth, _strata, 0.34f);
        DrawSlabFace(on, south, east, 0.92f, Depth, _strata, 0.42f);
        // Bancs de calcaire, à peine marqués.
        for (int k = 1; k < 6; k++)
        {
            var d = new Vector2(0, Depth * (k + 0.3f * Mathf.Sin(k * 2.1f)) / 6.4f);
            on.DrawPolyline(new[] { west + d, south + d, east + d }, new Color("2a1c16", 0.22f), 1.5f, true);
        }
    }

    /// <summary>
    /// La maçonnerie et la roche, dessinées dans le plan de la tranche. Redessinées seulement quand la pyramide monte
    /// ou que la tranche pivote. La pierre reste dans la pénombre : ce sont les salles qui éclairent.
    /// </summary>
    private void PaintWall(Layer on)
    {
        var plan = Main.Sim.Plan;
        Vector2[] Rect(float y0, float z0, float y1, float z1) => new[] { P(y0, z0), P(y1, z0), P(y1, z1), P(y0, z1) };
        const float ground = 900, low = -160;
        Color rockTop = new("8a6c4c"), rockLow = new("1c1310");
        // Fin de journée sur le plateau.
        Color high = new("232746"), mid = new("70506a"), glow = new("e3a25f");
        on.DrawPolygon(Rect(-ground, 0, ground, 75), new[] { glow, glow, mid, mid });
        on.DrawPolygon(Rect(-ground, 75, ground, 190), new[] { mid, mid, high, high });
        on.DrawColoredPolygon(Rect(-ground, 190, ground, 900), high);
        on.DrawPolygon(Rect(-ground, low, ground, 0), new[] { rockLow, rockLow, rockTop, rockTop }, new Vector2[] { new(0, 3.2f), new(18, 3.2f), new(18, 0), new(0, 0) }, _strata);
        on.DrawColoredPolygon(Rect(-ground, -900, ground, low), rockLow);
        on.DrawColoredPolygon(Rect(-ground, -0.1f, ground, 1.1f), new Color("a98553"));
        if (_built <= 0) return;

        int courses = Mathf.RoundToInt(_built / _def.CourseMeters);
        bool smooth = Main.Sim.IsComplete;
        void Stones(Vector2[] shape, Color tint, bool granite = false)
        {
            var corners = shape.Distinct().ToArray(); // la dernière assise finit en pointe
            on.DrawPolygon(corners.Select(P).ToArray(), new[] { tint }, corners.Select(m => granite ? new Vector2(m.X / 5.2f, -m.Y / 7.8f) : new Vector2(-m.X / CoreSpan.X, -m.Y / CoreSpan.Y)).ToArray(), granite ? _granite : _core);
        }
        for (int c = 0; c < courses; c++)
        {
            float z0 = c * _def.CourseMeters, z1 = z0 + _def.CourseMeters, w = _half - c / 2 * _def.BlockMeters;
            float a = smooth ? _half * (1 - z0 / _top) : w, b = smooth ? _half * (1 - z1 / _top) : w;
            if (plan.Definition.Faces is { } faces)
            {
                float Out(int k) => Math.Max(0.01f, _half - faces.Recess(k) / (float)faces.Grain * _def.BlockMeters);
                (a, b) = smooth ? (Out(c), Out(c + 1)) : (_half - faces.Inset(c) * _def.BlockMeters, _half - faces.Inset(c) * _def.BlockMeters);
            }
            bool bare = c >= _outer; // l'ancien projet, encore sans son enveloppe
            if (bare) a = b = plan.Stages[^2][c].Depth / 2f * _def.BlockMeters;
            uint h = (uint)(c * 2654435761u) >> 8;
            float tone = 0.40f + h % 17 / 700f + 0.10f * c / plan.Layers;
            Stones(new Vector2[] { new(-a, z0), new(a, z0), new(b, z1), new(-b, z1) }, new Color(tone, tone * 0.82f, tone * 0.62f));
            // Parement : une peau claire de Tourah sur les deux faces, de granit au pied s'il y en a.
            const float skin = 3.2f;
            bool granite = plan.Definition.Stones.LowCasing is { } foot && c < foot.Courses && foot.Material.StartsWith("granit");
            foreach (int side in new[] { -1, 1 })
                if (b > skin && !bare) Stones(new Vector2[] { new(side * a, z0), new(side * b, z1), new(side * (b - skin), z1), new(side * (a - skin), z0) }, granite ? new Color("d39a8c") : new Color("cdbf9d"), granite);
        }
        // Contour des projets que la forme finale a enveloppés.
        for (int g = 0; g < plan.Stages.Count - 1; g++)
        {
            var edge = new List<(float W, float Z)>();
            foreach (var c in plan.Stages[g].Where(c => c.Layer < courses)) { edge.Add((c.Depth / 2f * _def.BlockMeters, c.Layer * _def.CourseMeters)); edge.Add((c.Depth / 2f * _def.BlockMeters, (c.Layer + 1) * _def.CourseMeters)); }
            if (edge.Count == 0) continue;
            var line = edge.Select(e => P(-e.W, e.Z)).Concat(edge.AsEnumerable().Reverse().Select(e => P(e.W, e.Z))).ToArray();
            on.DrawPolyline(line, new Color("ffd9a0", 0.55f), 1.1f, true);
        }
        // Rocher naturel laissé au centre de la première assise.
        int rock = plan.BedrockAt(plan.OriginBX + plan.Definition.Base.Width / 2, plan.OriginBY + plan.Definition.Base.Depth / 2), cells = 0;
        for (int by = 0; by < plan.Definition.Base.Depth; by++) if (plan.BedrockAt(plan.OriginBX + plan.Definition.Base.Width / 2, plan.OriginBY + by) > 0) cells++;
        if (rock > 0)
        {
            float w = cells / 2f * _def.BlockMeters, top = rock * _def.CourseMeters;
            var crest = new List<Vector2> { P(-w, 0) };
            for (int k = 0; k <= 24; k++) crest.Add(P(-w + 2 * w * k / 24, top * (0.80f + 0.2f * Mathf.Sin(k * 1.9f) * Mathf.Cos(k * 0.7f))));
            crest.Add(P(w, 0));
            on.DrawPolygon(crest.ToArray(), new[] { new Color("8a6c4c") }, crest.Select(p => (p - _origin) / new Vector2(400, 200)).ToArray(), _strata);
            on.DrawPolyline(crest.ToArray(), new Color("2a1a10", 0.6f), 0.5f, true);
        }
    }

    /// <summary>Étendue de la texture de maçonnerie, en mètres.</summary>
    private static readonly Vector2 CoreSpan = new(25.6f, 12.8f);

    /// <summary>Maçonnerie du cœur, répétable : lits de 0,8 m, blocs équarris de largeurs inégales, joints de mortier.</summary>
    private static ImageTexture CoreTexture()
    {
        const int w = 512, h = 256, bed = 16;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        var rng = new Random(2560);
        for (int row = 0; row < h / bed; row++)
        {
            int start = rng.Next(20), x = 0;
            while (x < w)
            {
                int width = rng.Next(18, 40);
                if (w - x - width < 18) width = w - x;
                float tone = 0.86f + (float)rng.NextDouble() * 0.14f, warm = (float)rng.NextDouble() * 0.05f;
                for (int j = 0; j < bed; j++)
                    for (int i = 0; i < width; i++)
                    {
                        bool joint = j == bed - 1 || i == width - 1, corner = (i == 0 || i == width - 2) && (j == 0 || j == bed - 2);
                        float v = joint || corner ? 0.52f : tone * (j == 0 ? 1.07f : j == bed - 2 ? 0.90f : 1) - (rng.Next(9) == 0 ? 0.05f : 0);
                        img.SetPixel((x + i + start) % w, row * bed + j, new Color(v, v * (1 - warm * 0.5f), v * (1 - warm)));
                    }
                x += width;
            }
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static readonly Color Lit = new("d9b98a"), Dim = new("5d4530"), GraniteLit = new("f0b9a2"), GraniteDim = new("7d554a"), RockLit = new("a88760"), RockDim = new("47331f");

    private void Fill(Layer on, IEnumerable<Vector2[]> parts, Texture2D texture, Color low, Color high, float z0, float z1)
    {
        foreach (var part in parts)
        {
            if (Area(part) < 0.002f) continue;
            var points = part.Select(P).ToArray();
            // Éclairé par le bas, où sont les lampes.
            var colors = part.Select(m => low.Lerp(high, Mathf.Clamp((m.Y - z0) / Math.Max(0.5f, z1 - z0), 0, 1))).ToArray();
            on.DrawPolygon(points, colors, part.Select(m => new Vector2(m.X / 5.2f, -m.Y / 7.8f)).ToArray(), texture);
        }
    }

    /// <summary>Le passage tel qu'il est percé à cet instant, depuis la chambre basse.</summary>
    private Vector2[] Bore(ProfileDef.RoomDef r)
    {
        Vector2 a = new(r.Y0, r.Z0), b = a.Lerp(new Vector2(r.Y1, r.Z1), Bored), up = new(0, r.Height);
        return new[] { a, b, b + up, a + up };
    }

    private void PaintRooms(Layer on)
    {
        float px = 1f / Main.Camera.Zoom.X; // un pixel d'écran
        bool below = Mix > 0;
        // Maçonnerie soignée autour des salles, d'abord : les vides la recouvrent ensuite.
        // Les conduits passent derrière : les vrais contournent la Grande Galerie.
        foreach (var r in _def.Rooms.Where(r => r.Kind == "conduit"))
            foreach (var (a, b) in Clip(new Vector2(r.Y0, r.Z0), new Vector2(r.Y1, r.Z1))) on.DrawLine(P(a), P(b), new Color("38261b"), Math.Max(1.1f, 1.3f * px), true);
        for (int k = 0; k < _shapes.Length; k++)
        {
            var r = _def.Rooms[k];
            if (r.Id == "tunnel" && Bored <= 0) continue;
            var shape = r.Id == "tunnel" && Bored < 1 ? Bore(r) : _shapes[k];
            if (r.Kind is "conduit" or "puits" or "brute" || r.Dug) continue;
            float grow = r.Kind is "granit" or "decharge" ? 1.5f : r.Kind == "couloir" ? 0.4f : 0.9f;
            bool granite = r.Kind is "granit" or "decharge";
            var stone = granite ? new Color("eec0ae") : new Color("f6e8c8");
            foreach (var big in Geometry2D.OffsetPolygon(shape, grow, Geometry2D.PolyJoinType.Miter))
                foreach (var part in Existing(big, false))
                {
                    if (Area(part) < 0.01f) continue;
                    on.DrawPolygon(part.Select(P).ToArray(), new[] { stone }, part.Select(m => granite ? new Vector2(m.X / 5.2f, -m.Y / 7.8f) : new Vector2(-m.X / CoreSpan.X, -m.Y / CoreSpan.Y)).ToArray(), granite ? _granite : _core);
                    var line = part.Append(part[0]).Select(P).ToArray();
                    on.DrawPolyline(line, new Color("6b4a30", 0.75f), Math.Max(0.35f, px), true);
                }
        }
        for (int k = 0; k < _shapes.Length; k++)
        {
            var r = _def.Rooms[k];
            if (r.Id == "tunnel" && Bored <= 0) continue;
            var shape = r.Id == "tunnel" && Bored < 1 ? Bore(r) : _shapes[k];
            var parts = Existing(shape, below, r.Kind == "puits").ToList();
            if (parts.Count == 0) continue;
            if (r.Kind == "conduit")
            {
                if (k == _selected || k == _hover) foreach (var (a, b) in Clip(new Vector2(r.Y0, r.Z0), new Vector2(r.Y1, r.Z1))) on.DrawLine(P(a), P(b), new Color("ffd84a"), 2.4f * px, true);
                continue;
            }
            var (texture, low, high) = r.Kind switch
            {
                "granit" or "decharge" => (_granite, GraniteLit, GraniteDim),
                "brute" or "puits" => (_rough, RockLit, RockDim),
                _ => (_ashlar, Lit, Dim),
            };
            Fill(on, parts, texture, low, high, Math.Min(r.Z0, r.Z1), r.High);
            Details(on, r, px);
            foreach (var part in parts)
            {
                bool marked = k == _selected || k == _hover;
                on.DrawPolyline(part.Append(part[0]).Select(P).ToArray(), marked ? new Color("ffd84a") : new Color("2b1b14"), marked ? 2.4f * px : Math.Max(0.4f, px), true);
            }
        }
        Plugs(on);
        Figures(on);
        LastMen(on);
    }

    /// <summary>Partie d'un segment sous le niveau bâti et au-dessus du sol.</summary>
    private IEnumerable<(Vector2, Vector2)> Clip(Vector2 a, Vector2 b)
    {
        if (a.Y > b.Y) (a, b) = (b, a);
        if (a.Y >= _built) yield break;
        yield return (a, b.Y <= _built ? b : a.Lerp(b, (_built - a.Y) / (b.Y - a.Y)));
    }

    private void Line(Layer on, Vector2 a, Vector2 b, Color c, float width)
    {
        foreach (var (p, q) in Clip(a, b)) on.DrawLine(P(p), P(q), c, width, true);
    }

    private void Box(Layer on, float y0, float z0, float y1, float z1, Color c)
    {
        if (z1 > _built && z0 >= 0) return;
        on.DrawColoredPolygon(new[] { P(y0, z0), P(y1, z0), P(y1, z1), P(y0, z1) }, c);
    }

    /// <summary>Pendant un récit, les fissures s'ouvrent quand la pente raide approche du coude, puis on cale les troncs un à un.</summary>
    private float Strain => !Main.Sim.Told ? 1 : Mathf.Clamp((Main.Sim.StoryNow.Stones - 2.85f) / 0.15f, 0, 1);

    /// <summary>Part percée du passage qui relie les deux appartements : on l'a taillé après coup.</summary>
    private float Bored => !Main.Sim.Told ? 1 : Mathf.Clamp((Main.Sim.StoryNow.Stones - 2f) / 0.05f, 0, 1);

    /// <summary>Une fissure qui descend dans la voûte, rebouchée au plâtre.</summary>
    private void Crack(Layer on, ProfileDef.RoomDef r, float grow)
    {
        for (int n = 0; n < 2; n++)
        {
            float x = r.Y0 + (r.Y1 - r.Y0) * (n == 0 ? 0.30f : 0.72f), top = r.Z0 + r.Height * (n == 0 ? 0.62f : 0.48f), low = Mathf.Lerp(top, r.Z0 + r.Height * 0.06f, Mathf.Clamp(grow * 1.6f - n * 0.4f, 0, 1));
            var line = new List<Vector2>();
            for (int k = 0; k <= 9; k++)
            {
                float z = top - (top - r.Z0) * k / 9f;
                if (z < low) break;
                line.Add(P(x + 0.34f * Mathf.Sin(k * 2.3f + n * 1.7f) + (k - 4) * (n == 0 ? 0.07f : -0.06f), z));
            }
            if (line.Count < 2) continue;
            on.DrawPolyline(line.ToArray(), new Color("f3ead6", 0.75f), 1.1f, true);
            on.DrawPolyline(line.ToArray(), new Color("1d120c", 0.95f), 0.42f, true);
        }
    }

    private void Details(Layer on, ProfileDef.RoomDef r, float px)
    {
        Vector2 a = new(r.Y0, r.Z0), b = new(r.Y1, r.Z1);
        switch (r.Kind)
        {
            case "galerie":
                // Sept rangs en surplomb : autant de lignes d'ombre qui filent vers le haut, et la banquette au pied.
                for (int k = 0; k < 7; k++)
                {
                    var up = new Vector2(0, r.Height * (0.27f + k * 0.104f));
                    Line(on, a + up, b + up, new Color("2e1d12", 0.55f), 0.55f);
                    Line(on, a + up + new Vector2(0, 0.16f), b + up + new Vector2(0, 0.16f), new Color("f0d3a0", 0.40f), 0.3f);
                }
                Line(on, a + new Vector2(0, 0.6f), b + new Vector2(0, 0.6f), new Color("f3dcb0", 0.75f), 0.35f);
                break;
            case "encorbellement" when r.Along:
                // Le long mur, de face : quatre mètres d'aplomb, puis onze rangs dont chacun fait une ombre.
                for (int k = 0; k <= 10; k++)
                {
                    var up = new Vector2(0, r.Height * (0.325f + 0.675f * k / 11));
                    Line(on, a + up, b + up, new Color("2e1d12", 0.55f), 0.32f);
                    Line(on, a + up + new Vector2(0, 0.13f), b + up + new Vector2(0, 0.13f), new Color("f0d3a0", 0.35f), 0.2f);
                }
                if (r.Stairs && Sealed >= 2) Stairs(on, r);
                break;
            case "encorbellement":
                for (int k = 0; k <= 9; k++)
                {
                    float z = r.Z0 + r.Height * (0.3f + 0.7f * k / 9), inset = ((r.Y1 - r.Y0) / 2 - 0.25f) * k / 9;
                    if (k < 9) Line(on, new Vector2(r.Y0 + inset, z), new Vector2(r.Y1 - inset, z), new Color("2e1d12", 0.45f), 0.3f);
                }
                if (Main.Sim.Told && Main.Sim.Config.Monument.Faces is { CanBend: true } && Strain > 0) Crack(on, r, Strain);
                if (r.Coffin) Coffin(on, r);
                if (r.Beams) for (int k = 0; k < 4; k++)
                {
                    if (Strain < 0.4f + k * 0.15f) break;
                    // Troncs de cèdre calés d'un mur à l'autre.
                    float z = r.Z0 + 2.2f + k * 1.9f;
                    Box(on, r.Y0, z, r.Y1, z + 0.38f, new Color("7a4a26"));
                    Line(on, new Vector2(r.Y0, z + 0.36f), new Vector2(r.Y1, z + 0.36f), new Color("c98d52", 0.8f), 0.3f);
                }
                break;
            case "decharge":
                // Cinq vides bas séparés par des poutres de granit, puis les chevrons de calcaire.
                for (int k = 1; k <= 5; k++)
                {
                    float z = r.Z0 + r.Height * 0.86f * k / 5f;
                    if (z > _built) break;
                    var beam = new Vector2[] { new(r.Y0, z - 1.65f), new(r.Y1, z - 1.65f), new(r.Y1, z), new(r.Y0, z) };
                    on.DrawPolygon(beam.Select(P).ToArray(), new[] { new Color("dcaa98") }, beam.Select(m => new Vector2(m.X / 5.2f + k * 0.37f, -m.Y / 7.8f)).ToArray(), _granite);
                    Line(on, new Vector2(r.Y0, z - 1.65f), new Vector2(r.Y1, z - 1.65f), new Color("4a2d26", 0.8f), 0.35f);
                }
                break;
            case "chambre_chevrons" when r.SunkCoffin && Main.Sim.Told:
                // Le sarcophage est encastré dans le sol, dans le sens nord-sud ; le couvercle s'y pose aux funérailles, et finit de travers, cassé.
                float lid = r.Z0 + 0.45f, left = (r.Y0 + r.Y1) / 2 - 1.3f;
                SlabBox(on, left, r.Z0 - 0.6f, left + 2.6f, lid, new Color("7a4c40"));
                if (Sealed is > 0 and < 2) SlabBox(on, left - 0.06f, lid, left + 2.66f, lid + 0.24f, new Color("a56f60"));
                else if (Sealed >= 2) SlabBox(on, left + 1.7f, lid, left + 3.1f, lid + 0.24f, new Color("a56f60"));
                break;
            case "couloir" when r.Portcullis > 0 && Main.Sim.Told:
                // La herse attend dans le plafond, retenue par ses cales ; Belzoni l'a relevée à moitié.
                float at = r.Y0 + r.Portcullis, fall = Sealed >= 2 ? 0.45f : Ease(Mathf.Clamp((Sealed - 0.1f) / 0.75f, 0, 1)), under = r.Z0 + (r.Height - 0.1f) * (1 - fall);
                Line(on, new Vector2(at - 0.1f, r.Z0), new Vector2(at - 0.1f, r.Z0 + r.Height * 2), new Color("3a201a", 0.8f), 0.25f); Line(on, new Vector2(at + 0.8f, r.Z0), new Vector2(at + 0.8f, r.Z0 + r.Height * 2), new Color("3a201a", 0.8f), 0.25f);
                SlabBox(on, at, under, at + 0.7f, under + r.Height + 0.1f, new Color("c07a68"));
                break;
            case "granit" when r.Y1 - r.Y0 > 4.5f:
                // Sarcophage, contre le mur ouest. Dans un récit, on le pose avant les murs ; son couvercle n'y est qu'entre les funérailles et le pillage.
                if (_built < r.Z0 + (Main.Sim.Told ? 0 : 1.05f)) break;
                Sarcophagus(on, r.Y0 + 1.5f, r.Z0);
                if (Main.Sim.Told && Sealed is > 0 and < 2) SlabBox(on, r.Y0 + 1.42f, r.Z0 + 1.05f, r.Y0 + 3.88f, r.Z0 + 1.32f, new Color("a56f60"));
                break;
            case "granit" when _built >= r.High:
                for (int k = 0; k < 3; k++)
                {
                    // Trois herses retenues au-dessus du passage ; on lâche les cordes l'une après l'autre. Les pillards les ont brisées.
                    float y = r.Y0 + 0.7f + k * 0.85f, down = Ease(Mathf.Clamp((Sealed - 0.04f - (2 - k) * 0.09f) / 0.08f, 0, 1)), low = r.Z0 + 1.5f * (1 - down), top = low + r.Height - 1.7f;
                    Line(on, new Vector2(y, r.Z0), new Vector2(y, r.Z0 + r.Height), new Color("4a2d26", 0.7f), 0.2f);
                    if (Sealed >= 2) continue;
                    Line(on, new Vector2(y + 0.25f, top), new Vector2(y + 0.25f, r.Z0 + r.Height), new Color("d9b26a"), 0.35f);
                    SlabBox(on, y, low, y + 0.5f, top, new Color("a56f60"));
                }
                break;
        }
    }

    /// <summary>Avancement de la fermeture : 0 ouvert, 1 scellé, 2 rouvert et pillé.</summary>
    private float Sealed => Main.Sim.Told ? Main.Sim.StoryNow.Sealed : 0;

    /// <summary>La chambre du roi pendant un récit : son cercueil de cèdre, vu par le bout ; après les pilleurs, le trou de quatre mètres laissé dans le sol.</summary>
    private void Coffin(Layer on, ProfileDef.RoomDef r)
    {
        if (!Main.Sim.Told || _built < r.High) return;
        float mid = (r.Y0 + r.Y1) / 2;
        if (Sealed is > 0 and < 2)
        {
            SlabBox(on, mid - 0.55f, r.Z0, mid + 0.55f, r.Z0 + 1.0f, new Color("8a5428"));
            SlabBox(on, mid - 0.62f, r.Z0 + 1.0f, mid + 0.62f, r.Z0 + 1.16f, new Color("a4692f"));
        }
        if (Sealed < 2) return;
        float[] left = { 0, 0.25f, 0.2f, 0.7f, 0.6f, 1.1f }, right = { 0, 0.15f, 0.55f, 0.5f, 1.0f, 0.9f };
        var hole = new List<Vector2>();
        for (int k = 0; k < 6; k++) { hole.Add(new(r.Y0 + left[k], r.Z0 - k * 0.72f)); hole.Add(new(r.Y0 + left[k], r.Z0 - (k + 1) * 0.72f)); }
        for (int k = 5; k >= 0; k--) { hole.Add(new(r.Y1 - right[k], r.Z0 - (k + 1) * 0.72f)); hole.Add(new(r.Y1 - right[k], r.Z0 - k * 0.72f)); }
        on.DrawColoredPolygon(hole.Select(P).ToArray(), new Color("4a2f1e"));
        on.DrawPolyline(hole.Select(P).ToArray(), new Color("2b1b14"), 0.4f, true);
        for (int k = 0; k < 5; k++) SlabBox(on, r.Y0 + 1.2f + k * 0.42f, r.Z0 - 4.3f, r.Y0 + 1.55f + k * 0.42f, r.Z0 - 4.05f + k * 7 % 3 * 0.12f, new Color("9c6a45"));
    }

    /// <summary>L'escalier de bois des visiteurs, du sol de la deuxième salle à la porte percée dans le mur du sud.</summary>
    private void Stairs(Layer on, ProfileDef.RoomDef r)
    {
        var wood = new Color("a87444");
        Vector2 V(float south, float up) => P(r.Y0 + south, r.Z0 + up);
        void Flight(float y0, float z0, float y1, float z1)
        {
            on.DrawLine(V(y0, z0), V(y1, z1), wood, 0.9f, true);
            on.DrawLine(V(y0, z0 + 1), V(y1, z1 + 1), wood, 0.35f, true);
            for (int k = 0; k <= 5; k++) { float y = Mathf.Lerp(y0, y1, k / 5f), z = Mathf.Lerp(z0, z1, k / 5f); on.DrawLine(V(y, z), V(y, z + 1), wood, 0.3f, true); }
        }
        foreach (var (y, z) in new[] { (7.0f, 2.9f), (8.2f, 2.9f), (2.9f, 5.25f), (3.8f, 5.25f), (7.5f, 7.6f) }) on.DrawLine(V(y, 0), V(y, z), wood.Darkened(0.3f), 0.45f, true);
        Flight(3.2f, 0, 6.9f, 2.9f); Flight(6.9f, 2.9f, 3.9f, 5.25f); Flight(3.9f, 5.25f, 7.4f, 7.6f);
        foreach (var (y0, y1, z) in new[] { (6.9f, 8.3f, 2.9f), (2.9f, 3.9f, 5.25f), (7.4f, 8.4f, 7.6f) }) on.DrawLine(V(y0, z), V(y1, z), wood, 0.9f, true);
    }

    /// <summary>Un bloc de granit posé dans la coupe, visible dès que l'assise qui le porte est là.</summary>
    private void SlabBox(Layer on, float y0, float z0, float y1, float z1, Color c)
    {
        var box = new[] { P(y0, z0), P(y1, z0), P(y1, z1), P(y0, z1) };
        on.DrawColoredPolygon(box, c);
        on.DrawLine(P(y0, z1), P(y1, z1), c.Lightened(0.35f), 0.35f, true);
        on.DrawPolyline(box.Append(box[0]).ToArray(), new Color("3a201a", 0.8f), 0.25f, true);
    }

    private void Sarcophagus(Layer on, float y, float z) { SlabBox(on, y, z, y + 2.3f, z + 1.05f, new Color("7a4c40")); }

    /// <summary>
    /// Les trois bouchons de granit : ils attendent sur le sol de la Grande Galerie, puis glissent jusqu'au bas du couloir ascendant.
    /// Ils y sont toujours.
    /// </summary>
    private void Plugs(Layer on)
    {
        if (!Main.Sim.Told) return;
        var way = _def.Rooms.Find(r => r.Id == "couloir_montant");
        var hall = _def.Rooms.Find(r => r.Kind == "galerie");
        if (way == null || hall == null || _built < hall.High) return;
        float[] size = { 1.57f, 1.67f, 1.0f };
        float end = way.Y0 + 0.6f, wait = hall.Y0 + 3.2f;
        for (int k = 0; k < 3; k++)
        {
            float t = Mathf.Clamp((Sealed - 0.40f - k * 0.10f) / 0.14f, 0, 1), y = Mathf.Lerp(wait, end, t * t); // il prend de la vitesse
            float Floor(float at) => at < hall.Y0 ? Mathf.Lerp(way.Z0, way.Z1, (at - way.Y0) / (way.Y1 - way.Y0)) : Mathf.Lerp(hall.Z0, hall.Z1, (at - hall.Y0) / (hall.Y1 - hall.Y0));
            float a = Floor(y) + 0.03f, b = Floor(y + size[k]) + 0.03f;
            var box = new[] { P(y, a), P(y + size[k], b), P(y + size[k], b + 1.1f), P(y, a + 1.1f) };
            on.DrawColoredPolygon(box, new Color("b67a69"));
            on.DrawPolyline(box.Append(box[0]).ToArray(), new Color("3a201a", 0.9f), 0.25f, true);
            (end, wait) = (end + size[k] + 0.1f, wait + size[k] + 0.6f);
        }
    }

    /// <summary>Les derniers hommes poussent les bouchons, puis redescendent par le puits de service.</summary>
    private void LastMen(Layer on)
    {
        var hall = _def.Rooms.Find(r => r.Kind == "galerie");
        var shaft = _def.Rooms.Where(r => r.Kind == "puits").ToList();
        if (hall == null || shaft.Count < 2 || Sealed is <= 0 or >= 1) return;
        float slope = (hall.Z1 - hall.Z0) / (hall.Y1 - hall.Y0);
        var road = new[] { new Vector2(shaft[0].Y0, shaft[0].Z0), new Vector2(shaft[0].Y1, shaft[0].Z1), new Vector2(shaft[1].Y1, shaft[1].Z1) };
        float first = road[0].DistanceTo(road[1]), all = first + road[1].DistanceTo(road[2]);
        for (int k = 0; k < 4; k++)
        {
            float go = Mathf.Clamp((Sealed - 0.74f - k * 0.05f) / 0.05f, 0, 1), y = Mathf.Lerp(hall.Y0 + 9.6f + k * 1.1f, hall.Y0 + 0.9f, go);
            if (go < 1) { Figure(on, go > 0 ? "ouvrier_walk" : "ouvrier_lever", North, go > 0 ? 8 : 5, k, y, hall.Z0 + (y - hall.Y0) * slope); continue; }
            float d = (Sealed - 0.79f - k * 0.05f) / 0.21f * all * 1.15f;
            if (d > all) continue; // il a rejoint le couloir du bas
            bool upright = d < first;
            var at = upright ? road[0].Lerp(road[1], d / first) : road[1].Lerp(road[2], (d - first) / (all - first));
            var dir = P(upright ? road[0] : road[1]) - P(upright ? road[1] : road[2]);
            var c = SpriteBank.Clip("ouvrier_walk");
            var cell = c.Frame(South, (int)(_time * 6 + k) % c.Length);
            // Le corps suit le boyau, pieds en avant.
            on.DrawSetTransform(P(at), dir.Angle() + Mathf.Pi / 2, new Vector2(1, 1) * Scale1 * 0.82f);
            on.DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(-cell.Anchor + new Vector2(0, 30), cell.Region.Size), cell.Region);
            on.DrawSetTransform(Vector2.Zero);
        }
    }

    // ------------------------------------------------------------------ vie et lumière

    private const float PixelsPerPerson = 66f;
    private float Scale1 => PersonMeters / _def.CourseMeters * Iso.BlockLayerH / PixelsPerPerson;

    private void Figure(Layer on, string clip, int dir, float fps, float phase, float y, float z, float size = 1)
    {
        if (z >= 0 ? z + 2 > _built : Mix <= 0 || y > _front) return;
        var c = SpriteBank.Clip(clip);
        Show(on, c.Frame(dir, Mathf.PosMod((int)((_time + phase) * fps), c.Length)), Imhotep.Game.Clip.Mirrored(dir), y, z, Scale1 * size);
    }

    private void Show(Layer on, in SpriteCell cell, bool flip, float y, float z, float s)
    {
        on.DrawSetTransform(P(y, z), 0, new Vector2(flip ? -s : s, s));
        on.DrawTextureRectRegion(SpriteBank.Atlas, new Rect2(-cell.Anchor, cell.Region.Size), cell.Region);
        on.DrawSetTransform(Vector2.Zero);
    }

    // Vers le sud : le bas-gauche de l'écran sur le chantier, la gauche vu de face.
    private int South => _facing > 0.5f ? 6 : 7;
    private int North => _facing > 0.5f ? 2 : 3;

    /// <summary>Une torche sur pied dans les salles, une petite lampe à huile posée au sol dans les couloirs bas.</summary>
    private void Lamp(Layer on, ProfileDef.RoomDef r, float y, float z)
    {
        if (Tall(r))
        {
            var f = SpriteBank.Frames("fx_torch_stand");
            Show(on, f[Mathf.PosMod((int)(_time * 8 + y), f.Length)], false, y, z, Scale1);
            return;
        }
        var at = P(y, z + 0.05f);
        float lick = 1 + 0.2f * Mathf.Sin(_time * 11 + y);
        on.DrawColoredPolygon(new[] { at + new Vector2(-0.9f, -0.7f), at + new Vector2(0.9f, -0.7f), at + new Vector2(0.55f, 0), at + new Vector2(-0.55f, 0) }, new Color("8a5230"));
        on.DrawColoredPolygon(new[] { at + new Vector2(-0.35f, -0.8f), at + new Vector2(0.35f, -0.8f), at + new Vector2(0, -0.8f - 1.5f * lick) }, new Color("ffd36a"));
    }

    /// <summary>Une salle où un homme tient debout : dans les couloirs bas, on ne dessine personne, sa tête traverserait le plafond.</summary>
    private static bool Tall(ProfileDef.RoomDef r) => r.Height > PersonMeters + 0.1f;

    private void Figures(Layer on)
    {
        bool done = Main.Sim.IsComplete, told = Main.Sim.Told;
        foreach (var r in _def.Rooms)
        {
            float Floor(float y) => Mathf.Lerp(r.Z0, r.Z1, (y - r.Y0) / (r.Y1 - r.Y0));
            foreach (float y in Lamps(r))
            {
                float z = Floor(y);
                if (z >= 0 ? z + 2 > _built : Mix <= 0 || y > _front) continue;
                Lamp(on, r, y, z);
            }
            if (told && done) continue; // le roi repose seul ; pendant la visite, vous êtes seul aussi
            // Au front de taille du couloir, un homme accroupi.
            if (told && !Tall(r) && r.Kind == "couloir" && r.Low < 0 && _front > r.Y0 && _front < r.Y1 && Floor(_front) < 0) Figure(on, "excavateur_scoop", South, 6, 0, _front - 0.7f, Floor(_front - 0.7f), 0.85f);
            switch (r.Kind)
            {
                case "galerie":
                    // Une file monte la galerie, une autre redescend.
                    float len = r.Y1 - r.Y0 - 2;
                    for (int k = 0; k < 6; k++)
                    {
                        bool up = k % 3 != 2;
                        float t = Mathf.PosMod(_time * 0.9f + k * 7.3f, len), y = r.Y0 + 1 + (up ? t : len - t);
                        Figure(on, done ? "pretre_stand" : up ? "porteur_carry" : "ouvrier_walk", up ? South : North, 8, k, done ? r.Y0 + 6 + k * 6 : y, Floor(done ? r.Y0 + 6 + k * 6 : y));
                    }
                    break;
                case "granit" when r.Y1 - r.Y0 > 4.5f:
                    if (done) { Figure(on, "pretre_stand", South, 3, 0, r.Y0 + 0.8f, r.Z0); Figure(on, "pretre_stand", North, 3, 1, r.Y0 + 4.4f, r.Z0); }
                    else { Figure(on, "tailleur_chisel", South, 7, 0, r.Y0 + 0.9f, r.Z0); Figure(on, "contremaitre_order", North, 4, 0, r.Y0 + 4.5f, r.Z0); }
                    break;
                case "chambre_chevrons":
                    Figure(on, "architecte_plan", South, 3, 0, r.Y0 + 1.7f, r.Z0);
                    if (!done) Figure(on, "tailleur_chisel", South, 7, 2, r.Y0 + 3.8f, r.Z0);
                    break;
                case "brute":
                    if (!done) for (int k = 0; k < 3; k++) Figure(on, "excavateur_dig", South, 7, k, r.Y0 + 1.2f + k * 2.6f, r.Z0 + 0.1f);
                    break;
                case "encorbellement":
                    if (r.Y1 - r.Y0 < 5) break;
                    if (done) Figure(on, "pretre_stand", South, 3, 0, r.Y0 + 1.5f, r.Z0);
                    else { Figure(on, "tailleur_chisel", South, 7, r.Y0, r.Y0 + 1.6f, r.Z0); Figure(on, "architecte_plan", North, 3, 0, r.Y1 - 1.4f, r.Z0); }
                    break;
                case "couloir" when Tall(r) && r.Low < 0 && !r.Dug && !done && r.Y1 - r.Y0 > 20:
                    // Les gravats remontent par la descenderie.
                    float front = Math.Min(_front, r.Y1), run = Math.Max(1, front - r.Y0);
                    for (int k = 0; k < 5; k++)
                    {
                        bool up = k % 2 == 0;
                        float t = Mathf.PosMod(_time * 1.1f + k * run / 5, run), y = up ? front - t : r.Y0 + t;
                        Figure(on, up ? "porteur_carry" : "ouvrier_walk", up ? North : South, 8, k, y, Floor(y));
                    }
                    break;
            }
        }
    }

    private static IEnumerable<float> Lamps(ProfileDef.RoomDef r)
    {
        float len = r.Y1 - r.Y0;
        if (r.Kind == "galerie") for (int k = 0; k < 5; k++) yield return r.Y0 + len * (k + 0.5f) / 5;
        else if (r.Kind is "chambre_chevrons" or "brute" or "encorbellement" || r.Kind == "granit" && len > 4.5f) { yield return r.Y0 + len * 0.1f; yield return r.Y0 + len * 0.93f; }
        else if (r.Kind == "couloir" && len > 30) for (int k = 0; k < 4; k++) yield return r.Y0 + len * (k + 0.6f) / 4;
    }

    private void PaintGlow(Layer on)
    {
        float flicker = 1 + 0.06f * Mathf.Sin(_time * 9) + 0.04f * Mathf.Sin(_time * 23);
        foreach (var r in _def.Rooms)
        {
            float radius = r.Kind == "galerie" ? 13 : r.Kind == "couloir" ? 7 : 10;
            foreach (float y in Lamps(r))
            {
                float z = Mathf.Lerp(r.Z0, r.Z1, (y - r.Y0) / (r.Y1 - r.Y0));
                if (z >= 0 ? z + 2 > _built : Mix <= 0 || y > _front) continue;
                var c = P(y, z + (Tall(r) ? 1.6f : 0.4f));
                float px = radius * flicker * 5f;
                on.DrawTextureRect(_halo, new Rect2(c - new Vector2(px, px) / 2, new Vector2(px, px)), false, new Color(1, 1, 1, 0.95f));
            }
        }
    }

    // ------------------------------------------------------------------ noms

    /// <summary>Noms des salles principales, en colonne à droite de la coupe, reliés par un trait fin. Taille constante à l'écran.</summary>
    private void PaintLabels(Layer on)
    {
        // Pendant un récit, les noms utiles sont portés par ses propres repères.
        if (Mix > 1.6f) { if (Main.Story is not { Arrived: true }) PaintCaptions(on); return; }
        if (Mix < 0.9f || Main.Sim.Told) return;
        float px = 1f / Main.Camera.Zoom.X, fade = Math.Min(1, (Mix - 0.9f) * 10) * Mathf.Clamp((1.6f - Mix) * 2.5f, 0, 1);
        var font = KnowledgeTheme.TitleFont;
        const int size = 20;
        var ink = new Color("f6e7c4", fade);
        // Les couloirs secondaires se lisent au clic ; ici, les grandes salles et la descenderie.
        var list = _def.Rooms.Select((r, k) => (r, k)).Where(e => RoomProgress(e.r) > 0 && IsMain(e.r))
            .OrderBy(e => P(RoomAnchor(e.r)).Y).ToList();
        if (list.Count == 0) return;
        float x = Iso.ToScreen(_area.Z, _area.Y).X + 26, first = P(RoomAnchor(list[0].r)).Y - 90, last = float.MinValue;
        for (int n = 0; n < list.Count; n++)
        {
            var (r, k) = list[n];
            var from = P(RoomAnchor(r));
            var to = new Vector2(x, Math.Max(last + 34 * px, Math.Max(first, from.Y - (x - from.X) * 0.12f)));
            last = to.Y;
            var elbow = new Vector2(to.X - 34, to.Y);
            var path = new[] { from, elbow, to };
            bool marked = k == _selected || k == _hover;
            on.DrawPolyline(path, new Color("2b1b14", 0.55f * fade), 3.6f * px, true);
            on.DrawPolyline(path, marked ? new Color("ffd84a", fade) : ink, 1.5f * px, true);
            on.DrawCircle(from, 3.4f * px, marked ? new Color("ffd84a", fade) : ink);
            on.DrawSetTransform(to + new Vector2(8 * px, 6 * px), 0, new Vector2(px, px));
            on.DrawStringOutline(font, Vector2.Zero, r.Name, HorizontalAlignment.Left, -1, size, 7, new Color("2b1b14", 0.85f * fade));
            on.DrawString(font, Vector2.Zero, r.Name, HorizontalAlignment.Left, -1, size, marked ? new Color("ffd84a", fade) : ink);
            on.DrawSetTransform(Vector2.Zero);
        }
    }

    private static bool IsMain(ProfileDef.RoomDef r) => r.Kind is "galerie" or "decharge" or "brute" or "chambre_chevrons" or "encorbellement" || r.Kind == "granit" && r.Y1 - r.Y0 > 4.5f || r.Kind == "couloir" && r.High > 0 && r.Low < 0 && r.Y1 - r.Y0 > 20;

    /// <summary>De près, chaque salle porte son nom juste à côté d'elle.</summary>
    private void PaintCaptions(Layer on)
    {
        float px = 1f / Main.Camera.Zoom.X, fade = Mathf.Clamp((Mix - 1.7f) * 4, 0, 1);
        var font = KnowledgeTheme.TitleFont;
        const int size = 19;
        foreach (var r in _def.Rooms.Where(r => IsMain(r) && RoomProgress(r) > 0.35f))
        {
            float w = font.GetStringSize(r.Name, HorizontalAlignment.Left, -1, size).X;
            var m = RoomAnchor(r);
            // Sous la salle ; le long de sa pente pour un ouvrage incliné.
            float slope = r.Kind is "galerie" or "couloir" ? Mathf.Atan2(P(r.Y0, r.Z0).Y - P(r.Y1, r.Z1).Y, P(r.Y0, r.Z0).X - P(r.Y1, r.Z1).X) : 0;
            var at = P(m.X, r.Coffin && Sealed >= 2 ? r.Low - 5.4f : r.Kind is "galerie" or "couloir" ? m.Y - r.Height / 2 - 1.2f : r.Kind == "decharge" ? r.High + 1.8f : r.Low - (r.Kind == "granit" ? 1.8f : 1.2f));
            float drop = r.Kind == "decharge" ? -6 : 20;
            on.DrawSetTransform(at, slope, new Vector2(px, px));
            on.DrawStringOutline(font, new Vector2(-w / 2, drop), r.Name, HorizontalAlignment.Left, -1, size, 7, new Color("1c1210", 0.85f * fade));
            on.DrawString(font, new Vector2(-w / 2, drop), r.Name, HorizontalAlignment.Left, -1, size, new Color("f6e7c4", fade));
        }
        on.DrawSetTransform(Vector2.Zero);
    }

    private static Vector2 RoomAnchor(ProfileDef.RoomDef r)
    {
        float t = r.Kind == "couloir" ? 0.45f : 0.5f;
        return new Vector2(Mathf.Lerp(r.Y0, r.Y1, t), Mathf.Lerp(r.Z0, r.Z1, t) + r.Height / 2);
    }
}
