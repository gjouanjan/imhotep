using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Le plateau de Gizeh vers 2535 av. J.-C., autour du Sphinx : temple de la vallée et chaussée de Khéphren, port et ville à l'est, camp des
/// équipes au sud, et au loin les pyramides, à leur vraie taille et à leur vraie distance : Khéops et ses reines, achevées, et Khéphren, qui monte encore.
/// Mykérinos n'existe pas encore. Positions en mètres depuis le milieu de la statue (x vers l'est, y vers le sud), d'après les plans publiés ;
/// le temple de la vallée est décalé d'une dizaine de mètres vers le sud pour laisser voir l'esplanade ; camp, port et maisons sont supposés.
/// </summary>
public partial class PlateauDecor : Node2D
{
    /// <summary>Le plateau des pyramides domine le Sphinx d'environ quarante mètres.</summary>
    private const float High = 40, HighWest = 50;
    private static readonly (string Id, string Name, float X, float Y, float Base, float Height, float Rise)[] Pyramids =
    {
        ("kheops", "Pyramide de Khéops", -329, -435, 230.3f, 146.6f, High), ("", "Pyramide de reine, G Ia", -169, -485, 47, 30.3f, High), ("", "Pyramide de reine, G Ib", -169, -425, 47, 30, High),
        ("", "Pyramide de reine, G Ic", -169, -365, 47, 29.6f, High), ("khephren", "Pyramide de Khéphren", -651, -95, 215.3f, 143.5f, HighWest),
    };
    /// <summary>Ce qu'il faut voir du plateau : le pied et la pointe des deux grandes pyramides.</summary>
    internal static readonly (float, float, float)[] Corners = { (-780, 40, HighWest), (-651, -95, HighWest + 160), (-329, -435, High + 165), (-60, -540, High), (110, 60, 0) };

    private readonly List<(Sprite2D Sprite, SpriteCell[] Frames, float Fps, float Phase)> _loops = new();
    private readonly List<(Sprite2D Sprite, float X, float Speed)> _boats = new();
    private Vector2 _foot;
    private ShaderMaterial _land = null!;
    private TombSimulation _sim = null!;
    private ScenicBatch _still = null!;
    private NeighbourPyramid? _rising;
    private float _finished = 21;
    private float _time, _flood;

    public void Init(TombSimulation sim, Node2D entities, Vector2 origin)
    {
        _sim = sim;
        _foot = new Vector2(sim.Plan.FacadeAt.X, sim.Plan.FacadeAt.Y);
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 3, Seed = 11 } };
        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rive.gdshader") };
        _land.SetShaderParameter("sable", TombArt.Ground(0));
        _land.SetShaderParameter("bruit", noise);
        _land.SetShaderParameter("pied", _foot);
        _land.SetShaderParameter("est", true);
        _land.SetShaderParameter("nil", new Vector2(142, 262));
        var ground = new Rect2(origin, Vector2.Zero).Grow(90000);
        AddChild(new Polygon2D { Material = _land, ZIndex = -28, Position = -origin, Polygon = new[] { ground.Position, new Vector2(ground.End.X, ground.Position.Y), ground.End, new Vector2(ground.Position.X, ground.End.Y) } });

        var far = new Node2D { Name = "Au loin", ZIndex = -24 };
        AddChild(far);
        far.AddChild(new Far { ZIndex = 0 });
        foreach (var p in Pyramids.OrderBy(p => p.X + p.Y))
        {
            var shape = new Surroundings.Neighbour { Name = p.Name, BaseMeters = p.Base, HeightMeters = p.Height, Monument = p.Id };
            // Une pyramide déjà bâtie par le joueur garde la forme qu'il lui a donnée.
            if (p.Id != "" && CampaignSession.Progress.JudgementOf(p.Id) is { } built) shape.Take(Imhotep.Simulation.Monuments.MonumentDefinition.FromJson(Godot.FileAccess.GetFileAsString(TombScene.DataPath(p.Id))), built);
            var pyramid = NeighbourPyramid.Add(shape, new Vector2(p.X, p.Y), far, far, p.Rise);
            if (p.Id != "khephren") continue;
            // Le Sphinx est taillé dans les mêmes années : la pyramide du roi monte encore. Si le joueur l'a bâtie, elle finit l'année où il l'a finie.
            _rising = pyramid;
            if (CampaignSession.Progress.JudgementOf(p.Id) is { Year: > 0 } own) _finished = own.Year;
            Raise();
        }

        entities.AddChild(new Masses { Position = Iso.ToScreen(_foot.X + 90, _foot.Y + 97), Paint = ValleyTemple, Origin = _foot });
        entities.AddChild(new Masses { Position = Iso.ToScreen(_foot.X - 20, _foot.Y + 51), Paint = Causeway, Origin = _foot });
        entities.AddChild(_still = new ScenicBatch { Name = "Autour" });
        Camp(entities);
    }

    private static float Roll(int k, int salt) => ((uint)(k * 73 + salt * 1999) * 2654435761u ^ (uint)(k * 73 + salt * 1999) * 40503u) % 10007 / 10007f;
    private void Still(string name, float x, float y, bool flip = false) => _still.Add(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), Scenery.SizeOf(name) * (name.StartsWith("palm") || name.StartsWith("doum") ? 0.8f : 1f), flip);

    private Sprite2D Put(Node2D entities, string name, float x, float y, bool flip = false)
    {
        var s = SpriteBank.NewSprite(name, Iso.ToScreen(_foot.X + x, _foot.Y + y), flip);
        s.Scale = Vector2.One * Scenery.SizeOf(name);
        entities.AddChild(s);
        return s;
    }

    private void Camp(Node2D entities)
    {
        foreach (var (name, x, y) in new[]
                 {
                     // Ateliers entre l'esplanade et la chaussée.
                     ("stone_workshop_2x2_active", 6f, 40f), ("carpentry_2x2_active", 13f, 42f), ("stock_cedar_1x1_lvl4", 17f, 40f), ("beams_lashed", 9.5f, 38.5f), ("stock_rope_1x1_lvl4", 19.5f, 41f), ("rest_shelter_2x2_idle", 26f, 42f),
                     ("physician_tent_2x2_idle", -4f, 39f), ("rest_shelter_2x2_idle", -14f, 38f), ("scribes_office_2x2_idle", 33f, 44f), ("stock_beer_1x1_lvl4", 29.5f, 41f),
                     // Le camp des équipes, au sud de la chaussée.
                     ("bakery_2x2_active", 14f, 68f), ("brewery_2x2_active", 20f, 70f), ("granary_2x2_idle", 26f, 69f), ("granary_2x2_idle", 29.5f, 70f), ("kitchen_2x2_active", 8f, 70f), ("storehouse_3x3_idle", 34f, 75f),
                     ("house_lvl2_2x2_idle1", 0f, 66f), ("house_lvl2_2x2_idle2", -7f, 64f), ("house_lvl2_2x2_idle3", -14f, 62f), ("house_lvl2_2x2_idle1", -22f, 60f), ("house_lvl2_2x2_idle2", -30f, 58f), ("house_lvl2_2x2_idle3", -38f, 56f),
                     ("house_lvl1_1x1_idle1", -3f, 72f), ("house_lvl1_1x1_idle2", -9f, 71f), ("house_lvl1_1x1_idle3", -15f, 69f), ("house_lvl1_1x1_idle4", -21f, 67f), ("house_lvl1_1x1_idle1", -27f, 65f), ("house_lvl1_1x1_idle2", -33f, 64f),
                     ("house_lvl2_2x2_idle2", 2f, 78f), ("house_lvl2_2x2_idle3", -6f, 77f), ("house_lvl2_2x2_idle1", -14f, 76f), ("house_lvl2_2x2_idle2", -22f, 74f), ("house_lvl1_1x1_idle3", 10f, 79f), ("house_lvl1_1x1_idle4", 17f, 78f),
                     ("stock_grain_1x1_lvl4", 24f, 73f), ("stock_mudbrick_1x1_lvl4", -28f, 71f), ("stock_grain_1x1_lvl3", 11f, 73f),
                     // La ville de l'est, entre les temples et le port.
                     ("house_lvl2_2x2_idle1", 104f, -34f), ("house_lvl2_2x2_idle2", 111f, -31f), ("house_lvl2_2x2_idle3", 118f, -35f), ("house_lvl2_2x2_idle1", 107f, -26f), ("house_lvl1_1x1_idle1", 114f, -25f), ("house_lvl1_1x1_idle2", 119f, -27f),
                     ("house_lvl2_2x2_idle2", 105f, -17f), ("house_lvl1_1x1_idle3", 111f, -18f), ("house_lvl2_2x2_idle3", 117f, -17f), ("granary_2x2_idle", 124f, -21f), ("house_lvl1_1x1_idle4", 109f, -10f), ("house_lvl2_2x2_idle1", 116f, -9f),
                     ("house_lvl2_2x2_idle3", 103f, -44f), ("house_lvl2_2x2_idle2", 112f, -42f), ("house_lvl1_1x1_idle2", 120f, -43f), ("house_lvl1_1x1_idle4", 98f, -37f), ("house_lvl1_1x1_idle1", 99f, -28f),
                     // Le port.
                     ("landing_stage_3x2_active", 137f, 18f), ("landing_stage_3x2_active", 137f, 34f), ("storehouse_3x3_idle", 119f, 14f), ("stock_grain_1x1_lvl4", 126f, 18f), ("stock_grain_1x1_lvl4", 128f, 19.5f), ("stock_beer_1x1_lvl4", 126.5f, 22f),
                     ("stock_cedar_1x1_lvl4", 125f, 30f), ("stock_cedar_1x1_lvl3", 127.5f, 31f), ("stock_rope_1x1_lvl4", 130f, 28f), ("storehouse_3x3_idle", 118f, 36f),
                 })
            Still(name, x, y);
        for (int k = 0; k < 190; k++)
        {
            float y = -150 + k * 1.7f, n = Roll(k, 2), x = 128 + Roll(k, 3) * 8;
            bool port = y is > 8 and < 44;
            if (!port && n < 0.35f) Still($"palm_{(n < 0.12f ? "medium" : "large")}_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!port && n < 0.45f) Still($"doum_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!port && n < 0.6f) Still($"tamarisk_f0{1 + k % 3}", x - 3, y);
            else if (n < 0.9f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", 140 + Roll(k, 5) * 3, y);
            if (!port && Roll(k, 6) < 0.3f) Still($"palm_medium_f0{1 + k % 3}", 119 + Roll(k, 7) * 8, y);
            if (Roll(k, 9) < 0.6f) Still($"palm_{(k % 3 == 0 ? "large" : "medium")}_f0{1 + k % 3}", 270 + Roll(k, 7) * 12, y);
        }
        // Touffes et pierres du désert, au sud du camp et au bord du plateau.
        for (int k = 0; k < 90; k++)
        {
            float x = -110 + Roll(k, 11) * 230, y = 84 + Roll(k, 12) * 70;
            if (x is > 40 and < 96 && y < 100) continue;
            Still(k % 3 == 0 ? "rock_small" : k % 3 == 1 ? $"scrub_f0{1 + k % 3}" : "rock_medium", x, y, k % 2 == 0);
        }
        _still.Build();
        void Loop(string name, float x, float y, float fps) { var s = Put(entities, name + "_0", x, y); _loops.Add((s, SpriteBank.Frames(name), fps, x + 100)); }
        Loop("fx_campfire", 5f, 74f, 8); Loop("fx_campfire", -18f, 71.5f, 8); Loop("fx_campfire", 108f, -21f, 8);
        Loop("tailleur_chisel_se", 8f, 43f, 7); Loop("charpentier_saw_se", 15f, 45f, 6); Loop("boulanger_knead_se", 16.5f, 72f, 5); Loop("scribe_write_se", 34f, 47f, 3); Loop("ouvrier_eat_se", 6.4f, 75f, 4); Loop("ouvrier_eat_se", -16.6f, 72.4f, 4);
        Loop("scribe_count_se", 128f, 23f, 3); Loop("duo_chat_se", 106f, -13f, 3); Loop("duo_chat_se", 11f, 75f, 3);
        foreach (var (name, x, y, flip) in new[] { ("boat_cargo_rowing_e", 146f, 20f, true), ("boat_barge_empty_se", 148f, 36f, true), ("boat_skiff_e", 146f, 6f, true) }) Put(entities, name, x, y, flip);
        // Le fleuve descend vers le nord ; les voiles le remontent, vent dans le dos.
        foreach (var (name, x, speed, flip) in new[] { ("boat_cargo_sail_e", 168f, 1.5f, true), ("boat_cargo_rowing_e", 188f, -1.1f, false), ("boat_skiff_e", 158f, 0.7f, true), ("boat_cargo_sail_e", 210f, 1.2f, true) }) _boats.Add((Put(entities, name, x, 0, flip), x, speed));
    }

    /// <summary>
    /// Hauteur atteinte par la pyramide de Khéphren. Sur son chantier, les trois quarts des pierres sont posés vers l'an 16, et le cœur est fini
    /// deux ans avant le parement ; le volume monte régulièrement, donc la hauteur de plus en plus vite.
    /// </summary>
    private void Raise()
    {
        if (_rising == null || _sim.Date is not { } date) return;
        float year = date.Year + (date.Season == Simulation.Supply.Season.Epagomenal ? 1 : ((int)date.Season * 4 + date.Month - 1) / 12f), top = _finished - 2;
        float stones = top <= 16 ? 1 : Mathf.Clamp(0.75f + 0.25f * (year - 16) / (top - 16), 0.75f, 1);
        _rising.Raised = 1 - Mathf.Pow(1 - stones, 1 / 3f);
    }

    public void Refresh(float delta)
    {
        Raise();
        float dt = delta * Math.Min(_sim.Speed, 3);
        _time += dt;
        _land.SetShaderParameter("temps", _time);
        _flood = Mathf.MoveToward(_flood, _sim.Date is { Season: Simulation.Supply.Season.Akhet } ? 1 : 0, delta * 0.25f);
        _land.SetShaderParameter("monte", _flood);
        foreach (var (s, frames, fps, phase) in _loops) SpriteBank.Show(s, frames[(int)(_time * fps + phase) % frames.Length]);
        for (int k = 0; k < _boats.Count; k++)
        {
            var (sprite, x, speed) = _boats[k];
            sprite.Position = Iso.ToScreen(_foot.X + x, _foot.Y + Mathf.PosMod(k * 71 + 150 + _time * speed, 300) - 150) + new Vector2(0, 3 * Mathf.Sin(_time * 1.3f + k));
        }
    }

    // ------------------------------------------------------------------ volumes

    private partial class Masses : Node2D
    {
        public Action<CanvasItem, Texture2D> Paint = (_, _) => { };
        public Vector2 Origin;
        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;
        public override void _Draw()
        {
            DrawSetTransform(Iso.ToScreen(Origin.X, Origin.Y) - Position);
            Paint(this, TombArt.Ground(3, 0.45f));
        }
    }

    /// <summary>
    /// Temple de la vallée de Khéphren : 45 m de côté, une douzaine de mètres de haut, murs habillés de granit d'Assouan, deux portes à l'est,
    /// une petite cour à piliers sur le toit ; il est achevé.
    /// </summary>
    private static void ValleyTemple(CanvasItem on, Texture2D grain)
    {
        const float x = 44, y = 52, side = 45, h = 12, lean = 1.6f, parapet = 1.8f;
        Color wall = new("c4937c"), slab = new("dcc394"), seam = new(0.35f, 0.22f, 0.12f, 0.32f);
        on.DrawPolygon(new[] { Iso.ToScreen(x + side, y), Iso.ToScreen(x + side + 9, y + 3), Iso.ToScreen(x + side + 9, y + side + 3), Iso.ToScreen(x + side, y + side) }, new[] { new Color(0.24f, 0.13f, 0.16f, 0.32f) });
        // Le quai de pierre devant les portes.
        on.DrawColoredPolygon(Masonry.Box(x + side, y + 4, 8, side - 8).Select(p => Masonry.P(p, 0)).ToArray(), new Color("e3cb9b"));
        for (float s = 0; s <= side - 8; s += 3.7f) on.DrawLine(Masonry.P(new(x + side, y + 4 + s), 0), Masonry.P(new(x + side + 8, y + 4 + s), 0), seam, 2);
        var foot = Masonry.Box(x, y, side, side);
        Masonry.Prism(on, foot, 0, h, wall, grain, 5, lean);
        Masonry.Stones(on, foot, 0, h, 1.5f, 3.4f, lean);
        // Couronnement arrondi, un peu en saillie.
        Masonry.Prism(on, Masonry.Box(x + lean - 0.4f, y + lean - 0.4f, side - 2 * lean + 0.8f, side - 2 * lean + 0.8f), h, h + 0.8f, wall.Lightened(0.14f), grain, 3);
        float i0 = lean + parapet, inner = side - 2 * i0;
        Masonry.Pit(on, x + i0, y + i0, inner, inner, h + 0.8f, h - 0.4f, wall, slab);
        // Dalles du toit : de longues pierres posées d'un pilier à l'autre.
        float end = inner - 1.1f;
        for (int k = 1; k < 13; k++) on.DrawLine(Masonry.P(new(x + i0 + k * inner / 13, y + i0), h - 0.4f), Masonry.P(new(x + i0 + k * inner / 13, y + i0 + end), h - 0.4f), seam, 2.5f);
        for (int k = 0; k < 13; k++) for (int j = 1; j < 5; j++)
        {
            float at = y + i0 + (j + (k % 2 == 0 ? 0 : 0.5f)) * inner / 5.5f;
            on.DrawLine(Masonry.P(new(x + i0 + k * inner / 13, at), h - 0.4f), Masonry.P(new(x + i0 + Mathf.Min(end, (k + 1) * inner / 13), at), h - 0.4f), seam, 2.5f);
        }
        // Fentes de lumière au-dessus de la salle, et petite cour à six piliers.
        for (int k = 0; k < 5; k++) Masonry.Pit(on, x + 31, y + 9 + k * 5.6f, 2.6f, 0.9f, h - 0.4f, h - 1.2f, slab, new Color("33211a"));
        Masonry.Pit(on, x + 9, y + 11, 16, 15, h - 0.4f, h - 4.4f, wall, new Color("cdb68b"));
        for (int row = 0; row < 2; row++) for (int k = 0; k < 3; k++)
        {
            var pillar = Masonry.Box(x + 11 + k * 3.6f, y + 13.2f + row * 5, 1.2f, 1.2f);
            Masonry.Prism(on, pillar, h - 4.4f, h - 1.0f, Masonry.Granite, grain, 2);
        }
        foreach (float door in new[] { 10f, 32f })
        {
            // Portes encadrées de granit poli, à l'est, sous un linteau.
            Vector2 A(float at, float z) => Masonry.P(new(x + side - lean * z / h, y + door + at), z);
            on.DrawColoredPolygon(new[] { A(-1.6f, 0), A(4.6f, 0), A(4.6f, 8.4f), A(-1.6f, 8.4f) }, new Color("7c4a3f"));
            on.DrawColoredPolygon(new[] { A(-2f, 7), A(5f, 7), A(5f, 8.6f), A(-2f, 8.6f) }, new Color("925a4b"));
            on.DrawColoredPolygon(new[] { A(0, 0), A(3, 0), A(3, 6.4f), A(0, 6.4f) }, new Color("2a1a15"));
            on.DrawPolyline(new[] { A(-1.6f, 0), A(-1.6f, 7), A(-2f, 7), A(-2f, 8.6f), A(5f, 8.6f), A(5f, 7), A(4.6f, 7), A(4.6f, 0) }, new Color("4a2a20", 0.7f), 3);
        }
    }

    /// <summary>La chaussée couverte qui monte du temple de la vallée au pied de Khéphren.</summary>
    private static void Causeway(CanvasItem on, Texture2D grain)
    {
        (float X, float Y, float Z)[] way = { (-434, -95, HighWest - 4), (-60, 37, 1), (45, 62, 0) };
        for (int leg = 0; leg + 1 < way.Length; leg++)
        {
            var (a, b) = (way[leg], way[leg + 1]);
            Vector2 from = new(a.X, a.Y), to = new(b.X, b.Y), side = new Vector2(-(to - from).Y, (to - from).X).Normalized() * 2.6f;
            int n = (int)(from.DistanceTo(to) / 6);
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)n, u = (k + 1) / (float)n;
                Vector2 p = from.Lerp(to, t), q = from.Lerp(to, u);
                float zp = Mathf.Lerp(a.Z, b.Z, t), zq = Mathf.Lerp(a.Z, b.Z, u);
                float tone = 1 + 0.05f * Mathf.Sin(k * 12.9f);
                Color south = new(0.86f * tone, 0.76f * tone, 0.58f * tone), top = new(0.95f * tone, 0.87f * tone, 0.70f * tone);
                on.DrawPolygon(new[] { Masonry.P(p + side, zp), Masonry.P(q + side, zq), Masonry.P(q + side, zq + 3.4f), Masonry.P(p + side, zp + 3.4f) }, new[] { south });
                on.DrawPolygon(new[] { Masonry.P(p - side, zp + 3.4f), Masonry.P(q - side, zq + 3.4f), Masonry.P(q + side, zq + 3.4f), Masonry.P(p + side, zp + 3.4f) }, new[] { top });
                // Trois assises à joints décalés, les dalles du toit et la fente qui éclaire le couloir.
                Vector2 On(float along, float up) => Masonry.P(p.Lerp(q, along) + side, Mathf.Lerp(zp, zq, along) + up);
                Vector2 Roof(float along, float across) => Masonry.P(p.Lerp(q, along) + side * across, Mathf.Lerp(zp, zq, along) + 3.4f);
                Color seam = new("7d6040", 0.45f);
                for (int c = 0; c < 3; c++)
                {
                    float up = 3.4f * c / 3, shift = c % 2 == 0 ? 0 : 0.25f;
                    if (c > 0) on.DrawLine(On(0, up), On(1, up), seam, 2.5f);
                    on.DrawLine(On(shift, up), On(shift, up + 3.4f / 3), seam, 2.5f);
                    on.DrawLine(On(shift + 0.5f, up), On(shift + 0.5f, up + 3.4f / 3), seam, 2.5f);
                }
                for (int c = 0; c < 3; c++) on.DrawLine(Roof(c / 3f, -1), Roof(c / 3f, 1), seam, 2.5f);
                on.DrawLine(Roof(0.1f, 0), Roof(0.9f, 0), new Color("4a3422", 0.8f), 7);
                on.DrawLine(Masonry.P(p + side, zp + 3.4f), Masonry.P(q + side, zq + 3.4f), new Color("7d6040", 0.7f), 4);
            }
        }
    }

    /// <summary>Au pied des pyramides : dallages, temples hauts et rues de mastabas. Ils ne se voient que de loin.</summary>
    private partial class Far : Node2D
    {
        public override void _Draw()
        {
            foreach (var p in Pyramids.OrderBy(p => p.X + p.Y))
            {
                float half = p.Base / 2 + (p.Base > 100 ? 11 : 4);
                DrawColoredPolygon(Masonry.Box(p.X - half, p.Y - half, half * 2, half * 2).Select(q => Masonry.P(q, p.Rise)).ToArray(), new Color("efe0b8", 0.75f));
            }
            var tombs = new List<(float X, float Y, float W, float D, float H)>();
            // Cimetière de l'est, au-delà des reines, et cimetière de l'ouest, derrière Khéops.
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) tombs.Add((-120 + i * 34 - 4, -500 + j * 52, 17, 40, 8));
            for (int i = 0; i < 11; i++) for (int j = 0; j < 7; j++) if (Roll(i * 11 + j, 21) < 0.9f) tombs.Add((-520 - i * 26, -545 + j * 30, 11, 23, 5));
            foreach (var (x, y, w, d, h) in tombs.OrderBy(t => t.X + t.Y))
            {
                var foot = Masonry.Box(x, y, w, d);
                DrawColoredPolygon(new[] { new Vector2(x + w, y), new Vector2(x + w + h * 0.9f, y + h * 0.3f), new Vector2(x + w + h * 0.9f, y + d + h * 0.3f), new Vector2(x + w, y + d) }.Select(q => Masonry.P(q, High)).ToArray(), new Color(0.24f, 0.13f, 0.16f, 0.3f));
                Masonry.Prism(this, foot, High, High + h, Masonry.Limestone.Darkened(0.12f * Roll((int)(x * 3 + y), 31)), null, 6, 0.8f);
                Masonry.Stones(this, foot, High, High + h, h / 4, 5, 0.8f, 5, 0.12f);
                // Fausse porte et chapelle sur la face est, deux puits sur le toit.
                Vector2 A(float at, float z) => Masonry.P(new(x + w - 0.8f * z / h, y + at), High + z);
                DrawColoredPolygon(new[] { A(d * 0.75f, 0), A(d * 0.75f + 3, 0), A(d * 0.75f + 3, h * 0.6f), A(d * 0.75f, h * 0.6f) }, new Color("4c3524"));
                foreach (float at in new[] { 0.35f, 0.62f }) Masonry.Pit(this, x + w * 0.4f, y + d * at, 3, 3, High + h, High + h - 2, Masonry.Limestone, new Color("4c3524"));
            }
            HighTemple(-329 + 128, -461, 40, 52, High, 9);      // temple haut de Khéops
            HighTemple(-651 + 122, -120, 95, 50, HighWest, 11); // temple haut de Khéphren
        }

        /// <summary>Temple haut : une enceinte de pierre, une cour à piliers en son milieu, les pièces du culte contre la pyramide.</summary>
        private void HighTemple(float x, float y, float w, float d, float rise, float h)
        {
            var foot = Masonry.Box(x, y, w, d);
            Masonry.Prism(this, foot, rise, rise + h, Masonry.Limestone, null, 6, 1);
            Masonry.Stones(this, foot, rise, rise + h, h / 5, 6, 1, 5, 0.12f);
            Vector2 court = new(x + w * 0.38f, y + d * 0.16f), size = new(w * 0.34f, d * 0.68f);
            Masonry.Pit(this, court.X, court.Y, size.X, size.Y, rise + h, rise + 1, Masonry.Limestone, new Color("d8c08e"));
            float pillar = Mathf.Min(size.X, size.Y) * 0.09f;
            for (int k = 0; k < 6; k++) Masonry.Prism(this, Masonry.Box(court.X + size.X * 0.12f, court.Y + size.Y * (0.06f + k * 0.115f), pillar, pillar), rise + 1, rise + h - 1, Masonry.Granite, null, 3);
            for (int k = 1; k < 5; k++) Masonry.Prism(this, Masonry.Box(court.X + size.X * (0.12f + k * 0.13f), court.Y + size.Y * 0.06f, pillar, pillar), rise + 1, rise + h - 1, Masonry.Granite, null, 3);
            for (int k = 0; k < 5; k++) Masonry.Pit(this, x + w * 0.1f, y + d * (0.14f + k * 0.155f), w * 0.18f, d * 0.08f, rise + h, rise + h - 2, Masonry.Limestone, new Color("8a6d48"));
        }
    }
}
